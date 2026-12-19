// EVA Control sound engine - DSP building blocks (no Windows dependencies, easy to test).
#pragma once
#include <cmath>
#include <cstdint>
#include <string>
#include <vector>

namespace eva {

constexpr int kMaxFilters = 32;
constexpr int kMaxChannels = 16;
constexpr double kPi = 3.14159265358979323846;

// One filter as written in the config: type + frequency + gain + Q.
struct FilterSpec {
    char type = 'p';      // p = peaking, l = low shelf, h = high shelf, H = high pass, L = low pass
    double freq = 1000;   // Hz
    double gain = 0;      // dB (ignored for pass filters)
    double q = 0.707;
};

// Settings for one direction (speakers or microphone).
struct Section {
    std::vector<std::wstring> devices;   // endpoint GUIDs "{...}", lower case
    char stage = 's';                    // 's' = stream effect (SFX), 'e' = endpoint effect (EFX)
    bool enabled = false;
    double preampDb = 0;
    int balance = 0;                     // -100 (left only) .. +100 (right only)
    std::vector<FilterSpec> filters;
    double limiterDb = 1;                // ceiling in dBFS (-30..0); > 0 = no limiter
    double gateDb = 1;                   // noise gate threshold in dBFS (-90..-10); > 0 = no gate
    bool denoise = false;                // AI noise suppression (RNNoise, microphone only, adds 10 ms)
};

// Normalised biquad: y = b0 x + b1 x1 + b2 x2 - a1 y1 - a2 y2
struct Biquad { double b0 = 1, b1 = 0, b2 = 0, a1 = 0, a2 = 0; };

inline double clampd(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }

// RBJ "Audio EQ Cookbook" designs. Returns pass-through for anything out of range.
inline Biquad Design(const FilterSpec& f, double fs) {
    Biquad r;
    if (!(fs > 1000) || !(f.freq > 0) || f.freq >= fs * 0.49) return r;
    const double gain = clampd(f.gain, -24, 24), q = clampd(f.q, 0.1, 10);
    const double A = std::pow(10.0, gain / 40.0), w = 2 * kPi * f.freq / fs, cs = std::cos(w), sn = std::sin(w);
    double b0, b1, b2, a0, a1, a2;
    switch (f.type) {
    case 'p': {
        if (gain == 0) return r;
        const double al = sn / (2 * q);
        b0 = 1 + al * A; b1 = -2 * cs; b2 = 1 - al * A; a0 = 1 + al / A; a1 = -2 * cs; a2 = 1 - al / A; break;
    }
    case 'l': case 'h': {
        if (gain == 0) return r;
        const double al = sn / (2 * q), sq = 2 * std::sqrt(A) * al;
        if (f.type == 'l') {
            b0 = A * ((A + 1) - (A - 1) * cs + sq); b1 = 2 * A * ((A - 1) - (A + 1) * cs); b2 = A * ((A + 1) - (A - 1) * cs - sq);
            a0 = (A + 1) + (A - 1) * cs + sq; a1 = -2 * ((A - 1) + (A + 1) * cs); a2 = (A + 1) + (A - 1) * cs - sq;
        } else {
            b0 = A * ((A + 1) + (A - 1) * cs + sq); b1 = -2 * A * ((A - 1) + (A + 1) * cs); b2 = A * ((A + 1) + (A - 1) * cs - sq);
            a0 = (A + 1) - (A - 1) * cs + sq; a1 = 2 * ((A - 1) - (A + 1) * cs); a2 = (A + 1) - (A - 1) * cs - sq;
        }
        break;
    }
    case 'H': {
        const double al = sn / (2 * q);
        b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = (1 + cs) / 2; a0 = 1 + al; a1 = -2 * cs; a2 = 1 - al; break;
    }
    case 'L': {
        const double al = sn / (2 * q);
        b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = (1 - cs) / 2; a0 = 1 + al; a1 = -2 * cs; a2 = 1 - al; break;
    }
    default: return r;
    }
    r.b0 = b0 / a0; r.b1 = b1 / a0; r.b2 = b2 / a0; r.a1 = a1 / a0; r.a2 = a2 / a0;
    if (!std::isfinite(r.b0 + r.b1 + r.b2 + r.a1 + r.a2)) return Biquad{};
    return r;
}

// Everything the real-time code needs, precomputed for one sample rate.
// Nothing here looks ahead, so none of it adds delay.
struct Coeffs {
    bool bypass = true;
    bool denoise = false;
    int numFilters = 0;
    Biquad filters[kMaxFilters];
    float channelGain[kMaxChannels];     // target gains; the live gain glides there (no clicks on changes)
    double glide = 1;                    // per-sample smoothing factor for gain changes
    // Peak limiter: instant attack (the ceiling is never exceeded), hold, then smooth release.
    bool limiter = false;
    double ceiling = 1, limRelease = 0;
    int limHold = 0;
    // Noise gate (downward expander): quiet sound between words is turned down by gateFloor, not cut.
    bool gate = false;
    double gateThr = 0, gateFloor = 1, gateDetRelease = 0, gateOpen = 1, gateClose = 1;
    int gateHold = 0;
};

// Per-sample coefficient of a one-pole smoother with the given time constant.
inline double OnePole(double seconds, double fs) { return 1.0 - std::exp(-1.0 / (seconds * fs)); }

inline void Build(const Section* s, double fs, int channels, Coeffs& out) {
    out = Coeffs{};
    for (float& g : out.channelGain) g = 1.0f;
    if (!(fs > 1000)) fs = 48000;
    out.glide = OnePole(0.015, fs);
    if (!s || !s->enabled) return;
    out.bypass = false;
    out.denoise = s->denoise;
    const double pre = std::pow(10.0, clampd(s->preampDb, -40, 24) / 20.0);
    for (int c = 0; c < kMaxChannels; c++) out.channelGain[c] = (float)pre;
    // Balance turns the opposite side down (stereo only).
    if (channels >= 2 && s->balance != 0) {
        const double frac = 1.0 - std::abs(clampd(s->balance, -100, 100)) / 100.0;
        const float side = (float)(pre * frac);
        if (s->balance > 0) out.channelGain[0] = side; else out.channelGain[1] = side;
    }
    for (const FilterSpec& f : s->filters) {
        if (out.numFilters >= kMaxFilters) break;
        Biquad b = Design(f, fs);
        if (b.b0 == 1 && b.b1 == 0 && b.b2 == 0 && b.a1 == 0 && b.a2 == 0) continue;   // pass-through, skip
        out.filters[out.numFilters++] = b;
    }
    if (s->limiterDb <= 0) {
        out.limiter = true;
        out.ceiling = std::pow(10.0, clampd(s->limiterDb, -30, 0) / 20.0);
        out.limHold = (int)(0.010 * fs);                       // longer than half a 50 Hz cycle: no ripple
        out.limRelease = std::exp(-1.0 / (0.120 * fs));
    }
    if (s->gateDb <= 0) {
        out.gate = true;
        // Compared with the microphone's own level (before the boost), so turning the volume up
        // never lets more background noise through the gate.
        out.gateThr = std::pow(10.0, clampd(s->gateDb, -90, -10) / 20.0);
        out.gateFloor = std::pow(10.0, -18.0 / 20.0);          // turned down 18 dB, sounds natural
        out.gateDetRelease = std::exp(-1.0 / (0.030 * fs));
        out.gateOpen = OnePole(0.001, fs);                     // opens in ~1 ms: first syllable kept
        out.gateClose = OnePole(0.120, fs);
        out.gateHold = (int)(0.200 * fs);                      // stays open through short pauses
    }
}

// Filter memory: [channel][filter] -> x1, x2, y1, y2
struct State { double x1 = 0, x2 = 0, y1 = 0, y2 = 0; };

// Gain / limiter / gate memory for one stream (fixed size: lives inside the APO object).
struct Dyn {
    bool primed = false, settled = false;
    double gain[kMaxChannels] = {};
    double limEnv = 0; int limHoldLeft = 0;
    double gateEnv = 0, gateGain = 1; int gateHoldLeft = 0;
};

// Processes interleaved float frames in place. Real-time safe: no allocation, no locks.
// Returns false if something non-finite appeared (the caller then resets state and passes audio through).
inline bool Process(const Coeffs& c, State* st, Dyn& d, float* buf, uint32_t frames, int channels) {
    const int chMax = channels < kMaxChannels ? channels : kMaxChannels;
    if (!d.primed) { for (int ch = 0; ch < kMaxChannels; ch++) d.gain[ch] = c.channelGain[ch]; d.primed = true; }
    if (c.bypass && d.settled) return true;      // switched off and fully faded back: untouched audio
    d.settled = false;
    if (!c.gate) { d.gateGain = 1; d.gateEnv = 0; d.gateHoldLeft = 0; }
    if (!c.limiter) { d.limEnv = 0; d.limHoldLeft = 0; }
    const int nf = c.numFilters;
    double x[kMaxChannels];
    for (uint32_t i = 0; i < frames; i++) {
        float* frame = buf + (size_t)i * channels;
        double peak = 0, rawPeak = 0;
        for (int ch = 0; ch < chMax; ch++) {
            double v = frame[ch];
            State* s = st + ch * kMaxFilters;
            for (int k = 0; k < nf; k++) {
                const Biquad& b = c.filters[k];
                const double y = b.b0 * v + b.b1 * s[k].x1 + b.b2 * s[k].x2 - b.a1 * s[k].y1 - b.a2 * s[k].y2;
                s[k].x2 = s[k].x1; s[k].x1 = v; s[k].y2 = s[k].y1;
                s[k].y1 = (std::fabs(y) < 1e-25) ? 0.0 : y;   // keep denormals out of the feedback path
                v = y;
            }
            const double ra = std::fabs(v); if (ra > rawPeak) rawPeak = ra;     // level before the boost
            d.gain[ch] += (c.channelGain[ch] - d.gain[ch]) * c.glide;
            v *= d.gain[ch];
            x[ch] = v;
            const double a = std::fabs(v); if (a > peak) peak = a;
        }
        double g = 1;
        if (c.gate) {
            d.gateEnv = rawPeak > d.gateEnv ? rawPeak : d.gateEnv * c.gateDetRelease;
            bool open = d.gateEnv > c.gateThr;
            if (open) d.gateHoldLeft = c.gateHold; else if (d.gateHoldLeft > 0) { d.gateHoldLeft--; open = true; }
            const double target = open ? 1.0 : c.gateFloor;
            d.gateGain += (target - d.gateGain) * (target > d.gateGain ? c.gateOpen : c.gateClose);
            g = d.gateGain;
            peak *= g;
        }
        if (c.limiter) {
            if (peak >= d.limEnv) { d.limEnv = peak; d.limHoldLeft = c.limHold; }
            else if (d.limHoldLeft > 0) d.limHoldLeft--;
            else d.limEnv = d.limEnv * c.limRelease + peak * (1 - c.limRelease);
            if (d.limEnv > c.ceiling) g *= c.ceiling / d.limEnv;
        }
        for (int ch = 0; ch < chMax; ch++) frame[ch] = (float)(x[ch] * g);
    }
    if (c.bypass) {   // fading back to the original sound after "off": finished?
        bool done = true;
        for (int ch = 0; ch < chMax; ch++) done &= std::fabs(d.gain[ch] - 1.0) < 1e-4;
        if (done) { for (double& v : d.gain) v = 1.0; d.settled = true; }
    }
    // Cheap sanity check on the last frame.
    if (frames) {
        const float* last = buf + (size_t)(frames - 1) * channels;
        for (int ch = 0; ch < chMax; ch++) if (!std::isfinite(last[ch])) return false;
    }
    return true;
}

}  // namespace eva
