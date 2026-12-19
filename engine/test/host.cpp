// Offline test host for the EVA Control sound module.
// Loads EvaApo.dll directly (no registration, no audio devices touched), feeds it test tones the
// same way the Windows audio engine does, and checks the measured results.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <objbase.h>
#include <propsys.h>
#include <mmreg.h>
#include <audioenginebaseapo.h>
#include <audiomediatype.h>
#include <cmath>
#include <cstdio>
#include <string>
#include <vector>

static const CLSID CLSID_EvaApo = { 0x02f5c086, 0x7942, 0x4a7a, { 0x83, 0xaa, 0x4b, 0xd4, 0x58, 0x31, 0x97, 0x6f } };
static const CLSID CLSID_EvaApoEfx = { 0x90d0c079, 0x45c2, 0x4578, { 0x86, 0xc9, 0x1f, 0x38, 0x75, 0x02, 0x92, 0x04 } };
static const PROPERTYKEY PK_EndpointGuid = { { 0x1da5d803, 0xd492, 0x4edd, { 0x8c, 0x23, 0xe0, 0xc0, 0xff, 0xee, 0x7f, 0x0e } }, 4 };
static const wchar_t* kRender = L"{11111111-2222-3333-4444-555555555555}";
static const wchar_t* kMic = L"{aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee}";
static const wchar_t* kOther = L"{99999999-0000-0000-0000-000000000000}";

static int g_fail = 0, g_pass = 0;
static void Check(bool ok, const char* what, double got = NAN, const char* expect = "") {
    if (ok) g_pass++; else g_fail++;
    if (std::isnan(got)) printf("  [%s] %s\n", ok ? "ok " : "FAIL", what);
    else printf("  [%s] %-44s %+7.2f   (expected %s)\n", ok ? "ok " : "FAIL", what, got, expect);
}

// Minimal property store that only knows the endpoint GUID.
class FakeProps : public IPropertyStore {
public:
    explicit FakeProps(const wchar_t* g) : guid_(g) {}
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (riid == __uuidof(IUnknown) || riid == __uuidof(IPropertyStore)) { *ppv = this; return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; }
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP GetCount(DWORD* c) override { *c = 1; return S_OK; }
    STDMETHODIMP GetAt(DWORD, PROPERTYKEY* k) override { *k = PK_EndpointGuid; return S_OK; }
    STDMETHODIMP GetValue(REFPROPERTYKEY k, PROPVARIANT* v) override {
        PropVariantInit(v);
        if (k.fmtid != PK_EndpointGuid.fmtid || k.pid != PK_EndpointGuid.pid) return S_OK;
        size_t n = (wcslen(guid_) + 1) * sizeof(wchar_t);
        v->pwszVal = (LPWSTR)CoTaskMemAlloc(n); memcpy(v->pwszVal, guid_, n); v->vt = VT_LPWSTR;
        return S_OK;
    }
    STDMETHODIMP SetValue(REFPROPERTYKEY, REFPROPVARIANT) override { return E_NOTIMPL; }
    STDMETHODIMP Commit() override { return E_NOTIMPL; }
private:
    const wchar_t* guid_;
};

// Stand-in for the Windows audio engine's wrapper object (COM aggregation).
class Outer : public IUnknown {
public:
    IUnknown* inner = nullptr;
    LONG ref = 1;
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (riid == __uuidof(IUnknown)) { *ppv = this; AddRef(); return S_OK; }
        return inner ? inner->QueryInterface(riid, ppv) : E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return (ULONG)InterlockedIncrement(&ref); }
    STDMETHODIMP_(ULONG) Release() override {
        ULONG r = (ULONG)InterlockedDecrement(&ref);
        if (!r) { if (inner) inner->Release(); delete this; }
        return r;
    }
};

typedef HRESULT(STDAPICALLTYPE* GetClassObjectFn)(REFCLSID, REFIID, void**);
typedef HRESULT(STDAPICALLTYPE* CanUnloadFn)();
static GetClassObjectFn g_getClass;

