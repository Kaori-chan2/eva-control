// EVA Control - EQ profiles: built-in presets and the user's own, stored in profiles.txt.
// Windows-side sound processing only; nothing is sent to the headset.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace EvaControl
{
    class EqProfile
    {
        public static readonly int[] Freqs = { 31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };

        public string Name;
        public string BuiltIn;                 // id of the built-in preset (null = user profile)
        public double[] Bands = new double[10];// dB, -12..+12
        public double Bass, Mid, Treble;       // dB, -12..+12 (simple controls, added on top of bands)
        public int Balance;                    // -100 (left) .. +100 (right)
        public double Preamp;                  // dB, user offset
        public bool AutoProtect = true;        // lower volume automatically when boosting, to avoid distortion

        public EqProfile Clone(string newName)
        {
            var p = (EqProfile)MemberwiseClone();
            p.Bands = (double[])Bands.Clone();
            p.Name = newName; p.BuiltIn = null;
            return p;
        }

        public void CopyValuesFrom(EqProfile o)
        {
            Bands = (double[])o.Bands.Clone(); Bass = o.Bass; Mid = o.Mid; Treble = o.Treble;
            Balance = o.Balance; Preamp = o.Preamp; AutoProtect = o.AutoProtect;
        }

        /// Highest boost anywhere (rough, conservative) - used for automatic clipping protection.
        public double MaxBoost()
        {
            double b = Bands.Max();
            double simple = Math.Max(0, Math.Max(Bass, Math.Max(Mid, Treble)));
            return Math.Max(0, b + simple);
        }

        public double EffectivePreamp() { return Preamp - (AutoProtect ? MaxBoost() : 0); }
    }

    static class Presets
    {
        // id -> (Turkish name, English name, 10 bands: 31 62 125 250 500 1k 2k 4k 8k 16k Hz)
        // Designed from published listening research, not copied from any brand:
        //  * music: Harman listener-preference work - a warm bass shelf (the 105 Hz shelf convention),
        //    a small dip at 200-500 Hz against boominess, a neutral midrange and a gentle treble lift;
        //  * game / fps: footsteps and reloads sit around 1-4 kHz, explosions and engines below 250 Hz,
        //    so FPS trims the low end and lifts 2-4 kHz while keeping 8 kHz calm (no harsh "s" sounds).
        // Automatic level protection keeps every preset free of distortion.
        static readonly object[][] Table =
        {
            new object[] { "game",   "Oyun",              "Game",              new double[] {  2,  1.5, 0, -1.5, -0.5,  0,  1.5, 2.5, 1.5, 1   } },
            new object[] { "music",  "Müzik",             "Music",             new double[] {  4,  4,  2.5, -0.5, -0.5, 0,  0.5, 1,   0.5, 1.5 } },
            new object[] { "music2", "Müzik (enerjik)",   "Music (energetic)", new double[] {  6,  5,  3,    0,   -1.5, -1, 0,   2,   3,   3   } },
            new object[] { "fps",    "FPS (ayak sesleri)","FPS (footsteps)",   new double[] { -4, -3.5, -2.5, -2, -0.5,  1,  3,   4.5, 2,   0   } },
            new object[] { "movie",  "Film",              "Movie",             new double[] {  4,  3,  1,   -1,    0,    1,  2,   1.5, 1,   1   } },
            new object[] { "bass",   "Bas güçlendirme",   "Bass boost",        new double[] {  7,  6,  4,    1.5,  0,    0,  0,   0,   0,   0   } },
            new object[] { "voice",  "Konuşma / Podcast", "Voice / Podcast",   new double[] { -5, -4, -2,    0,    1,  2.5,  3,   2,   0,  -1   } },
            new object[] { "flat",   "Düz (sıfır)",       "Flat (zero)",       new double[] {  0,  0,  0,    0,    0,    0,  0,   0,   0,   0   } },
        };

        // Values of earlier versions: a built-in profile still exactly on these was never edited,
        // so it may move to the improved values above.
        static readonly Dictionary<string, double[][]> Old = new Dictionary<string, double[][]>
        {
            { "game",  new[] { new double[] {  1,  1,  0, -1,  0,  1,  2,  3,  2,  1 } } },
            { "music", new[] { new double[] {  3,  3,  2,  0, -1,  0,  1,  2,  2,  2 } } },
            { "fps",   new[] { new double[] { -3, -3, -2, -1,  0,  2,  4,  5,  3,  1 } } },
            { "movie", new[] { new double[] {  3,  2,  1,  0,  0,  1,  2,  1,  1,  1 } } },
            { "bass",  new[] { new double[] {  6,  5,  4,  2,  0,  0,  0,  0,  0,  0 } } },
            { "voice", new[] { new double[] { -4, -3, -1,  0,  1,  3,  3,  2,  0, -1 } } },
        };

        /// Moves an unedited built-in profile to the current preset values (keeps the user's level and balance).
        public static bool Upgrade(EqProfile p)
        {
            double[][] olds;
            if (p.BuiltIn == null || !Old.TryGetValue(p.BuiltIn, out olds)) return false;
            if (p.Bass != 0 || p.Mid != 0 || p.Treble != 0) return false;
            foreach (var o in olds)
                if (o.SequenceEqual(p.Bands))
                {
                    var now = Create(p.BuiltIn, "en");
                    if (now == null) return false;
                    p.Bands = now.Bands;
                    return true;
                }
            return false;
        }

        public static IEnumerable<string> Ids { get { return Table.Select(r => (string)r[0]); } }

        public static string NameOf(string id, string lang)
        {
            foreach (var r in Table) if ((string)r[0] == id) return (string)r[lang == "en" ? 2 : 1];
            return id;
        }

        public static EqProfile Create(string id, string lang)
        {
            foreach (var r in Table)
                if ((string)r[0] == id)
                    return new EqProfile { Name = (string)r[lang == "en" ? 2 : 1], BuiltIn = id, Bands = (double[])((double[])r[3]).Clone() };
            return null;
        }
    }

    class EqStore
    {
        public List<EqProfile> Profiles = new List<EqProfile>();
        static string FilePath { get { return Path.Combine(Program.DataDir, "profiles.txt"); } }

        static string D(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        static double P(string s) { double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0; }

        public static EqStore Load(string lang, bool fresh = false)
        {
            var st = new EqStore();
            try { if (!fresh && File.Exists(FilePath)) st.Profiles = Parse(File.ReadAllLines(FilePath, Encoding.UTF8)); }
            catch (Exception ex) { Program.Log("profiles load: " + ex.Message); }
            bool upgraded = false;
            foreach (var p in st.Profiles) upgraded |= Presets.Upgrade(p);
            if (upgraded) st.Save();
            // Make sure every built-in preset exists (first run, or a new preset added in an update).
            foreach (var id in Presets.Ids)
                if (!st.Profiles.Any(p => p.BuiltIn == id))
                {
                    var np = Presets.Create(id, lang);
                    np.Name = st.UniqueName(np.Name);         // never clash with a profile the user named the same
                    st.Profiles.Insert(Math.Min(st.Profiles.Count, Presets.Ids.ToList().IndexOf(id)), np);
                }
            return st;
        }

        public static List<EqProfile> Parse(IEnumerable<string> lines)
        {
            var list = new List<EqProfile>(); EqProfile cur = null;
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line == "[Profile]") { cur = new EqProfile(); list.Add(cur); continue; }
                if (cur == null) continue;
                int eq = line.IndexOf('='); if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "name": cur.Name = v; break;
                    case "builtin": cur.BuiltIn = v.Length > 0 ? v : null; break;
                    case "bands":
                        var parts = v.Split(',');
                        for (int i = 0; i < 10 && i < parts.Length; i++) cur.Bands[i] = Clamp(P(parts[i]), -12, 12);
                        break;
                    case "bass": cur.Bass = Clamp(P(v), -12, 12); break;
                    case "mid": cur.Mid = Clamp(P(v), -12, 12); break;
                    case "treble": cur.Treble = Clamp(P(v), -12, 12); break;
                    case "balance": cur.Balance = (int)Clamp(P(v), -100, 100); break;
                    case "preamp": cur.Preamp = Clamp(P(v), -20, 6); break;
                    case "autoprotect": cur.AutoProtect = v != "0"; break;
                }
            }
            list.RemoveAll(p => string.IsNullOrEmpty(p.Name));
            return list;
        }

        static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }

        public static string Serialize(IEnumerable<EqProfile> profiles, bool keepBuiltIn)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# EVA Control EQ profiles");
            foreach (var p in profiles)
            {
                sb.AppendLine("[Profile]");
                sb.AppendLine("name=" + p.Name);
                if (keepBuiltIn && p.BuiltIn != null) sb.AppendLine("builtin=" + p.BuiltIn);
                sb.AppendLine("bands=" + string.Join(",", p.Bands.Select(D)));
                sb.AppendLine("bass=" + D(p.Bass)); sb.AppendLine("mid=" + D(p.Mid)); sb.AppendLine("treble=" + D(p.Treble));
                sb.AppendLine("balance=" + p.Balance.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("preamp=" + D(p.Preamp));
                sb.AppendLine("autoprotect=" + (p.AutoProtect ? "1" : "0"));
                sb.AppendLine();
            }
            return sb.ToString();
        }

        public void Save()
        {
            try { File.WriteAllText(FilePath, Serialize(Profiles, true), Encoding.UTF8); }
            catch (Exception ex) { Program.Log("profiles save: " + ex.Message); }
        }

        public EqProfile Find(string name) { return Profiles.FirstOrDefault(p => p.Name == name); }

        public string UniqueName(string baseName)
        {
            if (Find(baseName) == null) return baseName;
            for (int i = 2; ; i++) { string n = baseName + " (" + i + ")"; if (Find(n) == null) return n; }
        }
    }
}
