// EVA Control sound module (Windows Audio Processing Object).
//
// Windows loads this DLL into its audio engine (audiodg.exe) for the EVA speaker and microphone
// endpoints. It applies the EQ / boost / balance written by the EVA Control app to
//   %ProgramData%\EVAControl\engine.cfg
// and reloads that file on change - no restart needed.
//
// Safety rules followed here:
//  * the real-time path (APOProcess) never allocates, locks, waits or touches files;
//  * anything unexpected (unknown device, bad config, non-finite samples) means "pass audio through";
//  * no COM/registry work happens outside Initialize / LockForProcess / DllRegisterServer.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <objbase.h>
#include <propsys.h>
#include <propvarutil.h>
#include <mmdeviceapi.h>
#include <audioenginebaseapo.h>
#include <baseaudioprocessingobject.h>
#include <xmmintrin.h>
#include <pmmintrin.h>
#include <atomic>
#include <mutex>
#include <new>
#include <string>
#include <vector>
#include <cstring>
#include <cstdarg>
#include <cwchar>
#include "config.h"
#include "denoise.h"

// Same code, two registrations, so one endpoint can use us in either slot without processing twice:
// {02F5C086-7942-4A7A-83AA-4BD45831976F}  stream effect (SFX)
static const CLSID CLSID_EvaApo = { 0x02f5c086, 0x7942, 0x4a7a, { 0x83, 0xaa, 0x4b, 0xd4, 0x58, 0x31, 0x97, 0x6f } };
// {90D0C079-45C2-4578-86C9-1F3875029204}  endpoint effect (EFX)
static const CLSID CLSID_EvaApoEfx = { 0x90d0c079, 0x45c2, 0x4578, { 0x86, 0xc9, 0x1f, 0x38, 0x75, 0x02, 0x92, 0x04 } };
// PKEY_AudioEndpoint_GUID
static const PROPERTYKEY PK_EndpointGuid = { { 0x1da5d803, 0xd492, 0x4edd, { 0x8c, 0x23, 0xe0, 0xc0, 0xff, 0xee, 0x7f, 0x0e } }, 4 };

static const wchar_t kVersion[] = L"3";   // 2: limiter, noise gate, click-free gain changes; 3: AI noise suppression, gate before boost
static HMODULE g_module = nullptr;
static std::atomic<long> g_objects{ 0 };
static std::atomic<long> g_locks{ 0 };

#define EVA_APO_FLAGS (APO_FLAG)(APO_FLAG_INPLACE | APO_FLAG_SAMPLESPERFRAME_MUST_MATCH | APO_FLAG_FRAMESPERSECOND_MUST_MATCH | APO_FLAG_BITSPERSAMPLE_MUST_MATCH)
static CRegAPOProperties<1> g_regProps(CLSID_EvaApo, L"EVA Control", L"EVA Control (open source)", 1, 0,
    __uuidof(IAudioProcessingObject), EVA_APO_FLAGS);
static CRegAPOProperties<1> g_regPropsEfx(CLSID_EvaApoEfx, L"EVA Control (endpoint)", L"EVA Control (open source)", 1, 0,
    __uuidof(IAudioProcessingObject), EVA_APO_FLAGS);

static std::wstring ConfigPath() {
    wchar_t buf[MAX_PATH];
    DWORD n = GetEnvironmentVariableW(L"EVA_ENGINE_CONFIG", buf, MAX_PATH);   // test override
    if (n > 0 && n < MAX_PATH) return buf;
    n = GetEnvironmentVariableW(L"ProgramData", buf, MAX_PATH);
    std::wstring base = (n > 0 && n < MAX_PATH) ? std::wstring(buf) : L"C:\\ProgramData";
    return base + L"\\EVAControl\\engine.cfg";
}

