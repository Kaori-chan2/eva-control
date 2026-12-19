// EVA Control - the link between the window (ui/app.js) and the tray app.
// The page sends small JSON messages ({ type, ... }); every value is checked and clamped here
// before it reaches the settings or the sound module.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;

namespace EvaControl
{
    partial class TrayApp
    {
        public const string Version = "1.0";
        bool micTestRunning;
        string lastStatus = "";
        readonly List<GameRule> games = Games.Load();
        string activeGame;                 // the listed game that is running now, or null
        readonly ChatMix mix = new ChatMix();
        bool mixDirty;                     // balance just went back to the middle: put apps back once
        Spatial.Info spatial;              // Windows Sonic state of the output in use (null = not read yet)
        bool spatialBusy, surroundTesting;
        readonly HashSet<string> needsLicense = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // Windows said: no license

        [System.Runtime.InteropServices.DllImport("combase.dll")] static extern int RoInitialize(int type);

        // ---- headset buttons ----
        HidButtons hid;
        KeyFilter keyFilter;
        readonly ButtonMap buttons = ButtonMap.Load();
        // ---- gestures (UI thread) ----
        // What the headset really sends (measured): every gesture arrives as a short press. Holding Up / Down
        // sends a series of presses ~150 ms apart (its continuous volume); holding Left / Right / Center sends
        // only one press (the headset keeps the hold for its own 2 s / 5 s functions). So "hold" is recognised
        // on Up / Down from that series, and isn't available on the other buttons.
        readonly int[] clicks = new int[HidButtons.Count], rapid = new int[HidButtons.Count];
        readonly long[] lastPressAt = new long[HidButtons.Count], pressAt = new long[HidButtons.Count];
        readonly bool[] inSeries = new bool[HidButtons.Count];
        readonly System.Windows.Forms.Timer[] clickTimers = new System.Windows.Forms.Timer[HidButtons.Count];
        readonly System.Windows.Forms.Timer[] seriesTimers = new System.Windows.Forms.Timer[HidButtons.Count];
        // Center button: the headset keeps fast double / triple presses for itself (its mic mute / voice
        // assistant) and only passes on presses at least ~0.45 s apart, so a double press there is a slow one.
        const int MultiWindowMs = 350, CenterWindowMs = 1000, SeriesGapMs = 300, RapidMinMs = 100, RapidMaxMs = 200;

        void StartButtons()
        {
            for (int i = 0; i < HidButtons.Count; i++)
            {
                int b = i;
                clickTimers[i] = new System.Windows.Forms.Timer { Interval = i == (int)HsButton.Play ? CenterWindowMs : MultiWindowMs };
                clickTimers[i].Tick += (s, e) => { clickTimers[b].Stop(); FireClicks(b); };
                seriesTimers[i] = new System.Windows.Forms.Timer { Interval = SeriesGapMs };
                seriesTimers[i].Tick += (s, e) => { seriesTimers[b].Stop(); inSeries[b] = false; rapid[b] = 0; };   // hold ended
            }
            StartMuteWatch();
            hid = new HidButtons();
            hid.Changed += (b, down) => { try { invoker.BeginInvoke((Action)(() => OnButton(b, down))); } catch { } };
            UpdateKeyFilter();
        }

        /// The keyboard filter runs only while at least one button has a new job.
        /// The keyboard filter runs only while at least one button has a new job.
        void UpdateKeyFilter()
        {
            if (buttons.AnyChanged && keyFilter == null) keyFilter = new KeyFilter(hid, b => buttons.Changed(b));
            else if (!buttons.AnyChanged && keyFilter != null) { keyFilter.Dispose(); keyFilter = null; }
        }

        void StopButtons()
        {
            if (muteWatch != null) { muteWatch.Dispose(); muteWatch = null; }
            if (keyFilter != null) { keyFilter.Dispose(); keyFilter = null; }
            if (hid != null) { hid.Dispose(); hid = null; }
        }

        public static bool CanHold(int b) { return b == (int)HsButton.VolUp || b == (int)HsButton.VolDown; }

        /// Holding: the chosen job; "default" = volume keeps changing (Up / Down).
        string HoldAction(int b) { return CanHold(b) ? buttons.Hold[b] : "none"; }
        static bool Repeats(string a) { return a == "default" || a == "volup" || a == "voldown"; }

