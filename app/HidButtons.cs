// EVA Control - reads the headset's buttons as the PC receives them (2.4G dongle and USB-C cable).
//
// READ ONLY: opens the headset's standard media-key channel (HID consumer control, the same reports
// Windows itself turns into volume / play keys) with read access and never writes anything to it.
// The vendor channel is not touched. Report: [01] [bits] [..]  bits: 01 vol+, 02 vol-, 08 play/pause,
// 10 next, 20 previous.
//
// Things the headset decides on its own (fast double click = its mic mute, power, game/music mode)
// never reach the PC, so they can't be seen or changed here.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace EvaControl
{
    enum HsButton { VolUp = 0, VolDown = 1, Play = 2, Next = 3, Prev = 4 }

    sealed class HidButtons : IDisposable
    {
        public const int Count = 5;
        static readonly byte[] Bits = { 0x01, 0x02, 0x08, 0x10, 0x20 };
        public static readonly string[] Keys = { "volup", "voldown", "play", "next", "prev" };

        /// Called on a reader thread: button, pressed (true) / released (false).
        public event Action<HsButton, bool> Changed;

        /// Stopwatch time of the last press of each button (read by the keyboard filter).
        readonly long[] lastPress = new long[Count];
        public long LastPress(HsButton b) { return Interlocked.Read(ref lastPress[(int)b]); }

        volatile bool stop;
        readonly Thread finder;
        readonly Dictionary<string, Reader> readers = new Dictionary<string, Reader>(StringComparer.OrdinalIgnoreCase);

        public HidButtons()
        {
            finder = new Thread(FindLoop) { IsBackground = true, Name = "EVA buttons" };
            finder.Start();
        }

        public void Dispose()
        {
            stop = true;
            lock (readers) { foreach (var r in readers.Values) r.Close(); readers.Clear(); }
        }

        // ---- finding the headset's media-key channel(s) ----
        [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid cls, string id, int flags);
        [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid cls, string id, char[] buf, int len, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr template);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, out HIDP_CAPS caps);
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr overlapped);

        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort a, b, c, d, e, f, g, h, i, j;
        }

        static readonly Guid HidInterface = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");

        static List<string> ConsumerPaths()
        {
            var res = new List<string>();
            Guid g = HidInterface; int len;
            if (CM_Get_Device_Interface_List_SizeW(out len, ref g, null, 0) != 0 || len <= 1) return res;
            var buf = new char[len];
            if (CM_Get_Device_Interface_ListW(ref g, null, buf, len, 0) != 0) return res;
            foreach (var p in new string(buf).Split('\0'))
            {
                if (p.Length == 0 || p.IndexOf("vid_3654&pid_4a55", StringComparison.OrdinalIgnoreCase) < 0) continue;
                using (var h = CreateFileW(p, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))   // no access: just to read its description
                {
                    if (h.IsInvalid) continue;
                    IntPtr pp;
                    if (!HidD_GetPreparsedData(h, out pp)) continue;
                    HIDP_CAPS caps; HidP_GetCaps(pp, out caps); HidD_FreePreparsedData(pp);
                    if (caps.UsagePage == 0x0C && caps.Usage == 0x01 && caps.InputReportByteLength >= 2) res.Add(p);   // consumer control
                }
            }
            return res;
        }

        void FindLoop()
        {
            while (!stop)
            {
                try
                {
                    var paths = ConsumerPaths();
                    lock (readers)
                    {
                        foreach (var p in paths)
                        {
                            Reader r;
                            if (readers.TryGetValue(p, out r) && r.Alive) continue;
                            if (r != null) r.Close();
                            var nr = new Reader(this, p);
                            readers[p] = nr;
                            Program.Log("buttons: " + (nr.Alive ? "listening on the headset's media-key channel" : "could not open the headset's media-key channel"));
                        }
                    }
                }
                catch (Exception ex) { Program.Log("buttons find: " + ex.Message); }
                for (int i = 0; i < 30 && !stop; i++) Thread.Sleep(100);   // look again every 3 s (plugged / unplugged)
            }
        }

        void Raise(int index, bool down)
        {
            if (down) Interlocked.Exchange(ref lastPress[index], Stopwatch.GetTimestamp());
            var h = Changed; if (h != null) h((HsButton)index, down);
        }

        sealed class Reader
        {
            readonly HidButtons owner;
            readonly SafeFileHandle h;
            readonly Thread t;
            public volatile bool Alive = true;

            public Reader(HidButtons owner, string path)
            {
                this.owner = owner;
                h = CreateFileW(path, 0x80000000 /*GENERIC_READ*/, 3 /*share read+write*/, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h.IsInvalid) { Alive = false; return; }
                t = new Thread(Run) { IsBackground = true, Name = "EVA buttons read" };
                t.Start();
            }

            public void Close()
            {
                Alive = false;
                try { if (!h.IsInvalid) CancelIoEx(h, IntPtr.Zero); } catch { }
                try { h.Dispose(); } catch { }
            }

            void Run()
            {
                var buf = new byte[64]; byte prev = 0;
                long opened = Stopwatch.GetTimestamp();
                try
                {
                    using (var fs = new FileStream(h, FileAccess.Read, 64, false))
                        while (Alive && !owner.stop)
                        {
                            int n = fs.Read(buf, 0, buf.Length);
                            if (n < 2) break;
                            if (buf[0] != 0x01) continue;                  // only the media-key report
                            byte bits = buf[1];
                            // The headset sends a volume -/+ pair by itself a few seconds after it connects
                            // (volume sync, not you): ignore button reports for the first 6 seconds.
                            bool settling = (Stopwatch.GetTimestamp() - opened) < 6 * Stopwatch.Frequency;
                            for (int i = 0; i < Count; i++)
                            {
                                bool was = (prev & Bits[i]) != 0, now = (bits & Bits[i]) != 0;
                                if (was != now && !settling) owner.Raise(i, now);
                            }
                            prev = bits;
                        }
                }
                catch (Exception) { }   // unplugged or closed: the finder opens it again
                Alive = false;
            }
        }
    }
}