struct Instance {
    IAudioProcessingObject* apo = nullptr;
    IAudioProcessingObjectRT* rt = nullptr;
    IAudioProcessingObjectConfiguration* cfg = nullptr;
    IAudioMediaType* fmt = nullptr;
    std::vector<float> buf;
    int ch = 2; int rate = 48000; UINT32 block = 480;
    FakeProps* props = nullptr;

    Outer* outer = nullptr;
    bool Open(const wchar_t* endpoint, int channels, int sampleRate, const CLSID& clsid = CLSID_EvaApo, bool aggregated = false, UINT32 blockFrames = 0) {
        ch = channels; rate = sampleRate; block = blockFrames ? blockFrames : (UINT32)(sampleRate / 100);
        props = new FakeProps(endpoint);
        IClassFactory* f = nullptr;
        if (FAILED(g_getClass(clsid, __uuidof(IClassFactory), (void**)&f))) return false;
        HRESULT hr;
        if (aggregated) {
            outer = new Outer();
            hr = f->CreateInstance(outer, __uuidof(IUnknown), (void**)&outer->inner);
            if (SUCCEEDED(hr)) hr = outer->QueryInterface(__uuidof(IAudioProcessingObject), (void**)&apo);
        } else {
            hr = f->CreateInstance(nullptr, __uuidof(IAudioProcessingObject), (void**)&apo);
        }
        f->Release();
        if (FAILED(hr)) return false;
        apo->QueryInterface(__uuidof(IAudioProcessingObjectRT), (void**)&rt);
        apo->QueryInterface(__uuidof(IAudioProcessingObjectConfiguration), (void**)&cfg);
        APOInitSystemEffects2 init = {};
        init.APOInit.cbSize = sizeof(init); init.APOInit.clsid = clsid;
        init.pAPOEndpointProperties = props;
        if (FAILED(apo->Initialize(sizeof(init), (BYTE*)&init))) return false;
        WAVEFORMATEX wf = {};
        wf.wFormatTag = WAVE_FORMAT_IEEE_FLOAT; wf.nChannels = (WORD)ch; wf.nSamplesPerSec = rate;
        wf.wBitsPerSample = 32; wf.nBlockAlign = (WORD)(4 * ch); wf.nAvgBytesPerSec = rate * wf.nBlockAlign;
        if (FAILED(CreateAudioMediaType(&wf, sizeof(wf), &fmt))) return false;
        buf.assign((size_t)block * ch, 0.0f);
        APO_CONNECTION_DESCRIPTOR in = { APO_CONNECTION_BUFFER_TYPE_EXTERNAL, (UINT_PTR)buf.data(), block, fmt, APO_CONNECTION_DESCRIPTOR_SIGNATURE };
        APO_CONNECTION_DESCRIPTOR out = in;
        APO_CONNECTION_DESCRIPTOR* pin = &in; APO_CONNECTION_DESCRIPTOR* pout = &out;
        hr = cfg->LockForProcess(1, &pin, 1, &pout);
        if (FAILED(hr)) { printf("  LockForProcess failed 0x%08lx\n", hr); return false; }
        return true;
    }
    void Close() {
        if (cfg) { cfg->UnlockForProcess(); cfg->Release(); }
        if (rt) rt->Release();
        if (apo) apo->Release();
        if (outer) { outer->Release(); outer = nullptr; }
        if (fmt) fmt->Release();
        delete props;
        apo = nullptr; rt = nullptr; cfg = nullptr; fmt = nullptr;
    }
    // Runs one block in place. Returns the output flags.
    UINT32 Run(UINT32 flags = BUFFER_VALID) {
        APO_CONNECTION_PROPERTY p = { (UINT_PTR)buf.data(), block, (APO_BUFFER_FLAGS)flags, APO_CONNECTION_PROPERTY_SIGNATURE };
        APO_CONNECTION_PROPERTY* pi = &p; APO_CONNECTION_PROPERTY* po = &p;
        rt->APOProcess(1, &pi, 1, &po);
        return p.u32BufferFlags;
    }
    // Plays a sine for `seconds`, returns the output level change (dB) per channel vs the input.
    std::vector<double> ToneGainDb(double freq, double seconds = 1.0) {
        const double amp = 0.1; double phase = 0;
        std::vector<double> sum(ch, 0.0); long n = 0;
        const long blocks = (long)(seconds * rate / block);
        for (long b = 0; b < blocks; b++) {
            for (UINT32 i = 0; i < block; i++) {
                float s = (float)(amp * sin(phase)); phase += 2 * 3.14159265358979 * freq / rate;
                for (int c = 0; c < ch; c++) buf[(size_t)i * ch + c] = s;
            }
            Run();
            if (b >= blocks / 2) { for (UINT32 i = 0; i < block; i++) for (int c = 0; c < ch; c++) { double v = buf[(size_t)i * ch + c]; sum[c] += v * v; } n += block; }
        }
        std::vector<double> db(ch);
        for (int c = 0; c < ch; c++) db[c] = 20 * log10(sqrt(sum[c] / n) / (amp / sqrt(2.0)));
        return db;
    }
};

