// EVA Control - tray app: connection mode, battery, automatic sound-device switching, mute, TR/EN.
// Windows-side only: nothing is ever sent to the headset or the dongle.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EvaControl
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--dump") { Diag.Dump(); return; }
            if (args.Length > 0 && args[0] == "--startup-on")     // used by the installer, as the signed-in user
            {
                try { using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) k.SetValue("EVAControl", "\"" + Application.ExecutablePath + "\" --tray"); }
                catch (Exception ex) { Log("startup: " + ex.Message); }
                return;
            }
            if (args.Length > 0 && args[0] == "--icons") { Diag.Icons(); return; }
            if (args.Length > 0 && args[0] == "--sessions") { Diag.Sessions(); return; }
            if (args.Length > 0 && args[0] == "--mixformat") { Diag.MixFormat(); return; }
            if (args.Length > 0 && args[0] == "--surround-dry")
            {
                var st = HeadsetState.Read(); int maxPos = -1;
                string r = SurroundTest.Run(st.OutFor(st.Mode).Id, p => { if (p > maxPos) maxPos = p; }, silent: true);
                File.WriteAllText(Path.Combine(DataDir, "surround.txt"), (r ?? "ok") + ", reached position " + maxPos);
                return;
            }
            if (args.Length > 1 && args[0] == "--spatial-set") { Diag.SpatialSet(args[1]); return; }
            bool tray = Array.IndexOf(args, "--tray") >= 0;   // started with Windows: stay in the tray
            bool created;
            using (var m = new Mutex(true, "EVAControl_SingleInstance", out created))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "EVAControl_Show"))
            {
                if (!created) { if (!tray) show.Set(); return; }   // already running: bring its window up
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                ToolStripManager.Renderer = new DarkMenu();         // tray menu and its sub-menus
                Application.Run(new TrayApp(!tray, show));
            }
        }

        public static string DataDir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EVAControl");
                Directory.CreateDirectory(d); return d;
            }
        }

        public static void Log(string s)
        {
            try
            {
                string path = Path.Combine(DataDir, "log.txt");
                var fi = new FileInfo(path);
                if (fi.Exists && fi.Length > 512 * 1024) File.Move(path, Path.Combine(DataDir, "log.old.txt"), true);   // keep it small: 2 files of 512 KB at most
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + s + "\r\n");
            }
            catch { }
        }
    }

    enum Mode { None, Dongle, Wired, Bluetooth }

    /// Which EVA endpoints exist right now, and which connection mode is in use.
    class HeadsetState
    {
        public Endpoint DongleOut, DongleMic, WiredOut, WiredMic, BtOut, BtMic;
        public Mode Mode;

        static bool IsEva(Endpoint e)
        {
            string all = (e.Name ?? "") + "|" + (e.Iface ?? "");
            if (e.InstanceId != null && e.InstanceId.IndexOf("VID_3654&PID_4A55", StringComparison.OrdinalIgnoreCase) >= 0
                && all.IndexOf("EVA", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            bool bt = string.Equals(e.Enumerator, "BTHENUM", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(e.Enumerator, "BTHHFENUM", StringComparison.OrdinalIgnoreCase);
            return bt && all.IndexOf("EVA", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static void Put(ref Endpoint slot, Endpoint e) { if (slot == null || (!slot.Active && e.Active)) slot = e; }

        public static HeadsetState Read()
        {
            var s = new HeadsetState();
            foreach (var e in Audio.List())
            {
                if (!IsEva(e)) continue;
                string en = (e.Enumerator ?? "").ToUpperInvariant();
                if (en == "USB")
                {
                    bool? dongle = e.Active ? Dev.IsDongle(e.InstanceId) : null;
                    if (dongle == null) continue;                       // not present: ignore
                    if (dongle.Value) { if (e.Render) Put(ref s.DongleOut, e); else Put(ref s.DongleMic, e); }
                    else { if (e.Render) Put(ref s.WiredOut, e); else Put(ref s.WiredMic, e); }
                }
                else if (en == "BTHENUM" && e.Render) Put(ref s.BtOut, e);      // stereo (A2DP)
                else if (en == "BTHHFENUM" && !e.Render) Put(ref s.BtMic, e);   // hands-free mic
            }
            if (s.WiredOut != null && s.WiredOut.Active) s.Mode = Mode.Wired;
            else if (s.BtOut != null && s.BtOut.Active) s.Mode = Mode.Bluetooth;
            else if (s.DongleOut != null && s.DongleOut.Active) s.Mode = Mode.Dongle;
            else s.Mode = Mode.None;
            return s;
        }

        public Endpoint OutFor(Mode m) { return m == Mode.Wired ? WiredOut : m == Mode.Bluetooth ? BtOut : m == Mode.Dongle ? DongleOut : null; }
        public Endpoint MicFor(Mode m) { return m == Mode.Wired ? WiredMic : m == Mode.Bluetooth ? BtMic : m == Mode.Dongle ? DongleMic : null; }
    }

    class Settings
    {
        public string Lang;
        public bool AutoSwitch = true, LowWarn = true;
        public int LastBatt = -1;
        public DateTime LastBattUtc = DateTime.MinValue;
        public bool EqOn = false;
        public string EqProfile = "";
        public bool MicOn = false, MicMuted = false, DiscordKey = false;
        public int MicBoost, MicLowCut, MicBass, MicPresence, MicTreble, MicGate;
        public int WinW, WinH; public bool WinMax;
        public bool MicDenoise;                  // AI noise suppression in the sound module
        public int OutLimit;                     // volume limit: 0 off, 1 light, 2 medium, 3 strong
        public int MixBalance;                   // game / chat: -100 (only game) .. 0 (both full) .. +100 (only chat)

        static string FilePath { get { return Path.Combine(Program.DataDir, "settings.ini"); } }

        static int I(string v) { int r; return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : 0; }
        static string N(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        int eq = line.IndexOf('='); if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                        if (k == "lang") s.Lang = v;
                        else if (k == "autoswitch") s.AutoSwitch = v == "1";
                        else if (k == "lowwarn") s.LowWarn = v == "1";
                        else if (k == "lastbatt") int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out s.LastBatt);
                        else if (k == "lastbattutc") { long t; if (long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out t)) s.LastBattUtc = new DateTime(t, DateTimeKind.Utc); }
                        else if (k == "eqon") s.EqOn = v == "1";
                        else if (k == "eqprofile") s.EqProfile = v;
                        else if (k == "micon") s.MicOn = v == "1";
                        else if (k == "micmuted") s.MicMuted = v == "1";
                        else if (k == "micboost") s.MicBoost = I(v);
                        else if (k == "miclowcut") s.MicLowCut = I(v);
                        else if (k == "micbass") s.MicBass = I(v);
                        else if (k == "micpresence") s.MicPresence = I(v);
                        else if (k == "mictreble") s.MicTreble = I(v);
                        else if (k == "discordkey") s.DiscordKey = v == "1";
                        else if (k == "micgate") s.MicGate = Math.Max(0, Math.Min(3, I(v)));
                        else if (k == "winw") s.WinW = I(v);
                        else if (k == "winh") s.WinH = I(v);
                        else if (k == "winmax") s.WinMax = v == "1";
                        else if (k == "micai") s.MicDenoise = v == "1";
                        else if (k == "outlimit") s.OutLimit = Math.Max(0, Math.Min(3, I(v)));
                        else if (k == "mix") s.MixBalance = Math.Max(-100, Math.Min(100, I(v)));
                    }
            }
            catch (Exception ex) { Program.Log("settings load: " + ex.Message); }
            if (s.Lang != "tr" && s.Lang != "en")
                s.Lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
            return s;
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(FilePath,
                    "lang=" + Lang + "\r\n" +
                    "autoswitch=" + (AutoSwitch ? "1" : "0") + "\r\n" +
                    "lowwarn=" + (LowWarn ? "1" : "0") + "\r\n" +
                    "lastbatt=" + LastBatt.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                    "lastbattutc=" + LastBattUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                    "eqon=" + (EqOn ? "1" : "0") + "\r\n" +
                    "eqprofile=" + EqProfile + "\r\n" +
                    "micon=" + (MicOn ? "1" : "0") + "\r\n" +
                    "micmuted=" + (MicMuted ? "1" : "0") + "\r\n" +
                    "micboost=" + N(MicBoost) + "\r\n" + "miclowcut=" + N(MicLowCut) + "\r\n" +
                    "micbass=" + N(MicBass) + "\r\n" + "micpresence=" + N(MicPresence) + "\r\n" +
                    "mictreble=" + N(MicTreble) + "\r\n" +
                    "micgate=" + N(MicGate) + "\r\n" +
                    "micai=" + (MicDenoise ? "1" : "0") + "\r\n" + "outlimit=" + N(OutLimit) + "\r\n" + "mix=" + N(MixBalance) + "\r\n" +
                    "winw=" + N(WinW) + "\r\n" + "winh=" + N(WinH) + "\r\n" + "winmax=" + (WinMax ? "1" : "0") + "\r\n" +
                    "discordkey=" + (DiscordKey ? "1" : "0") + "\r\n", Encoding.UTF8);
            }
            catch (Exception ex) { Program.Log("settings save: " + ex.Message); }
        }
    }

    static class L
    {
        public static string Lang = "tr";
        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            { "title",        new[] { "EVA Kontrol", "EVA Control" } },
            { "mode",         new[] { "Mod: {0}", "Mode: {0}" } },
            { "m_none",       new[] { "kulaklık bağlı değil", "headset not connected" } },
            { "m_dongle",     new[] { "2.4G kablosuz (dongle)", "2.4G wireless (dongle)" } },
            { "m_wired",      new[] { "kablolu (USB-C)", "wired (USB-C)" } },
            { "m_bt",         new[] { "Bluetooth", "Bluetooth" } },
            { "b_now",        new[] { "Pil: %{0}", "Battery: {0}%" } },
            { "b_last",       new[] { "Pil: son bilinen %{0} ({1} önce)", "Battery: last known {0}% ({1} ago)" } },
            { "b_lastnow",    new[] { "Pil: son bilinen %{0} (az önce)", "Battery: last known {0}% (just now)" } },
            { "b_unknown",    new[] { "Pil: bilinmiyor (Bluetooth'ta okunur)", "Battery: unknown (read over Bluetooth)" } },
            { "b_charging",   new[] { "şarj oluyor", "charging" } },
            { "b_hint",       new[] { "Pil yüzdesi yalnızca Bluetooth'ta okunabiliyor", "Battery % can only be read over Bluetooth" } },
            { "make_default", new[] { "EVA'yı şimdi varsayılan ses cihazı yap", "Make EVA the default sound device now" } },
            { "auto",         new[] { "Otomatik ses cihazı geçişi", "Switch sound device automatically" } },
            { "warn",         new[] { "Düşük pil uyarıları (%20 ve %10)", "Low battery warnings (20% and 10%)" } },
            { "startup",      new[] { "Windows ile başlat", "Start with Windows" } },
            { "lang",         new[] { "Dil / Language", "Dil / Language" } },
            { "exit",         new[] { "Çıkış", "Exit" } },
            { "switched",     new[] { "Ses cihazı EVA'ya geçti: {0}", "Sound device switched to EVA: {0}" } },
            { "no_device",    new[] { "Bağlı EVA ses cihazı bulunamadı.", "No connected EVA sound device found." } },
            { "already",      new[] { "EVA zaten varsayılan ses cihazı.", "EVA is already the default sound device." } },
            { "low",          new[] { "EVA pili azaldı: %{0}", "EVA battery low: {0}%" } },
            { "crit",         new[] { "EVA pili çok düşük: %{0}. Lütfen şarj edin.", "EVA battery very low: {0}%. Please charge." } },
            { "min",          new[] { "{0} dk", "{0} min" } },
            { "hour",         new[] { "{0} sa", "{0} h" } },
            { "day",          new[] { "{0} gün", "{0} d" } },
            // EQ
            { "eq_menu",      new[] { "EQ: {0}", "EQ: {0}" } },
            { "eq_off",       new[] { "kapalı (orijinal ses)", "off (original sound)" } },
            { "eq_enable",    new[] { "EQ açık", "EQ on" } },
            { "eq_settings",  new[] { "EQ ayarları…", "EQ settings…" } },
            { "eq_title",     new[] { "EVA Kontrol – EQ", "EVA Control – EQ" } },
            { "profiles",     new[] { "Profiller", "Profiles" } },
            { "new",          new[] { "Yeni", "New" } },
            { "copy",         new[] { "Kopyala", "Copy" } },
            { "rename",       new[] { "Yeniden adlandır", "Rename" } },
            { "delete",       new[] { "Sil", "Delete" } },
            { "import",       new[] { "İçe aktar…", "Import…" } },
            { "export",       new[] { "Dışa aktar…", "Export…" } },
            { "simple",       new[] { "Basit ayarlar", "Simple controls" } },
            { "bass",         new[] { "Bas", "Bass" } },
            { "mid",          new[] { "Orta", "Mid" } },
            { "treble",       new[] { "Tiz", "Treble" } },
            { "balance",      new[] { "Sol / sağ denge", "Left / right balance" } },
            { "preamp",       new[] { "Ses seviyesi (preamp)", "Level (preamp)" } },
            { "protect",      new[] { "Bozulmayı önle (bas/tiz artınca sesi otomatik biraz kıs)", "Prevent distortion (lower the level automatically when boosting)" } },
            { "bands",        new[] { "10 bant EQ (Hz)", "10-band EQ (Hz)" } },
            { "webview_missing", new[] { "Pencereyi göstermek için Microsoft WebView2 gerekiyor (Windows 10/11'de genelde zaten var). İndirme sayfası açılsın mı?", "The window needs Microsoft WebView2 (usually already part of Windows 10/11). Open the download page?" } },
            { "webview_failed", new[] { "Pencere açılamadı. Tepsi menüsü çalışmaya devam ediyor.", "The window could not open. The tray menu keeps working." } },
            { "reset_done",   new[] { "Tüm ayarlar ilk hâline döndü.", "All settings are back to their defaults." } },
            { "exported",     new[] { "Profil dışa aktarıldı.", "Profile exported." } },
            { "game_on",      new[] { "{1} açıldı: \"{0}\" ses profili kullanılıyor.", "{1} started: using the \"{0}\" sound profile." } },
            { "spatial_on",   new[] { "{0} açıldı: oyunların 7.1 sesi artık 3B duyulur.", "{0} is on: games' 7.1 sound is now heard in 3D." } },
            { "sonic_off",    new[] { "Sanal surround kapatıldı: normal stereo ses.", "Virtual surround is off: normal stereo sound." } },
            { "sonic_manual", new[] { "Windows bu ayarı programın değiştirmesine izin vermedi. Açılan Ses ayarlarında EVA'yı seçip \"Uzamsal ses\" ayarından değiştirebilirsin.", "Windows didn't let the program change this. In the Sound settings that opened, pick EVA and change \"Spatial sound\" there." } },
            { "exe_filter",   new[] { "Programlar", "Programs" } },
            { "spatial_license", new[] { "{0} bu kulaklık için lisanslı değil. Kullanmak için üreticisinin uygulamasından (DTS Sound Unbound, ücretli) lisans alınması gerekir. Windows Sonic ücretsizdir.", "{0} isn't licensed for this headset. It needs a licence from its maker's app (DTS Sound Unbound, paid). Windows Sonic is free." } },
            { "spatial_unsupported", new[] { "{0} bu bağlantıda desteklenmiyor.", "{0} isn't supported on this connection." } },
            { "surround_failed", new[] { "Test sesi çalınamadı.", "The test sound could not be played." } },
            { "hs_muted",     new[] { "Mikrofon kulaklıktan kapatıldı (orta tuşa hızlı 2 basış). Açmak için kulaklıkta tekrar hızlıca 2 kez bas.", "The mic was muted on the headset (fast double press of the center button). Press it twice quickly again to unmute." } },
            { "hs_tip",       new[] { "mikrofon kulaklıktan kapalı", "mic muted on headset" } },
            { "engine_working",  new[] { "Ses modülü kuruluyor… Windows izin isteyecek; ses birkaç saniye kesilebilir.", "Installing the sound module… Windows will ask for permission; sound may stop for a few seconds." } },
            { "engine_done",     new[] { "Ses modülü kuruldu ve EVA cihazlarında etkin.", "The sound module is installed and active on the EVA devices." } },
            { "engine_failed",   new[] { "Ses modülü kurulamadı. Ayrıntı: C:\\ProgramData\\EVAControl\\setup.log", "The sound module could not be installed. Details: C:\\ProgramData\\EVAControl\\setup.log" } },
            { "engine_declined", new[] { "Yönetici izni verilmedi; hiçbir şey değişmedi.", "Administrator permission was not given; nothing changed." } },
            { "engine_nofiles",  new[] { "Ses modülü dosyaları programın yanında bulunamadı (engine klasörü).", "The sound module files were not found next to the program (engine folder)." } },
            { "btn_eq_off",   new[] { "Ekolayzır kapalı", "Equalizer off" } },
            { "open",         new[] { "EVA Kontrol'ü aç", "Open EVA Control" } },
            { "reset",        new[] { "Varsayılana döndür", "Restore default" } },
            { "close",        new[] { "Kapat", "Close" } },
            { "new_name",     new[] { "Yeni profil", "New profile" } },
            { "copy_suffix",  new[] { " (kopya)", " (copy)" } },
            { "ask_name",     new[] { "Profil adı:", "Profile name:" } },
            { "ok",           new[] { "Tamam", "OK" } },
            { "cancel",       new[] { "İptal", "Cancel" } },
            { "confirm_delete", new[] { "\"{0}\" profili silinsin mi?", "Delete profile \"{0}\"?" } },
            { "confirm_reset",  new[] { "\"{0}\" varsayılan ayarlarına döndürülsün mü?", "Restore \"{0}\" to its default settings?" } },
            { "name_taken",   new[] { "Bu isimde bir profil zaten var.", "A profile with this name already exists." } },
            { "builtin_note", new[] { "Hazır profil: istediğin gibi düzenle, istediğin zaman varsayılana döndür.", "Built-in profile: edit freely, restore its default any time." } },
            { "custom_note",  new[] { "Kendi profilin: 'Varsayılana döndür' tüm ayarları sıfırlar.", "Your own profile: 'Restore default' sets everything to zero." } },
            { "off_note",     new[] { "EQ kapalı: kulaklığın orijinal sesini duyuyorsun. Açmak için soldaki kutuyu işaretle.", "EQ is off: you hear the headset's original sound. Tick the box on the left to turn it on." } },
            { "imported",     new[] { "{0} profil içe aktarıldı.", "{0} profile(s) imported." } },
            { "apo_missing",  new[] { "Equalizer APO bulunamadı. EQ için kurulu olmalı.", "Equalizer APO not found. It must be installed for EQ." } },
            { "center",       new[] { "Ortada", "Center" } },
            { "left",         new[] { "Sol", "Left" } },
            { "right",        new[] { "Sağ", "Right" } },
            // Microphone
            { "mic_menu_mute",  new[] { "Mikrofonu sessize al", "Mute microphone" } },
            { "mic_settings_menu", new[] { "Mikrofon ayarları…", "Microphone settings…" } },
            { "mic_title",      new[] { "EVA Kontrol – Mikrofon", "EVA Control – Microphone" } },
            { "mic_enable",     new[] { "Mikrofon ayarları açık", "Microphone processing on" } },
            { "mic_mute",       new[] { "Sessize al (tüm uygulamalarda)", "Muted (in every app)" } },
            { "mic_settings",   new[] { "Ayarlar", "Settings" } },
            { "mic_boost",      new[] { "Ses yükseltme", "Volume boost" } },
            { "mic_lowcut",     new[] { "Uğultu kesme (alçak frekans)", "Hum cut (low frequencies)" } },
            { "mic_bass",       new[] { "Kalınlık (ses gövdesi)", "Body (warmth)" } },
            { "mic_presence",   new[] { "Netlik (anlaşılırlık)", "Clarity (presence)" } },
            { "mic_treble",     new[] { "Parlaklık (tiz)", "Brightness (treble)" } },
            { "mic_gate",       new[] { "Arka plan sesi azaltma", "Background noise reduction" } },
            { "gate_1",         new[] { "Hafif", "Light" } },
            { "gate_2",         new[] { "Orta", "Medium" } },
            { "gate_3",         new[] { "Güçlü", "Strong" } },
            { "mic_safe_note",  new[] { "Cızırtı koruması her zaman açık: bağırsan bile ses bozulmaz.", "Crackle protection is always on: even shouting won't distort." } },
            { "mic_presets",    new[] { "Hazır ayarlar (birine tıkla, sonra \"Kaydet ve dinle\" ile farkı duy):", "Presets (click one, then use \"Record and listen\" to hear the difference):" } },
            { "micp_louder",    new[] { "Daha yüksek", "Louder" } },
            { "micpd_louder",   new[] { "Sesin aynı kalır, sadece daha yüksek duyulur.", "Your voice stays the same, just louder." } },
            { "micp_clear",     new[] { "Oyun / Discord", "Game / Discord" } },
            { "micpd_clear",    new[] { "Boğukluğu alır, oyun sesi arasında bile net duyulursun.", "Removes muddiness so you cut through game audio." } },
            { "micp_warm",      new[] { "Dolgun (yayın)", "Full (streaming)" } },
            { "micpd_warm",     new[] { "Daha kalın ve sıcak, radyo sunucusu gibi.", "Deeper and warmer, like a radio host." } },
            { "micp_fan",       new[] { "Fan / uğultu", "Fan / hum" } },
            { "micpd_fan",      new[] { "Fan, klima, masa uğultusunu ve cızırtıyı azaltır.", "Reduces fan, AC, desk rumble and hiss." } },
            { "micp_active",    new[] { "✓ {0}", "✓ {0}" } },
            { "discord_group",  new[] { "Discord", "Discord" } },
            { "discord_sync",   new[] { "Sessize alınca Discord'un sessiz simgesini de aç", "Also show Discord's mute icon when I mute" } },
            { "discord_setup",  new[] { "Discord'a öğret…", "Teach Discord…" } },
            { "discord_hint",   new[] { "Bir kez kurulum gerekir: \"Discord'a öğret\" düğmesine bas ve adımları izle.", "One-time setup needed: press \"Teach Discord\" and follow the steps." } },
            { "discord_steps",  new[] { "1) Discord'da: Kullanıcı Ayarları → Tuş Atamaları → \"Tuş Ataması Ekle\".\n2) Eylem olarak \"Sesi Kapat/Aç\" (Toggle Mute) seç.\n3) Tuş kutusundaki \"Tuş atamasını kaydet\" düğmesine bas.\n4) Sonra buradaki Tamam'a bas ve 3 saniye bekle: EVA Kontrol özel bir tuş (F13) gönderecek, Discord onu kaydedecek.\n5) Discord'da \"Kaydı durdur\" de. Hepsi bu.\n\nNot: Discord'da elle sessize alırsan ikisi ters düşebilir; o zaman Discord'da bir kez tıklaman yeterli.", "1) In Discord: User Settings → Keybinds → \"Add a Keybind\".\n2) Choose the action \"Toggle Mute\".\n3) Click \"Record Keybind\" in the key box.\n4) Then press OK here and wait 3 seconds: EVA Control sends a special key (F13) and Discord records it.\n5) Click \"Stop Recording\" in Discord. That's it.\n\nNote: if you mute by hand inside Discord the two can get out of step; one click in Discord fixes it." } },
            { "discord_sent",   new[] { "Tuş gönderildi. Discord'da kutuda \"F13\" görünüyorsa kurulum tamam.", "Key sent. If Discord's box shows \"F13\", setup is done." } },
            { "mic_confirm_reset", new[] { "Mikrofon ayarları varsayılana (orijinal ses, işlemsiz) döndürülsün mü?", "Restore microphone settings to default (original sound, no processing)?" } },
            { "mic_test_hint",  new[] { "Test: 5 saniye konuş, sonra kaydın sana geri çalınır. Böylece ayarlarının etkisini kendin duyarsın.", "Test: talk for 5 seconds, then the recording is played back to you, so you can hear your settings yourself." } },
            { "mic_test",       new[] { "🎙 Kaydet ve dinle (5 sn)", "🎙 Record and listen (5 s)" } },
            { "mic_recording",  new[] { "● Kaydediliyor… {0}", "● Recording… {0}" } },
            { "mic_playing",    new[] { "▶ Çalınıyor… {0}", "▶ Playing… {0}" } },
            { "mic_test_failed", new[] { "Test başarısız oldu.", "The test failed." } },
            { "mic_test_muted", new[] { "Mikrofon sessizde. Test için önce sesi aç.", "The microphone is muted. Unmute it first to test." } },
            { "mic_note_on",    new[] { "Ayarlar Discord, oyunlar ve tüm uygulamalar için geçerli.", "Settings apply to Discord, games and every app." } },
            { "mic_note_off",   new[] { "Mikrofon işlenmiyor: orijinal sesin gidiyor.", "No processing: your original voice is sent." } },
            { "mic_note_muted", new[] { "Mikrofon SESSİZDE: hiçbir uygulama sesini duymuyor.", "Microphone MUTED: no app can hear you." } },
            { "mic_muted_toast", new[] { "🎙 Mikrofon kapalı", "🎙 Microphone off" } },
            { "mic_unmuted_toast", new[] { "🎙 Mikrofon açık", "🎙 Microphone on" } },
            { "mic_tip_muted",  new[] { "mikrofon kapalı", "mic off" } },
            { "off",            new[] { "Kapalı", "Off" } },
        };
        public static string S(string key) { string[] v; return T.TryGetValue(key, out v) ? v[Lang == "en" ? 1 : 0] : key; }
        public static string F(string key, params object[] a) { return string.Format(CultureInfo.InvariantCulture, S(key), a); }
        public static string ModeName(Mode m) { return S(m == Mode.Dongle ? "m_dongle" : m == Mode.Wired ? "m_wired" : m == Mode.Bluetooth ? "m_bt" : "m_none"); }
        public static string Age(TimeSpan t)
        {
            if (t.TotalHours < 1) return F("min", Math.Max(1, (int)t.TotalMinutes));
            if (t.TotalDays < 1) return F("hour", (int)t.TotalHours);
            return F("day", (int)t.TotalDays);
        }
    }

    partial class TrayApp : ApplicationContext
    {
        readonly Settings cfg;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly System.Windows.Forms.Timer timer;
        ToolStripMenuItem miMode, miBatt, miMakeDefault, miAuto, miWarn, miStartup, miLang, miTr, miEn, miExit, miEq;
        readonly EqManager eq;
        MainWindow win;
        readonly System.Windows.Forms.Timer micApplyTimer = new System.Windows.Forms.Timer { Interval = 250 };
        readonly Control invoker = new Control();
        ToolStripMenuItem miMicMute;

        HeadsetState state;
        Mode mode = Mode.None;
        bool first = true;
        int btBatt = -1, warnedAt = 101;
        DateTime lastBattRead = DateTime.MinValue, lastSave = DateTime.MinValue;
        string iconKey = "";

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public TrayApp(bool openWindow, EventWaitHandle showSignal)
        {
            cfg = Settings.Load();
            L.Lang = cfg.Lang;
            var unused = invoker.Handle;   // creates the window handle used to get back onto the UI thread
            eq = new EqManager(cfg);
            EngineCfg.CurrentEq = () => eq.Override ?? (eq.On ? eq.Active : null);
            eq.Changed += () => { if (miEq != null) RefreshUi(); };
            eq.ApplyNow();
            micApplyTimer.Tick += (s, e) => { micApplyTimer.Stop(); EngineCfg.Write(cfg); cfg.Save(); };
            FixStartupEntry();
            menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Font = new Font("Segoe UI", 9.5f) };
            BuildMenu();
            tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true, Text = L.S("title") };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenWindow(null); };
            timer = new System.Windows.Forms.Timer { Interval = 2000 };
            timer.Tick += (s, e) => Tick();
            Tick();
            timer.Start();
            StartButtons();
            // A second start of the program (e.g. from the Start menu) shows this window.
            ThreadPool.RegisterWaitForSingleObject(showSignal, (o, t) => invoker.BeginInvoke((Action)(() => OpenWindow(null))), null, -1, false);
            if (openWindow) OpenWindow(null);
        }

        /// Opens (or brings up) the main window, optionally on a page: home, eq, mic, buttons, settings.
        public void OpenWindow(string page)
        {
            if (win == null || win.IsDisposed)
            {
                win = new MainWindow(this, cfg, page ?? "home");
                win.FormClosed += (s, e) => { win = null; TrimMemory(); };
                win.Show();
            }
            else
            {
                if (win.WindowState == FormWindowState.Minimized) win.WindowState = FormWindowState.Normal;
                win.Activate();
                if (page != null) win.Post(new { type = "go", page });
            }
        }

        void BuildMenu()
        {
            menu.Items.Clear();
            var miOpen = new ToolStripMenuItem(L.S("open"), null, (s, e) => OpenWindow(null)) { Font = new Font(menu.Font, FontStyle.Bold) };
            miMode = new ToolStripMenuItem { Enabled = false };
            miBatt = new ToolStripMenuItem { Enabled = false };
            miMakeDefault = new ToolStripMenuItem(L.S("make_default"), null, (s, e) => MakeDefaultNow());
            miAuto = new ToolStripMenuItem(L.S("auto"), null, (s, e) => { cfg.AutoSwitch = !cfg.AutoSwitch; cfg.Save(); RefreshUi(); });
            miWarn = new ToolStripMenuItem(L.S("warn"), null, (s, e) => { cfg.LowWarn = !cfg.LowWarn; cfg.Save(); RefreshUi(); });
            miStartup = new ToolStripMenuItem(L.S("startup"), null, (s, e) => ToggleStartup());
            miTr = new ToolStripMenuItem("Türkçe", null, (s, e) => SetLang("tr"));
            miEn = new ToolStripMenuItem("English", null, (s, e) => SetLang("en"));
            miLang = new ToolStripMenuItem(L.S("lang"), null, miTr, miEn);
            miExit = new ToolStripMenuItem(L.S("exit"), null, (s, e) => Quit());
            miEq = new ToolStripMenuItem("EQ");
            miEq.DropDownItems.Add("…");                       // placeholder so the arrow shows
            miEq.DropDownOpening += (s, e) => BuildEqMenu();
            var miEqSettings = new ToolStripMenuItem(L.S("eq_settings"), null, (s, e) => OpenWindow("eq"));
            miMicMute = new ToolStripMenuItem(L.S("mic_menu_mute"), null, (s, e) => ToggleMute());
            var miMicSettings = new ToolStripMenuItem(L.S("mic_settings_menu"), null, (s, e) => OpenWindow("mic"));
            menu.Items.AddRange(new ToolStripItem[] {
                miOpen, new ToolStripSeparator(),
                miMode, miBatt, new ToolStripSeparator(),
                miEq, miEqSettings, new ToolStripSeparator(),
                miMicMute, miMicSettings, new ToolStripSeparator(),
                miMakeDefault, miAuto, new ToolStripSeparator(),
                miWarn, miStartup, miLang, new ToolStripSeparator(), miExit });
        }

        void SetLang(string lang)
        {
            if (lang != "tr" && lang != "en") return;
            cfg.Lang = lang; cfg.Save(); L.Lang = lang;
            eq.Localize(lang); eq.ApplyNow();
            BuildMenu(); iconKey = ""; RefreshUi();
            PushState();
        }

        void BuildEqMenu()
        {
            miEq.DropDownItems.Clear();
            var on = new ToolStripMenuItem(L.S("eq_enable"), null, (s, e) => { eq.SetOn(!eq.On); PushState(); }) { Checked = eq.On };
            miEq.DropDownItems.Add(on);
            miEq.DropDownItems.Add(new ToolStripSeparator());
            foreach (var p in eq.Store.Profiles)
            {
                string name = p.Name;
                miEq.DropDownItems.Add(new ToolStripMenuItem(name, null, (s, e) => { eq.Select(name); if (!eq.On) eq.SetOn(true); PushState(); })
                    { Checked = eq.Active != null && eq.Active.Name == name, Enabled = true });
            }
        }

        IEnumerable<Endpoint> EvaMics()
        {
            if (state == null) yield break;
            foreach (var m in new[] { state.DongleMic, state.WiredMic, state.BtMic })
                if (m != null && m.Active) yield return m;
        }

        /// Windows-level mute of every connected EVA microphone, so all apps (Discord too) get silence.
        void ApplyMute()
        {
            foreach (var m in EvaMics())
                if (!Audio.SetMute(m.Id, cfg.MicMuted)) Program.Log("mute failed: " + m.Name);
        }

        void ToggleMute()
        {
            cfg.MicMuted = !cfg.MicMuted;
            ApplyMute(); cfg.Save();
            if (cfg.DiscordKey && DiscordKey.DiscordRunning()) DiscordKey.Press();
            if (win == null) Balloon(L.S(cfg.MicMuted ? "mic_muted_toast" : "mic_unmuted_toast"), cfg.MicMuted ? ToolTipIcon.Warning : ToolTipIcon.Info);
            RefreshUi();
            PushStatus();
        }

        /// If the mute was changed elsewhere (Windows sound settings), follow it.
        void SyncMuteFromWindows()
        {
            var mic = state.MicFor(mode);
            if (mic == null || !mic.Active) return;
            bool? m = Audio.GetMute(mic.Id);
            if (m.HasValue && m.Value != cfg.MicMuted)
            {
                cfg.MicMuted = m.Value; cfg.Save();
            }
        }

        void Tick()
        {
            try
            {
                state = HeadsetState.Read();

                if (state.Mode == Mode.Bluetooth)
                {
                    if ((DateTime.UtcNow - lastBattRead).TotalSeconds >= 15 || mode != Mode.Bluetooth)
                    {
                        lastBattRead = DateTime.UtcNow;
                        int b = Dev.BluetoothBattery(Dev.MacFromInstance(state.BtOut.InstanceId));
                        if (b >= 0)
                        {
                            btBatt = b;
                            bool changed = cfg.LastBatt != b;
                            cfg.LastBatt = b; cfg.LastBattUtc = DateTime.UtcNow;
                            BatteryLog.Add(b);
                            if (changed || (DateTime.UtcNow - lastSave).TotalMinutes >= 5) { cfg.Save(); lastSave = DateTime.UtcNow; }
                            CheckLowBattery(b);
                        }
                    }
                }
                else btBatt = -1;

                if (state.Mode != mode)
                {
                    Mode old = mode; mode = state.Mode;
                    // Switch only on a real change of connection, not at program start
                    // (Windows already remembers the last default device).
                    if (!first && cfg.AutoSwitch && mode != Mode.None) SwitchTo(mode, true);
                    if (!first)
                    {
                        eq.ApplyNow();   // a newly seen EVA device (e.g. first Bluetooth pairing) gets the EQ too
                        ApplyMute();     // the newly used microphone follows the mute state
                    }
                    Program.Log("mode " + old + " -> " + mode);
                    RefreshSpatial();
                }
                else SyncMuteFromWindows();
                if (first) SyncMuteFromWindows();
                first = false;
                CheckGames();
                if (cfg.MixBalance != 0 || mixDirty) { mix.Apply(cfg.MixBalance, EvaOutputs()); mixDirty = false; }
                RefreshUi();
                PushStatus();
            }
            catch (Exception ex) { Program.Log("tick: " + ex); }
        }

        bool SwitchTo(Mode m, bool notify)
        {
            bool changed = false;
            Endpoint o = state.OutFor(m), mic = state.MicFor(m);
            if (o != null && o.Active) changed |= Audio.SetDefault(o);
            if (mic != null && mic.Active) changed |= Audio.SetDefault(mic);
            if (changed && notify) Balloon(L.F("switched", L.ModeName(m)), ToolTipIcon.Info);
            return changed;
        }

        void MakeDefaultNow()
        {
            try
            {
                state = HeadsetState.Read();
                if (state.Mode == Mode.None) { Balloon(L.S("no_device"), ToolTipIcon.Warning); return; }
                if (!SwitchTo(state.Mode, true)) Balloon(L.S("already"), ToolTipIcon.Info);
            }
            catch (Exception ex) { Program.Log("make default: " + ex); }
        }

        void CheckLowBattery(int b)
        {
            if (b >= 25) { warnedAt = 101; return; }          // charged again: re-arm
            if (!cfg.LowWarn) return;
            if (b <= 10 && warnedAt > 10) { warnedAt = 10; Balloon(L.F("crit", b), ToolTipIcon.Warning); }
            else if (b <= 20 && warnedAt > 20) { warnedAt = 20; Balloon(L.F("low", b), ToolTipIcon.Warning); }
        }

        string BatteryLine()
        {
            if (btBatt >= 0) return L.F("b_now", btBatt);
            if (cfg.LastBatt >= 0 && cfg.LastBattUtc > DateTime.MinValue)
            {
                TimeSpan age = DateTime.UtcNow - cfg.LastBattUtc;
                string line = age.TotalMinutes < 1 ? L.F("b_lastnow", cfg.LastBatt) : L.F("b_last", cfg.LastBatt, L.Age(age));
                return mode == Mode.Wired ? line + " · " + L.S("b_charging") : line;
            }
            return mode == Mode.Wired ? L.S("b_unknown") + " · " + L.S("b_charging") : L.S("b_unknown");
        }

        void RefreshUi()
        {
            miMode.Text = L.F("mode", L.ModeName(mode));
            miEq.Text = L.F("eq_menu", eq.On && eq.Active != null ? eq.Active.Name : L.S("eq_off"));
            miMicMute.Checked = cfg.MicMuted;
            miBatt.Text = BatteryLine();
            miBatt.ToolTipText = btBatt >= 0 ? null : L.S("b_hint");
            miAuto.Checked = cfg.AutoSwitch;
            miWarn.Checked = cfg.LowWarn;
            miStartup.Checked = IsStartup();
            miTr.Checked = cfg.Lang == "tr"; miEn.Checked = cfg.Lang == "en";

            string tip = "EVA · " + L.ModeName(mode) + " · " + BatteryLine().Replace("Pil: ", "").Replace("Battery: ", "");
            if (cfg.MicMuted) tip = "EVA · " + L.S("mic_tip_muted") + " · " + L.ModeName(mode);
            else if (HeadsetMuted) tip = "EVA · " + L.S("hs_tip") + " · " + L.ModeName(mode);
            tray.Text = tip.Length > 63 ? tip.Substring(0, 62) + "…" : tip;

            // Icon: headset in the connection's LED colour, battery bar underneath, red dot when muted.
            int batt = btBatt >= 0 ? btBatt : (mode == Mode.Dongle || mode == Mode.Wired) ? cfg.LastBatt : -1;
            int px = TrayIcons.SizeFor(tray);
            bool micOff = cfg.MicMuted || HeadsetMuted;
            string key = mode + "|" + batt + "|" + (btBatt >= 0) + "|" + micOff + "|" + px;
            if (key != iconKey)
            {
                iconKey = key;
                Icon old = tray.Icon;
                tray.Icon = TrayIcons.Draw(px, mode, batt, btBatt >= 0, mode == Mode.Wired, micOff);
                if (old != null) old.Dispose();
            }
        }

        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);

        /// After the window closes, give the memory it used back to Windows (the tray part needs little).
        static void TrimMemory()
        {
            try
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                EmptyWorkingSet(System.Diagnostics.Process.GetCurrentProcess().Handle);
            }
            catch { }
        }

        /// A Windows notification, or a message inside the window when it is open and in front.
        void Balloon(string text, ToolTipIcon icon)
        {
            if (win != null && win.Visible && win.WindowState != FormWindowState.Minimized && Form.ActiveForm == win)
                Toast(text, icon == ToolTipIcon.Warning ? "warn" : "info");
            else tray.ShowBalloonTip(4000, L.S("title"), text, icon);
        }

        static string StartupCommand { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }

        /// Keeps the "start with Windows" entry pointing at this copy of the program (it moved in v0.5).
        void FixStartupEntry()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    var v = k == null ? null : k.GetValue("EVAControl") as string;
                    if (v != null && v != StartupCommand) k.SetValue("EVAControl", StartupCommand);
                }
            }
            catch (Exception ex) { Program.Log("startup fix: " + ex.Message); }
        }

        bool IsStartup()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("EVAControl") != null;
        }

        void ToggleStartup()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k.GetValue("EVAControl") != null) k.DeleteValue("EVAControl");
                    else k.SetValue("EVAControl", StartupCommand);
                }
            }
            catch (Exception ex) { Program.Log("startup: " + ex.Message); }
            RefreshUi();
        }

        void Quit()
        {
            if (win != null) win.Close();
            try { mix.Restore(EvaOutputs()); } catch (Exception ex) { Program.Log("chatmix restore: " + ex.Message); }
            StopButtons();
            eq.ApplyNow();   // flush any pending change
            if (micApplyTimer.Enabled) { micApplyTimer.Stop(); EngineCfg.Write(cfg); }
            cfg.Save();
            timer.Stop();
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }
    }

    /// --dump: writes what the program sees to dump.txt (for troubleshooting), then exits.
    static class Diag
    {
        /// --sessions: lists the apps playing on EVA outputs and whether the balance counts them as chat (read-only).
        public static void Sessions()
        {
            var sb = new StringBuilder();
            var st = HeadsetState.Read();
            foreach (var e in new[] { st.DongleOut, st.WiredOut, st.BtOut })
                if (e != null && e.Active)
                {
                    sb.AppendLine(e.Name);
                    foreach (var line in ChatMix.Describe(e.Id)) sb.AppendLine("   " + line);
                }
            File.WriteAllText(Path.Combine(Program.DataDir, "sessions.txt"), sb.ToString(), Encoding.UTF8);
        }

        /// --mixformat: the output's shared-mode format and spatial state (read-only, silent).
        public static void MixFormat()
        {
            var st = HeadsetState.Read(); var o = st.OutFor(st.Mode); string res;
            try
            {
                var dev = Audio.Device(o.Id);
                Guid iid = typeof(IAudioClient).GUID; object ob; dev.Activate(ref iid, 23, IntPtr.Zero, out ob);
                var ac = (IAudioClient)ob; IntPtr f; ac.GetMixFormat(out f);
                int ch = Marshal.ReadInt16(f, 2), rate = Marshal.ReadInt32(f, 4), mask = Marshal.ReadInt16(f, 0) == unchecked((short)0xFFFE) ? Marshal.ReadInt32(f, 20) : 0;
                Marshal.FreeCoTaskMem(f); Marshal.ReleaseComObject(ac); Marshal.ReleaseComObject(dev);
                var i = Spatial.Read(o.Id);
                res = "mix " + ch + " ch " + rate + " Hz mask 0x" + mask.ToString("x") + "; spatial=" + (i.Name ?? "off") + "; " + Spatial.Probe(o.Id);
            }
            catch (Exception ex) { res = "error " + ex.Message; }
            File.WriteAllText(Path.Combine(Program.DataDir, "mixformat.txt"), res);
        }

        /// --spatial-set <format id | off>: developer check of Windows' spatial sound API, result in spatial.txt.
        public static void SpatialSet(string format)
        {
            var st = HeadsetState.Read(); var o = st.OutFor(st.Mode);
            string res;
            try
            {
                int r = Spatial.SetFormat(o.Id, format == "off" ? null : format);
                var i = Spatial.Read(o.Id);
                res = "set " + format + " -> " + r + "; now active=" + i.Active + " (" + i.Name + ")  engine: " + Spatial.Probe(o.Id);
            }
            catch (Exception ex) { res = "error " + ex.Message; }
            File.WriteAllText(Path.Combine(Program.DataDir, "spatial.txt"), res);
        }

        /// --icons: saves previews of the tray icon in every state to icons.png (for checking the design).
        public static void Icons()
        {
            var states = new (Mode m, int b, bool live, bool mute)[] {
                (Mode.Dongle, 80, false, false), (Mode.Dongle, -1, false, false), (Mode.Bluetooth, 64, true, false), (Mode.Bluetooth, 15, true, false),
                (Mode.Wired, 40, false, false), (Mode.None, -1, false, false), (Mode.Dongle, 80, false, true), (Mode.Bluetooth, 15, true, true) };
            int[] sizes = { 16, 20, 24, 32 };
            using (var sheet = new Bitmap(states.Length * 40 + 10, sizes.Length * 40 + 10))
            {
                using (var g = Graphics.FromImage(sheet))
                {
                    g.Clear(Color.FromArgb(32, 32, 32));
                    for (int i = 0; i < states.Length; i++)
                        for (int j = 0; j < sizes.Length; j++)
                            using (var ic = TrayIcons.Draw(sizes[j], states[i].m, states[i].b, states[i].live, states[i].m == Mode.Wired, states[i].mute))
                            using (var bmp = ic.ToBitmap())
                                g.DrawImageUnscaled(bmp, 10 + i * 40, 10 + j * 40);
                }
                sheet.Save(Path.Combine(Program.DataDir, "icons.png"));
            }
        }

        public static void Dump()
        {
            var sb = new StringBuilder();
            try
            {
                foreach (var e in Audio.List())
                {
                    if ((e.Name ?? "").IndexOf("EVA", StringComparison.OrdinalIgnoreCase) < 0 && (e.Iface ?? "").IndexOf("EVA", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    bool? d = e.Active && string.Equals(e.Enumerator, "USB", StringComparison.OrdinalIgnoreCase) ? Dev.IsDongle(e.InstanceId) : null;
                    sb.AppendLine((e.Render ? "OUT " : "MIC ") + (e.Active ? "active   " : "inactive ") + e.Name + " | " + e.Iface + " | " + e.Enumerator + " | " + e.InstanceId + " | dongle=" + (d.HasValue ? d.Value.ToString() : "?") + " | " + e.Id + (e.Active ? " | level=" + Audio.LevelText(e.Id) + " mute=" + Audio.GetMute(e.Id) : ""));
                }
                var s = HeadsetState.Read();
                sb.AppendLine("MODE = " + s.Mode);
                if (s.BtOut != null) sb.AppendLine("BT mac = " + Dev.MacFromInstance(s.BtOut.InstanceId) + "  battery = " + Dev.BluetoothBattery(Dev.MacFromInstance(s.BtOut.InstanceId)));
                sb.AppendLine("default out = " + Audio.DefaultId(true, 0));
                sb.AppendLine("default mic = " + Audio.DefaultId(false, 0));
                var cfg = Settings.Load();
                var store = EqStore.Load(cfg.Lang);
                EqProfile p = cfg.EqOn ? store.Find(cfg.EqProfile) : null;
                sb.AppendLine("--- engine.cfg that would be written (module installed: " + EngineCfg.Installed + ") ---");
                sb.Append(EngineCfg.Build(p, cfg));
            }
            catch (Exception ex) { sb.AppendLine("ERROR " + ex); }
            File.WriteAllText(Path.Combine(Program.DataDir, "dump.txt"), sb.ToString(), Encoding.UTF8);
        }
    }
}
