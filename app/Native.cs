// EVA Control - Windows interop (audio endpoints, default device, device tree).
// Everything here works on the Windows side only. Nothing is ever sent to the headset.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace EvaControl
{
    // ---------- Core Audio (MMDevice) ----------
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCo { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
        [PreserveSig] int Commit();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PROPERTYKEY
    {
        public Guid fmtid; public int pid;
        public PROPERTYKEY(string g, int p) { fmtid = new Guid(g); pid = p; }
    }

    [StructLayout(LayoutKind.Explicit)]
    struct PROPVARIANT
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr p;
        [FieldOffset(16)] public IntPtr p2;   // keeps the struct at native size on x64
    }

    // Undocumented but long-stable interface used by Windows' own Sound panel to set the default device.
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigClient { }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr f);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, int def, IntPtr f);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr f1, IntPtr f2);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, int def, IntPtr a, IntPtr b);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr a);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr m);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr m);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr k, IntPtr v);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr k, IntPtr v);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out int count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(int ch, float levelDb, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(int ch, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(int ch, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(int ch, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    class Endpoint
    {
        public string Id;          // e.g. {0.0.0.00000000}.{guid}
        public string Name;        // e.g. "Hoparlör (EVA Headset)"
        public string Iface;       // e.g. "EVA Headset"
        public string InstanceId;  // e.g. USB\VID_3654&PID_4A55&MI_00\8&1A2B3C4D&0&0000
        public string Enumerator;  // USB / BTHENUM / BTHHFENUM
        public bool Render;
        public bool Active;
    }

    static class Audio
    {
        static IMMDeviceEnumerator en;
        static IMMDeviceEnumerator En { get { if (en == null) en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCo(); return en; } }

        static readonly PROPERTYKEY PK_FriendlyName = new PROPERTYKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
        static readonly PROPERTYKEY PK_Enumerator   = new PROPERTYKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 24);
        static readonly PROPERTYKEY PK_Instance     = new PROPERTYKEY("b3f8fa53-0004-438e-9003-51a46e139bfc", 2);
        static readonly PROPERTYKEY PK_IfaceName    = new PROPERTYKEY("b3f8fa53-0004-438e-9003-51a46e139bfc", 6);
        static readonly PROPERTYKEY PK_IfaceName2   = new PROPERTYKEY("026e516e-b814-414b-83cd-856d6fef4822", 2);

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);

        static string GetStr(IPropertyStore ps, PROPERTYKEY k)
        {
            PROPVARIANT v;
            if (ps.GetValue(ref k, out v) != 0) return null;
            string s = (v.vt == 31 && v.p != IntPtr.Zero) ? Marshal.PtrToStringUni(v.p) : null;   // VT_LPWSTR
            PropVariantClear(ref v);
            return s;
        }

        public static List<Endpoint> List()
        {
            var res = new List<Endpoint>();
            IMMDeviceCollection col;
            if (En.EnumAudioEndpoints(2 /*eAll*/, 0xF /*all states*/, out col) != 0) return res;
            int n; col.GetCount(out n);
            for (int i = 0; i < n; i++)
            {
                IMMDevice d; if (col.Item(i, out d) != 0) continue;
                try
                {
                    var ep = new Endpoint();
                    d.GetId(out ep.Id);
                    int st; d.GetState(out st); ep.Active = (st == 1);
                    ep.Render = ep.Id != null && ep.Id.StartsWith("{0.0.0.", StringComparison.Ordinal);
                    IPropertyStore ps;
                    if (d.OpenPropertyStore(0 /*STGM_READ*/, out ps) == 0)
                    {
                        ep.Name = GetStr(ps, PK_FriendlyName);
                        ep.Enumerator = GetStr(ps, PK_Enumerator);
                        ep.Iface = GetStr(ps, PK_IfaceName) ?? GetStr(ps, PK_IfaceName2);
                        string inst = GetStr(ps, PK_Instance);
                        if (inst != null && inst.StartsWith("{", StringComparison.Ordinal))
                        { int dot = inst.IndexOf("}.", StringComparison.Ordinal); if (dot > 0) inst = inst.Substring(dot + 2); }
                        ep.InstanceId = inst;
                        Marshal.ReleaseComObject(ps);
                    }
                    res.Add(ep);
                }
                finally { Marshal.ReleaseComObject(d); }
            }
            Marshal.ReleaseComObject(col);
            return res;
        }

        public static string DefaultId(bool render, int role)
        {
            IMMDevice d;
            if (En.GetDefaultAudioEndpoint(render ? 0 : 1, role, out d) != 0) return null;
            string id; d.GetId(out id); Marshal.ReleaseComObject(d);
            return id;
        }

        /// The device object for an endpoint id, or null. The caller releases it.
        public static IMMDevice Device(string id) { IMMDevice d; return En.GetDevice(id, out d) == 0 ? d : null; }

        static IAudioEndpointVolume Volume(string id, out IMMDevice dev)
        {
            dev = null;
            if (En.GetDevice(id, out dev) != 0) return null;
            Guid iid = typeof(IAudioEndpointVolume).GUID; object o;
            if (dev.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out o) != 0) { Marshal.ReleaseComObject(dev); dev = null; return null; }
            return (IAudioEndpointVolume)o;
        }

        /// Windows-level mute of a device (every app then gets silence from it). Returns false on failure.
        public static bool SetMute(string id, bool mute)
        {
            IMMDevice dev; var v = Volume(id, out dev); if (v == null) return false;
            Guid ctx = Guid.Empty;
            bool ok = v.SetMute(mute, ref ctx) == 0;
            Marshal.ReleaseComObject(v); Marshal.ReleaseComObject(dev);
            return ok;
        }

        /// Read-only: "NN% (x.x dB)" of the endpoint's Windows volume slider, or null.
        public static string LevelText(string id)
        {
            IMMDevice dev; var v = Volume(id, out dev); if (v == null) return null;
            float sc, db; string res = null;
            if (v.GetMasterVolumeLevelScalar(out sc) == 0 && v.GetMasterVolumeLevel(out db) == 0)
                res = Math.Round(sc * 100) + "% (" + db.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " dB)";
            Marshal.ReleaseComObject(v); Marshal.ReleaseComObject(dev);
            return res;
        }

        public static bool? GetMute(string id)
        {
            IMMDevice dev; var v = Volume(id, out dev); if (v == null) return null;
            bool m; bool? res = v.GetMute(out m) == 0 ? (bool?)m : null;
            Marshal.ReleaseComObject(v); Marshal.ReleaseComObject(dev);
            return res;
        }

        /// Makes the endpoint the default for all three roles (console, multimedia, communications).
        /// Returns true if anything changed.
        public static bool SetDefault(Endpoint ep)
        {
            bool changed = false;
            IPolicyConfig pc = null;
            for (int role = 0; role < 3; role++)
            {
                if (string.Equals(DefaultId(ep.Render, role), ep.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (pc == null) pc = (IPolicyConfig)new PolicyConfigClient();
                if (pc.SetDefaultEndpoint(ep.Id, role) == 0) changed = true;
            }
            if (pc != null) Marshal.ReleaseComObject(pc);
            return changed;
        }
    }

    // ---------- Device tree (CfgMgr32) ----------
    static class Dev
    {
        [StructLayout(LayoutKind.Sequential)] struct DEVPROPKEY { public Guid fmtid; public uint pid; }

        [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")] static extern int CM_Locate_DevNode(out uint dn, string id, uint flags);
        [DllImport("CfgMgr32.dll")] static extern int CM_Get_Parent(out uint dn, uint of, uint flags);
        [DllImport("CfgMgr32.dll")] static extern int CM_Get_Child(out uint dn, uint of, uint flags);
        [DllImport("CfgMgr32.dll")] static extern int CM_Get_Sibling(out uint dn, uint of, uint flags);
        [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_IDW")] static extern int CM_Get_Device_ID(uint dn, StringBuilder buf, int len, uint flags);
        [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_List_SizeW")] static extern int CM_Get_Device_ID_List_Size(out int len, string filter, uint flags);
        [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_ListW")] static extern int CM_Get_Device_ID_List(string filter, char[] buf, int len, uint flags);
        [DllImport("CfgMgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW")] static extern int CM_Get_DevNode_Property(uint dn, ref DEVPROPKEY key, out uint type, byte[] buf, ref int size, uint flags);

        static string Id(uint dn) { var sb = new StringBuilder(400); return CM_Get_Device_ID(dn, sb, sb.Capacity, 0) == 0 ? sb.ToString() : ""; }
        static bool Has(string s, string part) { return s != null && s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }

        static readonly Dictionary<string, bool> dongleCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        /// The 2.4G dongle and the USB-C headset share VID/PID. The dongle's control interface (MI_03)
        /// has three HID collections (Col01..Col03); the wired headset has only one. So: dongle = has Col02.
        /// Returns null if the device is not present (cannot tell).
        public static bool? IsDongle(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            bool cached; if (dongleCache.TryGetValue(instanceId, out cached)) return cached;
            uint dn, parent, child;
            if (CM_Locate_DevNode(out dn, instanceId, 0) != 0) return null;           // not present
            if (CM_Get_Parent(out parent, dn, 0) != 0) return null;
            bool result = false;
            if (CM_Get_Child(out child, parent, 0) == 0)
            {
                do
                {
                    if (Has(Id(child), "MI_03"))
                    {
                        uint hid;
                        if (CM_Get_Child(out hid, child, 0) == 0)
                            do { if (Has(Id(hid), "COL02")) result = true; } while (CM_Get_Sibling(out hid, hid, 0) == 0);
                    }
                } while (CM_Get_Sibling(out child, child, 0) == 0);
            }
            dongleCache[instanceId] = result;
            return result;
        }

        /// Bluetooth MAC (12 hex digits) from a BTHENUM instance id such as ...&0123456789AB_C00000000
        public static string MacFromInstance(string instanceId)
        {
            if (instanceId == null) return null;
            var m = Regex.Match(instanceId, "&([0-9A-Fa-f]{12})_C", RegexOptions.CultureInvariant);
            return m.Success ? m.Groups[1].Value : null;
        }

        /// Battery % that Windows received from the headset over Bluetooth (standard HFP report), or -1.
        public static int BluetoothBattery(string mac)
        {
            if (string.IsNullOrEmpty(mac)) return -1;
            int len;
            if (CM_Get_Device_ID_List_Size(out len, "BTHENUM", 0x1 | 0x100 /*FILTER_ENUMERATOR|FILTER_PRESENT*/) != 0 || len <= 1) return -1;
            var buf = new char[len];
            if (CM_Get_Device_ID_List("BTHENUM", buf, len, 0x1 | 0x100) != 0) return -1;
            var key = new DEVPROPKEY { fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), pid = 2 };
            foreach (var id in new string(buf).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Has(id, mac)) continue;
                uint dn; if (CM_Locate_DevNode(out dn, id, 0) != 0) continue;
                uint type; var b = new byte[4]; int size = b.Length;
                if (CM_Get_DevNode_Property(dn, ref key, out type, b, ref size, 0) == 0 && type == 0x03 /*BYTE*/ && size >= 1 && b[0] <= 100)
                    return b[0];
            }
            return -1;
        }
    }
}
