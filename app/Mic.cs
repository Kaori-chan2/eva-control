// EVA Control - microphone: presets, Discord mute key, record & listen test.
// Windows-side only: nothing is sent to the headset.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace EvaControl
{
    static class MicPresets
    {
        // Values: boost, low cut, bass, presence, treble, noise gate (0-3), AI noise suppression (0/1).
        // The engine's limiter (-1 dBFS) keeps the bigger boosts from ever crackling.
        public static readonly string[] PresetIds = { "studio", "louder", "clear", "warm", "fan" };
        public static int[] Preset(string id)
        {
            switch (id)
            {
                case "studio": return new[] { 8, 90, 0, 7, 3, 1, 1 };        // clean, open, natural: as close to hi-fi as a headset mic gets
                case "louder": return new[] { 10, 80, 0, 0, 0, 0, 1 };
                case "clear":  return new[] { 8, 120, -4, 5, 2, 1, 1 };
                case "warm":   return new[] { 7, 80, 4, 2, -2, 0, 0 };
                case "fan":    return new[] { 8, 150, -4, 3, -5, 2, 1 };
            }
            return new[] { 0, 0, 0, 0, 0, 0, 0 };
        }

        /// Noise reduction level -> gate threshold (dBFS). Quieter than this between words is turned down.
        public static double GateDb(int level) { return level >= 3 ? -42 : level == 2 ? -50 : -58; }

        /// Which preset the current values equal, or null.
        public static string Match(Settings c)
        {
            foreach (var id in PresetIds)
            {
                var v = Preset(id);
                if (c.MicBoost == v[0] && c.MicLowCut == v[1] && c.MicBass == v[2] && c.MicPresence == v[3] && c.MicTreble == v[4] && c.MicGate == v[5] && c.MicDenoise == (v[6] == 1)) return id;
            }
            return null;
        }
    }

    /// Presses F13, a key no physical keyboard has, which the user binds to "Toggle Mute" in Discord.
    static class DiscordKey
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        const byte VK_F13 = 0x7C, SCAN_F13 = 0x64; const uint KEYUP = 0x2;

        public static void Press()
        {
            keybd_event(VK_F13, SCAN_F13, 0, UIntPtr.Zero);
            Thread.Sleep(30);
            keybd_event(VK_F13, SCAN_F13, KEYUP, UIntPtr.Zero);
        }

        /// Only when Discord is running, so the key is never sent for nothing.
        public static bool DiscordRunning()
        {
            foreach (var n in new[] { "Discord", "DiscordPTB", "DiscordCanary" })
            {
                var ps = System.Diagnostics.Process.GetProcessesByName(n);
                bool any = ps.Length > 0;
                foreach (var p in ps) p.Dispose();
                if (any) return true;
            }
            return false;
        }
    }

    /// Records a few seconds from the default microphone and plays it back (classic waveIn/waveOut).
    /// Windows applies the microphone processing before apps receive the sound, so the test hears it too.
    static class MicTest
    {
        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }

        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, uint dev, ref WAVEFORMATEX f, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, uint dev, ref WAVEFORMATEX f, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        const uint WAVE_MAPPER = 0xFFFFFFFF, WHDR_DONE = 1;

        /// progress(phase, secondsLeft): phase 0 = recording, 1 = playing. Returns null on success, else an error text.
        public static string Run(int seconds, Action<int, int> progress)
        {
            var fmt = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = 48000, nAvgBytesPerSec = 96000, nBlockAlign = 2, wBitsPerSample = 16 };
            int bytes = 96000 * seconds, hsize = Marshal.SizeOf(typeof(WAVEHDR));
            IntPtr data = Marshal.AllocHGlobal(bytes), hdr = Marshal.AllocHGlobal(hsize);
            try
            {
                // --- record ---
                IntPtr hin;
                int r = waveInOpen(out hin, WAVE_MAPPER, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
                if (r != 0) return "waveInOpen " + r;
                Marshal.StructureToPtr(new WAVEHDR { lpData = data, dwBufferLength = (uint)bytes }, hdr, false);
                waveInPrepareHeader(hin, hdr, hsize); waveInAddBuffer(hin, hdr, hsize); waveInStart(hin);
                DateTime end = DateTime.UtcNow.AddSeconds(seconds + 2);
                while ((((WAVEHDR)Marshal.PtrToStructure(hdr, typeof(WAVEHDR))).dwFlags & WHDR_DONE) == 0 && DateTime.UtcNow < end)
                { progress(0, Math.Max(1, (int)Math.Ceiling((end - DateTime.UtcNow).TotalSeconds) - 2)); Thread.Sleep(100); }
                waveInReset(hin);
                uint recorded = ((WAVEHDR)Marshal.PtrToStructure(hdr, typeof(WAVEHDR))).dwBytesRecorded;
                waveInUnprepareHeader(hin, hdr, hsize); waveInClose(hin);
                if (recorded == 0) return "no sound recorded";

                // --- play back ---
                IntPtr hout;
                r = waveOutOpen(out hout, WAVE_MAPPER, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
                if (r != 0) return "waveOutOpen " + r;
                Marshal.StructureToPtr(new WAVEHDR { lpData = data, dwBufferLength = recorded }, hdr, false);
                waveOutPrepareHeader(hout, hdr, hsize); waveOutWrite(hout, hdr, hsize);
                end = DateTime.UtcNow.AddSeconds(recorded / 96000.0 + 1);
                while ((((WAVEHDR)Marshal.PtrToStructure(hdr, typeof(WAVEHDR))).dwFlags & WHDR_DONE) == 0 && DateTime.UtcNow < end)
                { progress(1, Math.Max(1, (int)Math.Ceiling((end - DateTime.UtcNow).TotalSeconds) - 1)); Thread.Sleep(100); }
                waveOutReset(hout); waveOutUnprepareHeader(hout, hdr, hsize); waveOutClose(hout);
                return null;
            }
            finally { Marshal.FreeHGlobal(hdr); Marshal.FreeHGlobal(data); }
        }
    }
}