// Diagnostic log (never called from the real-time path): %ProgramData%\EVAControl\engine.log, capped at 256 KB.
static void Log(const wchar_t* fmt, ...) {
    static std::mutex m;
    std::lock_guard<std::mutex> lk(m);
    wchar_t path[MAX_PATH];
    DWORD n = GetEnvironmentVariableW(L"ProgramData", path, MAX_PATH);
    if (!n || n >= MAX_PATH - 40) return;
    wcscat_s(path, L"\\EVAControl\\engine.log");
    HANDLE f = CreateFileW(path, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_ALWAYS, 0, nullptr);
    if (f == INVALID_HANDLE_VALUE) return;
    LARGE_INTEGER size{};
    if (GetFileSizeEx(f, &size) && size.QuadPart < 256 * 1024) {
        wchar_t msg[600];
        SYSTEMTIME t; GetLocalTime(&t);
        int k = swprintf_s(msg, L"%02u:%02u:%02u.%03u pid %lu  ", t.wHour, t.wMinute, t.wSecond, t.wMilliseconds, GetCurrentProcessId());
        va_list va; va_start(va, fmt);
        if (k > 0) vswprintf_s(msg + k, 600 - k - 3, fmt, va);
        va_end(va);
        wcscat_s(msg, L"\r\n");
        char utf8[1800];
        int len = WideCharToMultiByte(CP_UTF8, 0, msg, -1, utf8, sizeof(utf8), nullptr, nullptr);
        DWORD w; if (len > 1) WriteFile(f, utf8, (DWORD)(len - 1), &w, nullptr);
    }
    CloseHandle(f);
}

static const wchar_t* ModeName(const GUID& g) {
    static const GUID raw = { 0x9e90ea20, 0xb493, 0x4fd1, { 0xa1, 0xa8, 0x7e, 0x13, 0x61, 0xa9, 0x56, 0xcf } };
    static const GUID def = { 0xc18e2f7e, 0x933d, 0x4965, { 0xb7, 0xd1, 0x1e, 0xef, 0x22, 0x8d, 0x2a, 0xf3 } };
    static const GUID comm = { 0x98951333, 0xb9cd, 0x48b1, { 0xa0, 0xa3, 0xff, 0x40, 0x68, 0x2d, 0x73, 0xf7 } };
    if (g == raw) return L"raw"; if (g == def) return L"default"; if (g == comm) return L"communications";
    if (g == GUID_NULL) return L"none";
    return L"other";
}

class EvaApo;

// ---------------------------------------------------------------------------------------------
// One background thread per process watches the config file and rebuilds filter coefficients for
// every active APO instance. It holds a module reference so the DLL can't unload underneath it.
class Watcher {
public:
    static Watcher& Get() { static Watcher w; return w; }
    void Add(EvaApo* a);
    void Remove(EvaApo* a);
private:
    static DWORD WINAPI ThreadMain(LPVOID);
    void Loop();
    bool Reload();
    std::mutex m_;
    std::vector<EvaApo*> clients_;
    std::vector<eva::Section> config_;
    bool running_ = false;
    FILETIME lastWrite_ = {};
    ULONGLONG lastSize_ = ~0ull;
};

// ---------------------------------------------------------------------------------------------
class EvaApo : public CBaseAudioProcessingObject, public IAudioSystemEffects2 {
public:
    // The Windows audio engine creates APOs inside its own wrapper object (COM aggregation), so this
    // class has the usual two IUnknowns: `inner_` owns the lifetime, the public one delegates to the outer object.
    explicit EvaApo(char stage, IUnknown* outer) : CBaseAudioProcessingObject(stage == 'e' ? g_regPropsEfx : g_regProps), stage_(stage) {
        inner_.self = this;
        outer_ = outer ? outer : static_cast<IUnknown*>(&inner_);
        g_objects++; for (auto& c : slots_) eva::Build(nullptr, 48000, 2, c);
    }
    virtual ~EvaApo() { if (states_) { Watcher::Get().Remove(this); delete[] states_; } g_objects--; }

    struct Inner : IUnknown {
        EvaApo* self = nullptr;
        STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override { return self->InnerQueryInterface(riid, ppv); }
        STDMETHODIMP_(ULONG) AddRef() override { return (ULONG)InterlockedIncrement(&self->ref_); }
        STDMETHODIMP_(ULONG) Release() override { ULONG r = (ULONG)InterlockedDecrement(&self->ref_); if (!r) delete self; return r; }
    };
    Inner inner_;

