// EVA Control - game / chat balance (like a "ChatMix" dial).
// Uses the per-app volume of the Windows volume mixer on the EVA output: voice apps (Discord and
// friends) are "chat", everything else is "game". Turning the balance towards one side lowers the
// other side; in the middle nothing is touched. Each app's own mixer level is remembered and put back
// when the balance returns to the middle or the program exits.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace EvaControl
{
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr groupingParam, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr groupingParam, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        // IAudioSessionControl
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, ref Guid ctx);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, ref Guid ctx);
        [PreserveSig] int GetGroupingParam(out Guid param);
        [PreserveSig] int SetGroupingParam(ref Guid param, ref Guid ctx);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr client);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr client);
        // IAudioSessionControl2
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference(bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute(bool mute, ref Guid ctx);
        [PreserveSig] int GetMute(out bool mute);
    }

    sealed class ChatMix
    {
        static readonly HashSet<string> ChatApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "discord", "discordptb", "discordcanary", "ts3client_win64", "ts3client_win32", "teamspeak",
            "mumble", "skype", "teams", "ms-teams", "zoom", "guilded", "element", "slack", "whatsapp", "telegram"
        };

        sealed class Touched { public float Original, LastSet; }
        readonly Dictionary<string, Touched> touched = new Dictionary<string, Touched>();
        readonly Dictionary<uint, string> names = new Dictionary<uint, string>();
        readonly uint self = (uint)Environment.ProcessId;

        public static bool IsChat(string process) { return process != null && ChatApps.Contains(process); }

        string NameOf(uint pid)
        {
            string n;
            if (names.TryGetValue(pid, out n)) return n;
            try { using (var p = Process.GetProcessById((int)pid)) n = p.ProcessName; } catch { n = ""; }
            if (names.Count > 500) names.Clear();
            names[pid] = n;
            return n;
        }

        /// balance: -100 (only game) .. 0 (both full) .. +100 (only chat). Call every couple of seconds.
        public void Apply(int balance, IEnumerable<string> endpointIds)
        {
            float chat = balance < 0 ? 1f + balance / 100f : 1f, game = balance > 0 ? 1f - balance / 100f : 1f;
            var seen = new HashSet<string>();
            foreach (string id in endpointIds) ForEachSession(id, (key, pid, vol) =>
            {
                seen.Add(key);
                string name = NameOf(pid);
                float factor = IsChat(name) ? chat : game;
                Touched t;
                bool known = touched.TryGetValue(key, out t);
                if (factor >= 0.999f && !known) return;               // nothing to do for this app
                float cur; if (vol.GetMasterVolume(out cur) != 0) return;
                if (!known) { t = new Touched { Original = cur, LastSet = cur }; touched[key] = t; }
                else if (Math.Abs(cur - t.LastSet) > 0.01f)             // the user moved it in the mixer: that's the new level
                    t.Original = Math.Min(1f, factor > 0.01f ? cur / factor : t.Original);
                float target = Math.Max(0f, Math.Min(1f, t.Original * factor));
                if (factor >= 0.999f) { target = t.Original; touched.Remove(key); }
                if (Math.Abs(cur - target) > 0.002f) { Guid ctx = Guid.Empty; vol.SetMasterVolume(target, ref ctx); }
                t.LastSet = target;
            });
            // apps that closed: forget them
            var gone = new List<string>();
            foreach (var k in touched.Keys) if (!seen.Contains(k)) gone.Add(k);
            foreach (var k in gone) touched.Remove(k);
        }

        /// Puts every app we changed back to its own level (program exit).
        public void Restore(IEnumerable<string> endpointIds)
        {
            if (touched.Count == 0) return;
            foreach (string id in endpointIds) ForEachSession(id, (key, pid, vol) =>
            {
                Touched t;
                if (!touched.TryGetValue(key, out t)) return;
                Guid ctx = Guid.Empty; vol.SetMasterVolume(t.Original, ref ctx);
            });
            touched.Clear();
        }

        /// Read-only description of the apps on an output (for --sessions).
        public static List<string> Describe(string endpointId)
        {
            var res = new List<string>(); var m = new ChatMix();
            m.ForEachSession(endpointId, (key, pid, vol) =>
            {
                float v; vol.GetMasterVolume(out v);
                string n = m.NameOf(pid);
                res.Add(string.Format("{0,-22} pid {1,6}  volume {2,4:0}%  -> {3}", n, pid, v * 100, IsChat(n) ? "chat" : "game"));
            });
            return res;
        }

        void ForEachSession(string endpointId, Action<string, uint, ISimpleAudioVolume> action)
        {
            IMMDevice dev = null; IAudioSessionManager2 mgr = null; IAudioSessionEnumerator en = null;
            try
            {
                dev = Audio.Device(endpointId); if (dev == null) return;
                Guid iid = typeof(IAudioSessionManager2).GUID; object o;
                if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return;
                mgr = (IAudioSessionManager2)o;
                if (mgr.GetSessionEnumerator(out en) != 0) return;
                int n; en.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    IAudioSessionControl2 s;
                    if (en.GetSession(i, out s) != 0 || s == null) continue;
                    try
                    {
                        uint pid; string key;
                        if (s.IsSystemSoundsSession() == 0) continue;    // S_OK = system sounds: leave alone
                        if (s.GetProcessId(out pid) != 0 || pid == 0 || pid == self) continue;
                        if (s.GetSessionInstanceIdentifier(out key) != 0 || key == null) continue;
                        var vol = s as ISimpleAudioVolume;
                        if (vol != null) action(key, pid, vol);
                    }
                    catch (Exception ex) { Program.Log("chatmix: " + ex.Message); }
                    finally { Marshal.ReleaseComObject(s); }
                }
            }
            catch (Exception ex) { Program.Log("chatmix: " + ex.Message); }
            finally
            {
                if (en != null) Marshal.ReleaseComObject(en);
                if (mgr != null) Marshal.ReleaseComObject(mgr);
                if (dev != null) Marshal.ReleaseComObject(dev);
            }
        }
    }
}
