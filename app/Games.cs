// EVA Control - EQ profiles per game. While a listed game is running its profile is used; when it
// closes, your own choice comes back. Rules are kept in games.txt (one "program<TAB>profile" per line).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace EvaControl
{
    sealed class GameRule { public string Exe, Profile; }

    static class Games
    {
        static string FilePath { get { return Path.Combine(Program.DataDir, "games.txt"); } }

        public static List<GameRule> Load()
        {
            var list = new List<GameRule>();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        var parts = line.Split('\t');
                        if (parts.Length != 2) continue;
                        string exe = CleanExe(parts[0]), prof = parts[1].Trim();
                        if (exe != null && prof.Length > 0 && !list.Any(r => r.Exe == exe)) list.Add(new GameRule { Exe = exe, Profile = prof });
                    }
            }
            catch (Exception ex) { Program.Log("games load: " + ex.Message); }
            return list;
        }

        public static void Save(List<GameRule> rules)
        {
            try { File.WriteAllLines(FilePath, rules.Select(r => r.Exe + "\t" + r.Profile), Encoding.UTF8); }
            catch (Exception ex) { Program.Log("games save: " + ex.Message); }
        }

        /// "C:\Games\VALORANT.exe" or "valorant" -> "valorant" (process name, lower case), or null.
        public static string CleanExe(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = Path.GetFileName(s.Trim());
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
            s = new string(s.Where(c => !char.IsControl(c) && c != '\t').ToArray()).Trim().ToLowerInvariant();
            return s.Length == 0 || s.Length > 80 ? null : s;
        }

        /// Names of all running programs (lower case).
        public static HashSet<string> Running()
        {
            var set = new HashSet<string>();
            foreach (var p in Process.GetProcesses())
            {
                try { set.Add(p.ProcessName.ToLowerInvariant()); } catch { }
                p.Dispose();
            }
            return set;
        }

        /// Programs with a window right now (candidates for "add a game"), biggest first.
        public static List<KeyValuePair<string, string>> WindowedApps()
        {
            var res = new List<KeyValuePair<string, string>>();
            var seen = new HashSet<string>();
            int self = Environment.ProcessId;
            foreach (var p in Process.GetProcesses().OrderByDescending(x => { try { return x.WorkingSet64; } catch { return 0L; } }))
            {
                try
                {
                    if (p.Id == self || p.MainWindowHandle == IntPtr.Zero || string.IsNullOrEmpty(p.MainWindowTitle)) continue;
                    string n = p.ProcessName.ToLowerInvariant();
                    if (n == "explorer" || n == "applicationframehost" || n == "textinputhost" || n == "msedgewebview2" || !seen.Add(n)) continue;
                    res.Add(new KeyValuePair<string, string>(n, p.MainWindowTitle.Length > 60 ? p.MainWindowTitle.Substring(0, 60) + "…" : p.MainWindowTitle));
                }
                catch { }
                finally { p.Dispose(); }
                if (res.Count >= 30) break;
            }
            return res;
        }
    }
}