        void OnButton(HsButton hb, bool down)
        {
            int b = (int)hb;
            long now = Stopwatch.GetTimestamp();
            if (down) pressAt[b] = now;
            int heldMs = down ? 0 : (int)((now - pressAt[b]) * 1000 / Stopwatch.Frequency);
            if (win != null) win.Post(new { type = "button", key = HidButtons.Keys[b], down, ms = heldMs });   // live test
            if (!down) return;                       // the headset's presses are short: everything is decided on presses

            int sinceLast = lastPressAt[b] == 0 ? int.MaxValue : (int)((now - lastPressAt[b]) * 1000 / Stopwatch.Frequency);
            lastPressAt[b] = now;
            bool fast = sinceLast >= RapidMinMs && sinceLast <= RapidMaxMs;
            rapid[b] = fast ? rapid[b] + 1 : 0;
            if (!buttons.Changed(b)) return;         // untouched button: Windows does its normal job

            string hold = HoldAction(b);
            if (inSeries[b])                          // still holding
            {
                seriesTimers[b].Stop(); seriesTimers[b].Start();
                if (Repeats(hold)) DoButton(b, hold, quiet: true);
                return;
            }
            if (CanHold(b) && rapid[b] >= 2)          // third press in a steady ~150 ms series: that's a hold
            {
                inSeries[b] = true; clicks[b] = 0; clickTimers[b].Stop();
                seriesTimers[b].Stop(); seriesTimers[b].Start();
                DoButton(b, hold);
                return;
            }

            int maxClicks = buttons.Triple[b] != "none" ? 3 : buttons.Double[b] != "none" ? 2 : 1;
            bool mustWait = maxClicks > 1 || (CanHold(b) && buttons.Hold[b] != "default");
            if (!mustWait) { DoButton(b, buttons.Single[b]); return; }   // nothing to tell apart: act at once
            bool holdCustom = CanHold(b) && buttons.Hold[b] != "default";   // a hold must not start with a stray single press
            if (++clicks[b] >= maxClicks && !holdCustom && !(CanHold(b) && fast)) { clickTimers[b].Stop(); FireClicks(b); return; }
            clickTimers[b].Stop(); clickTimers[b].Start();               // another press (or a hold) may follow
        }

        void FireClicks(int b)
        {
            int n = clicks[b]; clicks[b] = 0;
            if (n <= 0 || inSeries[b]) return;
            string a = n >= 3 && buttons.Triple[b] != "none" ? buttons.Triple[b] : n >= 2 && buttons.Double[b] != "none" ? buttons.Double[b] : null;
            if (a != null) { DoButton(b, a); return; }
            for (int i = 0; i < n; i++) DoButton(b, buttons.Single[b]);       // no such gesture: they were single presses
        }

        void DoButton(int b, string action, bool quiet = false)
        {
            try
            {
                switch (action)
                {
                    case "default": KeyFilter.Press(KeyFilter.Vk[b]); break;     // what the button normally does
                    case "none": break;
                    case "playpause": KeyFilter.Press(0xB3); break;
                    case "next": KeyFilter.Press(0xB0); break;
                    case "prev": KeyFilter.Press(0xB1); break;
                    case "volup": KeyFilter.Press(0xAF); break;
                    case "voldown": KeyFilter.Press(0xAE); break;
                    case "micmute": ToggleMute(); break;
                    case "spkmute":
                    {
                        var o = state == null ? null : state.OutFor(mode);
                        if (o != null && o.Active) { bool? m = Audio.GetMute(o.Id); if (m.HasValue) Audio.SetMute(o.Id, !m.Value); }
                        break;
                    }
                    case "eqtoggle":
                        eq.SetOn(!eq.On); RefreshUi(); PushState();
                        Balloon(eq.On ? L.F("eq_menu", eq.Active != null ? eq.Active.Name : "") : L.S("btn_eq_off"), ToolTipIcon.None);
                        break;
                    case "eqnext":
                    {
                        var list = eq.Store.Profiles; if (list.Count == 0) break;
                        int idx = eq.Active == null ? -1 : list.IndexOf(eq.Active);
                        var next = list[(idx + 1) % list.Count];
                        eq.Select(next.Name); if (!eq.On) eq.SetOn(true);
                        RefreshUi(); PushState();
                        Balloon(L.F("eq_menu", next.Name), ToolTipIcon.None);
                        break;
                    }
                    case "open": OpenWindow(null); break;
                }
            }
            catch (Exception ex) { Program.Log("button action " + action + ": " + ex.Message); }
        }

        /// Active EVA outputs (dongle, cable, Bluetooth) - where the game / chat balance applies.
        IEnumerable<string> EvaOutputs()
        {
            var s = state; if (s == null) yield break;
            foreach (var e in new[] { s.DongleOut, s.WiredOut, s.BtOut }) if (e != null && e.Active) yield return e.Id;
        }

