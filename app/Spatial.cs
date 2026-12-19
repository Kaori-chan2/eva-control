// EVA Control - virtual 7.1 surround through Windows Sonic for Headphones (built into Windows).
//
// Windows Sonic takes the 7.1 (or spatial) sound a game outputs and turns it into 3D sound for
// headphones. We only read and set Windows' own per-device setting through the documented WinRT API
// Windows.Media.Audio.SpatialAudioDeviceConfiguration. It is called directly through its COM interface
// (layout from the Windows SDK header windows.media.audio.h) so no extra runtime package is needed.
// Runs on a background thread: never call it from the window's thread.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace EvaControl
{
    static unsafe class Spatial
    {
        public sealed class Format { public string Id, Name; }
        public sealed class Info
        {
            public bool Supported, Sonic, Other; public string Active = "", Name;
            public System.Collections.Generic.List<Format> Formats = new System.Collections.Generic.List<Format>();   // usable on this device
        }

        /// Windows' value for "spatial sound off" (checked: with it the engine offers games no 3D objects).
        public const string Off = "{00000000-0000-0000-0000-000000000000}";
        static bool IsOff(string id) { return string.IsNullOrEmpty(id) || string.Equals(id, Off, StringComparison.OrdinalIgnoreCase); }

        // Headphone formats, in the order of ISpatialAudioFormatSubtypeStatics (slot 6 + index).
        static readonly (int index, string name)[] HeadphoneFormats = { (0, "Windows Sonic"), (1, "Dolby Atmos"), (4, "DTS Headphone:X") };

        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int length, out IntPtr hstring);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr hstring);
        [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr classId, ref Guid iid, out IntPtr factory);

        static readonly Guid IID_DeviceConfigStatics = new Guid("3ec37f7b-936d-4e04-9728-2827d9f758c4");
        static readonly Guid IID_SubtypeStatics = new Guid("b3de8a47-83ee-4266-a945-bedf507afeed");
        static readonly Guid IID_AsyncInfo = new Guid("00000036-0000-0000-C000-000000000046");
        const string AudioRenderInterface = "{e6327cad-dcec-4949-ae8a-991e976a79d2}";

        // vtable slot of an interface method (IInspectable has 6 slots before the interface's own methods)
        static IntPtr Slot(IntPtr obj, int i) { return (*(IntPtr**)obj)[i]; }
        static void Release(IntPtr obj) { if (obj != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Slot(obj, 2))(obj); }

        static IntPtr HString(string s) { IntPtr h; Marshal.ThrowExceptionForHR(WindowsCreateString(s, s.Length, out h)); return h; }
        static string Str(IntPtr h)
        {
            if (h == IntPtr.Zero) return "";
            uint len; IntPtr p = WindowsGetStringRawBuffer(h, out len);
            string s = Marshal.PtrToStringUni(p, (int)len);
            WindowsDeleteString(h);
            return s;
        }

        static IntPtr Factory(string className, Guid iid)
        {
            IntPtr cls = HString(className), f;
            try { Marshal.ThrowExceptionForHR(RoGetActivationFactory(cls, ref iid, out f)); }
            finally { WindowsDeleteString(cls); }
            return f;
        }

        /// What the audio engine offers games right now: "activate=0x.. mask=0x.. dynamic=N" (developer check).
        public static string Probe(string endpointId)
        {
            var dev = Audio.Device(endpointId); if (dev == null) return "no device";
            try
            {
                Guid iid = new Guid("BBF8E066-AAAA-49BE-9A4D-FD2A858EA27F"); object o;
                int hr = dev.Activate(ref iid, 23, IntPtr.Zero, out o);
                if (hr != 0 || o == null) return "activate=0x" + hr.ToString("x8");
                IntPtr p = Marshal.GetIUnknownForObject(o);
                try
                {
                    Guid sid = iid; IntPtr sc; Marshal.QueryInterface(p, ref sid, out sc);
                    uint mask = 0, dyn = 0;
                    int h1 = ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(sc, 4))(sc, &mask);
                    int h2 = ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(sc, 5))(sc, &dyn);
                    Release(sc);
                    return "activate=ok mask=0x" + mask.ToString("x") + " (hr " + h1.ToString("x") + ") dynamic=" + dyn + " (hr " + h2.ToString("x") + ")";
                }
                finally { Marshal.Release(p); Marshal.ReleaseComObject(o); }
            }
            finally { Marshal.ReleaseComObject(dev); }
        }

        /// Friendly name of a format id: Windows Sonic, Dolby Atmos for Headphones, DTS Headphone:X ... or null.
        public static string NameOf(string formatId)
        {
            if (string.IsNullOrEmpty(formatId)) return null;
            string[] names = { "Windows Sonic", "Dolby Atmos for Headphones", "Dolby Atmos for Home Theater", "Dolby Atmos for Speakers", "DTS Headphone:X", "DTS:X Ultra" };
            IntPtr st = Factory("Windows.Media.Audio.SpatialAudioFormatSubtype", IID_SubtypeStatics);
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    IntPtr h;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(st, 6 + i))(st, &h) != 0) continue;
                    if (string.Equals(Str(h), formatId, StringComparison.OrdinalIgnoreCase)) return names[i];
                }
            }
            finally { Release(st); }
            return null;
        }

        public static string SonicIdForLog() { try { return SonicId(); } catch (Exception ex) { return "error " + ex.Message; } }

        static string SonicId()
        {
            IntPtr st = Factory("Windows.Media.Audio.SpatialAudioFormatSubtype", IID_SubtypeStatics);
            try
            {
                IntPtr h;
                Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(st, 6))(st, &h));   // get_WindowsSonic
                return Str(h);
            }
            finally { Release(st); }
        }

        /// The WinRT id of an endpoint from its Core Audio id, e.g. {0.0.0.00000000}.{guid}
        static IntPtr Config(string endpointId)
        {
            IntPtr st = Factory("Windows.Media.Audio.SpatialAudioDeviceConfiguration", IID_DeviceConfigStatics);
            IntPtr id = HString(@"\\?\SWD#MMDEVAPI#" + endpointId + "#" + AudioRenderInterface);
            try
            {
                IntPtr cfg;
                Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)Slot(st, 6))(st, id, &cfg));   // GetForDeviceId
                return cfg;
            }
            finally { WindowsDeleteString(id); Release(st); }
        }

        public static Info Read(string endpointId)
        {
            var r = new Info();
            if (endpointId == null) return r;
            IntPtr cfg = Config(endpointId);
            try
            {
                byte sup; IntPtr act;
                Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, byte*, int>)Slot(cfg, 7))(cfg, &sup));       // get_IsSpatialAudioSupported
                Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(cfg, 9))(cfg, &act));     // get_ActiveSpatialAudioFormat
                string active = Str(act);
                if (IsOff(active)) active = "";
                r.Active = active;
                r.Name = NameOf(active);
                r.Supported = sup != 0;
                r.Sonic = active.Length > 0 && string.Equals(active, SonicId(), StringComparison.OrdinalIgnoreCase);
                r.Other = active.Length > 0 && !r.Sonic;    // e.g. Dolby Atmos for Headphones, installed by the user
                // Which headphone formats this device can use (Dolby / DTS only when their app is installed and licensed)
                IntPtr st = Factory("Windows.Media.Audio.SpatialAudioFormatSubtype", IID_SubtypeStatics);
                try
                {
                    foreach (var f in HeadphoneFormats)
                    {
                        IntPtr h;
                        if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(st, 6 + f.index))(st, &h) != 0) continue;
                        string id = Str(h);
                        IntPtr hs = HString(id); byte ok = 0;
                        try { ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, byte*, int>)Slot(cfg, 8))(cfg, hs, &ok); }   // IsSpatialAudioFormatSupported
                        finally { WindowsDeleteString(hs); }
                        if (ok != 0 || string.Equals(id, active, StringComparison.OrdinalIgnoreCase)) r.Formats.Add(new Format { Id = id, Name = f.name });
                    }
                }
                finally { Release(st); }
            }
            finally { Release(cfg); }
            return r;
        }

        /// Asks Windows to turn Windows Sonic on (or spatial sound off). Returns Windows' answer:
        /// 0 done, 1 access denied, 4 not supported on this device, 5 unknown error, -1 timeout / failure.
        /// Format id (e.g. Dolby Atmos for Headphones' id), or null / Off to switch spatial sound off.
        public static int SetFormat(string endpointId, string formatId)
        {
            IntPtr cfg = Config(endpointId);
            IntPtr sub = HString(IsOff(formatId) ? Off : formatId);   // an empty value is refused ("access denied")
            IntPtr op = IntPtr.Zero, info = IntPtr.Zero;
            try
            {
                Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)Slot(cfg, 11))(cfg, sub, &op));   // SetDefaultSpatialAudioFormatAsync
                Guid iid = IID_AsyncInfo;
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(op, ref iid, out info));
                int status = 0;
                for (int i = 0; i < 100; i++)        // up to 10 s
                {
                    ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(info, 7))(info, &status);   // IAsyncInfo.get_Status
                    if (status != 0) break;          // 0 = still running
                    Thread.Sleep(100);
                }
                if (status != 1) return -1;          // 1 = completed
                IntPtr result;
                Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(op, 8))(op, &result));    // IAsyncOperation.GetResults
                try
                {
                    int st;
                    Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(result, 6))(result, &st)); // get_Status
                    return st;
                }
                finally { Release(result); }
            }
            finally
            {
                if (sub != IntPtr.Zero) WindowsDeleteString(sub);
                Release(info); Release(op); Release(cfg);
            }
        }
    }
}
