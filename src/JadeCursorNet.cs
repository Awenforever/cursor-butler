using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using JadeUi;

namespace JadeCursor
{
    // Network + self-update + online theme store for 光标管家 (v4.0.0).
    // Public source of truth:
    //   software  : https://github.com/Awenforever/cursor-butler  (latest.json on main)
    //   themes    : https://github.com/Awenforever/cursor-themes  (themes.json on main)
    public static class Net
    {
        public const string SoftwareVersion = "5.2.0";
        // github.com (incl. Release asset downloads) is reachable in CN networks; raw.githubusercontent.com often is not.
        public const string UpdateUrl = "https://github.com/Awenforever/cursor-butler/releases/latest/download/latest.json";
        public const string UpdateUrlFallback = "https://raw.githubusercontent.com/Awenforever/cursor-butler/main/latest.json";
        public const string ThemesUrl = "https://github.com/Awenforever/cursor-themes/releases/download/library/themes.json";
        public const string ThemesUrlFallback = "https://raw.githubusercontent.com/Awenforever/cursor-themes/main/themes.json";
        // v4.2.0: tailnet mirror on the NAS (same idea as the Tailscale subscription sub-server):
        // any device on the tailnet reaches it in ~15 ms even when GitHub is slow or blocked.
        public const string MirrorBase = "http://ugreen-nas.taila121a7.ts.net:18082";
        public const string UpdateUrlMirror = MirrorBase + "/cursor-butler/latest.json";
        public const string ThemesUrlMirror = MirrorBase + "/cursor-themes/themes.json";
        public const string CompanionsUrl = "https://github.com/Awenforever/cursor-themes/releases/download/library/companions.json";
        public const string CompanionsUrlFallback = "https://raw.githubusercontent.com/Awenforever/cursor-themes/main/companions.json";
        public const string CompanionsUrlMirror = MirrorBase + "/cursor-themes/companions.json";
        public const string UserAgent = "CursorButler/" + SoftwareVersion;

        public static Control UiInvoker = null;
        static int updateChecking = 0;

        public static void EnsureTls()
        {
            try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; } catch { }  // assign, NOT |= (default Ssl3|Tls makes handshakes time out)
            try { ServicePointManager.DefaultConnectionLimit = 8; } catch { }
        }

        public static void Post(Action a)
        {
            try
            {
                if (UiInvoker != null && UiInvoker.IsHandleCreated) { UiInvoker.BeginInvoke(a); return; }
            }
            catch { }
            try { a(); } catch { }
        }

