// EVA Control sound engine - settings file parser.
// File format (UTF-8 or ASCII, written by the EVA Control app):
//
//   # comment
//   [output]                      any name; one section per direction
//   devices={guid};{guid}         endpoint GUIDs this section applies to
//   stage=sfx                     sfx (per stream) or efx (whole endpoint - also covers Discord's voice mode)
//   enabled=1
//   preamp=-3.5                   dB
//   balance=0                     -100..100
//   filter=p 1000 3 1.41          type freq gain q   (p peak, l low shelf, h high shelf, H high pass, L low pass)
//   limiter=-1                    peak ceiling in dBFS (-30..0), no delay; omit = no limiter
//   gate=-50                      noise gate threshold in dBFS (-90..-10), measured before the boost; omit = no gate
//   denoise=1                     AI noise suppression (RNNoise; endpoint/microphone stage, 48 kHz; adds 10 ms)
//
// Anything malformed is skipped; values are clamped again when filters are designed.
#pragma once
#include <cwctype>
#include <sstream>
#include <string>
#include <vector>
#include "dsp.h"

namespace eva {

inline std::wstring Lower(std::wstring s) { for (auto& c : s) c = (wchar_t)std::towlower(c); return s; }
inline std::string Trim(const std::string& s) {
    size_t a = s.find_first_not_of(" \t\r\n"), b = s.find_last_not_of(" \t\r\n");
    return a == std::string::npos ? std::string() : s.substr(a, b - a + 1);
}
inline bool ParseNum(const std::string& s, double& out) {
    std::istringstream is(s); is.imbue(std::locale::classic());   // '.' decimal point whatever the system locale
    double v; if (!(is >> v) || !std::isfinite(v)) return false;
    out = v; return true;
}

inline std::vector<Section> ParseConfig(const std::string& text) {
    std::vector<Section> out;
    std::istringstream in(text);
    std::string line;
    Section* cur = nullptr;
    while (std::getline(in, line)) {
        line = Trim(line);
        if (line.empty() || line[0] == '#') continue;
        if (line.front() == '[') { out.emplace_back(); cur = &out.back(); continue; }
        if (!cur) continue;
        size_t eq = line.find('=');
        if (eq == std::string::npos) continue;
        std::string key = Trim(line.substr(0, eq)), val = Trim(line.substr(eq + 1));
        double d;
        if (key == "devices") {
            std::istringstream ds(val); std::string g;
            while (std::getline(ds, g, ';')) {
                g = Trim(g);
                if (g.size() >= 38 && g.front() == '{') cur->devices.push_back(Lower(std::wstring(g.begin(), g.end())));
            }
        } else if (key == "stage") cur->stage = (val == "efx") ? 'e' : 's';
        else if (key == "enabled") cur->enabled = (val == "1");
        else if (key == "preamp" && ParseNum(val, d)) cur->preampDb = clampd(d, -40, 24);
        else if (key == "balance" && ParseNum(val, d)) cur->balance = (int)clampd(d, -100, 100);
        else if (key == "limiter" && ParseNum(val, d)) cur->limiterDb = clampd(d, -30, 0);
        else if (key == "gate" && ParseNum(val, d)) cur->gateDb = clampd(d, -90, -10);
        else if (key == "denoise") cur->denoise = (val == "1");
        else if (key == "filter") {
            std::istringstream fs(val); fs.imbue(std::locale::classic());
            std::string type; FilterSpec f;
            if (!(fs >> type >> f.freq >> f.gain >> f.q) || type.size() != 1) continue;
            if (std::string("plhHL").find(type[0]) == std::string::npos) continue;
            if (!std::isfinite(f.freq) || !std::isfinite(f.gain) || !std::isfinite(f.q)) continue;
            f.type = type[0];
            if ((int)cur->filters.size() < kMaxFilters) cur->filters.push_back(f);
        }
    }
    return out;
}

inline const Section* FindSection(const std::vector<Section>& all, const std::wstring& endpointGuid, char stage) {
    std::wstring g = Lower(endpointGuid);
    for (const auto& s : all) {
        if (s.stage != stage) continue;
        for (const auto& d : s.devices) if (d == g) return &s;
    }
    return nullptr;
}

}  // namespace eva
