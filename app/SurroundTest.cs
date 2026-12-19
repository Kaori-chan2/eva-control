// EVA Control - 7.1 surround test: a short soft "shh" walks around your head, one speaker position at a
// time. It goes through Windows' spatial audio engine (ISpatialAudioClient, the way surround games do):
// with Windows Sonic / Dolby Atmos on, positions are turned into 3D sound (front, side, behind you);
// with spatial sound off the very same positions are folded into plain stereo. That's the difference to listen for.
// Interface layouts from the Windows SDK header spatialaudioclient.h.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace EvaControl
{
    static unsafe class SurroundTest
    {
        // Walking order (clockwise from front left) and the matching AudioObjectType flags.
        public static readonly string[] Positions = { "fl", "fc", "fr", "sr", "br", "bl", "sl" };
        static readonly uint[] ObjType = { 0x2, 0x8, 0x4, 0x40, 0x100, 0x80, 0x20 };

        static readonly Guid IID_SpatialClient = new Guid("BBF8E066-AAAA-49BE-9A4D-FD2A858EA27F");
        static readonly Guid IID_RenderStream = new Guid("BAB5F473-B423-477B-85F5-B5A332A04153");

        [DllImport("kernel32.dll")] static extern IntPtr CreateEventW(IntPtr sa, bool manual, bool initial, IntPtr name);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        static IntPtr Slot(IntPtr obj, int i) { return (*(IntPtr**)obj)[i]; }
        static void Release(IntPtr obj) { if (obj != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Slot(obj, 2))(obj); }
        static void Check(int hr, string what) { if (hr < 0) throw new Exception(what + " 0x" + hr.ToString("x8")); }

        /// Plays the walk on the given output; progress(index) as each position starts, -1 when done.
        /// Returns null when it worked, else a short error.
        public static string Run(string endpointId, Action<int> progress, bool silent = false)
        {
            IMMDevice dev = null; object clientObj = null;
            IntPtr client = IntPtr.Zero, fmtEnum = IntPtr.Zero, stream = IntPtr.Zero, evt = IntPtr.Zero;
            var objs = new IntPtr[ObjType.Length];
            IntPtr pars = Marshal.AllocHGlobal(48), pv = Marshal.AllocHGlobal(24);
            try
            {
                dev = Audio.Device(endpointId); if (dev == null) return "device";
                Guid iid = IID_SpatialClient;
                int hr = dev.Activate(ref iid, 23, IntPtr.Zero, out clientObj);
                if (hr != 0 || clientObj == null) return "spatial client 0x" + hr.ToString("x8");
                IntPtr unk = Marshal.GetIUnknownForObject(clientObj);
                Check(Marshal.QueryInterface(unk, ref iid, out client), "query"); Marshal.Release(unk);

                // the object format Windows wants (normally 48 kHz mono float)
                Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(client, 6))(client, &fmtEnum), "formats");
                IntPtr fmt;
                Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(fmtEnum, 4))(fmtEnum, 0, &fmt), "format");
                int rate = Marshal.ReadInt32(fmt, 4), bits = Marshal.ReadInt16(fmt, 14);
                if (bits != 32) return "format " + bits + " bit";

                uint mask = 0; foreach (var t in ObjType) mask |= t;
                evt = CreateEventW(IntPtr.Zero, false, false, IntPtr.Zero);
                // SpatialAudioObjectRenderStreamActivationParams (x64 layout)
                for (int i = 0; i < 48; i++) Marshal.WriteByte(pars, i, 0);
                Marshal.WriteIntPtr(pars, 0, fmt);          // ObjectFormat
                Marshal.WriteInt32(pars, 8, (int)mask);     // StaticObjectTypeMask
                Marshal.WriteInt32(pars, 12, 0);            // MinDynamicObjectCount
                Marshal.WriteInt32(pars, 16, 0);            // MaxDynamicObjectCount
                Marshal.WriteInt32(pars, 20, 6);            // Category: game effects
                Marshal.WriteIntPtr(pars, 24, evt);         // EventHandle
                Marshal.WriteIntPtr(pars, 32, IntPtr.Zero); // NotifyObject
                // PROPVARIANT VT_BLOB
                for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                Marshal.WriteInt16(pv, 0, 0x41);
                Marshal.WriteInt32(pv, 8, 40);
                Marshal.WriteIntPtr(pv, 16, pars);
                Guid sid = IID_RenderStream;
                Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)Slot(client, 10))(client, pv, &sid, &stream), "activate stream");

                for (int i = 0; i < ObjType.Length; i++)
                {
                    IntPtr o;
                    Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(stream, 10))(stream, ObjType[i], &o), "object");
                    objs[i] = o;
                }

                // the sound: 0.6 s of soft pink noise per position, 0.25 s pause in between
                int burst = rate * 6 / 10, gap = rate / 4, fade = rate / 50, step = burst + gap;
                long total = (long)ObjType.Length * step + gap;
                var noise = new float[burst];
                var rnd = new Random(7); double b0 = 0, b1 = 0, b2 = 0;
                for (int i = 0; i < burst; i++)
                {
                    double w = rnd.NextDouble() * 2 - 1;
                    b0 = 0.99765 * b0 + w * 0.0990460; b1 = 0.96300 * b1 + w * 0.2965164; b2 = 0.57000 * b2 + w * 1.0526913;
                    double env = Math.Min(1.0, Math.Min(i, burst - 1 - i) / (double)fade);
                    noise[i] = silent ? 0f : (float)((b0 + b1 + b2 + w * 0.1848) * 0.05 * env);    // about -20 dBFS: gentle
                }

                Check(((delegate* unmanaged[Stdcall]<IntPtr, int>)Slot(stream, 5))(stream), "start");
                long played = 0; int lastPos = -2;
                while (played < total)
                {
                    WaitForSingleObject(evt, 100);
                    uint avail, frames;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, uint*, uint*, int>)Slot(stream, 8))(stream, &avail, &frames) < 0) break;
                    for (int i = 0; i < objs.Length; i++)
                    {
                        byte* buf; uint len;
                        if (((delegate* unmanaged[Stdcall]<IntPtr, byte**, uint*, int>)Slot(objs[i], 3))(objs[i], &buf, &len) < 0) continue;
                        float* f = (float*)buf;
                        for (uint n = 0; n < frames && n * 4 < len; n++)
                        {
                            long t = played + n - gap;                    // time since the first burst
                            int p = t < 0 ? -1 : (int)(t / step), k = t < 0 ? 0 : (int)(t % step);
                            f[n] = p == i && k < burst ? noise[k] : 0f;
                        }
                    }
                    ((delegate* unmanaged[Stdcall]<IntPtr, int>)Slot(stream, 9))(stream);   // EndUpdatingAudioObjects
                    played += frames;
                    int pos = (int)Math.Min(ObjType.Length - 1, Math.Max(0, (played - gap) / step));
                    if (pos != lastPos) { lastPos = pos; progress(pos); }
                }
                Thread.Sleep(200);
                ((delegate* unmanaged[Stdcall]<IntPtr, int>)Slot(stream, 6))(stream);       // Stop
                return null;
            }
            catch (Exception ex) { return ex.Message; }
            finally
            {
                progress(-1);
                foreach (var o in objs) Release(o);
                Release(stream); Release(fmtEnum); Release(client);
                if (clientObj != null) Marshal.ReleaseComObject(clientObj);
                if (dev != null) Marshal.ReleaseComObject(dev);
                if (evt != IntPtr.Zero) CloseHandle(evt);
                Marshal.FreeHGlobal(pars); Marshal.FreeHGlobal(pv);
            }
        }
    }
}
