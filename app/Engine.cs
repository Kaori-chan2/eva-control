// EVA Control - writes the settings file read by our own sound module (EvaApo.dll):
//   C:\ProgramData\EVAControl\engine.cfg
// The file is only written when the module's installer has created that folder.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace EvaControl
{
    static class EngineCfg
    {
        public static Func<EqProfile> CurrentEq = () => null;   // set by the tray app: active profile, or null when EQ is off

        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "EVAControl"); } }
        public static bool Installed { get { return Directory.Exists(Dir); } }

        const string ClsidSfx = "{02F5C086-7942-4A7A-83AA-4BD45831976F}", ClsidEfx = "{90D0C079-45C2-4578-86C9-1F3875029204}";

        /// Is our sound module set on this endpoint? (Reads Windows' audio effect settings; read-only.)
        public static bool OnEndpoint(Endpoint e)
        {
            if (e == null || e.Id == null) return false;
            try
            {
                string flow = e.Render ? "Render" : "Capture", guid = GuidOf(e.Id);
                using (var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64)
                    .OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\" + flow + "\\" + guid + @"\FxProperties"))
                {
                    var v = k == null ? null : k.GetValue(e.Render ? "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},5" : "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},7") as string;
                    return v != null && string.Equals(v, e.Render ? ClsidSfx : ClsidEfx, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { return false; }
        }

        /// The setup script and module that ship next to the program (installer and portable versions).
        public static string SetupScript { get { return Path.Combine(AppContext.BaseDirectory, "engine", "eva-engine-setup.ps1"); } }
        public static string ModuleFile { get { return Path.Combine(AppContext.BaseDirectory, "engine", "EvaApo.dll"); } }

        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static string GuidOf(string endpointId) { int i = endpointId.LastIndexOf('{'); return i >= 0 ? endpointId.Substring(i).ToLowerInvariant() : endpointId; }

        static List<string> EvaGuids(bool render)
        {
            var res = new List<string>();
            foreach (var e in Audio.List())
            {
                if (e.Render != render) continue;
                if (((e.Name ?? "") + "|" + (e.Iface ?? "")).IndexOf("EVA", StringComparison.OrdinalIgnoreCase) < 0) continue;
                res.Add(GuidOf(e.Id));
            }
            return res;
        }

        /// Volume limit level -> ceiling in dBFS.
        public static double LimitDb(int level) { return level >= 3 ? -16 : level == 2 ? -11 : -6; }

        public static string Build(EqProfile p, Settings c)
        {
            var sb = new StringBuilder();
            sb.Append("# EVA Control engine settings - written by the app, read live by EvaApo.dll\r\n");

            sb.Append("[output]\r\nstage=sfx\r\n");
            sb.Append("devices=" + string.Join(";", EvaGuids(true)) + "\r\n");
            bool output = p != null || c.OutLimit > 0;
            sb.Append("enabled=" + (output ? "1" : "0") + "\r\n");
            if (p != null)
            {
                sb.Append("preamp=" + N(p.EffectivePreamp()) + "\r\n");
                sb.Append("balance=" + p.Balance.ToString(CultureInfo.InvariantCulture) + "\r\n");
                for (int i = 0; i < 10; i++)
                    if (p.Bands[i] != 0) sb.Append("filter=p " + EqProfile.Freqs[i].ToString(CultureInfo.InvariantCulture) + " " + N(p.Bands[i]) + " 1.41\r\n");
                if (p.Bass != 0) sb.Append("filter=l 105 " + N(p.Bass) + " 0.707\r\n");
                if (p.Mid != 0) sb.Append("filter=p 1000 " + N(p.Mid) + " 0.7\r\n");
                if (p.Treble != 0) sb.Append("filter=h 8000 " + N(p.Treble) + " 0.707\r\n");
            }
            // Limiter: EQ boosts never crackle (-0.3 dBFS); the volume limit caps loud sounds lower, quiet ones stay.
            if (output) sb.Append("limiter=" + N(c.OutLimit > 0 ? LimitDb(c.OutLimit) : -0.3) + "\r\n");

            bool mic = c.MicOn && (c.MicBoost != 0 || c.MicLowCut != 0 || c.MicBass != 0 || c.MicPresence != 0 || c.MicTreble != 0 || c.MicGate != 0 || c.MicDenoise);
            sb.Append("[mic]\r\nstage=efx\r\n");
            sb.Append("devices=" + string.Join(";", EvaGuids(false)) + "\r\n");
            sb.Append("enabled=" + (mic ? "1" : "0") + "\r\n");
            if (mic)
            {
                sb.Append("preamp=" + N(c.MicBoost) + "\r\n");
                if (c.MicLowCut > 0) sb.Append("filter=H " + c.MicLowCut.ToString(CultureInfo.InvariantCulture) + " 0 0.707\r\n");
                if (c.MicBass != 0) sb.Append("filter=l 180 " + N(c.MicBass) + " 0.707\r\n");
                if (c.MicPresence != 0)
                {
                    // Clarity, studio-vocal style: one slider moves three gentle filters together instead of one
                    // sharp 3 kHz spike (which sounds nasal and harsh):
                    //   less "boxy" 300 Hz, a broad lift where speech is understood (3.5 kHz), and a soft "air" shelf.
                    double k = c.MicPresence / 12.0;
                    if (k > 0)
                    {
                        sb.Append("filter=p 300 " + N(-5 * k) + " 1.0\r\n");
                        sb.Append("filter=p 3500 " + N(6 * k) + " 0.7\r\n");
                        sb.Append("filter=h 10000 " + N(4 * k) + " 0.707\r\n");
                    }
                    else sb.Append("filter=p 3000 " + N(6 * k) + " 0.8\r\n");    // below zero: softer, warmer voice
                }
                if (c.MicTreble != 0) sb.Append("filter=h 7000 " + N(c.MicTreble) + " 0.707\r\n");
                if (c.MicDenoise) sb.Append("denoise=1\r\n");       // AI noise suppression (+10 ms on the mic only)
                if (c.MicGate > 0) sb.Append("gate=" + N(MicPresets.GateDb(c.MicGate)) + "\r\n");
                sb.Append("limiter=-1\r\n");     // boost + shouting never crackles
            }
            return sb.ToString();
        }

        /// Writes atomically (temp file + replace) so the module never reads a half-written file.
        public static void Write(Settings c)
        {
            try
            {
                if (!Installed) return;
                string path = Path.Combine(Dir, "engine.cfg"), tmp = path + ".tmp";
                File.WriteAllText(tmp, Build(CurrentEq(), c), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            catch (Exception ex) { Program.Log("engine cfg: " + ex.Message); }
        }
    }
}