    HRESULT InnerQueryInterface(REFIID riid, void** ppv) {
        if (!ppv) return E_POINTER;
        *ppv = nullptr;
        if (riid == __uuidof(IUnknown)) { *ppv = static_cast<IUnknown*>(&inner_); inner_.AddRef(); return S_OK; }
        if (riid == __uuidof(IAudioProcessingObject)) *ppv = static_cast<IAudioProcessingObject*>(this);
        else if (riid == __uuidof(IAudioProcessingObjectRT)) *ppv = static_cast<IAudioProcessingObjectRT*>(this);
        else if (riid == __uuidof(IAudioProcessingObjectConfiguration)) *ppv = static_cast<IAudioProcessingObjectConfiguration*>(this);
        else if (riid == __uuidof(IAudioSystemEffects) || riid == __uuidof(IAudioSystemEffects2)) *ppv = static_cast<IAudioSystemEffects2*>(this);
        else return E_NOINTERFACE;   // Windows probes many optional interfaces; not worth logging
        static_cast<IUnknown*>(*ppv)->AddRef();   // delegating AddRef -> outer object when aggregated
        return S_OK;
    }

    // Public IUnknown: delegates (to the outer object when aggregated, otherwise to inner_).
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override { return outer_->QueryInterface(riid, ppv); }
    STDMETHODIMP_(ULONG) AddRef() override { return outer_->AddRef(); }
    STDMETHODIMP_(ULONG) Release() override { return outer_->Release(); }

    // IAudioProcessingObject
    STDMETHODIMP Initialize(UINT32 cbDataSize, BYTE* pbyData) override {
        if (!pbyData && cbDataSize) return E_POINTER;
        IPropertyStore* props = nullptr;
        if (cbDataSize == sizeof(APOInitSystemEffects2)) {
            auto* init = reinterpret_cast<APOInitSystemEffects2*>(pbyData);
            props = init->pAPOEndpointProperties;
            discoveryOnly_ = init->InitializeForDiscoveryOnly != FALSE;
        } else if (cbDataSize == sizeof(APOInitSystemEffects)) {
            props = reinterpret_cast<APOInitSystemEffects*>(pbyData)->pAPOEndpointProperties;
        } else if (cbDataSize != sizeof(APOInitBaseStruct) && cbDataSize != 0) {
            return E_INVALIDARG;
        }
        if (props) {
            PROPVARIANT v; PropVariantInit(&v);
            if (SUCCEEDED(props->GetValue(PK_EndpointGuid, &v)) && v.vt == VT_LPWSTR && v.pwszVal) endpoint_ = eva::Lower(v.pwszVal);
            PropVariantClear(&v);
        }
        Log(L"Initialize  stage=%c size=%u endpoint=%s mode=%s discovery=%d", stage_, cbDataSize, endpoint_.empty() ? L"?" : endpoint_.c_str(),
            cbDataSize == sizeof(APOInitSystemEffects2) ? ModeName(reinterpret_cast<APOInitSystemEffects2*>(pbyData)->AudioProcessingMode) : L"n/a",
            (int)discoveryOnly_);
        m_bIsInitialized = true;
        return S_OK;
    }

    STDMETHODIMP LockForProcess(UINT32 nIn, APO_CONNECTION_DESCRIPTOR** in, UINT32 nOut, APO_CONNECTION_DESCRIPTOR** out) override {
        HRESULT hr = CBaseAudioProcessingObject::LockForProcess(nIn, in, nOut, out);
        if (FAILED(hr)) return hr;
        channels_ = (int)GetSamplesPerFrame();
        rate_ = GetFramesPerSecond();
        if (!states_) states_ = new (std::nothrow) eva::State[(size_t)eva::kMaxChannels * eva::kMaxFilters];
        if (!states_) { CBaseAudioProcessingObject::UnlockForProcess(); return E_OUTOFMEMORY; }
        ResetStates(); dyn_ = eva::Dyn{};
        // The AI noise suppressor is prepared for every microphone stream (cheap), so it can be
        // switched on and off live without touching memory in the audio thread.
        denoiseReady_ = stage_ == 'e' && !discoveryOnly_ && denoiser_.Open(channels_, rate_);
        denoiseWasOn_ = false;
        if (!discoveryOnly_) Watcher::Get().Add(this);   // builds the first coefficient set right away
        const eva::Coeffs& c = slots_[current_.load()];
        Log(L"Lock        v%s stage=%c endpoint=%s %d ch %.0f Hz  processing=%s limiter=%d gate=%d denoise=%d (available=%d)", kVersion, stage_, endpoint_.c_str(), channels_, rate_,
            c.bypass ? L"off (pass-through)" : L"ON", (int)c.limiter, (int)c.gate, (int)c.denoise, (int)denoiseReady_);
        return S_OK;
    }

