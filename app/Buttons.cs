// EVA Control - new jobs for the headset's buttons.
//
// How it works: Windows turns the headset's button reports into media keys (play/pause, volume ...).
// For every button you changed, a keyboard filter holds back that key - but only when it came from
// the EVA (checked against the headset's own report a few milliseconds earlier), so a keyboard's media
// keys keep working. The program then does the job you chose instead. Buttons left on "default" are
// never touched, and with nothing changed the filter isn't even installed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace EvaControl
{
    /// What a button does. "default" = what the headset normally does (Windows' media key), "none" = nothing.
    static class ButtonActions
    {
        public static readonly string[] All = { "default", "none", "playpause", "next", "prev", "volup", "voldown", "micmute", "spkmute", "eqtoggle", "eqnext", "open" };
        public static bool Valid(string a) { return a != null && All.Contains(a); }
    }

    /// The user's choices. Slots: single / double / triple press and hold.
    /// single "default" = the button's normal job; hold "default" = normal (volume keeps changing for up/down);
    /// double / triple "none" = no such gesture.
    sealed class ButtonMap
    {
        public static readonly string[] Slots = { "single", "double", "triple", "hold" };
        static readonly string[] Empty = { "default", "none", "none", "default" };
        public readonly string[][] Map = new string[4][];
        public string[] Single { get { return Map[0]; } }
        public string[] Double { get { return Map[1]; } }
        public string[] Triple { get { return Map[2]; } }
        public string[] Hold { get { return Map[3]; } }

        public ButtonMap() { for (int s = 0; s < 4; s++) Map[s] = Enumerable.Repeat(Empty[s], HidButtons.Count).ToArray(); }

        static string FilePath { get { return Path.Combine(Program.DataDir, "buttons.txt"); } }

        public static string Normalize(int slot, string action) { return (slot == 1 || slot == 2) && action == "default" ? "none" : action; }
        public bool Changed(int b) { for (int s = 0; s < 4; s++) if (Map[s][b] != Empty[s]) return true; return false; }
        public bool AnyChanged { get { for (int i = 0; i < HidButtons.Count; i++) if (Changed(i)) return true; return false; } }
        public void Reset() { for (int s = 0; s < 4; s++) for (int b = 0; b < HidButtons.Count; b++) Map[s][b] = Empty[s]; }

        public static ButtonMap Load()
        {
            var m = new ButtonMap();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        var p = line.Split('\t');
                        if (p.Length != 3) continue;
                        int b = Array.IndexOf(HidButtons.Keys, p[0]), slot = Array.IndexOf(Slots, p[1]);
                        if (b < 0 || slot < 0 || !ButtonActions.Valid(p[2])) continue;
                        m.Map[slot][b] = Normalize(slot, p[2]);
                    }
            }
            catch (Exception ex) { Program.Log("buttons load: " + ex.Message); }
            return m;
        }

        public void Save()
        {
            var lines = new List<string>();
            for (int b = 0; b < HidButtons.Count; b++)
                for (int s = 0; s < 4; s++)
                    if (Map[s][b] != Empty[s]) lines.Add(HidButtons.Keys[b] + "\t" + Slots[s] + "\t" + Map[s][b]);
            try { File.WriteAllLines(FilePath, lines, Encoding.UTF8); } catch (Exception ex) { Program.Log("buttons save: " + ex.Message); }
        }
    }

    /// Holds back the media keys that came from the EVA for buttons the user changed.
    sealed class KeyFilter : IDisposable
    {
        const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104, WM_QUIT = 0x12;
        const uint LLKHF_INJECTED = 0x10;
        // Windows' virtual keys for each headset button (same order as HsButton)
        public static readonly byte[] Vk = { 0xAF /*VOLUME_UP*/, 0xAE /*VOLUME_DOWN*/, 0xB3 /*PLAY_PAUSE*/, 0xB0 /*NEXT*/, 0xB1 /*PREV*/ };

        [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }
        delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, int msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public int message; public IntPtr w, l; public uint time; public int x, y; }

        readonly HidButtons hid;
        readonly Func<int, bool> changed;            // is this button taken over?
        readonly bool[] holding = new bool[HidButtons.Count];
        readonly HookProc proc;
        readonly Thread thread;
        uint threadId;
        IntPtr hook;

        public KeyFilter(HidButtons hid, Func<int, bool> changed)
        {
            this.hid = hid; this.changed = changed; proc = Hook;
            // Own thread with its own message loop: a busy window can never slow the keyboard down.
            var ready = new ManualResetEventSlim();
            thread = new Thread(() =>
            {
                threadId = GetCurrentThreadId();
                hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
                if (hook == IntPtr.Zero) Program.Log("buttons: keyboard filter failed " + Marshal.GetLastWin32Error());
                ready.Set();
                MSG m; while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
                if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            }) { IsBackground = true, Name = "EVA key filter" };
            thread.Start();
            ready.Wait(2000);
        }

        public void Dispose() { if (threadId != 0) PostThreadMessage(threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero); }

        /// True if the EVA reported this button within the last moment (waits up to 40 ms for the report).
        bool FromEva(int b)
        {
            long limit = Stopwatch.Frequency / 8;    // 125 ms
            for (int i = 0; i < 40; i++)
            {
                long last = hid.LastPress((HsButton)b);
                if (last != 0 && Stopwatch.GetTimestamp() - last < limit) return true;
                Thread.Sleep(1);
            }
            return false;
        }

        /// Our own key presses carry this tag, so the filter never holds them back. (Windows may mark the keys
        /// it makes from the headset's media buttons as "injected" too, so that flag can't be used to tell.)
        static readonly UIntPtr OwnTag = (UIntPtr)0x45564131;   // "EVA1"

        IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int b = Array.IndexOf(Vk, (byte)k.vkCode);
                if (b >= 0 && k.extra != (IntPtr)(long)(ulong)OwnTag && changed(b))
                {
                    bool down = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                    if (down)
                    {
                        if (holding[b]) return (IntPtr)1;                                          // key repeat while held
                        if (FromEva(b)) { holding[b] = true; return (IntPtr)1; }        // the headset's key: held back
                    }
                    else if (holding[b]) { holding[b] = false; return (IntPtr)1; }
                }
            }
            return CallNextHookEx(hook, code, wParam, lParam);
        }

        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        /// Presses a media key (marked as "injected", so the filter lets it through).
        public static void Press(byte vk)
        {
            keybd_event(vk, 0, 1 /*EXTENDEDKEY*/, OwnTag);
            keybd_event(vk, 0, 1 | 2 /*KEYUP*/, OwnTag);
        }
    }
}