        public static string HttpGet(string url, int timeoutMs)
        {
            EnsureTls();
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = UserAgent;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        // v4.2.0: query several mirrors at once (GitHub release / raw / NAS tailnet); the first success wins.
        static string FetchFirst(string what, string[] urls, int timeoutMs)
        {
            int n = urls.Length;
            var results = new string[n];
            var errors = new Exception[n];
            var got = new ManualResetEvent(false);
            int pending = n;
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string body = null; Exception err = null;
                    for (int t = 0; t < 2 && body == null; t++)
                    {
                        try { body = HttpGet(urls[idx] + "?t=" + DateTime.UtcNow.Ticks, timeoutMs); }
                        catch (Exception ex) { err = ex; }
                    }
                    results[idx] = body; errors[idx] = err;
                    if (body != null) got.Set();
                    if (Interlocked.Decrement(ref pending) == 0) got.Set();
                });
            }
            got.WaitOne(timeoutMs * 2 + 3000);
            for (int i = 0; i < n; i++) if (results[i] != null) return results[i];
            Exception last = null;
            for (int i = n - 1; i >= 0; i--) if (errors[i] != null) { last = errors[i]; break; }
            throw new Exception((last != null ? last.Message : "无响应") + "（已尝试 GitHub 与 NAS 镜像）");
        }

        public static void Download(string url, string destPath, int timeoutMs)
        {            EnsureTls();
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = UserAgent;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            Directory.CreateDirectory(Path.GetDirectoryName(destPath));
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var rs = resp.GetResponseStream())
            using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                rs.CopyTo(fs);
        }

        public static string Sha256Of(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                var sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(fs)) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        static string JStr(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (!m.Success) return "";
            return m.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\").Replace("\\/", "/").Replace("\\n", "\n");
        }
        static long JNum(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+)");
            long v; if (m.Success && long.TryParse(m.Groups[1].Value, out v)) return v;
            return 0;
        }

        // ---------- version helpers ----------
        public static int CompareVersion(string a, string b)
        {
            string[] pa = (a ?? "").TrimStart('v', 'V').Split('.');
            string[] pb = (b ?? "").TrimStart('v', 'V').Split('.');
            int n = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < n; i++)
            {
                int x = 0, y = 0;
                if (i < pa.Length) int.TryParse(Regex.Replace(pa[i], "[^0-9].*$", ""), out x);
                if (i < pb.Length) int.TryParse(Regex.Replace(pb[i], "[^0-9].*$", ""), out y);
                if (x != y) return x < y ? -1 : 1;
            }
            return 0;
        }

        // ---------- self update ----------
        public class UpdateInfo
        {
            public string Version = "", Notes = "", SetupUrl = "", SetupSha = "", TrayUrl = "", TraySha = "";
            public string CompanionUrl = "", CompanionSha = "";
            public string PawUrl = "", PawSha = "";
        }

        public static UpdateInfo FetchLatest()
        {
            string json = FetchFirst("更新服务", new[] { UpdateUrl, UpdateUrlFallback, UpdateUrlMirror }, 15000);
            var u = new UpdateInfo
            {
                Version = JStr(json, "version"),
                Notes = JStr(json, "notes"),
                SetupUrl = JStr(json, "setup_url"),
                SetupSha = JStr(json, "setup_sha256"),
                TrayUrl = JStr(json, "tray_url"),
                TraySha = JStr(json, "tray_sha256"),
                CompanionUrl = JStr(json, "companion_url"),
                CompanionSha = JStr(json, "companion_sha256"),
                PawUrl = JStr(json, "paw_url"),
                PawSha = JStr(json, "paw_sha256"),
            };
            if (string.IsNullOrEmpty(u.Version)) throw new Exception("latest.json 缺少 version 字段");
            return u;
        }

        // manual=true: show result dialogs even when there is nothing new / on error.
        public static void CheckForUpdates(bool manual)
        {
            if (Interlocked.CompareExchange(ref updateChecking, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo u = null; string err = null;
                try { u = FetchLatest(); }
                catch (Exception ex) { err = ex.Message; }
                Post(delegate
                {
                    Interlocked.Exchange(ref updateChecking, 0);
                    if (err != null)
                    {
                        if (manual) GlassDialog.Info("检查更新失败\n" + err);
                        return;
                    }
                    if (CompareVersion(u.Version, SoftwareVersion) <= 0)
                    {
                        if (manual) GlassDialog.Info("已是最新版本 v" + SoftwareVersion + "。");
                        return;
                    }
                    string msg = "发现新版本 v" + u.Version + "（当前 v" + SoftwareVersion + "）\n\n" + (u.Notes ?? "");
                    if (!GlassDialog.Confirm(null, msg, "升级", "暂不")) return;
                    DoUpgrade(u);
                });
            });
        }

        static void DoUpgrade(UpdateInfo u)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                try
                {
                    string dir = Path.Combine(Program.AppDir, "update");
                    Directory.CreateDirectory(dir);
                    string setup = Path.Combine(dir, "JadeCursorSetup.exe");
                    string tray = Path.Combine(dir, "JadeCursorTray.exe");
                    Download(u.SetupUrl, setup, 120000);
                    Download(u.TrayUrl, tray, 120000);
                    if (!string.IsNullOrEmpty(u.SetupSha) && !Sha256Of(setup).Equals(u.SetupSha, StringComparison.OrdinalIgnoreCase)) throw new Exception("JadeCursorSetup.exe 校验失败（sha256 不符）");
                    if (!string.IsNullOrEmpty(u.TraySha) && !Sha256Of(tray).Equals(u.TraySha, StringComparison.OrdinalIgnoreCase)) throw new Exception("JadeCursorTray.exe 校验失败（sha256 不符）");
                    if (!string.IsNullOrEmpty(u.CompanionUrl))
                    {
                        string comp = Path.Combine(dir, "JadeCursorCompanion.exe");
                        Download(u.CompanionUrl, comp, 420000);
                        if (!string.IsNullOrEmpty(u.CompanionSha) && !Sha256Of(comp).Equals(u.CompanionSha, StringComparison.OrdinalIgnoreCase)) throw new Exception("JadeCursorCompanion.exe 校验失败（sha256 不符）");
                    }
                    if (!string.IsNullOrEmpty(u.PawUrl))
                    {
                        string paw = Path.Combine(dir, "JadeCursorPaw.exe");
                        Download(u.PawUrl, paw, 180000);
                        if (!string.IsNullOrEmpty(u.PawSha) && !Sha256Of(paw).Equals(u.PawSha, StringComparison.OrdinalIgnoreCase)) throw new Exception("JadeCursorPaw.exe 校验失败（sha256 不符）");
                    }
                    Post(delegate
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo { FileName = setup, Arguments = "--selfupdate --quiet", WorkingDirectory = dir, UseShellExecute = false });
                        }
                        catch (Exception ex) { GlassDialog.Info("启动升级失败\n" + ex.Message); return; }
                        Program.UiExit();
                    });
                }
                catch (Exception ex) { err = ex.Message; }
                if (err != null)
                    Post(delegate { GlassDialog.Info("升级失败\n" + err); });
            });
        }

        // ---------- theme store ----------
        public class StoreTheme
        {
            public string Id = "", Name = "", Version = "", Summary = "", Sha256 = "", Zip = "", Preview = "";
            public long Size = 0;
        }

        public static List<StoreTheme> FetchThemeStore()
        {
            string json = FetchFirst("主题库", new[] { ThemesUrl, ThemesUrlFallback, ThemesUrlMirror }, 15000);
            var res = new List<StoreTheme>();
            int start = json.IndexOf("\"themes\"", StringComparison.Ordinal);
            if (start < 0) return res;
            int lb = json.IndexOf('[', start), rb = json.IndexOf(']', lb);
            if (lb < 0 || rb < 0) return res;
            string body = json.Substring(lb, rb - lb + 1);
            foreach (Match m in Regex.Matches(body, "\\{[^{}]*\\}"))
            {
                string o = m.Value;
                var t = new StoreTheme
                {
                    Id = JStr(o, "id"), Name = JStr(o, "name"), Version = JStr(o, "version"),
                    Summary = JStr(o, "summary"), Sha256 = JStr(o, "sha256"),
                    Zip = JStr(o, "zip"), Preview = JStr(o, "preview"), Size = JNum(o, "size")
                };
                if (t.Id.Length == 0 || t.Zip.Length == 0) continue;
                res.Add(t);
            }
            return res;
        }

        // Returns the installed version of the theme described by e ("" if not installed).
        public static string InstalledVersion(StoreTheme e)
        {
            foreach (var t in Program.UiInstalledThemes())
            {
                bool hit = t.Slug.IndexOf(e.Id, StringComparison.OrdinalIgnoreCase) >= 0
                    || string.Equals(t.Name, e.Name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.SchemeName, e.Name, StringComparison.OrdinalIgnoreCase);
                if (hit) return t.Version ?? "";
            }
            return null;
        }

        public static string FindThemeJsonDir(string root)
        {
            try
            {
                foreach (var f in Directory.GetFiles(root, "theme.json", SearchOption.AllDirectories))
                    return Path.GetDirectoryName(f);
            }
            catch { }
            return null;
        }

        // v4.4.0: hot install/update. Download + verify + extract -> package's JadeCursorSetup.exe --install --noapply
        // (copies files + registers the theme only; the tray stays alive and the active scheme is NOT switched).
        // If the theme is the currently active one, reload it in-process (hot) after install.
        public static bool InstallTheme(StoreTheme e, int sizePx, out string message)
        {
            message = "";
            string work = Path.Combine(Path.GetTempPath(), "JadeCursorThemeInstall_" + e.Id);
            try
            {
                try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { }
                Directory.CreateDirectory(work);
                string zip = Path.Combine(work, "theme.zip");
                Download(e.Zip, zip, 900000);
                if (!string.IsNullOrEmpty(e.Sha256) && !Sha256Of(zip).Equals(e.Sha256, StringComparison.OrdinalIgnoreCase))
                { message = "安装包 sha256 校验失败"; return false; }
                string ext = Path.Combine(work, "x");
                ZipFile.ExtractToDirectory(zip, ext);
                string dir = FindThemeJsonDir(ext);
                if (dir == null) { message = "压缩包里没找到 theme.json"; return false; }
                string setup = Path.Combine(dir, "JadeCursorSetup.exe");
                if (!File.Exists(setup)) { message = "压缩包里没找到 JadeCursorSetup.exe"; return false; }
                string ilog = Path.Combine(Program.AppDir, "theme-install.log");
                var psi = new ProcessStartInfo { FileName = setup, Arguments = "--install --size " + sizePx + " --noapply --quiet --logfile \"" + ilog + "\"", WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true };
                using (var p = Process.Start(psi))
                {
                    if (!p.WaitForExit(180000)) { try { p.Kill(); } catch { } message = "安装超时（详见 theme-install.log）"; return false; }
                    if (p.ExitCode != 0) { message = "安装失败（Setup 退出码 " + p.ExitCode + "，详见 theme-install.log）"; return false; }
                }
                bool wasActive = false;
                try { wasActive = Program.UiIsStoreThemeActive(e); } catch { }
                if (wasActive) { try { Program.UiReapplyActive(); } catch { } }
                try { Program.UiNotify(); } catch { }
                message = (wasActive ? "已更新 " : "已安装 ") + e.Name + " v" + e.Version;
                return true;
            }
            catch (Exception ex) { message = ex.Message; return false; }
            finally { try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { } }
        }

        // ---------- companion store (v4.6.0) ----------
        public class StoreCompanion
        {
            public string Id = "", Name = "", Version = "", Summary = "", Sha256 = "", Zip = "", Preview = "", Engine = "";
            public long Size = 0;
        }

        public static List<StoreCompanion> FetchCompanionStore()
        {
            string json = FetchFirst("替身库", new[] { CompanionsUrl, CompanionsUrlFallback, CompanionsUrlMirror }, 15000);
            var res = new List<StoreCompanion>();
            int start = json.IndexOf("\"companions\"", StringComparison.Ordinal);
            if (start < 0) return res;
            int lb = json.IndexOf('[', start), rb = json.IndexOf(']', lb);
            if (lb < 0 || rb < 0) return res;
            string body = json.Substring(lb, rb - lb + 1);
            foreach (Match m in Regex.Matches(body, "\\{[^{}]*\\}"))
            {
                string o = m.Value;
                var c = new StoreCompanion
                {
                    Id = JStr(o, "id"), Name = JStr(o, "name"), Version = JStr(o, "version"),
                    Summary = JStr(o, "summary"), Sha256 = JStr(o, "sha256"), Zip = JStr(o, "zip"),
                    Preview = JStr(o, "preview"), Engine = JStr(o, "engine"), Size = JNum(o, "size")
                };
                if (c.Id.Length == 0) continue;
                res.Add(c);
            }
            return res;
        }

        public static string InstalledCompanionVersion(StoreCompanion e)
        {
            try
            {
                foreach (var c in Companion.List())
                    if (string.Equals(c.Id, e.Id, StringComparison.OrdinalIgnoreCase)) return c.Version ?? "";
            }
            catch { }
            return null;
        }

        static void SafeExtractZip(string zip, string dest, int maxFiles, long maxTotal)
        {
            string fullDest = Path.GetFullPath(dest);
            if (!fullDest.EndsWith(Path.DirectorySeparatorChar.ToString())) fullDest += Path.DirectorySeparatorChar;
            Directory.CreateDirectory(fullDest);
            int files = 0; long total = 0;
            using (var za = ZipFile.OpenRead(zip))
            {
                foreach (var en in za.Entries)
                {
                    string name = (en.FullName ?? "").Replace('\\', '/');
                    if (name.Length == 0) continue;
                    if (name.StartsWith("/") || name.Contains("..") || name.Contains(":")) throw new Exception("压缩包包含不安全的路径：" + name);
                    string outPath = Path.GetFullPath(Path.Combine(fullDest, name.Replace('/', Path.DirectorySeparatorChar)));
                    if (!outPath.StartsWith(fullDest, StringComparison.OrdinalIgnoreCase)) throw new Exception("压缩包路径越界：" + name);
                    if (name.EndsWith("/")) { Directory.CreateDirectory(outPath); continue; }
                    files++; if (files > maxFiles) throw new Exception("压缩包文件数超限");
                    total += en.Length; if (total > maxTotal) throw new Exception("压缩包体积超限");
                    Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                    en.ExtractToFile(outPath, true);
                }
            }
        }

        public static bool InstallCompanion(StoreCompanion e, out string message)
        {
            message = "";
            string work = Path.Combine(Path.GetTempPath(), "JadeCursorCompanionInstall_" + e.Id);
            try
            {
                if (e.Id.Length == 0 || e.Zip.Length == 0) { message = "缺少安装包地址"; return false; }
                if (string.Equals(e.Id, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase)) { message = "内置替身无需安装"; return false; }
                try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { }
                Directory.CreateDirectory(work);
                string zip = Path.Combine(work, "companion.zip");
                Download(e.Zip, zip, 900000);
                if (!string.IsNullOrEmpty(e.Sha256) && !Sha256Of(zip).Equals(e.Sha256, StringComparison.OrdinalIgnoreCase)) { message = "安装包 sha256 校验失败"; return false; }
                string ext = Path.Combine(work, "x");
                SafeExtractZip(zip, ext, 2048, 256L * 1024 * 1024);
                string manifest = null;
                try { foreach (var f in Directory.GetFiles(ext, "companion.json", SearchOption.AllDirectories)) { manifest = f; break; } } catch { }
                if (manifest == null) { message = "压缩包里没找到 companion.json"; return false; }
                string mdir = Path.GetDirectoryName(manifest);
                string mtext = File.ReadAllText(manifest, Encoding.UTF8);
                string mid = JStr(mtext, "id"), mname = JStr(mtext, "name"), mver = JStr(mtext, "version"), msum = JStr(mtext, "summary"), meng = JStr(mtext, "engine");
                string mhint = JStr(mtext, "hint"), mmain = JStr(mtext, "main");
                if (!string.Equals(mid, e.Id, StringComparison.OrdinalIgnoreCase)) { message = "companion.json 的 id 与商店不一致"; return false; }
                if (mname.Length == 0) mname = e.Name;
                if (mver.Length == 0) mver = e.Version;
                if (msum.Length == 0) msum = e.Summary;
                if (meng.Length == 0) meng = e.Engine;
                if (mhint.Length == 0) mhint = "ring";
                if (mhint != "wand" && mhint != "ring") mhint = "ring";
                if (mmain.Length == 0) mmain = "companion.js";
                string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string root = Path.Combine(lad, "JadeCursor", "Companions", e.Id);
                try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
                Directory.CreateDirectory(root);
                foreach (var f in Directory.GetFiles(mdir, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(mdir.Length).TrimStart('\\', '/');
                    string dst = Path.Combine(root, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(f, dst, true);
                }
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\JadeCursor\Companions\" + e.Id))
                {
                    k.SetValue("Name", mname, Microsoft.Win32.RegistryValueKind.String);
                    k.SetValue("Version", mver, Microsoft.Win32.RegistryValueKind.String);
                    k.SetValue("Summary", msum, Microsoft.Win32.RegistryValueKind.String);
                    k.SetValue("Engine", meng.Length > 0 ? meng : "js-original", Microsoft.Win32.RegistryValueKind.String);
                    k.SetValue("HintStyle", mhint, Microsoft.Win32.RegistryValueKind.String);
                    k.SetValue("Main", mmain, Microsoft.Win32.RegistryValueKind.String);
                    k.SetValue("Root", root, Microsoft.Win32.RegistryValueKind.String);
                    k.SetValue("Builtin", 0, Microsoft.Win32.RegistryValueKind.DWord);
                }
                message = "已安装 " + mname + " v" + mver;
                return true;
            }
            catch (Exception ex) { message = ex.Message; return false; }
            finally { try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { } }
        }
    }

    // ======================= Online theme store window =======================
    public class ThemeStoreForm : GlassForm
    {
        static ThemeStoreForm current;
        readonly int DW = 720, DH = 540;
        int mode = 0; // 0 = themes, 1 = companions
        GlassSegmented tabs;
        List<Net.StoreTheme> items = new List<Net.StoreTheme>();
        List<Net.StoreCompanion> compItems = new List<Net.StoreCompanion>();
        string status = "正在连接主题库…";
        bool loading = true, busy = false;
        int hover = -1;
        int hoverBtnAction = -1, hoverBtnRow = -1;
        int hoverClose = -1;
        int scroll = 0;
        const float ListTop = 112f, RowStep = 84f, RowHh = 74f;
        float xClose, yClose;

        public static void ShowStore() { ShowStore(0); }
        public static void ShowStore(int startMode)
        {
            if (current == null || current.IsDisposed) current = new ThemeStoreForm(startMode);
            else if (current.mode != startMode) { current.mode = startMode; current.tabs.SetSelectedSilent(startMode); }
            if (!current.Visible) current.Show();
            if (current.WindowState == FormWindowState.Minimized) current.WindowState = FormWindowState.Normal;
            current.Activate();
            current.BringToFront();
            current.Reload();
        }

        public ThemeStoreForm() : this(0) { }
        public ThemeStoreForm(int startMode)
        {
            Text = Program.AppName + " · 主题库";
            corner = 20;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = ClientSize; MaximumSize = ClientSize;
            mode = startMode == 1 ? 1 : 0;
            tabs = new GlassSegmented();
            tabs.Items = new string[] { "鼠标主题", "替身" };
            tabs.Bounds = Ui.Ri(146, 12, 200, 34);
            tabs.SetSelectedSilent(mode);
            tabs.SelectedChanged += delegate
            {
                int m = tabs.SelectedIndex;
                if (m != mode)
                {
                    mode = m;
                    Reload();
                }
            };
            Controls.Add(tabs);
            Reload();
        }

        public void Reload()
        {
            if (busy) return;
            int m = mode;
            loading = true; hover = -1; hoverBtnAction = -1; hoverBtnRow = -1; scroll = 0;
            status = m == 0 ? "正在连接主题库…" : "正在连接替身库…";
            if (m == 0) items = new List<Net.StoreTheme>(); else compItems = new List<Net.StoreCompanion>();
            Invalidate();
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Net.StoreTheme> gotT = null; List<Net.StoreCompanion> gotC = null; string err = null;
                try { if (m == 0) gotT = Net.FetchThemeStore(); else gotC = Net.FetchCompanionStore(); }
                catch (Exception ex) { err = ex.Message; }
                Net.Post(delegate
                {
                    if (mode != m) return;
                    loading = false;
                    if (err != null) { status = "加载失败：" + err; if (m == 0) items = new List<Net.StoreTheme>(); else compItems = new List<Net.StoreCompanion>(); }
                    else if (m == 0) { items = gotT ?? new List<Net.StoreTheme>(); status = "共 " + items.Count + " 套主题"; }
                    else { compItems = gotC ?? new List<Net.StoreCompanion>(); status = "共 " + compItems.Count + " 个替身"; }
                    Invalidate();
                });
            });
        }

        void Install(Net.StoreTheme e)
        {
            if (busy || loading) return;
            busy = true; status = "正在安装 " + e.Name + " v" + e.Version + " …";
            Invalidate();
            int px = Program.UiPx();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg; bool ok = Net.InstallTheme(e, px, out msg);
                Net.Post(delegate
                {
                    busy = false;
                    status = (ok ? "✔ " : "✘ ") + msg;
                    Invalidate();
                });
            });
        }

        void ApplyTheme(Net.StoreTheme e)
        {
            if (busy) return;
            bool ok = Program.UiApplyStoreTheme(e);
            status = ok ? ("✔ 已应用：" + e.Name) : ("✘ 应用失败：" + e.Name);
            Invalidate();
        }

        void RemoveTheme(Net.StoreTheme e)
        {
            if (busy) return;
            string msg = "移除「" + e.Name + "」？" + (Program.UiIsStoreThemeActive(e) ? "\n使用中：移除后还原原方案" : "");
            if (!GlassDialog.Confirm(this, msg)) return;
            bool ok = Program.UiRemoveStoreTheme(e);
            status = ok ? ("✔ 已移除：" + e.Name) : ("✘ 移除失败：" + e.Name);
            Invalidate();
        }

        void OpenDetail(Net.StoreTheme e)
        {
            string inst = Net.InstalledVersion(e);
            string[] paths = null;
            if (inst != null)
            {
                try
                {
                    var t = Program.FindInstalledForStore(e.Id, e.Name);
                    if (t != null) paths = Program.UiSchemePathsByName(t.SchemeName, false);
                }
                catch { }
            }
            bool active = false;
            try { active = Program.UiIsStoreThemeActive(e); } catch { }
            ThemeDetailForm.ShowStoreTheme(e, paths, inst, active);
        }

        void InstallCompanion(Net.StoreCompanion e)
        {
            if (busy || loading) return;
            bool updating = FindCompEntry(e.Id) != null;
            busy = true; status = (updating ? "正在更新 " : "正在安装 ") + e.Name + " v" + e.Version + " …";
            Invalidate();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg; bool ok = Net.InstallCompanion(e, out msg);
                Net.Post(delegate
                {
                    busy = false;
                    status = (ok ? "✔ " : "✘ ") + msg;
                    if (ok) { try { Program.UiCompanionAfterInstall(e.Id); } catch { } }
                    try { Program.NotifyCompanionChanged(); } catch { }
                    Invalidate();
                });
            });
        }

        void ApplyCompanion(Net.StoreCompanion e)
        {
            if (busy || loading) return;
            try { Program.UiCompanionSetActive(e.Id); } catch { }
            status = "✔ 已应用：" + e.Name;
            Invalidate();
        }

        void RemoveCompanion(Net.StoreCompanion e)
        {
            if (busy) return;
            bool active = string.Equals(Program.UiCompanionActive(), e.Id, StringComparison.OrdinalIgnoreCase);
            string msg = "移除「" + e.Name + "」？" + (active ? "\n使用中：移除后停用并恢复原光标" : "");
            if (!GlassDialog.Confirm(this, msg)) return;
            bool ok = Program.UiCompanionRemove(e.Id);
            status = ok ? ("✔ 已移除：" + e.Name) : ("✘ 移除失败：" + e.Name);
            try { Program.NotifyCompanionChanged(); } catch { }
            Invalidate();
        }

        void OpenCompanionDetail(Net.StoreCompanion e)
        {
            string info = e.Name + "  v" + e.Version + "\n\n" + (e.Summary ?? "") + "\n\n引擎：" + (e.Engine ?? "js-original");
            if (e.Size > 0) info += "\n大小：" + (e.Size / 1048576.0).ToString("0.0") + " MB";
            GlassDialog.Info(info);
        }

        float ListBottom { get { return DH - 16f; } }
        float ListViewH { get { return ListBottom - ListTop; } }
        float ContentH { get { int n = mode == 0 ? items.Count : compItems.Count; return n <= 0 ? 0f : n * RowStep - 10f; } }
        void ClampScroll()
        {
            float max = Math.Max(0f, ContentH - ListViewH);
            if (scroll > max) scroll = (int)Math.Ceiling(max);
            if (scroll < 0) scroll = 0;
        }
        RectangleF RowRect(int i) { return Ui.R(24, ListTop + i * RowStep - scroll, DW - 48, RowHh); }
        bool InListArea(int x, int y) { return y >= Ui.P(ListTop) && y <= Ui.P(ListBottom); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int old = scroll;
            scroll += e.Delta > 0 ? -72 : 72;
            ClampScroll();
            if (scroll != old) { hover = -1; hoverBtnAction = -1; hoverBtnRow = -1; Invalidate(); }
            else { Invalidate(); }
        }

        public class RowBtn { public string Label; public int Action; public int Style; public RectangleF Rect; }

        List<RowBtn> ButtonsFor(int i)
        {
            var res = new List<RowBtn>();
            if (i < 0 || i >= items.Count) return res;
            var t = items[i];
            string inst = Net.InstalledVersion(t);
            bool installed = inst != null;
            bool hasNew = installed && Net.CompareVersion(t.Version, inst) > 0;
            bool active = installed && Program.UiIsStoreThemeActive(t);
            float right = DW - 24 - 14, y = ListTop + i * RowStep - scroll + 21, w = 64, h = 32, gap = 8;
            float x = right;
            if (!installed) { x -= w; res.Add(new RowBtn { Label = "安装", Action = 0, Style = 0, Rect = Ui.R(x, y, w, h) }); }
            else
            {
                if (hasNew) { x -= w; res.Add(new RowBtn { Label = "更新", Action = 0, Style = 0, Rect = Ui.R(x, y, w, h) }); x -= gap; }
                if (!active) { x -= w; res.Add(new RowBtn { Label = "应用", Action = 1, Style = hasNew ? 1 : 0, Rect = Ui.R(x, y, w, h) }); x -= gap; }
                x -= w; res.Add(new RowBtn { Label = "移除", Action = 2, Style = 2, Rect = Ui.R(x, y, w, h) });
            }
            return res;
        }

        CompanionEntry FindCompEntry(string id)
        {
            try { foreach (var c in Companion.List()) if (string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase)) return c; } catch { }
            return null;
        }

        List<RowBtn> ButtonsForCompanion(int i)
        {
            var res = new List<RowBtn>();
            if (i < 0 || i >= compItems.Count) return res;
            var c = compItems[i];
            var ent = FindCompEntry(c.Id);
            bool builtin = (ent != null && ent.Builtin) || string.Equals(c.Id, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase);
            bool installed = ent != null;
            bool active = installed && Program.UiCompanionEnabled() && string.Equals(Program.UiCompanionActive(), c.Id, StringComparison.OrdinalIgnoreCase);
            bool hasNew = installed && !builtin && Net.CompareVersion(c.Version, ent.Version ?? "") > 0;
            float right = DW - 24 - 14, y = ListTop + i * RowStep - scroll + 21, w = 64, h = 32, gap = 8;
            float x = right;
            if (!installed)
            {
                x -= w; res.Add(new RowBtn { Label = "安装", Action = 0, Style = 0, Rect = Ui.R(x, y, w, h) });
            }
            else
            {
                if (hasNew) { x -= w; res.Add(new RowBtn { Label = "更新", Action = 0, Style = 0, Rect = Ui.R(x, y, w, h) }); x -= gap; }
                if (!active) { x -= w; res.Add(new RowBtn { Label = "应用", Action = 1, Style = hasNew ? 1 : 0, Rect = Ui.R(x, y, w, h) }); x -= gap; }
                if (!builtin) { x -= w; res.Add(new RowBtn { Label = "移除", Action = 2, Style = 2, Rect = Ui.R(x, y, w, h) }); }
            }
            return res;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            var ic = TrayUiState.AppIcon();
            if (ic != null) g.DrawImage(ic, Ui.R(24, 16, 24, 24));
            Ui.Text(g, "主题库", Ui.F(15f, true), Color.White, Ui.R(56, 12, 86, 34), StringAlignment.Near, StringAlignment.Center, false);

            xClose = DW - 46; yClose = 16;
            var cr = Ui.R(xClose, yClose, 26, 26);
            if (hoverClose == 1) Ui.FillRound(g, cr, Color.FromArgb(200, 239, 68, 68), Ui.P(13));
            using (var pen = new Pen(hoverClose == 1 ? Color.White : Ui.TextMid, Math.Max(1.4f, 1.5f * Ui.S)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float cx = cr.X + cr.Width / 2f, cy = cr.Y + cr.Height / 2f, k = Ui.P(5);
                g.DrawLine(pen, cx - k, cy - k, cx + k, cy + k);
                g.DrawLine(pen, cx - k, cy + k, cx + k, cy - k);
            }

            Ui.Text(g, status, Ui.F(9.5f, false), busy ? Ui.Amber : Ui.TextMid, Ui.R(24, 66, DW - 48, 22), StringAlignment.Near, StringAlignment.Center, false);
            if (mode == 0) PaintThemes(g); else PaintCompanions(g);
        }

        void PaintThemes(Graphics g)
        {
            if (loading)
            {
                Ui.Text(g, "正在加载主题列表…", Ui.F(10f, true), Ui.TextLo, Ui.R(0, 240, DW, 30), StringAlignment.Center);
                return;
            }
            if (items.Count == 0)
            {
                Ui.Text(g, "暂时没有可显示的主题（可点右上角 × 关闭后重试）", Ui.F(9f, false), Ui.TextLo, Ui.R(0, 240, DW, 30), StringAlignment.Center);
                return;
            }
            ClampScroll();
            g.SetClip(Ui.R(0, ListTop, DW, ListBottom - ListTop));
            for (int i = 0; i < items.Count; i++)
            {
                var t = items[i];
                var r = RowRect(i);
                if (r.Bottom < Ui.P(ListTop) || r.Top > Ui.P(ListBottom)) continue;
                bool hov = (hover == i);
                Ui.Glass(g, r, Ui.P(14), 16, hov, false);
                Ui.Text(g, t.Name, Ui.F(11.5f, true), Color.White, Ui.R(r.X / Ui.S + 18, r.Y / Ui.S + 7, 340, 24), StringAlignment.Near, StringAlignment.Center, false);
                string inst = Net.InstalledVersion(t);
                bool hasNew = inst != null && Net.CompareVersion(t.Version, inst) > 0;
                bool installed = inst != null;
                bool active = installed && Program.UiIsStoreThemeActive(t);
                float chipX = r.X / Ui.S + 18 + Ui.Measure(g, t.Name, Ui.F(11.5f, true)).Width / Ui.S + 10;
                if (installed) Ui.Chip(g, active ? ("使用中 · v" + inst) : (installed && !hasNew ? ("已装 v" + inst) : ("已装 v" + inst + " · 可更新")), Ui.F(8.8f, false), Ui.P(chipX), Ui.P(r.Y / Ui.S + 10), Color.FromArgb(60, 52, 211, 153), Color.FromArgb(167, 243, 208));
                Ui.Text(g, t.Summary, Ui.F(9.2f, false), Ui.TextMid, Ui.R(r.X / Ui.S + 18, r.Y / Ui.S + 33, r.Width / Ui.S - 236, 20), StringAlignment.Near, StringAlignment.Center, false);
                Ui.Text(g, "v" + t.Version + " · " + (t.Size / 1048576.0).ToString("0.0") + " MB", Ui.F(9f, false), Ui.TextLo, Ui.R(r.X / Ui.S + 18, r.Y / Ui.S + 53, r.Width / Ui.S - 236, 18), StringAlignment.Near, StringAlignment.Center, false);
                foreach (var b in ButtonsFor(i))
                {
                    bool bh = (hoverBtnRow == i && hoverBtnAction == b.Action);
                    if (b.Style == 0)
                    {
                        Ui.FillRound(g, b.Rect, bh ? Color.FromArgb(110, 231, 183) : Color.FromArgb(52, 211, 153), Ui.P(10));
                        Ui.Text(g, b.Label, Ui.F(9.5f, true), Ui.AccentText, b.Rect, StringAlignment.Center);
                    }
                    else if (b.Style == 2)
                    {
                        if (bh) Ui.FillRound(g, b.Rect, Color.FromArgb(190, 220, 38, 38), Ui.P(10));
                        else Ui.StrokeRound(g, b.Rect, Color.FromArgb(85, 255, 255, 255), Ui.P(10), Math.Max(1f, Ui.S));
                        Ui.Text(g, b.Label, Ui.F(9.5f, bh), bh ? Color.White : Color.FromArgb(238, 226, 232, 240), b.Rect, StringAlignment.Center);
                    }
                    else
                    {
                        if (bh) Ui.FillRound(g, b.Rect, Color.FromArgb(40, 255, 255, 255), Ui.P(10));
                        Ui.StrokeRound(g, b.Rect, Color.FromArgb(90, 255, 255, 255), Ui.P(10), Math.Max(1f, Ui.S));
                        Ui.Text(g, b.Label, Ui.F(9.5f, true), Color.FromArgb(235, 240, 246, 250), b.Rect, StringAlignment.Center);
                    }
                }
            }
            g.ResetClip();
            PaintStoreScrollbar(g);
        }

        void PaintStoreScrollbar(Graphics g)
        {
            float max = Math.Max(0f, ContentH - ListViewH);
            if (max <= 0.5f) return;
            float viewTop = Ui.P(ListTop), viewH = Ui.P(ListViewH);
            float sbH = Math.Max(Ui.P(28), viewH * (ListViewH / ContentH));
            float sbY = viewTop + Ui.P(4) + (viewH - Ui.P(8) - sbH) * (scroll / max);
            Ui.FillRound(g, new RectangleF(Ui.P(DW - 10), sbY, Ui.P(5), sbH), Color.FromArgb(120, 255, 255, 255), Ui.P(2.5f));
        }

        void PaintCompanions(Graphics g)
        {
            if (loading)
            {
                Ui.Text(g, "正在加载替身列表…", Ui.F(10f, true), Ui.TextLo, Ui.R(0, 240, DW, 30), StringAlignment.Center);
                return;
            }
            if (compItems.Count == 0)
            {
                Ui.Text(g, "暂时没有可显示的替身", Ui.F(9f, false), Ui.TextLo, Ui.R(0, 240, DW, 30), StringAlignment.Center);
                return;
            }
            ClampScroll();
            g.SetClip(Ui.R(0, ListTop, DW, ListBottom - ListTop));
            for (int i = 0; i < compItems.Count; i++)
            {
                var c = compItems[i];
                var r = RowRect(i);
                if (r.Bottom < Ui.P(ListTop) || r.Top > Ui.P(ListBottom)) continue;
                bool hov = (hover == i);
                Ui.Glass(g, r, Ui.P(14), 16, hov, false);
                bool isBuiltinComp = string.Equals(c.Id, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase);
                string compName = isBuiltinComp ? Companion.BuiltinName : c.Name;
                string compSummary = isBuiltinComp ? Companion.BuiltinSummary : (c.Summary ?? "");
                Ui.Text(g, compName, Ui.F(11.5f, true), Color.White, Ui.R(r.X / Ui.S + 18, r.Y / Ui.S + 7, 340, 24), StringAlignment.Near, StringAlignment.Center, false);
                var ent = FindCompEntry(c.Id);
                bool builtin = (ent != null && ent.Builtin) || isBuiltinComp;
                bool installed = ent != null;
                bool active = installed && Program.UiCompanionEnabled() && string.Equals(Program.UiCompanionActive(), c.Id, StringComparison.OrdinalIgnoreCase);
                bool hasNew = installed && !builtin && Net.CompareVersion(c.Version, ent.Version ?? "") > 0;
                float chipX = r.X / Ui.S + 18 + Ui.Measure(g, compName, Ui.F(11.5f, true)).Width / Ui.S + 10;
                if (builtin)
                    Ui.Chip(g, active ? "使用中 · 内置" : "内置", Ui.F(8.8f, false), Ui.P(chipX), Ui.P(r.Y / Ui.S + 10), Color.FromArgb(60, 52, 211, 153), Color.FromArgb(167, 243, 208));
                else if (installed)
                    Ui.Chip(g, active ? ("使用中 · v" + ent.Version) : (hasNew ? ("已装 v" + ent.Version + " · 可更新") : ("已装 v" + ent.Version)), Ui.F(8.8f, false), Ui.P(chipX), Ui.P(r.Y / Ui.S + 10), Color.FromArgb(60, 52, 211, 153), Color.FromArgb(167, 243, 208));
                Ui.Text(g, compSummary, Ui.F(9.2f, false), Ui.TextMid, Ui.R(r.X / Ui.S + 18, r.Y / Ui.S + 33, r.Width / Ui.S - 236, 20), StringAlignment.Near, StringAlignment.Center, false);
                string szTxt = c.Size >= 1048576 ? (" · " + (c.Size / 1048576.0).ToString("0.0") + " MB") : (c.Size > 0 ? " · " + Math.Max(1, c.Size / 1024) + " KB" : "");
                Ui.Text(g, "v" + c.Version + szTxt, Ui.F(9f, false), Ui.TextLo, Ui.R(r.X / Ui.S + 18, r.Y / Ui.S + 53, r.Width / Ui.S - 236, 18), StringAlignment.Near, StringAlignment.Center, false);
                foreach (var b in ButtonsForCompanion(i))
                {
                    bool bh = (hoverBtnRow == i && hoverBtnAction == b.Action);
                    if (b.Style == 0)
                    {
                        Ui.FillRound(g, b.Rect, bh ? Color.FromArgb(110, 231, 183) : Color.FromArgb(52, 211, 153), Ui.P(10));
                        Ui.Text(g, b.Label, Ui.F(9.5f, true), Ui.AccentText, b.Rect, StringAlignment.Center);
                    }
                    else if (b.Style == 2)
                    {
                        if (bh) Ui.FillRound(g, b.Rect, Color.FromArgb(190, 220, 38, 38), Ui.P(10));
                        else Ui.StrokeRound(g, b.Rect, Color.FromArgb(85, 255, 255, 255), Ui.P(10), Math.Max(1f, Ui.S));
                        Ui.Text(g, b.Label, Ui.F(9.5f, bh), bh ? Color.White : Color.FromArgb(238, 226, 232, 240), b.Rect, StringAlignment.Center);
                    }
                    else
                    {
                        if (bh) Ui.FillRound(g, b.Rect, Color.FromArgb(40, 255, 255, 255), Ui.P(10));
                        Ui.StrokeRound(g, b.Rect, Color.FromArgb(90, 255, 255, 255), Ui.P(10), Math.Max(1f, Ui.S));
                        Ui.Text(g, b.Label, Ui.F(9.5f, true), Color.FromArgb(235, 240, 246, 250), b.Rect, StringAlignment.Center);
                    }
                }
            }
            g.ResetClip();
            PaintStoreScrollbar(g);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int nh = -1, na = -1, nr = -1, nc = -1;
            if (e.X >= Ui.P(xClose) && e.X <= Ui.P(xClose + 26) && e.Y >= Ui.P(yClose) && e.Y <= Ui.P(yClose + 26)) nc = 1;
            if (mode == 0 && InListArea(e.X, e.Y))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (!RowRect(i).Contains(e.Location)) continue;
                    nh = i;
                    foreach (var b in ButtonsFor(i))
                        if (b.Rect.Contains(e.Location)) { na = b.Action; nr = i; break; }
                    break;
                }
            }
            else if (mode == 1 && InListArea(e.X, e.Y))
            {
                for (int i = 0; i < compItems.Count; i++)
                {
                    if (!RowRect(i).Contains(e.Location)) continue;
                    nh = i;
                    foreach (var b in ButtonsForCompanion(i))
                        if (b.Rect.Contains(e.Location)) { na = b.Action; nr = i; break; }
                    break;
                }
            }
            if (nh != hover || na != hoverBtnAction || nr != hoverBtnRow || nc != hoverClose) { hover = nh; hoverBtnAction = na; hoverBtnRow = nr; hoverClose = nc; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; hoverBtnAction = -1; hoverBtnRow = -1; hoverClose = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= Ui.P(xClose) && e.X <= Ui.P(xClose + 26) && e.Y >= Ui.P(yClose) && e.Y <= Ui.P(yClose + 26)) { Hide(); return; }
            if (e.Y < Ui.P(60)) { BeginDrag(); return; }
            if (mode == 0 && InListArea(e.X, e.Y))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (!RowRect(i).Contains(e.Location)) continue;
                    foreach (var b in ButtonsFor(i))
                    {
                        if (!b.Rect.Contains(e.Location)) continue;
                        if (busy || loading) return;
                        if (b.Action == 0) Install(items[i]);
                        else if (b.Action == 1) ApplyTheme(items[i]);
                        else if (b.Action == 2) RemoveTheme(items[i]);
                        return;
                    }
                    OpenDetail(items[i]);
                    return;
                }
            }
            else if (mode == 1 && InListArea(e.X, e.Y))
            {
                for (int i = 0; i < compItems.Count; i++)
                {
                    if (!RowRect(i).Contains(e.Location)) continue;
                    foreach (var b in ButtonsForCompanion(i))
                    {
                        if (!b.Rect.Contains(e.Location)) continue;
                        if (busy || loading) return;
                        if (b.Action == 0) InstallCompanion(compItems[i]);
                        else if (b.Action == 1) ApplyCompanion(compItems[i]);
                        else if (b.Action == 2) RemoveCompanion(compItems[i]);
                        return;
                    }
                    OpenCompanionDetail(compItems[i]);
                    return;
                }
            }
        }
    }
}
