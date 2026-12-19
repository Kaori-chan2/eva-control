// EVA Control - live microphone level for the window's meter.
// Opens a normal shared capture stream (like any voice app) only while the window is open, reads the
// level and throws the sound away. Windows applies our sound module first, so the meter shows what
// Discord hears. Nothing is recorded or stored.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace EvaControl
{
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, uint flags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long def, out long min);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpc);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }

    sealed class MicMeter : IDisposable
    {
        readonly Func<string> deviceId;      // which microphone to watch (the one in use), may change
        readonly Action<double> report;      // 0..1, called about 15 times a second on the meter thread
        volatile bool stop;
        readonly Thread thread;

        public MicMeter(Func<string> deviceId, Action<double> report)
        {
            this.deviceId = deviceId; this.report = report;
            thread = new Thread(Run) { IsBackground = true, Name = "EVA mic meter" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public void Dispose() { stop = true; }

        void Run()
        {
            while (!stop)
            {
                string id = null;
                try { id = deviceId(); } catch (Exception ex) { Fail("device lookup: " + ex.Message, 0); }
                if (id == null) { report(0); Sleep(1000); continue; }
                try { Capture(id); } catch (Exception ex) { Program.Log("meter: " + ex.Message); }
                report(0);
                Sleep(1000);   // device gone or changed: try again shortly
            }
        }

        string failLogged;
        /// Logs a failed step once (not every retry), e.g. when microphone access is off in Windows privacy settings.
        void Fail(string step, int hr)
        {
            string key = step + hr;
            if (failLogged == key) return;
            failLogged = key;
            Program.Log("meter: " + step + " failed 0x" + hr.ToString("x8"));
        }

        void Sleep(int ms) { for (int i = 0; i < ms / 50 && !stop; i++) Thread.Sleep(50); }

        /// Captures from one device until stopped or the device changes / disappears.
        void Capture(string id)
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCo();
            IMMDevice dev = null; IAudioClient ac = null; IAudioCaptureClient cc = null; IntPtr fmt = IntPtr.Zero;
            try
            {
                int hr;
                if ((hr = en.GetDevice(id, out dev)) != 0) { Fail("GetDevice", hr); return; }
                Guid iid = typeof(IAudioClient).GUID; object o;
                if ((hr = dev.Activate(ref iid, 23, IntPtr.Zero, out o)) != 0) { Fail("Activate", hr); return; }
                ac = (IAudioClient)o;
                if ((hr = ac.GetMixFormat(out fmt)) != 0) { Fail("GetMixFormat", hr); return; }
                int channels = Marshal.ReadInt16(fmt, 2), bits = Marshal.ReadInt16(fmt, 14);
                if (bits != 32 || channels < 1) { Fail("format " + bits + " bit", 0); return; }   // shared-mode mix format is 32-bit float
                if ((hr = ac.Initialize(0 /*shared*/, 0, 2000000 /*200 ms*/, 0, fmt, IntPtr.Zero)) != 0) { Fail("Initialize", hr); return; }
                Guid ci = typeof(IAudioCaptureClient).GUID; object co;
                if ((hr = ac.GetService(ref ci, out co)) != 0) { Fail("GetService", hr); return; }
                cc = (IAudioCaptureClient)co;
                if ((hr = ac.Start()) != 0) { Fail("Start", hr); return; }
                failLogged = null;

                double peak = 0, shown = 0; var lastReport = DateTime.UtcNow; var lastCheck = DateTime.UtcNow;
                var buf = new float[4096];
                while (!stop)
                {
                    Thread.Sleep(15);
                    uint packet;
                    if (cc.GetNextPacketSize(out packet) != 0) return;   // device removed
                    while (packet > 0)
                    {
                        IntPtr data; uint frames, flags; ulong p1, p2;
                        if (cc.GetBuffer(out data, out frames, out flags, out p1, out p2) != 0) return;
                        int n = (int)frames * channels;
                        if ((flags & 2 /*silent*/) == 0 && n > 0)
                        {
                            if (buf.Length < n) buf = new float[n];
                            Marshal.Copy(data, buf, 0, n);
                            for (int i = 0; i < n; i++) { double a = Math.Abs(buf[i]); if (a > peak) peak = a; }
                        }
                        cc.ReleaseBuffer(frames);
                        if (cc.GetNextPacketSize(out packet) != 0) return;
                    }
                    var now = DateTime.UtcNow;
                    if ((now - lastReport).TotalMilliseconds >= 66)
                    {
                        // dBFS -> 0..1 over -54..0 dB; fast rise, gentle fall like a hardware meter
                        double lvl = peak > 0 ? Math.Max(0, Math.Min(1, (20 * Math.Log10(peak) + 54) / 54)) : 0;
                        shown = lvl > shown ? lvl : Math.Max(lvl, shown - 0.08);
                        report(shown);
                        peak = 0; lastReport = now;
                    }
                    if ((now - lastCheck).TotalSeconds >= 2)
                    {
                        lastCheck = now;
                        string cur = null; try { cur = deviceId(); } catch { }
                        if (cur != id) return;                        // headset switched mode
                    }
                }
            }
            finally
            {
                if (ac != null) { try { ac.Stop(); } catch { } }
                if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt);
                if (cc != null) Marshal.ReleaseComObject(cc);
                if (ac != null) Marshal.ReleaseComObject(ac);
                if (dev != null) Marshal.ReleaseComObject(dev);
                Marshal.ReleaseComObject(en);
            }
        }
    }
}
