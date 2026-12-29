using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;
using JadeUi;
using Microsoft.Win32;

namespace JadeCursor
{
    public class CompanionEntry
    {
        public string Id, Name, Version, Summary, Engine, Root;
        public bool Builtin, Installed;
    }

    public class CompanionSettings
    {
        public string Mode = "replace";
        public int Scale = 100;
        public string Hint = "on";
        public string HintColor = "default"; // default | custom | contrast
        public string HintOutline = "#FF3B30";
        public string HintFill = "#FFFFFF";
        public string Toy = "yarn";          // cat-cursor / paw: yarn | bird | paper | none
        public string Trail = "normal";      // little-fairy: short | normal | long
        public string HintShape = "default"; // default | ring | wand-a..d | star-a..d
        public string Coat = "black";        // cat-cursor coat: black|orange|calico|ragdoll|tabby|siamese|abyssinian|blue
        public bool PawSound = true;         // PawCursor 3D cats: sound on/off
        public bool PawYarn = true;          // PawCursor 3D cats: yarn ball on/off
    }

    public class CompanionStatus
    {
        public bool Running;
        public int Pid;
        public string Mode = "", Hint = "", State = "";
        public int Scale = 100;
        public bool HoldsCursor, Suspended;
        public double Fps = 0, WsMB = 0;
        public long Frames = 0, UptimeMs = 0;
        public DateTime Updated = DateTime.MinValue;

