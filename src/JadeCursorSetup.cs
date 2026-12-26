using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using JadeUi;
using Microsoft.Win32;

namespace JadeCursorSetup
{
    // Metadata of the theme package this installer sits in (theme.json next to the exe).
    public class ThemeInfo
    {
        public string Name = "";
        public string Identifier = "";
        public string Slug = "";
        public string Version = "";
        public string InstallRootName = "";
        public string SchemeName = "";
        public List<KeyValuePair<string, string>> Roles = new List<KeyValuePair<string, string>>();
        public string RoleFile(string role)
        {
            foreach (var kv in Roles) if (kv.Key == role) return kv.Value;
            return null;
        }
    }

    // Generic installer / uninstaller for ANY cursor theme package that ships a theme.json.
    // Multiple theme packages can be installed side by side; they share one 光标管家 (JadeCursorTray)
    // and one original-cursor backup (%LOCALAPPDATA%\JadeCursor\backup-original.json).
    static class Program
    {
        public static readonly string[] RoleOrder = { "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person" };
        public static readonly int[] Sizes = { 32, 48, 64, 80, 96, 112, 128, 144, 160, 176, 192, 208, 224, 240, 256 };
        public static readonly Dictionary<int, string> SizeLabels = new Dictionary<int, string> {
            {32, "原始"}, {48, "48"}, {64, "小"}, {80, "80"}, {96, "中"}, {112, "112"}, {128, "大"},
            {144, "144"}, {160, "160"}, {176, "176"}, {192, "192"}, {208, "208"}, {224, "224"}, {240, "240"}, {256, "256"}
        };
        public const string CfgKey = @"Software\JadeCursor";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\JadeCursor";
        public const string RunName = "JadeCursor";
        public const string TrayAppName = "光标管家";
        public const string WizardTitle = "光标管家 · 主题安装向导";
        public const string SoftwareVersion = "4.8.0";
        public const string ShortcutName = "光标管家";
        public static string DesktopLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutName + ".lnk"); } }
        public static string StartMenuLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ShortcutName + ".lnk"); } }
        const string LegacyRootPrefix = "MousePointerTheme-";

        public static string PackageDir = AppDomain.CurrentDomain.BaseDirectory;
        public static string AppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JadeCursor");
        public static string TrayExePath = Path.Combine(AppDir, "JadeCursorTray.exe");
        public static string SetupExePath = Path.Combine(AppDir, "JadeCursorSetup.exe");
        public static string BackupPath = Path.Combine(AppDir, "backup-original.json");
        public static ThemeInfo Pack = null;   // null if this dir is not a theme package (e.g. installed copy)

        static string CliLogPath = null;

        [STAThread]
        static void Main(string[] args)
        {
            Pack = LoadThemeInfo(PackageDir);
            if (Has(args, "--selfupdate"))
            {
                int sli = IndexOf(args, "--logfile");
                if (sli >= 0 && sli + 1 < args.Length) CliLogPath = args[sli + 1];
                bool okSelf = DoSelfUpdate(CliLog);
                Environment.Exit(okSelf ? 0 : 1);
            }
            bool quiet = Has(args, "--quiet");
            bool yes = Has(args, "--yes");
            bool uninstallRun = Has(args, "--uninstall-run");
            bool uninstall = Has(args, "--uninstall") || uninstallRun;
            int logIdx = IndexOf(args, "--logfile");
            if (logIdx >= 0 && logIdx + 1 < args.Length) CliLogPath = args[logIdx + 1];

            int stIdx = IndexOf(args, "--status");
            if (stIdx >= 0)
            {
                string f = (stIdx + 1 < args.Length && !args[stIdx + 1].StartsWith("--")) ? args[stIdx + 1] : null;
                WriteStatus(f);
                return;
            }

            if (quiet)
            {
                if (uninstall)
                {
                    if (!uninstallRun && IsRunningFromAppDir())
                    {
                        RelaunchFromTemp("--uninstall-run --yes --quiet" + (CliLogPath != null ? " --logfile \"" + CliLogPath + "\"" : ""));
                        return;
                    }
                    bool ok = DoUninstall(CliLog);
                    Environment.Exit(ok ? 0 : 1);
                }
                int px = ParseIntArg(args, "--size", 96);
                bool autostart = ParseIntArg(args, "--autostart", 1) != 0;
                bool start = ParseIntArg(args, "--start", 1) != 0;
                bool shortcuts = ParseIntArg(args, "--shortcuts", 1) != 0;
                bool apply = !Has(args, "--noapply");
                bool ok2 = DoInstall(px, autostart, start, shortcuts, CliLog, apply);
                Environment.Exit(ok2 ? 0 : 1);
            }

            Ui.InitDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (uninstall && !uninstallRun && IsRunningFromAppDir())
            {
                RelaunchFromTemp("--uninstall-run --yes");
                return;
            }
            Application.Run(new WizardForm(uninstall, uninstallRun && yes));
        }

        // ---------- theme.json ----------
        static string JStr(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? UnescapeJson(m.Groups[1].Value) : null;
        }
        static string UnescapeJson(string s)
        {
            return s.Replace("\\\\", "\u0001").Replace("\\\"", "\"").Replace("\\/", "/").Replace("\u0001", "\\");
        }
        static string JsonEscape(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
        public static ThemeInfo LoadThemeInfo(string dir)
        {
            try
            {
                string path = Path.Combine(dir, "theme.json");
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path, Encoding.UTF8);
                var t = new ThemeInfo();
                t.Name = JStr(json, "name") ?? "";
                t.Identifier = JStr(json, "identifier") ?? "";
                t.Slug = JStr(json, "slug") ?? "";
                t.Version = JStr(json, "version") ?? "";
                t.InstallRootName = JStr(json, "installRootName") ?? ("MousePointerTheme-" + t.Slug);
                t.SchemeName = JStr(json, "schemeName") ?? t.Name;
                if (t.Slug.Length == 0 || t.Name.Length == 0) return null;
                Match rm = Regex.Match(json, "\"roles\"\\s*:\\s*\\{([^}]*)\\}");
                if (rm.Success)
                {
                    foreach (Match m in Regex.Matches(rm.Groups[1].Value, "\"([^\"]+)\"\\s*:\\s*\"([^\"]+)\""))
                        t.Roles.Add(new KeyValuePair<string, string>(m.Groups[1].Value, m.Groups[2].Value));
                }
                return t;
            }
            catch { return null; }
        }
        public static string PackInstallRoot()
        {
            string n = (Pack != null && Pack.InstallRootName.Length > 0) ? Pack.InstallRootName : "MousePointerTheme-theme";
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), n);
        }

        // ---------- tiny arg helpers ----------
        static bool Has(string[] args, string flag) { return IndexOf(args, flag) >= 0; }
        static int IndexOf(string[] args, string flag)
        {
            for (int i = 0; i < args.Length; i++) if (args[i] == flag) return i;
            return -1;
        }
        static int ParseIntArg(string[] args, string name, int def)
        {
            int i = IndexOf(args, name);
            int v;
            if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out v)) return v;
            return def;
        }
        static void CliLog(string s) { LogToFile(CliLogPath ?? Path.Combine(AppDir, "setup-log.txt"), s); }
        public static void LogToFile(string path, string s)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\r\n", new UTF8Encoding(false));
            }
            catch { }
            Console.WriteLine(s);
        }

        // ---------- path / process helpers ----------
        public static bool IsRunningFromAppDir()
        {
            try
            {
                string d = Path.GetDirectoryName(Path.GetFullPath(Application.ExecutablePath)).TrimEnd('\\');
                return string.Equals(d, Path.GetFullPath(AppDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
        static void RelaunchFromTemp(string extraArgs)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "JadeCursorSetup_tmp.exe");
            File.Copy(Application.ExecutablePath, tmp, true);
            var psi = new ProcessStartInfo(tmp, extraArgs);
            psi.UseShellExecute = false;
            Process.Start(psi);
        }
        public static void KillTray()
        {
            foreach (var p in Process.GetProcessesByName("JadeCursorTray"))
            {
                try { p.Kill(); p.WaitForExit(3000); } catch { }
            }
        }
        public static bool TrayRunning()
        {
            return Process.GetProcessesByName("JadeCursorTray").Length > 0;
        }
        static void TryDeleteDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        // ---------- registry helpers ----------
        public static int RegInt(string sub, string name, int def)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(sub))
            {
                if (k == null) return def;
                object v = k.GetValue(name);
                if (v == null) return def;
                try { return Convert.ToInt32(v); } catch { return def; }
            }
        }
        public static string RegStr(string sub, string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(sub))
            {
                if (k == null) return null;
                object v = k.GetValue(name);
                return v == null ? null : v.ToString();
            }
        }
        static void DelValue(string sub, string name)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(sub, true))
                {
                    if (k != null && k.GetValue(name) != null) k.DeleteValue(name, false);
                }
            }
            catch { }
        }

        // ---------- installed themes registry (HKCU\Software\JadeCursor\Themes\<slug>) ----------
        public class ThemeRec
        {
            public string Slug = "", Name = "", Version = "", Root = "", SchemeName = "", InstalledAt = "";
        }
        public static List<ThemeRec> ListThemes()
        {
            var res = new List<ThemeRec>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(CfgKey + @"\Themes"))
                {
                    if (k == null) return res;
                    foreach (var slug in k.GetSubKeyNames())
                    {
                        using (var s = k.OpenSubKey(slug))
                        {
                            if (s == null) continue;
                            res.Add(new ThemeRec
                            {
                                Slug = slug,
                                Name = (s.GetValue("Name") as string) ?? slug,
                                Version = (s.GetValue("Version") as string) ?? "",
                                Root = (s.GetValue("Root") as string) ?? "",
                                SchemeName = (s.GetValue("SchemeName") as string) ?? "",
                                InstalledAt = (s.GetValue("InstalledAt") as string) ?? ""
                            });
                        }
                    }
                }
            }
            catch { }
            res.Sort(delegate(ThemeRec a, ThemeRec b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            return res;
        }
        static void RegisterTheme(ThemeRec t)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(CfgKey + @"\Themes\" + t.Slug))
            {
                k.SetValue("Name", t.Name, RegistryValueKind.String);
                k.SetValue("Slug", t.Slug, RegistryValueKind.String);
                k.SetValue("Version", t.Version, RegistryValueKind.String);
                k.SetValue("Root", t.Root, RegistryValueKind.String);
                k.SetValue("SchemeName", t.SchemeName, RegistryValueKind.String);
                k.SetValue("InstalledAt", t.InstalledAt, RegistryValueKind.String);
            }
        }
        static string FindSchemeNameForRoot(string root)
        {
            try
            {
                root = root.TrimEnd('\\');
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes"))
                {
                    if (k == null) return null;
                    foreach (var name in k.GetValueNames())
                    {
                        if (name.Length == 0) continue;
                        string raw = k.GetValue(name) as string;
                        if (string.IsNullOrEmpty(raw)) continue;
                        string first = raw.Split(',')[0].Trim();
                        if (first.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return name;
                    }
                }
            }
            catch { }
            return null;
        }

        // ---------- original backup (global, taken once before the first install/apply) ----------
        static Dictionary<string, string> ParseFlatJson(string json)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(json, "\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:\\s*(?:\"((?:[^\"\\\\]|\\\\.)*)\"|(-?\\d+))"))
                d[UnescapeJson(m.Groups[1].Value)] = m.Groups[2].Success ? UnescapeJson(m.Groups[2].Value) : m.Groups[3].Value;
            return d;
        }
        static bool EnsureOriginalBackup(Action<string> log)
        {
            if (File.Exists(BackupPath)) return true;
            try { Directory.CreateDirectory(AppDir); } catch { }
            try
            {
                string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                foreach (var d in Directory.GetDirectories(lad, LegacyRootPrefix + "*"))
                {
                    string legacy = Path.Combine(d, "cursor-backup.json");
                    if (File.Exists(legacy))
                    {
                        File.Copy(legacy, BackupPath, true);
                        try { File.Delete(legacy); } catch { }
                        log("已迁移旧版原始光标备份 → " + BackupPath);
                        return true;
                    }
                }
            }
            catch { }
            try
            {
                var sb = new StringBuilder();
                sb.Append("{\n");
                using (var ck = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
                {
                    if (ck != null)
                    {
                        foreach (var role in RoleOrder)
                        {
                            object v = ck.GetValue(role);
                            if (v != null) sb.Append("  \"" + role + "\": \"" + JsonEscape(v.ToString()) + "\",\n");
                        }
                        object src = ck.GetValue("Scheme Source");
                        if (src != null) sb.Append("  \"Scheme Source\": " + Convert.ToInt32(src) + ",\n");
                        object bs = ck.GetValue("CursorBaseSize");
                        if (bs != null) sb.Append("  \"CursorBaseSize\": " + Convert.ToInt32(bs) + ",\n");
                    }
                }
                using (var ak = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility"))
                {
                    if (ak != null)
                    {
                        object cs = ak.GetValue("CursorSize");
                        if (cs != null) sb.Append("  \"CursorSize\": " + Convert.ToInt32(cs) + ",\n");
                    }
                }
                string text = sb.ToString().TrimEnd(',', '\n') + "\n}\n";
                File.WriteAllText(BackupPath, text, new UTF8Encoding(false));
                log("已备份安装前的光标方案（原始备份 → " + BackupPath + "）");
                return true;
            }
            catch (Exception ex) { log("!创建原始光标备份失败：" + ex.Message); return false; }
        }
        static bool RestoreOriginalBackup(Action<string> log)
        {
            if (!File.Exists(BackupPath)) { log("!未找到原始光标备份，跳过还原（当前光标设置保持不变）。"); return false; }
            try
            {
                var b = ParseFlatJson(File.ReadAllText(BackupPath, Encoding.UTF8));
                using (var ck = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
                {
                    foreach (var role in RoleOrder)
                    {
                        string v;
                        if (b.TryGetValue(role, out v)) ck.SetValue(role, v, RegistryValueKind.String);
                        else if (ck.GetValue(role) != null) ck.DeleteValue(role, false);
                    }
                    string s;
                    if (b.TryGetValue("Scheme Source", out s)) ck.SetValue("Scheme Source", int.Parse(s), RegistryValueKind.DWord);
                    else if (ck.GetValue("Scheme Source") != null) ck.DeleteValue("Scheme Source", false);
                    if (b.TryGetValue("CursorBaseSize", out s)) ck.SetValue("CursorBaseSize", int.Parse(s), RegistryValueKind.DWord);
                    else if (ck.GetValue("CursorBaseSize") != null) ck.DeleteValue("CursorBaseSize", false);
                }
                string cs;
                if (b.TryGetValue("CursorSize", out cs))
                {
                    using (var ak = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Accessibility"))
                        ak.SetValue("CursorSize", int.Parse(cs), RegistryValueKind.DWord);
                }
                if (!Native.Spi(0x57, IntPtr.Zero, 0x03)) Native.Spi(0x57, IntPtr.Zero, 0x00);
                try
                {
                    string obs;
                    int ob = 32;
                    if (b.TryGetValue("CursorBaseSize", out obs)) int.TryParse(obs, out ob);
                    CursorLive.ApplyFromRegistry(ob);
                }
                catch { }
                log("已还原安装前的光标方案与大小");
                return true;
            }
            catch (Exception ex) { log("!还原原始光标备份失败：" + ex.Message); return false; }
        }

        // ---------- legacy single-theme migration ----------
        public static void MigrateLegacy(Action<string> log)
        {
            try
            {
                string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                foreach (var d in Directory.GetDirectories(lad, LegacyRootPrefix + "*"))
                {
                    if (!File.Exists(Path.Combine(d, "Arrow.cur"))) continue;
                    string slug = Path.GetFileName(d).Substring(LegacyRootPrefix.Length);
                    if (RegStr(CfgKey + @"\Themes\" + slug, "Name") != null) continue;
                    string scheme = FindSchemeNameForRoot(d);
                    if (scheme == null) continue;
                    string legacyRoot = RegStr(CfgKey, "InstallRoot");
                    string ver = (legacyRoot != null && string.Equals(legacyRoot.TrimEnd('\\'), d.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        ? (RegStr(CfgKey, "InstalledVersion") ?? "legacy") : "legacy";
                    RegisterTheme(new ThemeRec { Slug = slug, Name = scheme, Version = ver, Root = d, SchemeName = scheme, InstalledAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm") });
                    log("已登记旧版已安装主题：" + scheme + "（" + slug + " v" + ver + "）");
                }
            }
            catch { }
            try
            {
                using (var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (rk != null)
                    {
                        foreach (var name in rk.GetValueNames())
                        {
                            if (name.StartsWith("MousePointerTheme-", StringComparison.OrdinalIgnoreCase))
                            {
                                rk.DeleteValue(name, false);
                                log("已清理旧版登录自启项：" + name);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // ---------- package checks ----------
        public static bool PackageLooksComplete()
        {
            if (Pack == null) return false;
            foreach (var role in RoleOrder)
            {
                string f = Pack.RoleFile(role);
                if (string.IsNullOrEmpty(f) || !File.Exists(Path.Combine(PackageDir, f))) return false;
            }
            return File.Exists(Path.Combine(PackageDir, "JadeCursorTray.exe"));
        }
        static bool VerifyPackage(Action<string> log)
        {
            string sums = Path.Combine(PackageDir, "SHA256SUMS.txt");
            if (!File.Exists(sums))
            {
                log("!未提供 SHA256SUMS.txt，跳过安装包完整性校验（继续安装）。");
                return true;
            }
            int n = 0, bad = 0;
            using (var sha = SHA256.Create())
            {
                foreach (var line in File.ReadAllLines(sums, Encoding.UTF8))
                {
                    if (line.Length < 67) continue;
                    string hash = line.Substring(0, 64).Trim().ToLowerInvariant();
                    string rel = line.Substring(64).TrimStart(' ', '*');
                    if (rel.Length == 0) continue;
                    string relNorm = rel.Replace('\\', '/');
                    if (relNorm.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) continue;
                    bool isThemeJson = relNorm.Equals("theme.json", StringComparison.OrdinalIgnoreCase);
                    string path = Path.Combine(PackageDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(path)) { log("!缺少文件：" + rel); bad++; continue; }
                    string actual;
                    using (var fs = File.OpenRead(path))
                        actual = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                    if (actual != hash)
                    {
                        if (isThemeJson) { log("提示：theme.json 与打包时不同（按当前 theme.json 安装）。"); continue; }
                        log("!校验失败：" + rel); bad++;
                    }
                    n++;
                }
            }
            if (bad > 0)
            {
                log("!安装包完整性校验失败（" + bad + " 项不匹配/缺失），已中止安装。");
                return false;
            }
            log("安装包完整性校验通过（" + n + " 个文件）");
            return true;
        }

        // ---------- P/Invoke ----------
        static class Native
        {
            [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
            static extern bool SystemParametersInfo(uint action, uint uiParam, IntPtr pvParam, uint winIni);
            public static bool Spi(uint action, IntPtr pvParam, uint winIni)
            {
                return SystemParametersInfo(action, 0, pvParam, winIni);
            }
        }

        // ---------- status ----------
        public static string CurrentSchemeLabel()
        {
            try
            {
                using (var ck = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
                {
                    if (ck == null) return "未设置";
                    string arrow = ck.GetValue("Arrow") as string;
                    if (string.IsNullOrEmpty(arrow)) return "未设置";
                    foreach (string hive in new string[] { "HKCU", "HKLM" })
                    {
                        using (var k = hive == "HKCU"
                            ? Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes")
                            : Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Cursors\Schemes"))
                        {
                            if (k == null) continue;
                            foreach (var name in k.GetValueNames())
                            {
                                if (name.Length == 0) continue;
                                string raw = k.GetValue(name) as string;
                                if (string.IsNullOrEmpty(raw)) continue;
                                string first = Environment.ExpandEnvironmentVariables(raw.Split(',')[0].Trim());
                                if (string.Equals(first, arrow, StringComparison.OrdinalIgnoreCase)) return name;
                            }
                        }
                    }
                    object src = ck.GetValue("Scheme Source");
                    int s = 0; try { s = src == null ? 0 : Convert.ToInt32(src); } catch { }
                    return s == 2 ? "系统默认方案" : "自定义方案";
                }
            }
            catch { return "未知"; }
        }
        public static string BuildStatusText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("【本安装向导所在】");
            if (Pack != null)
            {
                sb.AppendLine("  主题包：" + Pack.Name + "  v" + Pack.Version);
                sb.AppendLine("  标识：" + Pack.Slug + "（方案名：" + Pack.SchemeName + "）");
                string ir = PackInstallRoot();
                int files = 0;
                foreach (var role in RoleOrder)
                {
                    string f = Pack.RoleFile(role);
                    if (!string.IsNullOrEmpty(f) && File.Exists(Path.Combine(ir, f))) files++;
                }
                string installedVer = RegStr(CfgKey + @"\Themes\" + Pack.Slug, "Version");
                string st = installedVer == null ? "未安装" : (installedVer == Pack.Version ? "已安装 v" + installedVer : "已安装 v" + installedVer + "（可更新到 v" + Pack.Version + "）");
                sb.AppendLine("  状态：" + st + (installedVer != null ? "（主题文件 " + files + "/17）" : ""));
            }
            else sb.AppendLine("  非主题包目录（从已安装的向导副本运行：仅可查看状态 / 卸载）");
            sb.AppendLine("【" + TrayAppName + "】");
            sb.AppendLine("  运行状态：" + (TrayRunning() ? "运行中" : "未运行"));
            bool run = RegStr(@"Software\Microsoft\Windows\CurrentVersion\Run", RunName) != null;
            sb.AppendLine("  登录自启：" + (run ? "开" : "关"));
            int desired = RegInt(CfgKey, "DesiredSize", 0);
            sb.AppendLine("  自动守护：" + (desired > 0 ? "始终开启（守护 " + desired + " px）" : "始终开启"));
            sb.AppendLine("  程序目录：" + AppDir + "（" + (File.Exists(TrayExePath) ? "已部署" : "未部署") + "）");
            sb.AppendLine("【已安装主题】");
            var themes = ListThemes();
            string cur = CurrentSchemeLabel();
            if (themes.Count == 0) sb.AppendLine("  （无）");
            foreach (var t in themes)
                sb.AppendLine("  · " + t.Name + "  v" + t.Version + ((cur == t.SchemeName || cur == t.Name) ? "  （使用中）" : ""));
            sb.AppendLine("【当前光标】");
            sb.AppendLine("  方案：" + cur + " · " + RegInt(@"Control Panel\Cursors", "CursorBaseSize", 32) + " px");
            sb.AppendLine("  原始备份：" + (File.Exists(BackupPath) ? "有" : "无"));
            sb.AppendLine("【卸载登记】");
            sb.AppendLine("  " + (RegStr(UninstallKey, "UninstallString") != null ? "已登记（设置 → 应用 → 已安装的应用）" : "未登记"));
            return sb.ToString();
        }
        static void WriteStatus(string file)
        {
            string text = BuildStatusText();
            if (file != null)
            {
                try { File.WriteAllText(file, text, new UTF8Encoding(false)); } catch { }
            }
            Console.WriteLine(text);
        }

        static string PackTraySource()
        {
            string p = Path.Combine(PackageDir, "JadeCursorTray.exe");
            return File.Exists(p) ? p : null;
        }
        static string PackRolesSource(ThemeInfo info, string role)
        {
            string f = info.RoleFile(role);
            if (string.IsNullOrEmpty(f)) return null;
            return Path.Combine(PackageDir, f);
        }

        // ---------- self update (v4.0.0) ----------
        // Invoked from the freshly downloaded copy in %LOCALAPPDATA%\JadeCursor\update\ (next to the new tray exe):
        // wait for the running tray to exit -> backup & replace the two exes in AppDir -> restart the tray.
        public static bool DoSelfUpdate(Action<string> log)
        {
            try
            {
                log("== 自升级到 v" + SoftwareVersion + " ==");
                string srcTray = Path.Combine(PackageDir, "JadeCursorTray.exe");
                string srcSetup = Path.Combine(PackageDir, "JadeCursorSetup.exe");
                if (!File.Exists(srcTray) || !File.Exists(srcSetup)) { log("!更新目录缺少 exe：" + PackageDir); return false; }
                if (string.Equals(Path.GetFullPath(PackageDir).TrimEnd('\\'), Path.GetFullPath(AppDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    log("!自升级应从 update 目录运行，而非安装目录"); return false;
                }
                for (int i = 0; i < 50; i++)
                {
                    Process[] ps = Process.GetProcessesByName("JadeCursorTray");
                    if (ps.Length == 0) break;
                    Thread.Sleep(200);
                }
                foreach (Process p in Process.GetProcessesByName("JadeCursorTray")) { try { p.Kill(); } catch { } }
                Thread.Sleep(500);
                Directory.CreateDirectory(AppDir);
                var names = new List<string> { "JadeCursorTray.exe", "JadeCursorSetup.exe" };
                if (File.Exists(Path.Combine(PackageDir, "JadeCursorCompanion.exe"))) names.Add("JadeCursorCompanion.exe");
                if (File.Exists(Path.Combine(PackageDir, "JadeCursorPaw.exe"))) names.Add("JadeCursorPaw.exe");
                foreach (string name in names)
                {
                    string dst = Path.Combine(AppDir, name);
                    string src = Path.Combine(PackageDir, name);
                    if (File.Exists(dst)) { try { File.Copy(dst, dst + ".bak", true); } catch { } }
                    File.Copy(src, dst, true);
                }
                try { using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey, true)) { if (k != null) k.SetValue("DisplayVersion", SoftwareVersion, RegistryValueKind.String); } } catch { }
                try { using (var k = Registry.CurrentUser.CreateSubKey(CfgKey)) k.SetValue("InstalledVersion", SoftwareVersion, RegistryValueKind.String); } catch { }
                try { Process.Start(new ProcessStartInfo { FileName = TrayExePath, Arguments = "--tray --apply", WorkingDirectory = AppDir, UseShellExecute = false }); } catch (Exception ex) { log("!启动托盘失败：" + ex.Message); }
                CreateShortcuts(log); // v4.1.0: make sure the desktop / Start Menu entry exists after self-update
                log("自升级完成：" + SoftwareVersion);
                return true;
            }
            catch (Exception ex) { log("!自升级失败：" + ex.Message); return false; }
        }

        // ---------- install ----------
        public static bool DoInstall(int px, bool autostart, bool startTray, bool shortcuts, Action<string> log, bool apply = true)
        {
            log(apply ? "== 开始安装 ==" : "== 开始安装（热安装 · 不切换当前方案、不重启管家） ==");
            if (Pack == null) { log("!当前目录缺少 theme.json：不是有效的主题包，无法安装。"); return false; }
            string label;
            if (!SizeLabels.TryGetValue(px, out label)) { log("!不支持的尺寸：" + px + " px"); return false; }
            if (!PackageLooksComplete()) { log("!主题包不完整（缺少角色文件或 JadeCursorTray.exe）。"); return false; }
            if (!VerifyPackage(log)) return false;
            log("主题：" + Pack.Name + " v" + Pack.Version + "（" + Pack.Slug + "）");

            try { Directory.CreateDirectory(AppDir); }
            catch (Exception ex) { log("!无法创建程序目录：" + ex.Message); return false; }

            // 1) original backup first (before we touch anything)
            if (!EnsureOriginalBackup(log)) return false;
            if (apply) MigrateLegacy(log);

            // 2) deploy manager exes (only when applying; hot install leaves the running manager untouched)
            if (apply)
            {
                bool wasRunning = TrayRunning();
                KillTray();
                if (wasRunning) Thread.Sleep(400);
                try
                {
                    string traySrc = PackTraySource();
                    if (!SamePath(traySrc, TrayExePath)) File.Copy(traySrc, TrayExePath, true);
                    if (!SamePath(Application.ExecutablePath, SetupExePath)) File.Copy(Application.ExecutablePath, SetupExePath, true);
                    string compSrc = Path.Combine(PackageDir, "JadeCursorCompanion.exe");
                    if (File.Exists(compSrc))
                    {
                        string compDst = Path.Combine(AppDir, "JadeCursorCompanion.exe");
                        if (!SamePath(compSrc, compDst)) File.Copy(compSrc, compDst, true);
                        log("已部署替身引擎 JadeCursorCompanion.exe 到 " + AppDir);
                    }
                    string pawSrc = Path.Combine(PackageDir, "JadeCursorPaw.exe");
                    if (File.Exists(pawSrc))
                    {
                        string pawDst = Path.Combine(AppDir, "JadeCursorPaw.exe");
                        if (!SamePath(pawSrc, pawDst)) File.Copy(pawSrc, pawDst, true);
                        log("已部署 3D 猫伴生引擎 JadeCursorPaw.exe 到 " + AppDir);
                    }
                }
                catch (Exception ex) { log("!复制程序文件失败：" + ex.Message); return false; }
                log("已部署 " + TrayAppName + " 到 " + AppDir);
            }

            // 3) copy theme role files
            string ir = PackInstallRoot();
            try
            {
                Directory.CreateDirectory(ir);
                foreach (var role in RoleOrder)
                {
                    string src = PackRolesSource(Pack, role);
                    string dst = Path.Combine(ir, Pack.RoleFile(role));
                    if (!string.Equals(Path.GetFullPath(src), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase)) File.Copy(src, dst, true);
                }
            }
            catch (Exception ex) { log("!复制主题文件失败：" + ex.Message); return false; }
            log("已复制主题文件到 " + ir + "（17/17）");

            // 4) register theme (+ apply scheme when apply==true; hot install only registers)
            string[] paths = new string[RoleOrder.Length];
            for (int i = 0; i < RoleOrder.Length; i++) paths[i] = Path.Combine(ir, Pack.RoleFile(RoleOrder[i]));
            try
            {
                RegisterTheme(new ThemeRec { Slug = Pack.Slug, Name = Pack.SchemeName, Version = Pack.Version, Root = ir, SchemeName = Pack.SchemeName, InstalledAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm") });
                if (apply)
                {
                    using (var ck = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
                    {
                        for (int i = 0; i < RoleOrder.Length; i++) ck.SetValue(RoleOrder[i], paths[i], RegistryValueKind.String);
                        ck.SetValue("Scheme Source", 1, RegistryValueKind.DWord);
                        ck.SetValue("CursorBaseSize", px, RegistryValueKind.DWord);
                        using (var sk = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors\Schemes"))
                            sk.SetValue(Pack.SchemeName, string.Join(",", paths), RegistryValueKind.ExpandString);
                    }
                    using (var ak = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Accessibility"))
                        ak.SetValue("CursorSize", (px - 32) / 16 + 1, RegistryValueKind.DWord);
                    Native.Spi(0x2029, (IntPtr)px, 3);
                    Native.Spi(0x57, IntPtr.Zero, 0);
                    try
                    {
                        bool fb;
                        if (CursorLive.EnsureLive(paths, px, out fb) && fb)
                            log("系统未即时应用指针尺寸（Windows 11 光标回归），已用 SetSystemCursor 兜底应用 " + CursorLive.TargetPx(px) + " px");
                    }
                    catch { }
                }
                else
                {
                    using (var sk = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors\Schemes"))
                        sk.SetValue(Pack.SchemeName, string.Join(",", paths), RegistryValueKind.ExpandString);
                }
            }
            catch (Exception ex) { log("!写入光标设置失败：" + ex.Message); return false; }
            log(apply ? ("已应用主题方案：" + Pack.SchemeName + " @ " + px + " px") : ("已注册主题方案：" + Pack.SchemeName + "（未应用，当前方案保持不变）"));

            // 5) manager config (active selection — skipped for hot install)
            if (apply) try
            {
                using (var ck = Registry.CurrentUser.CreateSubKey(CfgKey))
                {
                    ck.SetValue("InstallRoot", ir, RegistryValueKind.String);
                    ck.SetValue("DesiredSize", px, RegistryValueKind.DWord);
                    ck.SetValue("Guard", 1, RegistryValueKind.DWord);
                    ck.SetValue("SchemeName", Pack.SchemeName, RegistryValueKind.String);
                    ck.SetValue("SchemeSource", 1, RegistryValueKind.DWord);
                    ck.SetValue("SchemePaths", string.Join("|", paths), RegistryValueKind.String);
                    ck.SetValue("TrayExe", TrayExePath, RegistryValueKind.String);
                    ck.SetValue("SetupExe", SetupExePath, RegistryValueKind.String);
                    ck.SetValue("InstalledVersion", Pack.Version, RegistryValueKind.String);
                }
            }
            catch (Exception ex) { log("!写入守护配置失败：" + ex.Message); return false; }

            // 6) autostart (single value for the manager — only when applying)
            if (apply) try
            {
                using (var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (rk != null)
                    {
                        foreach (var name in rk.GetValueNames())
                            if (name.StartsWith("MousePointerTheme-", StringComparison.OrdinalIgnoreCase)) rk.DeleteValue(name, false);
                        if (autostart) rk.SetValue(RunName, "\"" + TrayExePath + "\" --tray --apply", RegistryValueKind.String);
                        else if (rk.GetValue(RunName) != null) rk.DeleteValue(RunName, false);
                    }
                }
            }
            catch { }
            if (apply) log("登录自启：" + (autostart ? "开" : "关") + "；自动守护：始终开启");

            // 7) single uninstall entry for the manager (+ all themes)
            WriteUninstallEntry();

            // 8) desktop + Start Menu shortcuts: the visible UI entry for everyone
            if (apply && shortcuts) CreateShortcuts(log);

            if (apply && startTray)
            {
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = TrayExePath, Arguments = "--tray --apply --window", WorkingDirectory = AppDir, UseShellExecute = false });
                    log("已启动 " + TrayAppName);
                }
                catch (Exception ex) { log("!启动 " + TrayAppName + " 失败：" + ex.Message); }
            }
            if (apply) log("安装完成：" + Pack.Name + " v" + Pack.Version + " · " + px + " px（已安装主题数：" + ListThemes().Count + "）");
            else log("安装完成（未应用）：" + Pack.Name + " v" + Pack.Version + "（已安装主题数：" + ListThemes().Count + "）");
            return true;
        }
        // ---------- shortcuts (v4.1.0: visible UI entry — desktop + Start Menu) ----------
        static bool WriteShortcut(string lnkPath, string target, string args, string desc, Action<string> log)
        {
            try
            {
                string dir = Path.GetDirectoryName(lnkPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Type wt = Type.GetTypeFromProgID("WScript.Shell");
                if (wt == null) throw new Exception("WScript.Shell 不可用");
                object shell = Activator.CreateInstance(wt);
                object sc = wt.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
                st.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(target) });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { desc });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                return true;
            }
            catch (Exception ex)
            {
                if (log != null) log("!创建快捷方式失败（" + Path.GetFileName(lnkPath) + "）：" + ex.Message);
                return false;
            }
        }
        public static bool CreateShortcuts(Action<string> log)
        {
            if (!File.Exists(TrayExePath)) { if (log != null) log("!未找到 " + TrayExePath + "，跳过快捷方式"); return false; }
            string desc = TrayAppName + " — 鼠标光标主题管理（打开主界面）";
            bool okDesktop = WriteShortcut(DesktopLnk, TrayExePath, "--window", desc, log);
            bool okStart = WriteShortcut(StartMenuLnk, TrayExePath, "--window", desc, log);
            if (log != null)
            {
                if (okDesktop) log("已创建桌面快捷方式：" + ShortcutName);
                if (okStart) log("已创建开始菜单快捷方式：" + ShortcutName);
            }
            return okDesktop || okStart;
        }
        public static void RemoveShortcuts(Action<string> log)
        {
            foreach (string p in new[] { DesktopLnk, StartMenuLnk })
            {
                try
                {
                    if (File.Exists(p)) { File.Delete(p); if (log != null) log("已移除快捷方式：" + ShortcutName + ".lnk"); }
                }
                catch { }
            }
        }
        static void WriteUninstallEntry()
        {
            try
            {
                long bytes = 0;
                try
                {
                    if (File.Exists(TrayExePath)) bytes += new FileInfo(TrayExePath).Length;
                    if (File.Exists(SetupExePath)) bytes += new FileInfo(SetupExePath).Length;
                    foreach (var t in ListThemes())
                        if (!string.IsNullOrEmpty(t.Root) && Directory.Exists(t.Root))
                            foreach (var f in Directory.GetFiles(t.Root)) bytes += new FileInfo(f).Length;
                }
                catch { }
                int count = ListThemes().Count;
                using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
                {
                    k.SetValue("DisplayName", "光标管家 — 鼠标光标主题管理器（含 " + count + " 套主题）", RegistryValueKind.String);
                    k.SetValue("DisplayVersion", SoftwareVersion, RegistryValueKind.String);
                    k.SetValue("Publisher", "光标管家", RegistryValueKind.String);
                    k.SetValue("DisplayIcon", TrayExePath, RegistryValueKind.String);
                    k.SetValue("InstallLocation", AppDir, RegistryValueKind.String);
                    k.SetValue("UninstallString", "\"" + SetupExePath + "\" --uninstall", RegistryValueKind.String);
                    k.SetValue("QuietUninstallString", "\"" + SetupExePath + "\" --uninstall --yes --quiet", RegistryValueKind.String);
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", (int)Math.Max(1, bytes / 1024), RegistryValueKind.DWord);
                    k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
                }
            }
            catch { }
        }

        // ---------- uninstall (everything: manager + all themes + restore original) ----------
        public static bool DoUninstall(Action<string> log)
        {
            log("== 开始卸载（光标管家 + 全部主题） ==");
            MigrateLegacy(log);
            KillTray();
            Thread.Sleep(300);
            log("已停止 " + TrayAppName);
            RemoveShortcuts(log);

            bool restored = RestoreOriginalBackup(log);

            var themes = ListThemes();
            foreach (var t in themes)
            {
                try
                {
                    if (!string.IsNullOrEmpty(t.SchemeName))
                    {
                        using (var sk = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes", true))
                            if (sk != null && sk.GetValue(t.SchemeName) != null) sk.DeleteValue(t.SchemeName, false);
                    }
                    if (!string.IsNullOrEmpty(t.Root) && Directory.Exists(t.Root) &&
                        Path.GetFileName(t.Root).StartsWith(LegacyRootPrefix, StringComparison.OrdinalIgnoreCase))
                        Directory.Delete(t.Root, true);
                    log("已移除主题：" + t.Name + "（v" + t.Version + "）");
                }
                catch (Exception ex) { log("!移除主题 " + t.Name + " 时出现问题：" + ex.Message); }
            }
            try
            {
                string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                foreach (var d in Directory.GetDirectories(lad, LegacyRootPrefix + "*"))
                {
                    string sn = FindSchemeNameForRoot(d);
                    if (sn != null)
                    {
                        using (var sk = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes", true))
                            if (sk != null && sk.GetValue(sn) != null) sk.DeleteValue(sn, false);
                    }
                    TryDeleteDir(d);
                }
            }
            catch { }

            try { foreach (var p in Process.GetProcessesByName("JadeCursorCompanion")) { try { p.Kill(); } catch { } } } catch { }
            try { foreach (var p in Process.GetProcessesByName("JadeCursorPaw")) { try { p.Kill(); } catch { } } } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\JadeCursor\Companion", false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\JadeCursor\Companions", false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(CfgKey, false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            log("已移除 守护配置 / 主题登记 / 卸载登记");

            if (!IsRunningFromAppDir())
            {
                if (Directory.Exists(AppDir))
                {
                    TryDeleteDir(AppDir);
                    log("已删除程序目录 " + AppDir);
                }
            }
            else log("正在从安装目录运行：卸载副本将继续完成清理。");
            log("卸载完成" + (restored ? "：光标已还原为安装前方案。" : "。"));
            return true;
        }
    }

    // ======================= Glass wizard GUI (generic) =======================
    class WizardForm : GlassForm
    {
        const int DW = 780, DH = 520;
        GlassPanel pageStatus, pageInstall, pageProgress, pageUninstall;
        GlassLog statusLog, log, confirmLog;
        GlassSlider slider;
        GlassToggle tAuto, tStart, tShortcut;
        GlassButton btnInstall, btnUninstall, btnRefresh, btnExit;
        GlassButton btnBack1, btnDoInstall, btnCancel;
        GlassButton btnFinish, btnOpen;
        GlassButton btnBack2, btnDoUninstall;
        string titleText = "", subText = "";
        bool busy = false;
        static Bitmap iconCache;

        public WizardForm(bool startOnUninstall, bool autoRunUninstall)
        {
            toolWindow = false;
            corner = 22;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MaximumSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            Text = Program.WizardTitle;
            BuildStatusPage();
            BuildInstallPage();
            BuildProgressPage();
            BuildUninstallPage();
            if (startOnUninstall)
            {
                PrepareUninstallPage();
                if (autoRunUninstall) Shown += delegate { BeginInvoke((Action)delegate { StartUninstall(); }); };
            }
            else
            {
                ShowPage(pageStatus, MainTitle(), MainSub());
                RefreshStatus();
            }
        }
        string MainTitle()
        {
            return Program.Pack != null ? "安装主题：" + Program.Pack.Name + " v" + Program.Pack.Version : Program.WizardTitle;
        }
        string MainSub()
        {
            return Program.TrayAppName + " v" + Program.SoftwareVersion + " · 通用安装器：可安装任意主题包，与已装主题共存、在光标管家里一键切换";
        }

        // ---------- pages ----------
        void BuildStatusPage()
        {
            pageStatus = NewPage();
            statusLog = NewLog(Ui.Ri(0, 0, 732, 354));
            pageStatus.Controls.Add(statusLog);
            btnInstall = NewButton("安装 / 更新此主题", 0, 368, 170, GlassButton.Kinds.Primary, pageStatus);
            btnInstall.Click += delegate { PrepareInstallPage(); };
            btnUninstall = NewButton("卸载全部", 182, 368, 112, GlassButton.Kinds.Danger, pageStatus);
            btnUninstall.Click += delegate { PrepareUninstallPage(); };
            btnRefresh = NewButton("刷新状态", 306, 368, 108, GlassButton.Kinds.Ghost, pageStatus);
            btnRefresh.Click += delegate { RefreshStatus(); };
            btnExit = NewButton("退出", 620, 368, 112, GlassButton.Kinds.Ghost, pageStatus);
            btnExit.Click += delegate { Close(); };
        }
        void BuildInstallPage()
        {
            pageInstall = NewPage();
            pageInstall.Paint += delegate(object s, PaintEventArgs e)
            {
                var g = e.Graphics;
                Ui.SetupGfx(g);
                Ui.Text(g, "光标大小（15 档；之后可在" + Program.TrayAppName + "里随时调整）", Ui.F(9.5f, true), Ui.TextHi, Ui.R(4, 0, 560, 22), StringAlignment.Near);
                int px = slider.Pixels;
                string lbl = px + " px · " + Program.SizeLabels[px];
                if (px == 96) lbl += " · 推荐";
                Ui.Text(g, lbl, Ui.F(15f, true), Ui.Accent, Ui.R(480, 0, 248, 26), StringAlignment.Far);
                string[] notes = {
                    "安装说明",
                    "· 通用安装器：读取本主题包内的 theme.json 安装该主题；多套主题可同时安装、互不覆盖，在「光标管家」里一键切换；",
                    "· 首次安装前会备份你当前的光标方案（原始备份），「卸载全部」可一键还原；之后装别的主题不会再改动它；",
                    "· 只写当前用户设置（HKCU），无需管理员权限；重复运行为更新 / 修复；会在桌面与开始菜单创建「光标管家」快捷方式；",
                    "· 包内有 SHA256SUMS.txt 时先做完整性校验；想让其它主题共存？直接运行那个主题的安装向导即可。" };
                float y = 248;
                for (int i = 0; i < notes.Length; i++)
                {
                    Ui.Text(g, notes[i], Ui.F(9.2f, i == 0), i == 0 ? Ui.TextMid : Ui.TextLo, Ui.R(6, y, 716, 18), StringAlignment.Near);
                    y += 19;
                }
            };
            slider = new GlassSlider();
            slider.Bounds = Ui.Ri(0, 26, 728, 64);
            slider.ValueChanged += delegate { pageInstall.Invalidate(); };
            pageInstall.Controls.Add(slider);

            tAuto = NewToggle("登录时自动启动" + Program.TrayAppName + "（推荐）", 0, 106, 640, pageInstall);
            tStart = NewToggle("安装完成后立即启动" + Program.TrayAppName + "并打开主窗口", 0, 140, 660, pageInstall);
            tShortcut = NewToggle("在桌面和开始菜单创建「" + Program.TrayAppName + "」快捷方式（推荐）", 0, 174, 660, pageInstall);

            btnBack1 = NewButton("上一步", 0, 368, 112, GlassButton.Kinds.Ghost, pageInstall);
            btnBack1.Click += delegate { ShowPage(pageStatus, MainTitle(), MainSub()); RefreshStatus(); };
            btnDoInstall = NewButton("开始安装", 488, 368, 140, GlassButton.Kinds.Primary, pageInstall);
            btnDoInstall.Click += delegate { StartInstall(); };
            btnCancel = NewButton("取消", 638, 368, 90, GlassButton.Kinds.Ghost, pageInstall);
            btnCancel.Click += delegate { ShowPage(pageStatus, MainTitle(), MainSub()); RefreshStatus(); };
            pageInstall.Visible = false;
        }
        void BuildProgressPage()
        {
            pageProgress = NewPage();
            log = NewLog(Ui.Ri(0, 0, 732, 354));
            pageProgress.Controls.Add(log);
            btnFinish = NewButton("完成", 620, 368, 112, GlassButton.Kinds.Ghost, pageProgress);
            btnFinish.Enabled = false;
            btnFinish.Click += delegate { ShowPage(pageStatus, MainTitle(), MainSub()); RefreshStatus(); };
            btnOpen = NewButton("打开光标管家", 458, 368, 150, GlassButton.Kinds.Primary, pageProgress);
            btnOpen.Visible = false;
            btnOpen.Click += delegate { try { Process.Start(Program.TrayExePath, "--window"); } catch { } Close(); };
            pageProgress.Visible = false;
        }
        void BuildUninstallPage()
        {
            pageUninstall = NewPage();
            confirmLog = NewLog(Ui.Ri(0, 0, 732, 354));
            pageUninstall.Controls.Add(confirmLog);
            btnBack2 = NewButton("返回", 400, 368, 112, GlassButton.Kinds.Ghost, pageUninstall);
            btnBack2.Click += delegate { ShowPage(pageStatus, MainTitle(), MainSub()); RefreshStatus(); };
            btnDoUninstall = NewButton("确认卸载全部", 522, 368, 210, GlassButton.Kinds.Danger, pageUninstall);
            btnDoUninstall.Click += delegate { StartUninstall(); };
            pageUninstall.Visible = false;
        }

        // ---------- helpers ----------
        GlassPanel NewPage()
        {
            var p = new GlassPanel();
            p.Bounds = Ui.Ri(24, 92, 732, 406);
            Controls.Add(p);
            return p;
        }
        GlassLog NewLog(Rectangle bounds)
        {
            var l = new GlassLog();
            l.Bounds = bounds;
            return l;
        }
        GlassButton NewButton(string text, int x, int y, int w, GlassButton.Kinds kind, GlassPanel parent)
        {
            var b = new GlassButton();
            b.Text = text;
            b.Kind = kind;
            b.Bounds = Ui.Ri(x, y, w, 38);
            parent.Controls.Add(b);
            return b;
        }
        GlassToggle NewToggle(string text, int x, int y, int w, GlassPanel parent)
        {
            var t = new GlassToggle();
            t.Text = text;
            t.Bounds = Ui.Ri(x, y, w, 30);
            parent.Controls.Add(t);
            return t;
        }
        void ShowPage(GlassPanel page, string title, string sub)
        {
            foreach (Control c in Controls) if (c is GlassPanel) c.Visible = false;
            page.Visible = true;
            titleText = title;
            subText = sub;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            var ic = IconBitmap();
            if (ic != null) g.DrawImage(ic, Ui.R(24, 20, 26, 26));
            Ui.Text(g, titleText, Ui.F(14.5f, true), Color.White, Ui.R(60, 16, 680, 34), StringAlignment.Near);
            Ui.Text(g, subText, Ui.F(8.7f, false), Ui.TextLo, Ui.R(61, 46, 700, 18), StringAlignment.Near);
            using (var pen = new Pen(Color.FromArgb(26, 255, 255, 255), Math.Max(1f, Ui.S)))
                g.DrawLine(pen, Ui.P(24), Ui.P(80), Width - Ui.P(24), Ui.P(80));
        }
        Bitmap IconBitmap()
        {
            try
            {
                if (iconCache == null) { using (var ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath)) iconCache = ico.ToBitmap(); }
                return iconCache;
            }
            catch { return null; }
        }

        // ---------- status ----------
        void RefreshStatus()
        {
            statusLog.Clear();
            foreach (var line in Program.BuildStatusText().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) statusLog.Append(line);
            btnInstall.Enabled = true;
            btnUninstall.Enabled = true;
        }
        void PrepareInstallPage()
        {
            if (Program.Pack == null || !Program.PackageLooksComplete())
            {
                GlassDialog.Info(this, Program.WizardTitle, "当前目录不是可安装的主题包。\n请从主题包解压目录运行安装向导。");
                return;
            }
            int cur = Program.RegInt(@"Control Panel\Cursors", "CursorBaseSize", 96);
            slider.SetIndexSilent(GlassSlider.IndexOfPixels(cur));
            tAuto.SetCheckedSilent(true);
            tStart.SetCheckedSilent(true);
            tShortcut.SetCheckedSilent(true);
            ShowPage(pageInstall, "安装选项 — " + Program.Pack.Name + " v" + Program.Pack.Version,
                "选择光标大小与" + Program.TrayAppName + "选项 · 只写入当前用户设置，无需管理员权限");
            pageInstall.Invalidate();
        }
        void PrepareUninstallPage()
        {
            var themes = Program.ListThemes();
            var lines = new List<string>();
            lines.Add("即将卸载「" + Program.TrayAppName + "」以及全部已安装主题，请确认：");
            lines.Add("");
            lines.Add("  1. " + (File.Exists(Program.BackupPath) ? "还原安装前备份的原始光标方案与大小（恢复到第一次安装主题之前）" : "!未找到原始备份：光标设置将保持不变"));
            lines.Add("  2. 停止 " + Program.TrayAppName + "，移除登录自启、自动守护配置与主题登记");
            if (themes.Count > 0)
            {
                lines.Add("  3. 删除全部已安装主题（共 " + themes.Count + " 套）：");
                foreach (var t in themes) lines.Add("       · " + t.Name + "  v" + t.Version);
            }
            else lines.Add("  3. （当前没有已登记的主题）");
            lines.Add("  4. 删除程序目录：" + Program.AppDir + " 及卸载登记");
            lines.Add("");
            lines.Add("只移除某个主题：在「" + Program.TrayAppName + "」主窗口里把鼠标移到该主题卡片上点「移除」。");
            confirmLog.Clear();
            foreach (var l in lines) confirmLog.Append(l);
            btnDoUninstall.Enabled = true;
            ShowPage(pageUninstall, "卸载与还原", "将卸载光标管家与全部已安装主题");
        }
        void StartInstall()
        {
            if (busy) return;
            busy = true;
            int px = slider.Pixels;
            bool auto = tAuto.Checked, start = tStart.Checked, sc = tShortcut.Checked;
            log.Clear();
            ShowPage(pageProgress, "正在安装…", "请稍候，请勿关闭窗口");
            btnFinish.Enabled = false;
            if (btnOpen != null) btnOpen.Visible = false;
            var th = new Thread(delegate()
            {
                bool ok = false;
                try { ok = Program.DoInstall(px, auto, start, sc, AppendLog); }
                catch (Exception ex) { AppendLog("!发生异常：" + ex.Message); }
                FinishOp(ok, ok ? "安装完成" : "安装失败，详见上方输出", true);
            });
            th.IsBackground = true;
            th.Start();
        }
        void StartUninstall()
        {
            if (busy) return;
            busy = true;
            log.Clear();
            ShowPage(pageProgress, "正在卸载…", "正在还原光标方案并清理全部主题与文件");
            btnFinish.Enabled = false;
            if (btnOpen != null) btnOpen.Visible = false;
            var th = new Thread(delegate()
            {
                bool ok = false;
                try { ok = Program.DoUninstall(AppendLog); }
                catch (Exception ex) { AppendLog("!发生异常：" + ex.Message); }
                FinishOp(ok, ok ? "卸载完成" : "卸载出现问题，详见上方输出", false);
            });
            th.IsBackground = true;
            th.Start();
        }
        void AppendLog(string s)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((Action<string>)AppendLog, s); } catch { }
                return;
            }
            log.Append(s);
        }
        void FinishOp(bool ok, string msg, bool isInstall)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((Action<bool, string, bool>)FinishOp, ok, msg, isInstall); } catch { }
                return;
            }
            busy = false;
            titleText = msg;
            subText = ok ? "可以关闭窗口，或点击下方按钮" : "请查看输出中的原因";
            btnFinish.Enabled = true;
            if (btnOpen != null) btnOpen.Visible = ok && isInstall;
            Invalidate();
            try { File.AppendAllText(Path.Combine(Program.AppDir, "setup-log.txt"), "\r\n==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + " ====\r\n", new UTF8Encoding(false)); } catch { }
        }
    }
}