        /// Per-game EQ: called from the 2-second timer.
        void CheckGames()
        {
            string found = null;
            if (games.Count > 0)
            {
                var running = Games.Running();
                foreach (var r in games) if (running.Contains(r.Exe) && eq.Store.Find(r.Profile) != null) { found = r.Exe; break; }
            }
            if (found == activeGame) return;
            activeGame = found;
            var rule = found == null ? null : games.First(r => r.Exe == found);
            eq.Override = rule == null ? null : eq.Store.Find(rule.Profile);
            eq.ApplyNow();
            if (rule != null) Balloon(L.F("game_on", rule.Profile, found), ToolTipIcon.Info);
            Program.Log("game profile: " + (found ?? "none"));
            PushState();
        }

        /// Reads Windows Sonic state on a background thread, then tells the window.
        void RefreshSpatial()
        {
            if (spatialBusy) return;
            var o = state == null ? null : state.OutFor(mode);
            string id = o != null && o.Active ? o.Id : null;
            spatialBusy = true;
            System.Threading.Tasks.Task.Run(() =>
            {
                Spatial.Info info = null;
                try
                {
                    RoInitialize(1);
                    if (id != null) info = Spatial.Read(id);
                    if (info != null && (spatial == null || info.Active != spatial.Active || info.Supported != spatial.Supported))
                        Program.Log("spatial: supported=" + info.Supported + " active=" + (info.Name ?? (info.Active.Length > 0 ? info.Active : "off")) +
                                    " formats=" + string.Join(", ", info.Formats.Select(f => f.Name)));
                }
                catch (Exception ex) { Program.Log("spatial read: " + ex.Message); }
                invoker.BeginInvoke((Action)(() => { spatialBusy = false; spatial = info; if (win != null) win.Post(new { type = "spatial", spatial = SpatialState() }); }));
            });
        }

        object SpatialState()
        {
            var s = spatial;
            if (s == null) return new { known = false, supported = false, active = "", formats = new object[0] };
            return new
            {
                known = true, supported = s.Supported,
                active = s.Active,                                       // "" = off
                activeName = s.Name ?? (s.Active.Length > 0 ? "?" : null),
                formats = s.Formats.Select(f => new { id = f.Id, name = f.Name, license = needsLicense.Contains(f.Id) }).ToArray()
            };
        }

        /// Switches the output in use to a spatial format (id from the list) or off ("").
        void SetSpatial(string formatId)
        {
            var o = state == null ? null : state.OutFor(mode);
            if (o == null || !o.Active) { Toast(L.S("no_device"), "error"); return; }
            var s = spatial;
            if (!string.IsNullOrEmpty(formatId) && (s == null || !s.Formats.Any(f => string.Equals(f.Id, formatId, StringComparison.OrdinalIgnoreCase)))) return;
            string id = o.Id;
            System.Threading.Tasks.Task.Run(() =>
            {
                int r;
                try { RoInitialize(1); r = Spatial.SetFormat(id, formatId); }
                catch (Exception ex) { Program.Log("spatial set: " + ex.Message); r = -1; }
                invoker.BeginInvoke((Action)(() =>
                {
                    Program.Log("spatial set " + (string.IsNullOrEmpty(formatId) ? "off" : formatId) + " -> " + r);
                    string name = string.IsNullOrEmpty(formatId) ? "" : s.Formats.First(f => string.Equals(f.Id, formatId, StringComparison.OrdinalIgnoreCase)).Name;
                    if (r == 0) Toast(string.IsNullOrEmpty(formatId) ? L.S("sonic_off") : L.F("spatial_on", name));
                    else if (r == 2 || r == 3) { needsLicense.Add(formatId); Toast(L.F("spatial_license", name), "warn"); }   // license expired / not for this device
                    else if (r == 4) Toast(L.F("spatial_unsupported", name), "warn");
                    else { Toast(L.S("sonic_manual"), "warn"); OpenSoundSettings(); }
                    RefreshSpatial();
                }));
            });
        }