    STDMETHODIMP UnlockForProcess() override {
        Watcher::Get().Remove(this);
        denoiser_.Close(); denoiseReady_ = false;
        return CBaseAudioProcessingObject::UnlockForProcess();
    }

    // IAudioProcessingObjectRT - real-time: no allocation, no locks.
    STDMETHODIMP_(void) APOProcess(UINT32 nIn, APO_CONNECTION_PROPERTY** in, UINT32 nOut, APO_CONNECTION_PROPERTY** out) override {
        if (nIn < 1 || nOut < 1 || !in || !out) return;
        APO_CONNECTION_PROPERTY* i = in[0];
        APO_CONNECTION_PROPERTY* o = out[0];
        const UINT32 frames = i->u32ValidFrameCount;
        o->u32ValidFrameCount = frames;
        if (i->u32BufferFlags == BUFFER_SILENT || !states_) {
            if (o->pBuffer != i->pBuffer && frames && i->u32BufferFlags != BUFFER_SILENT)
                memcpy((void*)o->pBuffer, (const void*)i->pBuffer, (size_t)frames * channels_ * sizeof(float));
            o->u32BufferFlags = i->u32BufferFlags;
            return;
        }
        float* dst = reinterpret_cast<float*>(o->pBuffer);
        if (o->pBuffer != i->pBuffer) memcpy(dst, (const void*)i->pBuffer, (size_t)frames * channels_ * sizeof(float));

        const int idx = current_.load(std::memory_order_acquire);
        const eva::Coeffs& c = slots_[idx];
        const unsigned gen = generation_.load(std::memory_order_acquire);
        if (gen != seenGeneration_) { ResetStates(); seenGeneration_ = gen; }

        const unsigned csr = _mm_getcsr();
        _mm_setcsr(csr | _MM_FLUSH_ZERO_ON | _MM_DENORMALS_ZERO_ON);
        const bool dn = denoiseReady_ && !c.bypass && c.denoise;
        if (dn) {
            if (!denoiseWasOn_) denoiser_.Clear();
            denoiser_.Process(dst, frames, channels_);       // first in the chain: clean voice, then EQ / boost
        }
        denoiseWasOn_ = dn;
        const bool ok = eva::Process(c, states_, dyn_, dst, frames, channels_);
        _mm_setcsr(csr);
        if (!ok) {   // never let NaN/Inf out: silence this block and start clean
            memset(dst, 0, (size_t)frames * channels_ * sizeof(float));
            ResetStates(); dyn_ = eva::Dyn{};
        }
        o->u32BufferFlags = BUFFER_VALID;
    }

    // IAudioSystemEffects2: we expose no Windows-controllable effects.
    STDMETHODIMP GetEffectsList(LPGUID* ids, UINT* count, HANDLE) override {
        if (!ids || !count) return E_POINTER;
        *ids = nullptr; *count = 0;
        return S_OK;
    }

    // Called by the watcher thread (under its lock) with the latest config.
    void Rebuild(const std::vector<eva::Section>& cfg) {
        const eva::Section* s = eva::FindSection(cfg, endpoint_, stage_);
        const int next = (current_.load(std::memory_order_relaxed) + 1) % 3;
        eva::Build(s, rate_, channels_, slots_[next]);
        const eva::Coeffs& cur = slots_[current_.load(std::memory_order_relaxed)];
        const bool structural = cur.bypass != slots_[next].bypass || cur.numFilters != slots_[next].numFilters;
        current_.store(next, std::memory_order_release);
        if (structural) generation_.fetch_add(1, std::memory_order_release);
    }

private:
    void ResetStates() { if (states_) for (size_t k = 0; k < (size_t)eva::kMaxChannels * eva::kMaxFilters; k++) states_[k] = eva::State{}; }