        public static CompanionStatus Read(string path)
        {
            var st = new CompanionStatus();
            try
            {
                if (!File.Exists(path)) return st;
                st.Updated = File.GetLastWriteTimeUtc(path);
                foreach (var raw in File.ReadAllLines(path))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                    switch (k)
                    {
                        case "pid": int.TryParse(v, out st.Pid); break;
                        case "mode": st.Mode = v; break;
                        case "hint": st.Hint = v; break;
                        case "state": st.State = v; break;
                        case "scale": int.TryParse(v, out st.Scale); break;
                        case "holdsCursor": st.HoldsCursor = v == "1"; break;
                        case "suspended": st.Suspended = v == "1"; break;
                        case "fps": double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out st.Fps); break;
                        case "wsMB": double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out st.WsMB); break;
                        case "frames": long.TryParse(v, out st.Frames); break;
                        case "uptimeMs": long.TryParse(v, out st.UptimeMs); break;
                    }
                }
            }
            catch { }
            return st;
        }
    }

    // Companion (光标替身) service: config, companion list, helper process supervision, guard cooperation.
    public static class Companion
    {
        public const string BuiltinId = "cat-cursor";
        public const string BuiltinName = "猫";
        public const string BuiltinVersion = "1.0.0";
        public const string BuiltinSummary = "从网页里跳出来的黑猫 · 原版引擎，追着你的鼠标玩";
        public static readonly string[] PawIds = { "paw-black", "paw-orange", "paw-white", "paw-calico", "paw-silver-tabby", "paw-mackerel", "paw-siamese", "paw-tuxedo", "paw-ragdoll", "paw-blue", "paw-golden", "paw-silver" };
        public static readonly string[] PawNames = { "黑猫", "橘猫", "白猫·灰心", "三花", "美短·银虎斑", "狸花", "暹罗猫", "奶牛猫", "布偶猫", "英短蓝猫", "金渐层", "银渐层" };
        public const string PawSummary = "PawCursor 3D 猫 · MIT · 实时 3D 毛绒渲染 + 音效 + 手势";
        public static bool IsPawId(string id) { if (string.IsNullOrEmpty(id)) return false; for (int i = 0; i < PawIds.Length; i++) if (string.Equals(PawIds[i], id, StringComparison.OrdinalIgnoreCase)) return true; return false; }
        public static int PawIndex(string id) { for (int i = 0; i < PawIds.Length; i++) if (string.Equals(PawIds[i], id, StringComparison.OrdinalIgnoreCase)) return i; return -1; }
        static Process proc;
        static string runningId;
        static bool stopping;
        static int crashCount;
        static DateTime crashWindowStart = DateTime.MinValue;

        static string CompReg { get { return @"Software\JadeCursor\Companion"; } }
        public static string HelperExe { get { return Path.Combine(Program.AppDir, "JadeCursorCompanion.exe"); } }
        public static string PawExe { get { return Path.Combine(Program.AppDir, "JadeCursorPaw.exe"); } }
        public static string PawLogFile { get { return Path.Combine(Program.AppDir, "paw-companion.log"); } }
        public static string StatusFile { get { return Path.Combine(Program.AppDir, "companion-status.txt"); } }
        public static string LogFile { get { return Path.Combine(Program.AppDir, "companion.log"); } }
        public static string TrayLogFile { get { return Path.Combine(Program.AppDir, "companion-tray.log"); } }
        public static bool HelperAvailable { get { return File.Exists(HelperExe); } }
        public static bool PawAvailable { get { return File.Exists(PawExe); } }
        public static bool AvailableFor(string id) { return IsPawId(id) ? PawAvailable : HelperAvailable; }

        static void Log(string s)
        {
            try { File.AppendAllText(TrayLogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + s + "\r\n", new UTF8Encoding(false)); } catch { }
        }

        public static bool Enabled
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(CompReg)) { object v = k != null ? k.GetValue("Enabled") : null; return v != null && Convert.ToInt32(v) != 0; } }
                catch { return false; }
            }
        }
        public static void WriteEnabled(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(CompReg)) k.SetValue("Enabled", on ? 1 : 0, RegistryValueKind.DWord);
        }
        public static string ReadActiveRaw()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(CompReg)) { return (k != null ? k.GetValue("Active") as string : null) ?? ""; } }
            catch { return ""; }
        }
        public static string ActiveId { get { string a = ReadActiveRaw(); return a.Length > 0 ? a : BuiltinId; } }
        public static void WriteActive(string id)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(CompReg)) k.SetValue("Active", id ?? "", RegistryValueKind.String);
        }

        public static CompanionSettings ReadSettings(string id)
        {
            var s = new CompanionSettings();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(CompReg + @"\Settings\" + id))
                {
                    if (k != null)
                    {
                        string m = (k.GetValue("Mode") as string ?? "").ToLowerInvariant();
                        if (m == "replace" || m == "follow") s.Mode = m;
                        object sc = k.GetValue("Scale");
                        if (sc != null) { int v = Convert.ToInt32(sc); if (v >= 50 && v <= 200) s.Scale = v; }
                        string h = (k.GetValue("HotspotHint") as string ?? "").ToLowerInvariant();
                        if (h == "off") s.Hint = "off";
                        else if (h == "on" || h == "auto" || h == "always") s.Hint = "on";
                        string hc = (k.GetValue("HintColor") as string ?? "").ToLowerInvariant();
                        if (hc == "default" || hc == "custom" || hc == "contrast") s.HintColor = hc;
                        string ho = (k.GetValue("HintOutline") as string ?? "").Trim();
                        if (IsHexColor(ho)) s.HintOutline = ho.ToUpperInvariant();
                        string hf = (k.GetValue("HintFill") as string ?? "").Trim();
                        if (IsHexColor(hf)) s.HintFill = hf.ToUpperInvariant();
                        object tv = k.GetValue("Prop_toy");
                        if (tv != null) s.Toy = NormalizeToyCsv(tv.ToString());
                        string tr = (k.GetValue("Prop_trail") as string ?? "").ToLowerInvariant();
                        if (tr == "short" || tr == "normal" || tr == "long") s.Trail = tr;
                        string hsh = (k.GetValue("HintShape") as string ?? "").ToLowerInvariant();
                        if (IsHintShape(hsh)) s.HintShape = hsh;
                        string ct = (k.GetValue("Prop_coat") as string ?? "").Trim().ToLowerInvariant();
                        if (IsCoat(ct)) s.Coat = ct;
                        object ps = k.GetValue("PawSound"); if (ps != null) s.PawSound = Convert.ToInt32(ps) != 0;
                        object py = k.GetValue("PawYarn"); if (py != null) s.PawYarn = Convert.ToInt32(py) != 0;
                    }
                }
            }
            catch { }
            if (IsPawId(id)) s.Mode = "follow";
            return s;
        }
        public static bool IsHintShape(string s)
        {
            return s == "default" || s == "ring" || s == "star";
        }
        public static bool IsCoat(string s)
        {
            return s == "black" || s == "orange" || s == "calico" || s == "ragdoll" || s == "tabby" || s == "siamese" || s == "abyssinian" || s == "blue";
        }
        public static string NormalizeCoat(string raw)
        {
            string c = (raw ?? "").Trim().ToLowerInvariant();
            return IsCoat(c) ? c : "black";
        }
        public static string NormalizeToyCsv(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "none";
            bool y = false, p = false, b = false, f = false;
            string[] parts = raw.ToLowerInvariant().Split(new char[] { ',', ';', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string s = parts[i].Trim();
                if (s == "yarn") y = true;
                else if (s == "paper") p = true;
                else if (s == "bird" || s == "mouse") b = true;
                else if (s == "butterfly" || s == "bfly") f = true;
            }
            var l = new List<string>();
            if (y) l.Add("yarn");
            if (p) l.Add("paper");
            if (b) l.Add("bird");
            if (f) l.Add("butterfly");
            return l.Count == 0 ? "none" : String.Join(",", l.ToArray());
        }
        public static bool ToyHas(string csv, string k)
        {
            string c = NormalizeToyCsv(csv);
            if (c == "none") return false;
            string[] a = c.Split(',');
            for (int i = 0; i < a.Length; i++) if (a[i] == k) return true;
            return false;
        }
        public static bool IsHexColor(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            string t = s[0] == '#' ? s.Substring(1) : s;
            if (t.Length != 6) return false;
            for (int i = 0; i < 6; i++) { char c = t[i]; bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'); if (!ok) return false; }
            return true;
        }
        public static void SaveSettings(string id, CompanionSettings s)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(CompReg + @"\Settings\" + id))
            {
                k.SetValue("Mode", IsPawId(id) || s.Mode == "follow" ? "follow" : "replace", RegistryValueKind.String);
                k.SetValue("Scale", Math.Max(50, Math.Min(200, s.Scale)), RegistryValueKind.DWord);
                k.SetValue("HotspotHint", s.Hint == "off" ? "off" : "on", RegistryValueKind.String);
                k.SetValue("HintColor", (s.HintColor == "custom" || s.HintColor == "contrast") ? s.HintColor : "default", RegistryValueKind.String);
                k.SetValue("HintOutline", IsHexColor(s.HintOutline) ? s.HintOutline : "#FF3B30", RegistryValueKind.String);
                k.SetValue("HintFill", IsHexColor(s.HintFill) ? s.HintFill : "#FFFFFF", RegistryValueKind.String);
                k.SetValue("Prop_toy", NormalizeToyCsv(s.Toy), RegistryValueKind.String);
                k.SetValue("Prop_trail", (s.Trail == "short" || s.Trail == "long") ? s.Trail : "normal", RegistryValueKind.String);
                k.SetValue("HintShape", IsHintShape(s.HintShape) ? s.HintShape : "default", RegistryValueKind.String);
                k.SetValue("Prop_coat", NormalizeCoat(s.Coat), RegistryValueKind.String);
                k.SetValue("PawSound", s.PawSound ? 1 : 0, RegistryValueKind.DWord);
                k.SetValue("PawYarn", s.PawYarn ? 1 : 0, RegistryValueKind.DWord);
            }
        }

        public static void EnsureBuiltinRegistered()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\JadeCursor\Companions\" + BuiltinId))
                {
                    k.SetValue("Name", BuiltinName, RegistryValueKind.String);
                    k.SetValue("Version", BuiltinVersion, RegistryValueKind.String);
                    k.SetValue("Summary", BuiltinSummary, RegistryValueKind.String);
                    k.SetValue("Engine", "js-original", RegistryValueKind.String);
                    k.SetValue("Builtin", 1, RegistryValueKind.DWord);
                }
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\JadeCursor\Companions\" + BuiltinId))
                {
                    // keep builtin name/summary fresh, preserve version (may be updated by store)
                    if (k != null)
                    {
                        try { k.SetValue("Name", BuiltinName, RegistryValueKind.String); k.SetValue("Summary", BuiltinSummary, RegistryValueKind.String); } catch { }
                    }
                }
                using (var k = Registry.CurrentUser.OpenSubKey(CompReg + @"\Settings\" + BuiltinId))
                {
                    if (k == null) SaveSettings(BuiltinId, new CompanionSettings());
                }
            }
            catch { }
        }

        public static List<CompanionEntry> List()
        {
            var res = new List<CompanionEntry>();
            var builtin = new CompanionEntry { Id = BuiltinId, Name = BuiltinName, Version = BuiltinVersion, Summary = BuiltinSummary, Engine = "js-original", Builtin = true, Installed = true, Root = "" };
            try
            {
                using (var bk = Registry.CurrentUser.OpenSubKey(@"Software\JadeCursor\Companions\" + BuiltinId))
                {
                    if (bk != null)
                    {
                        string v = bk.GetValue("Version") as string;
                        if (!string.IsNullOrEmpty(v)) builtin.Version = v;
                    }
                }
            }
            catch { }
            res.Add(builtin);
            try
            {
                using (var root = Registry.CurrentUser.OpenSubKey(@"Software\JadeCursor\Companions"))
                {
                    if (root != null)
                    {
                        foreach (var id in root.GetSubKeyNames())
                        {
                            if (string.Equals(id, BuiltinId, StringComparison.OrdinalIgnoreCase)) continue;
                            using (var k = root.OpenSubKey(id))
                            {
                                if (k == null) continue;
                                res.Add(new CompanionEntry
                                {
                                    Id = id,
                                    Name = (k.GetValue("Name") as string) ?? id,
                                    Version = (k.GetValue("Version") as string) ?? "1.0.0",
                                    Summary = (k.GetValue("Summary") as string) ?? "",
                                    Engine = (k.GetValue("Engine") as string) ?? "js-original",
                                    Builtin = false, Installed = true,
                                    Root = (k.GetValue("Root") as string) ?? ""
                                });
                            }
                        }
                    }
                }
            }
            catch { }
            for (int pi = 0; pi < PawIds.Length; pi++)
            {
                res.Add(new CompanionEntry { Id = PawIds[pi], Name = PawNames[pi], Version = "1.5.4", Summary = PawSummary, Engine = "paw-3d", Builtin = true, Installed = true, Root = "" });
            }
            return res;
        }

        public static CompanionEntry Find(string id)
        {
            foreach (var e in List()) if (string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public static bool IsRunning { get { try { return proc != null && !proc.HasExited; } catch { return false; } } }

        public static CompanionStatus ReadStatus()
        {
            var st = CompanionStatus.Read(StatusFile);
            try
            {
                bool alive = IsRunning;
                bool fresh = st.Updated != DateTime.MinValue && (DateTime.UtcNow - st.Updated).TotalSeconds < 4.0;
                if (!alive && st.Pid > 0 && fresh)
                {
                    try { var hp = Process.GetProcessById(st.Pid); alive = !hp.HasExited; } catch { }
                }
                st.Running = alive && fresh;
            }
            catch { }
            return st;
        }

        // True while the helper is running in replace mode and (assumed to be) holding hidden cursors.
        // GuardTick / OnSessionEvent / ApplySize skip cursor re-application while this is true.
        public static bool HoldsCursor
        {
            get
            {
                try
                {
                    if (previewActive) return true;
                    if (!Enabled) return false;
                    string id = ActiveId;
                    // Works across processes: prefer the helper's fresh status file; fall back to local process handle.
                    var st = CompanionStatus.Read(StatusFile);
                    bool fresh = st.Updated != DateTime.MinValue && (DateTime.UtcNow - st.Updated).TotalSeconds < 4.0;
                    bool alive = IsRunning;
                    if (!alive && st.Pid > 0)
                    {
                        try { var hp = Process.GetProcessById(st.Pid); alive = !hp.HasExited; } catch { }
                    }
                    if (!alive) return false;
                    if (fresh && st.HoldsCursor) return true;
                    if (!fresh && IsRunning)
                    {
                        if (string.Equals(id, BuiltinId, StringComparison.OrdinalIgnoreCase) || string.Equals(id, runningId, StringComparison.OrdinalIgnoreCase))
                            return ReadSettings(runningId ?? id).Mode == "replace";
                    }
                    return false;
                }
                catch { return false; }
            }
        }

        static bool previewActive;
        public static bool PreviewActive { get { return previewActive; } }
        // While the preview dialog is open the active companion is parked and the preview engine owns the cursor.
        public static void BeginPreview()
        {
            if (previewActive) return;
            previewActive = true;
            try
            {
                if (IsRunning) StopHelper(false);
                Program.ApplyDesiredForce();
            }
            catch { }
        }
        public static void EndPreview()
        {
            if (!previewActive) return;
            previewActive = false;
            try
            {
                Program.ApplyDesiredForce();
                if (Enabled && !IsRunning) StartActive();
            }
            catch { }
        }

        public static void Boot()
        {
            EnsureBuiltinRegistered();
            try
            {
                if (Enabled) StartActive();
            }
            catch (Exception ex) { Log("boot err " + ex.Message); }
        }

        public static bool StartActive()
        {
            string id = ActiveId;
            if (IsRunning)
            {
                if (string.Equals(runningId, id, StringComparison.OrdinalIgnoreCase)) return true;
                StopHelper(true);
            }
            bool paw = IsPawId(id);
            if (!AvailableFor(id)) { Log("helper missing: " + (paw ? PawExe : HelperExe)); return false; }
            try
            {
                try { if (File.Exists(StatusFile)) File.Delete(StatusFile); } catch { }
                string args;
                string exe;
                if (paw)
                {
                    var ps0 = ReadSettings(id);
                    exe = PawExe;
                    args = "--companion --coat " + PawIndex(id) + " --scale " + ps0.Scale + " --sound " + (ps0.PawSound ? "1" : "0") + " --toy " + (string.IsNullOrEmpty(ps0.Toy) ? "yarn" : ps0.Toy) + " --yarn " + (ps0.PawYarn ? "1" : "0") + " --reg-id " + id + " --owner-pid " + Process.GetCurrentProcess().Id + " --status \"" + StatusFile + "\" --log \"" + PawLogFile + "\"";
                }
                else
                {
                    exe = HelperExe;
                    args = "--reg-id " + id + " --watch-reg --owner-pid " + Process.GetCurrentProcess().Id + " --status \"" + StatusFile + "\" --log \"" + LogFile + "\"";
                }
                var psi = new ProcessStartInfo { FileName = exe, Arguments = args, WorkingDirectory = Program.AppDir, UseShellExecute = false, CreateNoWindow = true };
                stopping = false;
                var p = Process.Start(psi);
                if (p == null) return false;
                proc = p;
                runningId = id;
                try
                {
                    p.EnableRaisingEvents = true;
                    p.Exited += delegate { OnHelperExited(p); };
                }
                catch { }
                Log("helper started id=" + id + " pid=" + p.Id + " args=" + args);
                return true;
            }
            catch (Exception ex) { Log("start err " + ex.Message); return false; }
        }

        public static void StopHelper(bool restoreCursors)
        {
            var p = proc;
            string wasId = runningId;
            proc = null;
            runningId = null;
            if (p == null) return;
            stopping = true;
            try
            {
                // paw does not watch the registry Active key: stop it quickly; helper exits on its own (~0.5s poll)
                int waitMs = IsPawId(wasId) ? 120 : 900;
                if (!p.WaitForExit(waitMs))
                {
                    try { p.Kill(); } catch { }
                    try { p.WaitForExit(600); } catch { }
                }
            }
            catch { }
            stopping = false;
            Log("helper stopped");
            if (restoreCursors)
            {
                try { Program.ApplyDesired(); } catch { }
            }
        }

        static void OnHelperExited(Process p)
        {
            if (proc != p) return;
            bool byUs = stopping;
            proc = null;
            runningId = null;
            if (byUs) return;
            Net.Post(delegate
            {
                try
                {
                    int ec = -1; try { ec = p.ExitCode; } catch { }
                    Log("helper exited unexpectedly pid=" + p.Id + " exit=" + ec);
                    if (Enabled)
                    {
                        try { Program.ApplyDesired(); } catch { }
                        DateTime now = DateTime.UtcNow;
                        if ((now - crashWindowStart).TotalSeconds > 60) { crashWindowStart = now; crashCount = 0; }
                        crashCount++;
                        if (crashCount <= 3)
                        {
                            var t = new System.Windows.Forms.Timer();
                            t.Interval = 1200;
                            t.Tick += delegate
                            {
                                t.Stop(); t.Dispose();
                                if (Enabled && !IsRunning) StartActive();
                                try { Program.NotifyCompanionChanged(); } catch { }
                            };
                            t.Start();
                        }
                    }
                }
                catch { }
                try { Program.NotifyCompanionChanged(); } catch { }
            });
        }

        // Enable/disable companion. When disabling, helper notices registry Enabled=0 and exits gracefully
        // (restoring cursors itself); fallback kills + re-applies theme cursor.
        public static void SetEnabled(bool on)
        {
            if (on)
            {
                WriteEnabled(true);
                if (ReadActiveRaw().Length == 0) WriteActive(BuiltinId);
                StartActive();
            }
            else
            {
                WriteEnabled(false);
                if (IsRunning) StopHelper(true);
            }
        }

        // Single-active switching: selecting a companion enables it and replaces any other running one.
        // Common settings inherit from the previous active companion when the target has no settings yet.
        public static void SetActive(string id)
        {
            if (id == null || id.Length == 0) id = BuiltinId;
            string prev = ActiveId;
            if (!string.Equals(prev, id, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    bool targetHas = false;
                    using (var k = Registry.CurrentUser.OpenSubKey(CompReg + @"\Settings\" + id)) { targetHas = k != null; }
                    if (!targetHas)
                    {
                        var src = ReadSettings(prev);
                        var dst = new CompanionSettings();
                        dst.Mode = src.Mode; dst.Scale = src.Scale; dst.Hint = src.Hint;
                        dst.HintColor = src.HintColor; dst.HintOutline = src.HintOutline; dst.HintFill = src.HintFill;
                        dst.Coat = src.Coat;
                        if (IsPawId(id)) dst.Mode = "follow";
                        SaveSettings(id, dst);
                    }
                }
                catch { }
            }
            WriteActive(id);
            WriteEnabled(true);
            if (IsRunning && string.Equals(runningId, id, StringComparison.OrdinalIgnoreCase)) return;
            if (IsRunning) StopHelper(true);
            StartActive();
        }
        public static void RestartIfActive(string id)
        {
            try
            {
                if (!Enabled) return;
                if (!string.Equals(ActiveId, id, StringComparison.OrdinalIgnoreCase)) return;
                if (IsRunning) StopHelper(true);
                StartActive();
            }
            catch { }
        }

        public static bool Remove(string id)
        {
            if (string.IsNullOrEmpty(id) || string.Equals(id, BuiltinId, StringComparison.OrdinalIgnoreCase) || IsPawId(id)) return false;
            try
            {
                string rt = null;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\JadeCursor\Companions\" + id)) { if (k != null) rt = k.GetValue("Root") as string; }
                if (IsRunning && string.Equals(runningId, id, StringComparison.OrdinalIgnoreCase)) { WriteEnabled(false); StopHelper(true); }
                if (string.Equals(ActiveId, id, StringComparison.OrdinalIgnoreCase)) { WriteEnabled(false); WriteActive(""); }
                try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\JadeCursor\Companions\" + id, false); } catch { }
                try { Registry.CurrentUser.DeleteSubKeyTree(CompReg + @"\Settings\" + id, false); } catch { }
                if (!string.IsNullOrEmpty(rt) && Directory.Exists(rt)) Directory.Delete(rt, true);
                return true;
            }
            catch { return false; }
        }

        public static string StatusLine()
        {
            if (!Enabled) return "已关闭";
            if (!AvailableFor(ActiveId)) return "未找到引擎";
            var st = ReadStatus();
            if (!st.Running) return "未运行";
            string s = "运行中";
            if (st.Mode.Length > 0) s += " · " + (st.Mode == "replace" ? "replace" : "follow");
            if (st.State.Length > 0) s += " · " + st.State;
            if (st.Suspended) s += " · 已挂起";
            if (st.Fps > 0) s += " · " + st.Fps.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " fps";
            if (st.WsMB > 0) s += " · " + st.WsMB.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
            return s;
        }
    }

    // Companion list for the MainForm companion tab: rows with logo/badge/summary and explicit
    // [应用] / [更新] / [移除] actions; clicking the row opens the interactive preview.
    public class CompanionList : Control
    {
        public class Item
        {
            public CompanionEntry Entry;
            public bool Active;
            public bool Removable;
            public string UpdateTo;
        }
        List<Item> items = new List<Item>();
        int hover = -1, hoverBtn = 0; // hoverBtn: 0 none, 1 apply, 2 remove, 3 update
        int scroll;
        public event Action<int> ApplyRequested;
        public event Action<int> PreviewRequested;
        public event Action<int> RemoveRequested;
        public event Action<int> UpdateRequested;
        const float RowH = 92f, Gap = 10f, RightGutter = 12f;
        static readonly Color ChipGreen = Color.FromArgb(232, 21, 128, 61);
        static readonly Color ChipBlue = Color.FromArgb(232, 2, 132, 199);
        static readonly Color ChipSlate = Color.FromArgb(225, 71, 85, 105);

        public CompanionList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
        }
        public List<Item> ItemsSnapshot() { return new List<Item>(items); }
        public void SetItems(List<Item> list)
        {
            int oldCount = items.Count;
            items = list ?? new List<Item>();
            hover = -1; hoverBtn = 0;
            if (items.Count != oldCount) scroll = 0;
            Invalidate();
        }
        float ContentH { get { return items.Count <= 0 ? 0f : items.Count * RowH + (items.Count - 1) * Gap; } }
        float ViewH { get { return Height / Ui.S; } }
        RectangleF RowRect(int i) { return new RectangleF(0f, Ui.P(i * (RowH + Gap) - scroll), Width - Ui.P(RightGutter), Ui.P(RowH)); }
        RectangleF LogoRect(int i)
        {
            var r = RowRect(i);
            float d = Ui.P(60);
            return new RectangleF(r.X + Ui.P(16), r.Y + (r.Height - d) / 2f, d, d);
        }
        struct Btn { public int Kind; public string Label; public RectangleF R; }
        List<Btn> Buttons(int i)
        {
            var res = new List<Btn>();
            if (i < 0 || i >= items.Count) return res;
            var it = items[i];
            var r = RowRect(i);
            float w = 72f, h = 34f, gap = 8f;
            float y = r.Y / Ui.S + (RowH - h) / 2f;
            float x = (r.X + r.Width) / Ui.S - 14f - w;
            string mainLabel = it.Active ? "使用中" : "应用";
            res.Add(new Btn { Kind = 1, Label = mainLabel, R = Ui.R(x, y, w, h) });
            x -= gap + w;
            if (it.Removable)
            {
                if (!string.IsNullOrEmpty(it.UpdateTo))
                {
                    res.Add(new Btn { Kind = 3, Label = "更新", R = Ui.R(x, y, w, h) });
                    x -= gap + w;
                }
                res.Add(new Btn { Kind = 2, Label = "移除", R = Ui.R(x, y, 62f, h) });
            }
            return res;
        }
        int RowAt(int x, int y)
        {
            for (int i = 0; i < items.Count; i++) if (RowRect(i).Contains(x, y)) return i;
            return -1;
        }
        int ButtonAt(int i, int x, int y)
        {
            if (i < 0) return 0;
            foreach (var b in Buttons(i)) if (b.R.Contains(x, y)) return b.Kind;
            return 0;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int nh = RowAt(e.X, e.Y), nk = ButtonAt(nh, e.X, e.Y);
            if (nh != hover || nk != hoverBtn) { hover = nh; hoverBtn = nk; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; hoverBtn = 0; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            float max = Math.Max(0f, ContentH - ViewH);
            scroll = (int)Math.Max(0, Math.Min(max, scroll + (e.Delta > 0 ? -56 : 56)));
            hover = -1; hoverBtn = 0;
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = RowAt(e.X, e.Y);
            if (i < 0) return;
            int kind = ButtonAt(i, e.X, e.Y);
            if (kind == 1 && !items[i].Active) { if (ApplyRequested != null) ApplyRequested(i); return; }
            if (kind == 2) { if (RemoveRequested != null) RemoveRequested(i); return; }
            if (kind == 3) { if (UpdateRequested != null) UpdateRequested(i); return; }
            if (PreviewRequested != null) PreviewRequested(i);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            float max = Math.Max(0f, ContentH - ViewH);
            if (scroll > max) scroll = (int)max;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var r = RowRect(i);
                if (r.Bottom < 0 || r.Top > Height + 1) continue;
                bool hov = (hover == i);
                Ui.Glass(g, r, Ui.P(16), 16, hov || it.Active, false);
                if (it.Active) Ui.StrokeRound(g, r, Color.FromArgb(130, 52, 211, 153), Ui.P(16), Math.Max(1f, 1.2f * Ui.S));
                float rx = r.X / Ui.S, ry = r.Y / Ui.S, rw = r.Width / Ui.S;
                CompanionLogos.Draw(g, it.Entry, LogoRect(i), Ui.P(14));
                var btns = Buttons(i);
                float btnLeft = rx + rw - 12f;
                foreach (var b in btns) { float bx = b.R.X / Ui.S - 10f; if (bx < btnLeft) btnLeft = bx; }
                float tx = rx + 86, textW = Math.Max(60f, btnLeft - tx);
                Font nf = Ui.F(12.5f, true);
                Ui.Text(g, it.Entry.Name, nf, Color.White, Ui.R(tx, ry + 11, textW, 24), StringAlignment.Near, StringAlignment.Center, false);
                float chipX = tx + g.MeasureString(it.Entry.Name, nf).Width / Ui.S + 10;
                Font cf = Ui.F(9f, true);
                string chip; Color chipBg;
                if (string.Equals(it.Entry.Engine, "paw-3d", StringComparison.OrdinalIgnoreCase)) { chip = "3D"; chipBg = ChipBlue; }
                else if (it.Entry.Builtin) { chip = "内置"; chipBg = ChipGreen; }
                else { chip = "v" + it.Entry.Version; chipBg = ChipSlate; }
                if (chipX + Ui.ChipW(g, chip, cf) < tx + textW + 10)
                    Ui.Chip(g, chip, cf, Ui.P(chipX), Ui.P(ry + 14), chipBg, Color.White);
                Ui.Text(g, it.Entry.Summary ?? "", Ui.F(9.5f, false), Color.FromArgb(214, 226, 232, 240), Ui.R(tx, ry + 42, textW, 22), StringAlignment.Near, StringAlignment.Center, false);
                foreach (var b in btns)
                {
                    bool bh = (hover == i && hoverBtn == b.Kind);
                    float rad = Math.Min(Ui.P(11), b.R.Height / 2f);
                    if (b.Kind == 1)
                    {
                        if (it.Active)
                        {
                            Ui.FillRound(g, b.R, Color.FromArgb(48, 52, 211, 153), rad);
                            Ui.StrokeRound(g, b.R, Color.FromArgb(135, 52, 211, 153), rad, Math.Max(1f, Ui.S));
                            Ui.Text(g, b.Label, Ui.F(10f, true), Color.FromArgb(167, 243, 208), b.R, StringAlignment.Center);
                        }
                        else
                        {
                            Ui.FillRound(g, b.R, bh ? Color.FromArgb(110, 231, 183) : Color.FromArgb(52, 211, 153), rad);
                            Ui.Text(g, b.Label, Ui.F(10f, true), Ui.AccentText, b.R, StringAlignment.Center);
                        }
                    }
                    else if (b.Kind == 3)
                    {
                        if (bh) Ui.FillRound(g, b.R, Color.FromArgb(60, 245, 158, 11), rad);
                        else Ui.StrokeRound(g, b.R, Color.FromArgb(150, 245, 158, 11), rad, Math.Max(1f, Ui.S));
                        Ui.Text(g, b.Label, Ui.F(10f, true), bh ? Color.White : Color.FromArgb(253, 230, 138), b.R, StringAlignment.Center);
                    }
                    else
                    {
                        if (bh) Ui.FillRound(g, b.R, Color.FromArgb(190, 220, 38, 38), rad);
                        else Ui.StrokeRound(g, b.R, Color.FromArgb(80, 255, 255, 255), rad, Math.Max(1f, Ui.S));
                        Ui.Text(g, b.Label, Ui.F(10f, true), bh ? Color.White : Color.FromArgb(238, 226, 232, 240), b.R, StringAlignment.Center);
                    }
                }
            }
            if (max > 0.5f)
            {
                float sbH = Math.Max(Ui.P(28), (Height - Ui.P(8)) * (ViewH / ContentH));
                float sbY = Ui.P(4) + (Height - Ui.P(8) - sbH) * (scroll / max);
                Ui.FillRound(g, new RectangleF(Width - Ui.P(9), sbY, Ui.P(5), sbH), Color.FromArgb(120, 255, 255, 255), Ui.P(2.5f));
            }
        }
    }
}

