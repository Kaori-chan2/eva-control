// EVA Control - notices when the microphone was muted ON THE HEADSET (fast double press of the center
// button). The headset sends no signal for that, but a muted headset sends pure digital silence: exact
// zeros, which a real microphone never produces, even in a quiet room. While some app is using the mic
// (Discord, a game, our own level meter) we read Windows' level meter for it a few times a second; if it
// stays at exactly zero for 1.5 s, the headset has muted it (or the detachable mic is unplugged).
// Nothing is recorded: only Windows' own peak meter value is read.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace EvaControl
{
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
        [PreserveSig] int GetMeteringChannelCount(out int count);
        [PreserveSig] int GetChannelsPeakValues(int count, [Out, MarshalAs(UnmanagedType.LPArray)] float[] peaks);
        [PreserveSig] int QueryHardwareSupport(out int mask);
    }

    sealed class MuteWatch : IDisposable
    {
        readonly Func<string> micId;          // EVA microphone in use, or null
        readonly Func<bool> mutedByUs;        // our own (Windows) mute: silence is expected then
        readonly Action<bool> changed;        // called on the watch thread when the state flips
        volatile bool stop;
        public volatile bool HeadsetMuted;

        public MuteWatch(Func<string> micId, Func<bool> mutedByUs, Action<bool> changed)
        {
            this.micId = micId; this.mutedByUs = mutedByUs; this.changed = changed;
            var t = new Thread(Run) { IsBackground = true, Name = "EVA mute watch" };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
        }

        public void Dispose() { stop = true; }

        void Set(bool muted) { if (HeadsetMuted == muted) return; HeadsetMuted = muted; try { changed(muted); } catch { } }

        void Run()
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCo();
            string curId = null; IMMDevice dev = null; IAudioMeterInformation meter = null; IAudioSessionManager2 sessions = null;
            int zeroMs = 0, sinceSessionCheck = 1000; bool inUse = false;
            try
            {
                while (!stop)
                {
                    Thread.Sleep(250);
                    string id = null; try { id = micId(); } catch { }
                    if (id != curId)
                    {
                        if (meter != null) Marshal.ReleaseComObject(meter);
                        if (sessions != null) Marshal.ReleaseComObject(sessions);
                        if (dev != null) Marshal.ReleaseComObject(dev);
                        meter = null; sessions = null; dev = null; curId = id; zeroMs = 0;
                        if (id != null && en.GetDevice(id, out dev) == 0)
                        {
                            Guid mi = typeof(IAudioMeterInformation).GUID, si = typeof(IAudioSessionManager2).GUID; object o;
                            if (dev.Activate(ref mi, 23, IntPtr.Zero, out o) == 0) meter = (IAudioMeterInformation)o;
                            if (dev.Activate(ref si, 23, IntPtr.Zero, out o) == 0) sessions = (IAudioSessionManager2)o;
                        }
                    }
                    if (meter == null || sessions == null || mutedByUs()) { zeroMs = 0; Set(false); continue; }

                    // Is any app capturing from the mic? (Without one, the meter reads 0 anyway.)
                    if ((sinceSessionCheck += 250) >= 1000) { sinceSessionCheck = 0; inUse = AnyActive(sessions); }
                    if (!inUse) { zeroMs = 0; Set(false); continue; }

                    float peak;
                    if (meter.GetPeakValue(out peak) != 0) continue;
                    if (peak == 0f) { zeroMs += 250; if (zeroMs >= 1500) Set(true); }
                    else { zeroMs = 0; Set(false); }
                }
            }
            catch (Exception ex) { Program.Log("mute watch: " + ex.Message); }
            finally
            {
                if (meter != null) Marshal.ReleaseComObject(meter);
                if (sessions != null) Marshal.ReleaseComObject(sessions);
                if (dev != null) Marshal.ReleaseComObject(dev);
                Marshal.ReleaseComObject(en);
            }
        }

        static bool AnyActive(IAudioSessionManager2 mgr)
        {
            IAudioSessionEnumerator e;
            if (mgr.GetSessionEnumerator(out e) != 0 || e == null) return false;
            try
            {
                int n; e.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    IAudioSessionControl2 s;
                    if (e.GetSession(i, out s) != 0 || s == null) continue;
                    try { int st; if (s.GetState(out st) == 0 && st == 1 /*active*/) return true; }
                    finally { Marshal.ReleaseComObject(s); }
                }
                return false;
            }
            finally { Marshal.ReleaseComObject(e); }
        }
    }
}