static double Noise();
static double Voice(long n, int rate);
static double RunSignal(Instance& a, double seconds, double voiceAmp, double noiseAmp, std::vector<float>* in, std::vector<float>* out) {
    const long total = (long)(seconds * a.rate); long n = 0; double ei = 0, eo = 0;
    while (n < total) {
        for (UINT32 i = 0; i < a.block; i++) a.buf[i] = (float)(voiceAmp * Voice(n + i, a.rate) / 0.12 * 0.12 + noiseAmp * Noise());
        if (in) in->insert(in->end(), a.buf.begin(), a.buf.begin() + a.block);
        double e = 0; for (UINT32 i = 0; i < a.block; i++) e += (double)a.buf[i] * a.buf[i];
        a.Run();
        if (out) out->insert(out->end(), a.buf.begin(), a.buf.begin() + a.block);
        if (n >= total / 2) { ei += e; for (UINT32 i = 0; i < a.block; i++) eo += (double)a.buf[i] * a.buf[i]; }
        n += a.block;
    }
    return ei > 0 ? 10 * log10((eo + 1e-30) / ei) : 0;
}
// Delay (in samples) that lines the output up best with the input.
static int BestLag(const std::vector<float>& in, const std::vector<float>& out, int maxLag) {
    int best = 0; double bestC = -1e30; size_t start = in.size() / 2, len = in.size() / 4;
    for (int lag = 0; lag <= maxLag; lag++) {
        double c = 0; for (size_t i = start; i < start + len; i++) c += (double)in[i] * out[i + lag];
        if (c > bestC) { bestC = c; best = lag; }
    }
    return best;
}

static std::wstring g_cfgPath;
static void WriteConfig(const char* text) {
    FILE* f = nullptr;
    if (_wfopen_s(&f, g_cfgPath.c_str(), L"wb") || !f) { printf("cannot write test config\n"); return; }
    fputs(text, f); fclose(f);
    Sleep(600);   // the module polls every 250 ms
}
static bool Near(double v, double target, double tol) { return fabs(v - target) <= tol; }

// Test signals for the noise tests (mono).
static unsigned g_seed = 12345;
static int g_noiseColour = 1;     // 0 white hiss, 1 fan-like rumble, 2 pink (in between)
static double White() { g_seed = g_seed * 1664525u + 1013904223u; return (g_seed >> 8) / 16777216.0 - 0.5; }
static double Noise() {
    static double b0 = 0, b1 = 0, b2 = 0;
    double w = White();
    if (g_noiseColour == 0) return w;
    if (g_noiseColour == 1) { b0 = 0.995 * b0 + w * 0.1; return b0 * 1.2; }
    b0 = 0.99765 * b0 + w * 0.0990460; b1 = 0.96300 * b1 + w * 0.2965164; b2 = 0.57000 * b2 + w * 1.0526913;   // Paul Kellet's pink filter
    return (b0 + b1 + b2 + w * 0.1848) * 0.25;
}
// Voice-like: 140 Hz harmonics with a little vibrato, spoken in 4 syllables per second.
static double Voice(long n, int rate) {
    double t = (double)n / rate, f0 = 140 + 6 * sin(2 * 3.14159265 * 5 * t), v = 0;
    static double ph = 0; if (n == 0) ph = 0;
    ph += 2 * 3.14159265 * f0 / rate;
    for (int k = 1; k <= 12; k++) v += sin(k * ph) / k;
    double syl = 0.5 - 0.5 * cos(2 * 3.14159265 * 4 * t);
    return 0.12 * v * syl * syl;
}
// Runs `seconds` of signal through the instance; returns output/input energy in dB over the second half.
// Optionally keeps the input and output for a delay measurement.
static double RunSignal(struct Instance& a, double seconds, double voiceAmp, double noiseAmp, std::vector<float>* in = nullptr, std::vector<float>* out = nullptr);