    LONG ref_ = 1;
    IUnknown* outer_ = nullptr;
    const char stage_;
    bool discoveryOnly_ = false;
    std::wstring endpoint_;
    int channels_ = 2;
    double rate_ = 48000;
    eva::State* states_ = nullptr;
    eva::Dyn dyn_;
    eva::Denoiser denoiser_;
    bool denoiseReady_ = false, denoiseWasOn_ = false;
    eva::Coeffs slots_[3];
    std::atomic<int> current_{ 0 };
    std::atomic<unsigned> generation_{ 0 };
    unsigned seenGeneration_ = 0;
};

// ---------------------------------------------------------------------------------------------
void Watcher::Add(EvaApo* a) {
    std::lock_guard<std::mutex> lk(m_);
    if (!running_) {
        Reload();
        HMODULE self = nullptr;
        GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, reinterpret_cast<LPCWSTR>(&ThreadMain), &self);  // +1 ref
        HANDLE t = CreateThread(nullptr, 0, ThreadMain, this, 0, nullptr);
        if (t) { CloseHandle(t); running_ = true; }
        else if (self) FreeLibrary(self);
    }
    for (auto* c : clients_) if (c == a) { a->Rebuild(config_); return; }
    clients_.push_back(a);
    a->Rebuild(config_);
}

void Watcher::Remove(EvaApo* a) {
    std::lock_guard<std::mutex> lk(m_);
    for (size_t k = 0; k < clients_.size(); k++) if (clients_[k] == a) { clients_.erase(clients_.begin() + k); break; }
}

bool Watcher::Reload() {   // caller holds m_
    WIN32_FILE_ATTRIBUTE_DATA fa;
    const std::wstring path = ConfigPath();
    if (!GetFileAttributesExW(path.c_str(), GetFileExInfoStandard, &fa)) {
        if (lastSize_ == 0 && config_.empty()) return false;
        lastSize_ = 0; config_.clear();          // file gone: pass everything through
        return true;
    }
    const ULONGLONG size = ((ULONGLONG)fa.nFileSizeHigh << 32) | fa.nFileSizeLow;
    if (size == lastSize_ && CompareFileTime(&fa.ftLastWriteTime, &lastWrite_) == 0) return false;
    if (size > 256 * 1024) return false;          // not ours / corrupt: ignore
    HANDLE f = CreateFileW(path.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, 0, nullptr);
    if (f == INVALID_HANDLE_VALUE) return false;   // being written: try again next round
    std::string text((size_t)size, '\0');
    DWORD got = 0;
    const BOOL ok = ReadFile(f, text.data(), (DWORD)size, &got, nullptr);
    CloseHandle(f);
    if (!ok || got != size) return false;
    lastWrite_ = fa.ftLastWriteTime; lastSize_ = size;
    config_ = eva::ParseConfig(text);
    return true;
}

DWORD WINAPI Watcher::ThreadMain(LPVOID p) {
    static_cast<Watcher*>(p)->Loop();
    FreeLibraryAndExitThread(g_module, 0);     // drops the reference taken in Add()
}

void Watcher::Loop() {
    for (;;) {
        Sleep(250);
        std::lock_guard<std::mutex> lk(m_);
        if (clients_.empty()) { running_ = false; return; }
        if (Reload()) { for (auto* c : clients_) c->Rebuild(config_); Log(L"Settings reloaded for %u active instance(s)", (unsigned)clients_.size()); }
    }
}

// ---------------------------------------------------------------------------------------------
class Factory : public IClassFactory {
public:
    explicit Factory(char stage) : stage_(stage) {}
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == __uuidof(IUnknown) || riid == __uuidof(IClassFactory)) { *ppv = this; return S_OK; }
        wchar_t g[64]; StringFromGUID2(riid, g, 64); Log(L"Factory QueryInterface: not supported %s", g);
        *ppv = nullptr; return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; }
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppv) override {
        wchar_t g[64]; StringFromGUID2(riid, g, 64);
        if (!ppv) return E_POINTER;
        *ppv = nullptr;
        if (outer && riid != __uuidof(IUnknown)) { Log(L"CreateInstance stage=%c aggregated with %s: refused", stage_, g); return CLASS_E_NOAGGREGATION; }
        EvaApo* a = new (std::nothrow) EvaApo(stage_, outer);
        if (!a) return E_OUTOFMEMORY;
        HRESULT hr = a->inner_.QueryInterface(riid, ppv);
        Log(L"CreateInstance stage=%c iid=%s aggregated=%d -> 0x%08lx", stage_, g, outer ? 1 : 0, (unsigned long)hr);
        a->inner_.Release();   // balances the initial reference; *ppv now holds one
        return hr;
    }
    STDMETHODIMP LockServer(BOOL lock) override { if (lock) g_locks++; else g_locks--; return S_OK; }
