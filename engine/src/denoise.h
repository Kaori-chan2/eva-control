// EVA Control sound engine - AI noise suppression for the microphone (RNNoise by Xiph.Org / Mozilla, BSD).
//
// RNNoise works on 10 ms frames (480 samples at 48 kHz) and delays the sound by one frame (10 ms).
// The Windows audio engine also hands us 10 ms blocks, so normally each block is one frame and nothing
// else is added. If a block of another size ever arrives, a small queue lines the frames up (10 ms more).
//
// Real-time rules: all memory is created in Open() (stream start), never while processing.
#pragma once
#include <cmath>
#include <cstdint>
#include <cstring>
#include <mutex>
#include <new>
extern "C" {
#include "rnnoise.h"
}

namespace eva {

class Denoiser {
public:
    static constexpr int kFrame = 480;
    static constexpr int kMaxCh = 2;

    ~Denoiser() { Close(); }

    // Not real-time. Returns false when this stream can't be denoised (then audio passes through untouched).
    bool Open(int channels, double rate) {
        Close();
        if (rate != 48000 || channels < 1 || channels > kMaxCh) return false;
        static std::mutex initLock;            // RNNoise fills shared tables on first use: do it once, here
        std::lock_guard<std::mutex> lk(initLock);
        for (int c = 0; c < channels; c++) {
            st_[c] = rnnoise_create(nullptr);  // built-in model
            if (!st_[c]) { Close(); return false; }
            float z[kFrame] = {}, o[kFrame];
            rnnoise_process_frame(st_[c], o, z);   // warms the shared tables up outside the audio thread
        }
        channels_ = channels;
        Clear();
        return true;
    }

    void Close() {
        for (auto& s : st_) if (s) { rnnoise_destroy(s); s = nullptr; }
        channels_ = 0;
    }

    bool Ready() const { return channels_ > 0 && !broken_; }
    bool Broken() const { return broken_; }

    // Real-time. Processes interleaved float samples in place.
    void Process(float* buf, uint32_t frames, int channels) {
        if (!Ready() || channels != channels_) return;
        if (!queued_ && frames % kFrame == 0) {            // the usual case: whole 10 ms frames
            for (uint32_t f = 0; f < frames; f += kFrame) Frame(buf + (size_t)f * channels);
            return;
        }
        if (!queued_) {                                       // switch to the queue (starts with 10 ms of silence)
            Clear(); queued_ = true;
            memset(out_, 0, sizeof(out_)); outFill_ = kFrame;
        }
        for (uint32_t i = 0; i < frames; i++) {
            float* s = buf + (size_t)i * channels;
            for (int c = 0; c < channels; c++) in_[inFill_ * kMaxCh + c] = s[c];
            if (++inFill_ == kFrame) {
                Frame(in_);
                memmove(out_ + outFill_ * kMaxCh, in_, sizeof(float) * kFrame * kMaxCh);   // in_ now holds the result
                outFill_ += kFrame; inFill_ = 0;
            }
            for (int c = 0; c < channels; c++) s[c] = out_[outRead_ * kMaxCh + c];
            if (++outRead_ == outFill_ || outRead_ >= kFrame) {    // keep the queue short: shift what's left down
                const int left = outFill_ - outRead_;
                if (left > 0) memmove(out_, out_ + outRead_ * kMaxCh, sizeof(float) * left * kMaxCh);
                outFill_ = left; outRead_ = 0;
            }
        }
    }

    // Real-time: forget queued sound (used when the feature is switched on again).
    void Clear() { inFill_ = 0; outFill_ = 0; outRead_ = 0; queued_ = false; }

private:
    // One frame of `channels_` interleaved samples with kMaxCh stride in queue mode, or the stream's
    // own stride in direct mode: both are handled by copying through planar scratch buffers.
    void Frame(float* interleaved) {
        const int stride = queued_ ? kMaxCh : channels_;
        for (int c = 0; c < channels_; c++) {
            for (int i = 0; i < kFrame; i++) {
                float v = interleaved[i * stride + c];
                inF_[i] = std::isfinite(v) ? v * 32768.0f : 0.0f;   // RNNoise expects 16-bit scale
            }
            rnnoise_process_frame(st_[c], outF_, inF_);
            bool ok = true;
            for (int i = 0; i < kFrame; i++) {
                float v = outF_[i] * (1.0f / 32768.0f);
                if (!std::isfinite(v)) { ok = false; v = 0; }
                interleaved[i * stride + c] = v;
            }
            if (!ok) broken_ = true;          // never again for this stream: pass through instead
        }
    }

    DenoiseState* st_[kMaxCh] = {};
    int channels_ = 0;
    bool broken_ = false, queued_ = false;
    float inF_[kFrame], outF_[kFrame];
    float in_[kFrame * kMaxCh];
    float out_[kFrame * 2 * kMaxCh];
    int inFill_ = 0, outFill_ = 0, outRead_ = 0;
};

}  // namespace eva