int wmain(int argc, wchar_t** argv) {
    if (argc < 2) { printf("usage: host <EvaApo.dll>\n"); return 2; }
    CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    wchar_t tmp[MAX_PATH]; GetTempPathW(MAX_PATH, tmp);
    g_cfgPath = std::wstring(tmp) + L"eva-engine-test.cfg";
    SetEnvironmentVariableW(L"EVA_ENGINE_CONFIG", g_cfgPath.c_str());
    DeleteFileW(g_cfgPath.c_str());

    HMODULE dll = LoadLibraryW(argv[1]);
    if (!dll) { printf("cannot load %ls (error %lu)\n", argv[1], GetLastError()); return 2; }
    g_getClass = (GetClassObjectFn)GetProcAddress(dll, "DllGetClassObject");
    auto canUnload = (CanUnloadFn)GetProcAddress(dll, "DllCanUnloadNow");
    if (!g_getClass || !canUnload) { printf("exports missing\n"); return 2; }

    char cfg[2048];
    snprintf(cfg, sizeof cfg,
        "# test\n[output]\ndevices=%ls\nenabled=1\npreamp=0\nbalance=50\n"
        "filter=l 105 6 0.707\nfilter=p 4000 6 1.41\n"
        "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=3\nfilter=H 100 0 0.707\nfilter=l 180 -2 0.707\nfilter=p 3000 4 1.0\nfilter=h 7000 2 0.707\n",
        kRender, kMic);

    printf("1. No config file: audio passes through unchanged\n");
    {
        Instance a; Check(a.Open(kRender, 2, 48000), "module loads and locks (48 kHz stereo)");
        auto g = a.ToneGainDb(1000); Check(Near(g[0], 0, 0.01) && Near(g[1], 0, 0.01), "1 kHz unchanged", g[0], "0");
        a.Close();
    }
    WriteConfig(cfg);

    printf("2. Speaker EQ: bass shelf +6, 4 kHz +6, balance right 50\n");
    {
        Instance a; Check(a.Open(kRender, 2, 48000), "open");
        auto g = a.ToneGainDb(40);   Check(Near(g[1], 5.8, 0.5), "40 Hz right (bass shelf)", g[1], "~+5.8");
        g = a.ToneGainDb(1000);      Check(Near(g[1], 0, 0.6), "1 kHz right", g[1], "~0");
                                     Check(Near(g[0], -6.02, 0.6), "1 kHz left (balance)", g[0], "~-6.0");
        g = a.ToneGainDb(4000);      Check(Near(g[1], 6, 0.5), "4 kHz right (peak)", g[1], "~+6");
        a.Close();
    }

    printf("3. Microphone chain (Clear voice preset), endpoint slot, 48 kHz mono\n");
    {
        Instance s; Check(s.Open(kMic, 1, 48000, CLSID_EvaApo), "open stream-slot instance");
        auto gs = s.ToneGainDb(3000); Check(Near(gs[0], 0, 0.01), "stream slot does not process the mic too", gs[0], "0");
        s.Close();
        Instance a; Check(a.Open(kMic, 1, 48000, CLSID_EvaApoEfx), "open endpoint-slot instance");
        auto g = a.ToneGainDb(50);   Check(g[0] < -8, "50 Hz hum cut", g[0], "< -8");
        g = a.ToneGainDb(1000);      Check(Near(g[0], 3.4, 0.8), "1 kHz (boost)", g[0], "~+3.5");
        g = a.ToneGainDb(3000);      Check(Near(g[0], 7.1, 0.8), "3 kHz (boost + clarity)", g[0], "~+7");
        a.Close();
    }

    printf("3b. Created the way the Windows audio engine does it (aggregated)\n");
    {
        Instance a; Check(a.Open(kRender, 2, 48000, CLSID_EvaApo, true), "aggregated creation + Initialize + Lock");
        auto g = a.ToneGainDb(4000); Check(Near(g[1], 6, 0.5), "4 kHz right (peak) through the wrapper", g[1], "~+6");
        a.Close();
    }

    printf("4. Device not in the config is left alone\n");
    {
        Instance a; a.Open(kOther, 2, 48000);
        auto g = a.ToneGainDb(40); Check(Near(g[0], 0, 0.01), "40 Hz unchanged", g[0], "0");
        a.Close();
    }

    printf("5. Live reload while running\n");
    {
        Instance a; a.Open(kRender, 2, 48000);
        auto before = a.ToneGainDb(4000);
        char c2[512];
        snprintf(c2, sizeof c2, "[output]\ndevices=%ls\nenabled=1\npreamp=-10\n", kRender);
        WriteConfig(c2);
        auto after = a.ToneGainDb(4000);
        Check(Near(after[1], -10, 0.3), "new setting heard without restart", after[1], "-10");
        snprintf(c2, sizeof c2, "[output]\ndevices=%ls\nenabled=0\npreamp=-10\n", kRender);
        WriteConfig(c2);
        after = a.ToneGainDb(4000);
        Check(Near(after[1], 0, 0.01), "switched off -> original sound", after[1], "0");
        (void)before;
        a.Close();
    }

    printf("6. Robustness\n");
    {
        WriteConfig(cfg);
        Instance a; a.Open(kRender, 2, 48000);
        for (auto& v : a.buf) v = NAN;
        a.Run();
        bool finite = true; for (float v : a.buf) finite &= std::isfinite(v);
        Check(finite, "NaN input -> no NaN output (silenced)");
        auto g = a.ToneGainDb(1000); Check(Near(g[1], 0, 0.6), "recovers on the next blocks", g[1], "~0");
        for (auto& v : a.buf) v = 0.5f;
        UINT32 fl = a.Run(BUFFER_SILENT); Check(fl == BUFFER_SILENT, "silent buffers stay silent");
        a.Close();

        WriteConfig("[x]\ndevices={11111111-2222-3333-4444-555555555555}\nenabled=1\npreamp=9e99\nbalance=-7e30\n"
                    "filter=p 0 1e9 0\nfilter=l -5 nan inf\nfilter=Z 100 3 1\nfilter=p 30000 12 0.001\ngarbage line\n[\n=\n");
        Instance b; b.Open(kRender, 2, 48000);
        auto g2 = b.ToneGainDb(1000);
        // preamp 9e99 is clamped to +24 dB, balance -7e30 to -100 (left only), bad filters are skipped.
        Check(std::isfinite(g2[0]) && Near(g2[0], 24, 0.3), "garbage config: left clamped to +24 dB", g2[0], "+24");
        Check(g2[1] < -100, "garbage config: balance -100 mutes right", g2[1], "silent");
        b.Close();

        WriteConfig(cfg);
        const int rates[] = { 16000, 44100, 96000, 192000 };
        const int chans[] = { 1, 2, 6, 8 };
        bool allOk = true;
        for (int r : rates) for (int c : chans) {
            Instance x; if (!x.Open(kRender, c, r)) { allOk = false; continue; }
            auto gg = x.ToneGainDb(1000, 0.2);
            for (double v : gg) allOk &= std::isfinite(v);
            x.Close();
        }
        Check(allOk, "16/44.1/96/192 kHz x 1/2/6/8 channels all fine");
    }

    printf("8. Crackle protection (limiter), noise gate, click-free changes\n");
    {
        char c3[512];
        snprintf(c3, sizeof c3, "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=20\nlimiter=-1\n", kMic);
        WriteConfig(c3);
        Instance a; a.Open(kMic, 1, 48000, CLSID_EvaApoEfx);
        // Loud shout (-6 dBFS) with +20 dB boost would be +14 dBFS: must stay at the -1 dBFS ceiling.
        double phase = 0, maxOut = 0;
        for (int b = 0; b < 100; b++) {
            for (UINT32 i = 0; i < a.block; i++) { a.buf[i] = (float)(0.5 * sin(phase)); phase += 2 * 3.14159265358979 * 440 / a.rate; }
            a.Run();
            for (UINT32 i = 0; i < a.block; i++) maxOut = fmax(maxOut, fabs(a.buf[i]));
        }
        Check(maxOut <= 0.8913 + 1e-4, "loud +20 dB boost never passes -1 dBFS (peak dBFS)", 20 * log10(maxOut), "<= -1.0");
        // Normal speech level is untouched by the limiter: +20 dB of a -50 dBFS tone is -30 dBFS.
        auto g = a.ToneGainDb(1000);   // ToneGainDb uses amplitude 0.1 (-20 dBFS): +20 dB would be 0 dBFS -> limited
        Check(g[0] < 19.5, "a tone that would reach 0 dBFS is held below it", g[0], "< +19.5");
        a.Close();

        snprintf(c3, sizeof c3, "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=6\nlimiter=-1\n", kMic);
        WriteConfig(c3);
        Instance q; q.Open(kMic, 1, 48000, CLSID_EvaApoEfx);
        auto gq = q.ToneGainDb(1000);   // -20 dBFS + 6 = -14 dBFS: below the ceiling, limiter must be transparent
        Check(Near(gq[0], 6, 0.05), "below the ceiling the limiter does nothing", gq[0], "+6.0");
        q.Close();

        snprintf(c3, sizeof c3, "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=0\ngate=-50\nlimiter=-1\n", kMic);
        WriteConfig(c3);
        Instance n; n.Open(kMic, 1, 48000, CLSID_EvaApoEfx);
        // Fan noise at about -70 dBFS: turned down ~18 dB.
        unsigned seed = 1; double inE = 0, outE = 0;
        for (int b = 0; b < 100; b++) {
            for (UINT32 i = 0; i < n.block; i++) { seed = seed * 1664525u + 1013904223u; n.buf[i] = (float)(((seed >> 8) / 16777216.0 - 0.5) * 0.0006); }
            double e = 0; for (UINT32 i = 0; i < n.block; i++) e += (double)n.buf[i] * n.buf[i];
            n.Run();
            if (b >= 50) { inE += e; for (UINT32 i = 0; i < n.block; i++) outE += (double)n.buf[i] * n.buf[i]; }
        }
        double gn = 10 * log10(outE / inE);
        Check(Near(gn, -18, 1.0), "gate turns quiet background noise down", gn, "~-18");
        auto gv = n.ToneGainDb(1000);   // voice at -20 dBFS opens the gate fully
        Check(Near(gv[0], 0, 0.05), "gate lets the voice through unchanged", gv[0], "0");
        n.Close();

        snprintf(c3, sizeof c3, "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=0\n", kMic);
        WriteConfig(c3);
        Instance z; z.Open(kMic, 1, 48000, CLSID_EvaApoEfx);
        for (int b = 0; b < 20; b++) { for (auto& v : z.buf) v = 0.05f; z.Run(); }
        snprintf(c3, sizeof c3, "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=12\n", kMic);
        FILE* f = nullptr; _wfopen_s(&f, g_cfgPath.c_str(), L"wb"); if (f) { fputs(c3, f); fclose(f); }
        double maxStep = 0, last = 0.05;
        for (int b = 0; b < 100; b++) {   // 1 s at 10 ms blocks, the change arrives in the middle
            for (auto& v : z.buf) v = 0.05f;
            z.Run();
            for (float v : z.buf) { maxStep = fmax(maxStep, fabs(v - last)); last = v; }
            Sleep(10);
        }
        Check(last > 0.19 && last < 0.2, "+12 dB change reached", 20 * log10(last / 0.05), "+12");
        Check(maxStep < 0.002, "no jump (click) when the setting changes (largest step x1000)", maxStep * 1000, "< 2");
        z.Close();
    }

    printf("9. Background noise: gate measured before the boost, AI noise suppression\n");
    {
        char c4[512];
        snprintf(c4, sizeof c4, "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=20\ngate=-50\nlimiter=-1\n", kMic);
        WriteConfig(c4);
        Instance a; a.Open(kMic, 1, 48000, CLSID_EvaApoEfx);
        g_noiseColour = 0;
        double g = RunSignal(a, 2.0, 0, 0.004);   // quiet room hiss around -60 dBFS, +20 dB boost
        g_noiseColour = 1;
        Check(g < 5, "boost +20 with gate: background noise stays down", g, "< +5 (old: +20)");
        a.Close();

        snprintf(c4, sizeof c4, "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=0\ndenoise=1\n", kMic);
        WriteConfig(c4);
        Instance d; Check(d.Open(kMic, 1, 48000, CLSID_EvaApoEfx), "open with AI noise suppression");
        const char* names[] = { "white hiss", "fan rumble", "pink noise" };
        for (int colour = 0; colour < 3; colour++)
            for (double amp : { 0.02, 0.06, 0.2 }) {
                g_noiseColour = colour;
                double gn = RunSignal(d, 3.0, 0, amp);
                printf("      info: %-10s at %5.1f dBFS -> %+6.1f dB\n", names[colour], 20 * log10(amp * 0.3), gn);
            }
        g_noiseColour = 1;
        LARGE_INTEGER f0, t0, t1; QueryPerformanceFrequency(&f0); QueryPerformanceCounter(&t0);
        double gn = RunSignal(d, 3.0, 0, 0.06);    // loud fan-like noise only
        QueryPerformanceCounter(&t1);
        printf("      info: CPU time for 3 s of sound: %.1f ms (%.2f%% of one core)\n",
               1000.0 * (t1.QuadPart - t0.QuadPart) / f0.QuadPart, 100.0 * (t1.QuadPart - t0.QuadPart) / f0.QuadPart / 3.0);
        Check(gn < -12, "AI suppression: fan noise alone is removed", gn, "< -12");
        d.Close();

        Instance v; v.Open(kMic, 1, 48000, CLSID_EvaApoEfx);
        std::vector<float> in, out;
        double gv = RunSignal(v, 3.0, 1, 0, &in, &out);
        Check(gv > -6, "AI suppression: the voice stays", gv, "> -6");
        int lag = BestLag(in, out, 1500);
        Check(lag >= 470 && lag <= 490, "added delay is 10 ms (samples; RNNoise's own low-cut shifts it slightly)", lag, "~480");
        double gvn = RunSignal(v, 3.0, 1, 0.03);
        Check(std::isfinite(gvn), "voice + noise: no errors");
        v.Close();

        Instance q; q.Open(kMic, 1, 48000, CLSID_EvaApoEfx, false, 256);   // odd block size -> queue
        std::vector<float> qi, qo;
        double gq = RunSignal(q, 3.0, 0, 0.06, &qi, &qo);
        Check(gq < -12, "odd block sizes (256) also work", gq, "< -12");
        q.Close();

        Instance r; r.Open(kMic, 1, 44100, CLSID_EvaApoEfx);                // RNNoise is 48 kHz only
        double gr = RunSignal(r, 1.0, 0, 0.06);
        Check(Near(gr, 0, 0.1), "44.1 kHz: passes through untouched", gr, "0");
        r.Close();

        snprintf(c4, sizeof c4, "[mic]\ndevices=%ls\nstage=efx\nenabled=1\npreamp=0\ndenoise=0\n", kMic);
        Instance o; o.Open(kMic, 1, 48000, CLSID_EvaApoEfx);
        RunSignal(o, 0.5, 0, 0.06);
        WriteConfig(c4);
        double go = RunSignal(o, 1.0, 0, 0.06);
        Check(Near(go, 0, 0.1), "switched off live: original sound again", go, "0");
        o.Close();
    }

    printf("7. Clean unload\n");
    {
        DeleteFileW(g_cfgPath.c_str());
        Sleep(700);   // watcher thread exits once no instance is active
        Check(canUnload() == S_OK, "DllCanUnloadNow says the module can unload");
    }

    printf("\n%d passed, %d failed\n", g_pass, g_fail);
    return g_fail ? 1 : 0;
}
