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
        public string Toy = "yarn";          // cat-cursor: yarn | mouse | paper | none
        public string Trail = "normal";      // little-fairy: short | normal | long
        public string HintShape = "default"; // default | ring | wand-a..d | star-a..d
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
                        string t = (k.GetValue("Prop_toy") as string ?? "").ToLowerInvariant();
                        if (t == "yarn" || t == "mouse" || t == "paper" || t == "none") s.Toy = t;
                        string tr = (k.GetValue("Prop_trail") as string ?? "").ToLowerInvariant();
                        if (tr == "short" || tr == "normal" || tr == "long") s.Trail = tr;
                        string hsh = (k.GetValue("HintShape") as string ?? "").ToLowerInvariant();
                        if (IsHintShape(hsh)) s.HintShape = hsh;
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
            return s == "default" || s == "ring" || s == "wand" || s == "wand-a" || s == "wand-b" || s == "wand-c" || s == "wand-d" || s == "star-a" || s == "star-b" || s == "star-c" || s == "star-d";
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
                k.SetValue("Prop_toy", (s.Toy == "mouse" || s.Toy == "paper" || s.Toy == "none") ? s.Toy : "yarn", RegistryValueKind.String);
                k.SetValue("Prop_trail", (s.Trail == "short" || s.Trail == "long") ? s.Trail : "normal", RegistryValueKind.String);
                k.SetValue("HintShape", IsHintShape(s.HintShape) ? s.HintShape : "default", RegistryValueKind.String);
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
            for (int pi = 0; pi < PawIds.Length; pi++)
            {
                res.Add(new CompanionEntry { Id = PawIds[pi], Name = PawNames[pi], Version = "1.5.4", Summary = PawSummary, Engine = "paw-3d", Builtin = true, Installed = true, Root = "" });
            }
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
                    args = "--companion --coat " + PawIndex(id) + " --scale " + ps0.Scale + " --sound " + (ps0.PawSound ? "1" : "0") + " --yarn " + (ps0.PawYarn ? "1" : "0") + " --reg-id " + id + " --owner-pid " + Process.GetCurrentProcess().Id + " --status \"" + StatusFile + "\" --log \"" + PawLogFile + "\"";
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
                Log("helper started id=" + id + " pid=" + p.Id);
                return true;
            }
            catch (Exception ex) { Log("start err " + ex.Message); return false; }
        }

        public static void StopHelper(bool restoreCursors)
        {
            var p = proc;
            proc = null;
            runningId = null;
            if (p == null) return;
            stopping = true;
            try
            {
                if (!p.WaitForExit(2200))
                {
                    try { p.Kill(); } catch { }
                    try { p.WaitForExit(800); } catch { }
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
                    Log("helper exited unexpectedly");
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

    // Companion list control for the MainForm companion tab (rows with badge/summary + explicit [应用] button;
    // the bottom-left "启用光标替身" toggle stays as the global on/off master switch).
    public class CompanionList : Control
    {
        public class Item
        {
            public CompanionEntry Entry;
            public bool Active;
        }
        List<Item> items = new List<Item>();
        int hover = -1, hoverBtn = 0; // hoverBtn 1 = apply button
        int scroll;
        public event Action<int> ApplyRequested;
        public event Action<int> PreviewRequested;
        const float RowH = 96f, Gap = 10f, RightGutter = 14f;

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
            items = list ?? new List<Item>();
            hover = -1; hoverBtn = 0;
            scroll = 0;
            Invalidate();
        }
        float ContentH { get { return items.Count <= 0 ? 0f : items.Count * RowH + (items.Count - 1) * Gap; } }
        float ViewH { get { return Height / Ui.S; } }
        RectangleF RowRect(int i) { return new RectangleF(0f, Ui.P(i * (RowH + Gap) - scroll), Width - Ui.P(RightGutter), Ui.P(RowH)); }
        RectangleF LogoRect(int i)
        {
            var r = RowRect(i);
            float d = Ui.P(64);
            return new RectangleF(r.X + Ui.P(18), r.Y + (r.Height - d) / 2f, d, d);
        }
        RectangleF ApplyRect(int i)
        {
            var r = RowRect(i);
            float w = Ui.P(88), h = Ui.P(38);
            return new RectangleF(r.Right - w - Ui.P(18), r.Y + (r.Height - h) / 2f, w, h);
        }
        int RowAt(int x, int y)
        {
            for (int i = 0; i < items.Count; i++) if (RowRect(i).Contains(x, y)) return i;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int nh = RowAt(e.X, e.Y), nk = 0;
            if (nh >= 0 && !items[nh].Active && ApplyRect(nh).Contains(e.Location)) nk = 1;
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
            if (!items[i].Active && ApplyRect(i).Contains(e.Location))
            {
                if (ApplyRequested != null) ApplyRequested(i);
            }
            else
            {
                if (PreviewRequested != null) PreviewRequested(i);
            }
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            float max = Math.Max(0f, ContentH - ViewH);
            if (scroll > max) scroll = (int)max;
            float rowW = (Width - Ui.P(RightGutter)) / Ui.S;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var r = RowRect(i);
                if (r.Bottom < 0 || r.Top > Height + 1) continue;
                bool hov = (hover == i);
                Ui.Glass(g, r, Ui.P(16), 16, hov || it.Active, false);
                if (it.Active) Ui.StrokeRound(g, r, Color.FromArgb(130, 52, 211, 153), Ui.P(16), Math.Max(1f, 1.2f * Ui.S));
                float rx = r.X / Ui.S, ry = r.Y / Ui.S;
                CompanionLogos.Draw(g, it.Entry, LogoRect(i), Ui.P(14));
                float tx = rx + 98;
                Ui.Text(g, it.Entry.Name, Ui.F(12.5f, true), Color.White, Ui.R(tx, ry + 13, rowW - 98 - 130, 26), StringAlignment.Near, StringAlignment.Center, false);
                float chipX = tx + Ui.Measure(g, it.Entry.Name, Ui.F(12.5f, true)).Width / Ui.S + 10;
                Font cf = Ui.F(9f, false);
                if (string.Equals(it.Entry.Engine, "paw-3d", StringComparison.OrdinalIgnoreCase))
                    Ui.Chip(g, "3D", cf, Ui.P(chipX), Ui.P(ry + 16), Color.FromArgb(56, 56, 189, 248), Color.FromArgb(186, 230, 253));
                else if (it.Entry.Builtin)
                    Ui.Chip(g, "内置", cf, Ui.P(chipX), Ui.P(ry + 16), Color.FromArgb(60, 52, 211, 153), Color.FromArgb(167, 243, 208));
                else
                    Ui.Chip(g, "v" + it.Entry.Version, cf, Ui.P(chipX), Ui.P(ry + 16), Color.FromArgb(56, 56, 189, 248), Color.FromArgb(186, 230, 253));
                Ui.Text(g, it.Entry.Summary ?? "", Ui.F(9.5f, false), Ui.TextMid, Ui.R(tx, ry + 46, rowW - 98 - 130, 24), StringAlignment.Near, StringAlignment.Center, false);
                var br = ApplyRect(i);
                float rad = Math.Min(Ui.P(12), br.Height / 2f);
                if (it.Active)
                {
                    Ui.FillRound(g, br, Color.FromArgb(48, 52, 211, 153), rad);
                    Ui.StrokeRound(g, br, Color.FromArgb(135, 52, 211, 153), rad, Math.Max(1f, Ui.S));
                    Ui.Text(g, "使用中", Ui.F(10f, true), Color.FromArgb(167, 243, 208), br, StringAlignment.Center);
                }
                else
                {
                    bool bh = (hoverBtn == 1 && hover == i);
                    Ui.FillRound(g, br, bh ? Color.FromArgb(110, 231, 183) : Color.FromArgb(52, 211, 153), rad);
                    Ui.Text(g, "应用", Ui.F(10.5f, true), Ui.AccentText, br, StringAlignment.Center);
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