private:
    const char stage_;
};
static Factory g_factory('s'), g_factoryEfx('e');

extern "C" BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) { g_module = h; DisableThreadLibraryCalls(h); }
    return TRUE;
}

STDAPI DllGetClassObject(REFCLSID clsid, REFIID riid, void** ppv) {
    { wchar_t g[64]; StringFromGUID2(riid, g, 64);
      Log(L"DllGetClassObject %s iid=%s", clsid == CLSID_EvaApo ? L"SFX" : clsid == CLSID_EvaApoEfx ? L"EFX" : L"unknown", g); }
    if (clsid == CLSID_EvaApo) return g_factory.QueryInterface(riid, ppv);
    if (clsid == CLSID_EvaApoEfx) return g_factoryEfx.QueryInterface(riid, ppv);
    if (ppv) *ppv = nullptr;
    return CLASS_E_CLASSNOTAVAILABLE;
}

STDAPI DllCanUnloadNow() { return (g_objects == 0 && g_locks == 0) ? S_OK : S_FALSE; }

static std::wstring ClsidKey(REFCLSID clsid) {
    wchar_t g[64]; StringFromGUID2(clsid, g, 64);
    return std::wstring(L"SOFTWARE\\Classes\\CLSID\\") + g;
}

static HRESULT RegisterClass(REFCLSID clsid, const wchar_t* path) {
    HKEY k;
    LSTATUS st = RegCreateKeyExW(HKEY_LOCAL_MACHINE, ClsidKey(clsid).c_str(), 0, nullptr, 0, KEY_WRITE, nullptr, &k, nullptr);
    if (st) return HRESULT_FROM_WIN32(st);
    const wchar_t name[] = L"EVA Control sound module";
    RegSetValueExW(k, nullptr, 0, REG_SZ, (const BYTE*)name, sizeof(name));
    HKEY ks;
    st = RegCreateKeyExW(k, L"InprocServer32", 0, nullptr, 0, KEY_WRITE, nullptr, &ks, nullptr);
    if (!st) {
        RegSetValueExW(ks, nullptr, 0, REG_SZ, (const BYTE*)path, (DWORD)((wcslen(path) + 1) * sizeof(wchar_t)));
        const wchar_t tm[] = L"Both";
        RegSetValueExW(ks, L"ThreadingModel", 0, REG_SZ, (const BYTE*)tm, sizeof(tm));
        RegCloseKey(ks);
    }
    RegCloseKey(k);
    return HRESULT_FROM_WIN32(st);
}

// Registers both COM classes and both APOs. Needs administrator rights (used only by the installer).
STDAPI DllRegisterServer() {
    wchar_t path[MAX_PATH];
    if (!GetModuleFileNameW(g_module, path, MAX_PATH)) return HRESULT_FROM_WIN32(GetLastError());
    HRESULT hr = RegisterClass(CLSID_EvaApo, path);
    if (SUCCEEDED(hr)) hr = RegisterClass(CLSID_EvaApoEfx, path);
    if (SUCCEEDED(hr)) hr = RegisterAPO(g_regProps);
    if (SUCCEEDED(hr)) hr = RegisterAPO(g_regPropsEfx);
    return hr;
}

STDAPI DllUnregisterServer() {
    UnregisterAPO(CLSID_EvaApo);
    UnregisterAPO(CLSID_EvaApoEfx);
    RegDeleteTreeW(HKEY_LOCAL_MACHINE, ClsidKey(CLSID_EvaApo).c_str());
    RegDeleteTreeW(HKEY_LOCAL_MACHINE, ClsidKey(CLSID_EvaApoEfx).c_str());
    return S_OK;
}