        static void OpenSoundSettings()
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true }); } catch { }
        }

        /// The microphone of the connection in use (for the level meter), or null.
        public string CurrentMicId
        {
            get { var s = state; if (s == null) return null; var m = s.MicFor(s.Mode); return m != null && m.Active ? m.Id : null; }
        }

        static string ModeKey(Mode m) { return m == Mode.Dongle ? "dongle" : m == Mode.Bluetooth ? "bt" : m == Mode.Wired ? "wired" : "none"; }

        object BatteryInfo()
        {
            int v = btBatt >= 0 ? btBatt : cfg.LastBatt;
            if (v < 0) return new { value = -1 };
            int age = btBatt >= 0 || cfg.LastBattUtc == DateTime.MinValue ? 0 : (int)(DateTime.UtcNow - cfg.LastBattUtc).TotalMinutes;
            return new { value = v, live = btBatt >= 0, ageMin = age, hoursLeft = btBatt >= 0 ? BatteryLog.HoursLeft() : null, history = BatteryLog.Recent(24) };
        }

        object Status() { return new { mode = ModeKey(mode), battery = BatteryInfo(), micMuted = cfg.MicMuted, headsetMuted = HeadsetMuted }; }

        MuteWatch muteWatch;
        bool HeadsetMuted { get { return muteWatch != null && muteWatch.HeadsetMuted; } }

        void StartMuteWatch()
        {
            muteWatch = new MuteWatch(() => CurrentMicId, () => cfg.MicMuted, muted =>
            {
                try
                {
                    invoker.BeginInvoke((Action)(() =>
                    {
                        Program.Log("headset mic " + (muted ? "muted on the headset (digital silence)" : "sending sound again"));
                        iconKey = ""; RefreshUi(); PushStatus();
                        if (muted) Balloon(L.S("hs_muted"), ToolTipIcon.Warning);
                    }));
                }
                catch { }
            });
        }

        string MicPresetId()
        {
            if (!cfg.MicOn) return "off";
            if (cfg.MicBoost == 0 && cfg.MicLowCut == 0 && cfg.MicBass == 0 && cfg.MicPresence == 0 && cfg.MicTreble == 0 && cfg.MicGate == 0 && !cfg.MicDenoise) return "off";
            return MicPresets.Match(cfg) ?? "custom";
        }

        /// "ok" = installed and active on the EVA in use, "partial" = installed but not on this EVA device yet
        /// (e.g. first time with the cable), "missing" = not installed.
        string EngineState()
        {
            if (!EngineCfg.Installed) return "missing";
            var s = state; if (s == null) return "ok";
            var o = s.OutFor(s.Mode); var m = s.MicFor(s.Mode);
            if (s.Mode == Mode.Bluetooth) return "ok";                     // not handled over Bluetooth yet
            if ((o != null && o.Active && !EngineCfg.OnEndpoint(o)) || (m != null && m.Active && !EngineCfg.OnEndpoint(m))) return "partial";
            return "ok";
        }

        bool engineFixing;
        /// Runs the sound-module setup as administrator (Windows asks first), then reports the result.
        void FixEngine()
        {
            if (engineFixing) return;
            if (!File.Exists(EngineCfg.SetupScript) || !File.Exists(EngineCfg.ModuleFile)) { Toast(L.S("engine_nofiles"), "error"); return; }
            engineFixing = true;
            Toast(L.S("engine_working"));
            var th = new Thread(() =>
            {
                int code = -1;
                try
                {
                    var psi = new ProcessStartInfo("powershell.exe",
                        "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + EngineCfg.SetupScript + "\" -Action install -Log -Dll \"" + EngineCfg.ModuleFile + "\"")
                    { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                    using (var p = Process.Start(psi)) { p.WaitForExit(); code = p.ExitCode; }
                }
                catch (Exception ex) { Program.Log("engine setup: " + ex.Message); code = -2; }   // e.g. the admin prompt was declined
                invoker.BeginInvoke((Action)(() =>
                {
                    engineFixing = false;
                    Program.Log("engine setup finished with code " + code);
                    Toast(L.S(code == 0 ? "engine_done" : code == -2 ? "engine_declined" : "engine_failed"), code == 0 ? "info" : "error");
                    eq.ApplyNow(); EngineCfg.Write(cfg); PushState();
                }));
            }) { IsBackground = true };
            th.Start();
        }

        /// The page has loaded: send everything, and read Windows Sonic in the background.
        public void PageReady() { PushState(); RefreshSpatial(); }

        /// Everything the page shows. Sent when the page loads and after structural changes.
        public void PushState()
        {
            if (win == null) return;
            var active = eq.Active;
            win.Post(new
            {
                type = "state",
                state = new
                {
                    lang = cfg.Lang,
                    version = Version,
                    mode = ModeKey(mode),
                    battery = BatteryInfo(),
                    micMuted = cfg.MicMuted,
                    features = new { noise = cfg.MicOn && cfg.MicGate > 0, game = (bool?)null, limit = (bool?)null, surround = (bool?)null, mix = (bool?)null, warn = cfg.LowWarn },
                    eq = new
                    {
                        on = eq.On,
                        active = active != null ? active.Name : null,
                        profiles = eq.Store.Profiles.Select(p => new
                        {
                            name = p.Name, bands = p.Bands, bass = p.Bass, mid = p.Mid, treble = p.Treble,
                            balance = p.Balance, preamp = p.Preamp, protect = p.AutoProtect, custom = p.BuiltIn == null
                        }).ToList()
                    },
                    mic = new
                    {
                        preset = MicPresetId(), boost = cfg.MicBoost, hum = cfg.MicLowCut, body = cfg.MicBass,
                        clarity = cfg.MicPresence, bright = cfg.MicTreble, noise = cfg.MicGate, ai = cfg.MicDenoise
                    },
                    buttons = new { single = buttons.Single, @double = buttons.Double, triple = buttons.Triple, hold = buttons.Hold, filter = keyFilter != null },
                    settings = new { autoSwitch = cfg.AutoSwitch, lowWarn = cfg.LowWarn, startup = IsStartup(), discord = cfg.DiscordKey, engine = EngineState(), limit = cfg.OutLimit, canFix = File.Exists(EngineCfg.SetupScript) && File.Exists(EngineCfg.ModuleFile) },
                    mix = cfg.MixBalance,
                    games = new
                    {
                        rules = games.Select(r => new { exe = r.Exe, profile = r.Profile }).ToList(),
                        active = activeGame,
                        activeProfile = eq.Override != null ? eq.Override.Name : null
                    },
                    spatial = SpatialState()
                }
            });
            lastStatus = JsonSerializer.Serialize(Status());
        }

        /// Connection / battery / mute only - sent from the 2-second timer when something changed.
        public void PushStatus()
        {
            if (win == null) return;
            var st = Status();
            string key = JsonSerializer.Serialize(st);
            if (key == lastStatus) return;
            lastStatus = key;
            win.Post(new { type = "status", status = st });
        }

        void Toast(string text, string kind = "info") { if (win != null) win.Post(new { type = "toast", text, kind }); }

        // ---- reading values from a message (anything missing or of the wrong type gives the fallback) ----
        static string Str(JsonElement m, string k) { return m.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null; }
        static bool? Bool(JsonElement m, string k)
        {
            if (!m.TryGetProperty(k, out var v)) return null;
            return v.ValueKind == JsonValueKind.True ? true : v.ValueKind == JsonValueKind.False ? false : (bool?)null;
        }
        static double Num(JsonElement m, string k, double lo, double hi, double fallback)
        {
            if (!m.TryGetProperty(k, out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out var d) || double.IsNaN(d) || double.IsInfinity(d)) return fallback;
            return d < lo ? lo : d > hi ? hi : d;
        }
        static string CleanName(string n)
        {
            if (n == null) return null;
            n = new string(n.Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (n.Length > 40) n = n.Substring(0, 40).Trim();
            return n.Length == 0 ? null : n;
        }

        public void HandleUi(string type, JsonElement m, MainWindow w)
        {
            switch (type)
            {
                case "lang": SetLang(Str(m, "lang")); break;

                case "mute":
                {
                    bool? muted = Bool(m, "muted");
                    if (muted.HasValue && muted.Value != cfg.MicMuted) ToggleMute();
                    PushStatus();
                    break;
                }

                case "eqSelect":
                {
                    string name = Str(m, "name");
                    if (name == null || eq.Store.Find(name) == null) { PushState(); break; }
                    eq.Select(name);
                    if (Bool(m, "on") == true && !eq.On) eq.SetOn(true);
                    RefreshUi();
                    break;
                }

                case "eqOn": { bool? on = Bool(m, "on"); if (on.HasValue) { eq.SetOn(on.Value); RefreshUi(); } break; }

                case "eqEdit":
                {
                    if (!m.TryGetProperty("profile", out var pr) || pr.ValueKind != JsonValueKind.Object) break;
                    var p = eq.Store.Find(Str(pr, "name") ?? ""); if (p == null) break;
                    if (pr.TryGetProperty("bands", out var bands) && bands.ValueKind == JsonValueKind.Array && bands.GetArrayLength() == 10)
                    {
                        int i = 0;
                        foreach (var b in bands.EnumerateArray())
                        {
                            if (b.ValueKind == JsonValueKind.Number && b.TryGetDouble(out var d) && !double.IsNaN(d)) p.Bands[i] = Math.Max(-12, Math.Min(12, d));
                            i++;
                        }
                    }
                    p.Bass = Num(pr, "bass", -12, 12, p.Bass);
                    p.Mid = Num(pr, "mid", -12, 12, p.Mid);
                    p.Treble = Num(pr, "treble", -12, 12, p.Treble);
                    p.Balance = (int)Num(pr, "balance", -100, 100, p.Balance);
                    p.Preamp = Num(pr, "preamp", -20, 6, p.Preamp);
                    eq.RequestApply();
                    break;
                }

                case "eqReset":
                {
                    var p = eq.Store.Find(Str(m, "name") ?? ""); if (p == null) break;
                    if (p.BuiltIn != null) p.CopyValuesFrom(Presets.Create(p.BuiltIn, "en")); else p.CopyValuesFrom(new EqProfile());
                    eq.RequestApply(); PushState();
                    break;
                }

                case "eqProtect": { bool? on = Bool(m, "on"); var p = eq.Active; if (on.HasValue && p != null) { p.AutoProtect = on.Value; eq.RequestApply(); } break; }

                case "eqNew":
                case "eqCopy":
                case "eqRename":
                {
                    string n = CleanName(Str(m, "name"));
                    var cur = eq.Active;
                    if (n == null) break;
                    if (type == "eqRename" && cur != null && n == cur.Name) break;
                    if (eq.Store.Find(n) != null) { Toast(L.S("name_taken"), "error"); break; }
                    if (type == "eqRename") { if (cur == null) break; cur.Name = n; }
                    else
                    {
                        var p = type == "eqNew" || cur == null ? new EqProfile { Name = n } : cur.Clone(n);
                        eq.Store.Profiles.Add(p);
                    }
                    eq.Select(n); RefreshUi(); PushState();
                    break;
                }

                case "eqDelete":
                {
                    var p = eq.Active; if (p == null || p.BuiltIn != null) break;
                    int idx = eq.Store.Profiles.IndexOf(p);
                    eq.Store.Profiles.Remove(p);
                    eq.Select(eq.Store.Profiles[Math.Max(0, Math.Min(idx, eq.Store.Profiles.Count) - 1)].Name);
                    RefreshUi(); PushState();
                    break;
                }

                case "eqImport": ImportProfiles(w); break;
                case "eqExport": ExportProfile(w); break;

                case "mic":
                {
                    if (!m.TryGetProperty("mic", out var mc) || mc.ValueKind != JsonValueKind.Object) break;
                    cfg.MicBoost = (int)Math.Round(Num(mc, "boost", 0, 20, cfg.MicBoost));
                    cfg.MicLowCut = (int)Math.Round(Num(mc, "hum", 0, 150, cfg.MicLowCut));
                    cfg.MicBass = (int)Math.Round(Num(mc, "body", -12, 12, cfg.MicBass));
                    cfg.MicPresence = (int)Math.Round(Num(mc, "clarity", -12, 12, cfg.MicPresence));
                    cfg.MicTreble = (int)Math.Round(Num(mc, "bright", -12, 12, cfg.MicTreble));
                    cfg.MicGate = (int)Math.Round(Num(mc, "noise", 0, 3, cfg.MicGate));
                    bool? ai = Bool(mc, "ai"); if (ai.HasValue) cfg.MicDenoise = ai.Value;
                    cfg.MicOn = true;
                    micApplyTimer.Stop(); micApplyTimer.Start();     // applied 250 ms after the last move
                    break;
                }

                case "micPreset":
                {
                    string id = Str(m, "id");
                    int[] v = id == "off" ? new int[7] : MicPresets.PresetIds.Contains(id) ? MicPresets.Preset(id) : null;
                    if (v == null) break;
                    cfg.MicBoost = v[0]; cfg.MicLowCut = v[1]; cfg.MicBass = v[2]; cfg.MicPresence = v[3]; cfg.MicTreble = v[4]; cfg.MicGate = v[5];
                    cfg.MicDenoise = v[6] == 1;
                    cfg.MicOn = true;
                    micApplyTimer.Stop(); EngineCfg.Write(cfg); cfg.Save();
                    PushState();
                    break;
                }

                case "micTest": RunMicTest(w); break;

                case "resetAll":
                {
                    cfg.EqOn = false; cfg.MicOn = false;
                    cfg.MicBoost = cfg.MicLowCut = cfg.MicBass = cfg.MicPresence = cfg.MicTreble = cfg.MicGate = 0;
                    cfg.MicDenoise = false; cfg.OutLimit = 0;
                    if (cfg.MixBalance != 0) { cfg.MixBalance = 0; mixDirty = true; }
                    cfg.AutoSwitch = true; cfg.LowWarn = true; cfg.DiscordKey = false;
                    eq.ResetAll();
                    micApplyTimer.Stop(); EngineCfg.Write(cfg); cfg.Save();
                    RefreshUi(); PushState();
                    Toast(L.S("reset_done"));
                    break;
                }

                case "makeDefault": MakeDefaultNow(); break;

                case "setting":
                {
                    string key = Str(m, "key"); bool? val = Bool(m, "value");
                    if (key == "limit")
                    {
                        cfg.OutLimit = (int)Math.Round(Num(m, "value", 0, 3, cfg.OutLimit));
                        cfg.Save(); EngineCfg.Write(cfg);
                        break;
                    }
                    if (key == null || !val.HasValue) break;
                    if (key == "autoSwitch") cfg.AutoSwitch = val.Value;
                    else if (key == "lowWarn") cfg.LowWarn = val.Value;
                    else if (key == "discord") cfg.DiscordKey = val.Value;
                    else if (key == "startup") { if (IsStartup() != val.Value) ToggleStartup(); }
                    else break;
                    cfg.Save(); RefreshUi();
                    break;
                }

                case "mix":
                {
                    int v = (int)Math.Round(Num(m, "value", -100, 100, cfg.MixBalance));
                    if (Math.Abs(v) < 4) v = 0;                         // snaps to the middle
                    if (v == cfg.MixBalance) break;
                    if (v == 0) mixDirty = true;
                    cfg.MixBalance = v; cfg.Save();
                    mix.Apply(cfg.MixBalance, EvaOutputs());
                    break;
                }

                case "gameApps":
                    w.Post(new { type = "gameApps", apps = Games.WindowedApps().Select(a => new { exe = a.Key, title = a.Value }).ToList() });
                    break;

                case "gameBrowse":
                    using (var d = new OpenFileDialog { Filter = L.S("exe_filter") + " (*.exe)|*.exe" })
                        if (d.ShowDialog(w) == DialogResult.OK) w.Post(new { type = "gameBrowsed", exe = Games.CleanExe(d.FileName) });
                    break;

                case "gameAdd":
                {
                    string exe = Games.CleanExe(Str(m, "exe")), prof = Str(m, "profile");
                    if (exe == null || prof == null || eq.Store.Find(prof) == null) break;
                    var r = games.FirstOrDefault(x => x.Exe == exe);
                    if (r == null) games.Add(new GameRule { Exe = exe, Profile = prof }); else r.Profile = prof;
                    Games.Save(games);
                    activeGame = "\u0000";                              // re-check now
                    CheckGames(); PushState();
                    break;
                }

                case "gameRemove":
                {
                    string exe = Games.CleanExe(Str(m, "exe"));
                    if (games.RemoveAll(x => x.Exe == exe) > 0) { Games.Save(games); activeGame = "\u0000"; CheckGames(); PushState(); }
                    break;
                }

                case "spatial": { string id = Str(m, "id"); if (id != null) SetSpatial(id); break; }
                case "spatialOpen": OpenSoundSettings(); break;
                case "engineFix": FixEngine(); break;

                case "surroundTest":
                {
                    var o = state == null ? null : state.OutFor(mode);
                    if (surroundTesting || o == null || !o.Active) break;
                    surroundTesting = true;
                    string id = o.Id;
                    var th = new Thread(() =>
                    {
                        string err = SurroundTest.Run(id, pos => UiPost(new { type = "surround", pos }));
                        if (err != null) Program.Log("surround test: " + err);
                        invoker.BeginInvoke((Action)(() => { surroundTesting = false; if (err != null) Toast(L.S("surround_failed"), "error"); }));
                    }) { IsBackground = true };
                    th.Start();
                    break;
                }

                case "buttonSet":
                {
                    int b = Array.IndexOf(HidButtons.Keys, Str(m, "key") ?? ""), slot = Array.IndexOf(ButtonMap.Slots, Str(m, "slot") ?? "");
                    string action = Str(m, "action");
                    if (b < 0 || slot < 0 || !ButtonActions.Valid(action)) break;
                    buttons.Map[slot][b] = ButtonMap.Normalize(slot, action);
                    buttons.Save(); UpdateKeyFilter();
                    break;
                }

                case "buttonsReset":
                    buttons.Reset(); buttons.Save(); UpdateKeyFilter(); PushState();
                    break;

                case "discordTeach":
                {
                    // The user has Discord's "Record Keybind" box active; send the key after 3 seconds.
                    var t = new System.Windows.Forms.Timer { Interval = 3000 };
                    t.Tick += (s, e) =>
                    {
                        t.Stop(); t.Dispose();
                        DiscordKey.Press();
                        cfg.DiscordKey = true; cfg.Save();
                        PushState();
                        if (win != null) win.Post(new { type = "discordTaught" });
                    };
                    t.Start();
                    break;
                }
            }
        }

        void RunMicTest(MainWindow w)
        {
            if (micTestRunning) return;
            if (cfg.MicMuted) { Toast(L.S("mic_test_muted"), "error"); w.Post(new { type = "micTest", phase = "done" }); return; }
            micTestRunning = true;
            var th = new Thread(() =>
            {
                string err = null;
                try
                {
                    int lastPhase = -1, lastLeft = -1;
                    err = MicTest.Run(5, (phase, left) =>
                    {
                        if (phase == lastPhase && left == lastLeft) return;
                        lastPhase = phase; lastLeft = left;
                        UiPost(new { type = "micTest", phase = phase == 0 ? "rec" : "play", left });
                    });
                }
                catch (Exception ex) { err = ex.Message; }
                if (err != null) Program.Log("mic test: " + err);
                invoker.BeginInvoke((Action)(() =>
                {
                    micTestRunning = false;
                    if (win != null) win.Post(new { type = "micTest", phase = "done" });
                    if (err != null) Toast(L.S("mic_test_failed"), "error");
                }));
            }) { IsBackground = true };
            th.Start();
        }

        /// Posts to the window from any thread.
        void UiPost(object message) { try { invoker.BeginInvoke((Action)(() => { if (win != null) win.Post(message); })); } catch { } }

        void ImportProfiles(MainWindow w)
        {
            using (var d = new OpenFileDialog { Filter = "EVA EQ (*.evaeq)|*.evaeq|*.*|*.*" })
            {
                if (d.ShowDialog(w) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(d.FileName).Length > 1024 * 1024) throw new IOException("file too large");
                    var list = EqStore.Parse(File.ReadAllLines(d.FileName, Encoding.UTF8));
                    foreach (var p in list) { p.BuiltIn = null; p.Name = eq.Store.UniqueName(CleanName(p.Name) ?? L.S("new_name")); eq.Store.Profiles.Add(p); }
                    if (list.Count > 0) eq.Select(list[list.Count - 1].Name);
                    RefreshUi(); PushState();
                    Toast(L.F("imported", list.Count));
                }
                catch (Exception ex) { Toast(ex.Message, "error"); }
            }
        }

        void ExportProfile(MainWindow w)
        {
            var p = eq.Active; if (p == null) return;
            string safe = new string(p.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            using (var d = new SaveFileDialog { Filter = "EVA EQ (*.evaeq)|*.evaeq", FileName = safe + ".evaeq" })
            {
                if (d.ShowDialog(w) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, EqStore.Serialize(new[] { p }, false), Encoding.UTF8); Toast(L.S("exported")); }
                catch (Exception ex) { Toast(ex.Message, "error"); }
            }
        }
    }

    /// Bluetooth battery readings over time (battery.txt), for the history line and the time-left estimate.
    static class BatteryLog
    {
        static string FilePath { get { return Path.Combine(Program.DataDir, "battery.txt"); } }
        static List<KeyValuePair<DateTime, int>> cache;

        static List<KeyValuePair<DateTime, int>> Items()
        {
            if (cache != null) return cache;
            cache = new List<KeyValuePair<DateTime, int>>();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        var parts = line.Split(' ');
                        if (parts.Length == 2 && long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var t)
                            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= 0 && v <= 100
                            && t > 0 && t < DateTime.MaxValue.Ticks)
                            cache.Add(new KeyValuePair<DateTime, int>(new DateTime(t, DateTimeKind.Utc), v));
                    }
            }
            catch (Exception ex) { Program.Log("battery log: " + ex.Message); }
            return cache;
        }

        /// Records a reading when it differs from the last one.
        public static void Add(int value)
        {
            var list = Items();
            if (list.Count > 0 && list[list.Count - 1].Value == value) return;
            list.Add(new KeyValuePair<DateTime, int>(DateTime.UtcNow, value));
            if (list.Count > 300) list.RemoveRange(0, list.Count - 300);
            try { File.WriteAllLines(FilePath, list.Select(x => x.Key.Ticks.ToString(CultureInfo.InvariantCulture) + " " + x.Value.ToString(CultureInfo.InvariantCulture))); }
            catch (Exception ex) { Program.Log("battery log: " + ex.Message); }
        }

        public static int[] Recent(int n) { var l = Items(); return l.Skip(Math.Max(0, l.Count - n)).Select(x => x.Value).ToArray(); }

        /// Hours until empty, from the current discharge (needs a 3%+ drop over 20+ minutes), else null.
        public static int? HoursLeft()
        {
            var l = Items(); if (l.Count < 2) return null;
            int i = l.Count - 1;
            while (i > 0 && l[i - 1].Value >= l[i].Value) i--;       // back to where this discharge started
            var first = l[i]; var last = l[l.Count - 1];
            double hours = (last.Key - first.Key).TotalHours;
            int drop = first.Value - last.Value;
            if (drop < 3 || hours < 1.0 / 3) return null;
            double h = last.Value / (drop / hours);
            return h > 0 && h < 200 ? (int?)Math.Max(1, (int)Math.Round(h)) : null;
        }
    }
}
