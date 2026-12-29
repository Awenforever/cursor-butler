using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using JadeUi;
using Microsoft.Win32;

namespace JadeCursor
{
    static class Native
    {
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool SystemParametersInfo(uint action, uint uiParam, IntPtr pvParam, uint winIni);
        public const uint SPI_SETCURSORS = 0x0057;
        public const uint SPI_SETCURSORSIZE = 0x2029;

        [DllImport("wtsapi32.dll", SetLastError = true)]
        public static extern bool WTSRegisterSessionNotification(IntPtr hWnd, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int maxCount);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    }

    // .NET Framework NotifyIcon has no MouseWheel event. Subclass the NotifyIcon's internal window
    // so WM_MOUSEWHEEL (sent by the taskbar to the icon's callback window) steps the cursor size.
    class TrayWheelHook : NativeWindow
    {
        const int WM_MOUSEWHEEL = 0x020A;
        NativeWindow inner;
        MethodInfo innerWndProc;
        Action<int> onWheel;

        public static void Attach(NotifyIcon ni, Action<int> wheel)
        {
            try
            {
                var fi = typeof(NotifyIcon).GetField("window", BindingFlags.Instance | BindingFlags.NonPublic);
                if (fi == null) return;
                var inner = fi.GetValue(ni) as NativeWindow;
                if (inner == null || inner.Handle == IntPtr.Zero) return;
                var hook = new TrayWheelHook();
                hook.inner = inner;
                hook.onWheel = wheel;
                hook.innerWndProc = typeof(NativeWindow).GetMethod("WndProc", BindingFlags.Instance | BindingFlags.NonPublic);
                hook.AssignHandle(inner.Handle);
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEWHEEL)
            {
                int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                if (delta != 0 && onWheel != null) onWheel(delta);
                return;
            }
            try
            {
                object[] p = new object[] { m };
                innerWndProc.Invoke(inner, p);
                m = (Message)p[0];
            }
            catch { }
        }
    }

    // Hidden top-level window that receives session (lock/unlock), power-resume and display-change
    // notifications, plus WM_APP_SET (size), WM_APP_SHOW (open main), WM_APP_FLYOUT, WM_APP_REFRESH.
    class MsgWindow : NativeWindow
    {
        public const int WM_WTSSESSION_CHANGE = 0x02B1;
        public const int WM_POWERBROADCAST = 0x0218;
        public const int WM_DISPLAYCHANGE = 0x007E;
        public const int WM_APP_SET = 0x8000 + 5;
        public const int WM_APP_SHOW = 0x8000 + 6;
        public const int WM_APP_FLYOUT = 0x8000 + 7;
        public const int WM_APP_REFRESH = 0x8000 + 8;
        public const int WM_APP_STORE = 0x8000 + 9;
        public const int WM_APP_COMP_STORE = 0x8000 + 19;
        public const int WM_APP_COMPANION_ON = 0x8000 + 10;
        public const int WM_APP_COMPANION_OFF = 0x8000 + 11;
        public const int WM_APP_COMPANION_CHG = 0x8000 + 12;
        public const int WM_APP_COMPANION_SWITCH = 0x8000 + 13;
        public const int WM_APP_EXIT = 0x8000 + 14;
        const int WTS_CONSOLE_CONNECT = 0x1;
        const int WTS_REMOTE_CONNECT = 0x3;
        const int WTS_SESSION_LOGON = 0x5;
        const int WTS_SESSION_UNLOCK = 0x8;
        const int PBT_APMRESUMESUSPEND = 0x7;
        const int PBT_APMRESUMEAUTOMATIC = 0x12;

        public MsgWindow()
        {
            var cp = new CreateParams();
            cp.ClassName = "STATIC";
            cp.Caption = "JadeCursorTrayMsgWnd";
            cp.Style = unchecked((int)0x80000000); // WS_POPUP, not visible
            cp.ExStyle = 0;
            cp.X = -30000;
            cp.Y = -30000;
            cp.Width = 1;
            cp.Height = 1;
            CreateHandle(cp);
            Native.WTSRegisterSessionNotification(Handle, 0); // NOTIFY_FOR_THIS_SESSION
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_WTSSESSION_CHANGE:
                    int ev = m.WParam.ToInt32();
                    if (ev == WTS_SESSION_UNLOCK || ev == WTS_SESSION_LOGON || ev == WTS_CONSOLE_CONNECT || ev == WTS_REMOTE_CONNECT)
                        Program.OnSessionEvent("锁屏解锁后");
                    break;
                case WM_POWERBROADCAST:
                    int pe = m.WParam.ToInt32();
                    if (pe == PBT_APMRESUMEAUTOMATIC || pe == PBT_APMRESUMESUSPEND)
                        Program.OnSessionEvent("睡眠唤醒后");
                    break;
                case WM_DISPLAYCHANGE:
                    Program.OnSessionEvent("显示设置变更后");
                    break;
                case WM_APP_SET:
                    Program.OnCliSet(m.WParam.ToInt32());
                    break;
                case WM_APP_SHOW:
                    TrayUi.ShowMain();
                    break;
                case WM_APP_FLYOUT:
                    TrayUi.ToggleFlyout();
                    break;
                case WM_APP_STORE:
                    ThemeStoreForm.ShowStore();
                    break;
                case WM_APP_COMP_STORE:
                    ThemeStoreForm.ShowStore(1);
                    break;
                case WM_APP_COMPANION_ON:
                    Program.OnCompanionOnMsg();
                    break;
                case WM_APP_COMPANION_OFF:
                    Program.OnCompanionOffMsg();
                    break;
                case WM_APP_COMPANION_CHG:
                    TrayUi.NotifyChanged();
                    break;
                case WM_APP_COMPANION_SWITCH:
                    {
                        Companion.SetActive(Companion.ActiveId);
                        TrayUi.NotifyChanged();
                    }
                    break;
                case WM_APP_REFRESH:
                    Program.ApplyDesired();   // re-apply in the interactive session so CLI switches refresh the live cursor
                    Program.UpdateTooltipPublic();
                    TrayUi.NotifyChanged();
                    break;
                case WM_APP_EXIT:
                    Program.UiExit();
                    break;
            }
            base.WndProc(ref m);
        }
    }

    public class UiTheme
    {
        public string Slug = "", Name = "", Version = "", Root = "", SchemeName = "";
    }

    // Generic multi-theme cursor manager: guards whatever scheme/size the user picked last and
    // manages any number of installed cursor themes (HKCU\Software\JadeCursor\Themes\<slug>).
    static class Program
    {
        static readonly string[] Roles = { "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person" };
        public static readonly int[] Sizes = { 32, 48, 64, 80, 96, 112, 128, 144, 160, 176, 192, 208, 224, 240, 256 };
        public const string AppName = "光标管家";
        const string RunName = "JadeCursor";
        const string CfgKey = @"Software\JadeCursor";
        const string MsgWndCaption = "JadeCursorTrayMsgWnd";
        const int GuardIntervalMs = 1000;
        static DateTime guardRetryAt = DateTime.MinValue;
        const string LegacyRootPrefix = "MousePointerTheme-";

        static NotifyIcon tray;
        static System.Windows.Forms.Timer guardTimer;
        static MsgWindow msgWin;
        static int pendingVerifies = 0;
        static DateTime nextVerifyAt = DateTime.MinValue;
        static string pendingReason = null;
        static DateTime lastBalloonAt = DateTime.MinValue;
        public static bool UiSyncing = false;

        public static string AppDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JadeCursor"); } }
        public static string BackupPath { get { return Path.Combine(AppDir, "backup-original.json"); } }

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Any(delegate(string a) { return a == "--replace"; }))
            {
                IntPtr oldWnd = FindMsgWindow();
                if (oldWnd != IntPtr.Zero) { Native.PostMessage(oldWnd, MsgWindow.WM_APP_EXIT, IntPtr.Zero, IntPtr.Zero); Thread.Sleep(500); }
            }
            int cliPx;
            if (TryGetSetArg(args, out cliPx)) { CliSet(cliPx); return; }
            string argTheme = GetArgValue(args, "--theme");
            if (argTheme != null) { bool ok = CliSwitchTheme(argTheme); Environment.Exit(ok ? 0 : 1); }
            string argRemove = GetArgValue(args, "--remove");
            if (argRemove != null) { bool ok = CliRemoveTheme(argRemove); Environment.Exit(ok ? 0 : 1); }
            if (args.Any(delegate(string a) { return a == "--check-update"; }))
            {
                try
                {
                    Net.UpdateInfo u = Net.FetchLatest();
                    CliLogLine("check-update latest=" + u.Version + " current=" + Net.SoftwareVersion + " newer=" + (Net.CompareVersion(u.Version, Net.SoftwareVersion) > 0));
                    Environment.Exit(0);
                }
                catch (Exception ex) { CliLogLine("check-update ERR " + ex.Message); Environment.Exit(2); }
            }
            if (args.Any(delegate(string a) { return a == "--companion-on"; }))
            {
                IntPtr hw = FindMsgWindow();
                if (hw != IntPtr.Zero) { Native.PostMessage(hw, MsgWindow.WM_APP_COMPANION_ON, IntPtr.Zero, IntPtr.Zero); return; }
                Companion.WriteEnabled(true);
                if (Companion.ReadActiveRaw().Length == 0) Companion.WriteActive(Companion.BuiltinId);
                Environment.Exit(Companion.StartActive() ? 0 : 1);
            }
            if (args.Any(delegate(string a) { return a == "--companion-off"; }))
            {
                IntPtr hw = FindMsgWindow();
                if (hw != IntPtr.Zero) { Native.PostMessage(hw, MsgWindow.WM_APP_COMPANION_OFF, IntPtr.Zero, IntPtr.Zero); return; }
                Companion.WriteEnabled(false);
                Environment.Exit(0);
            }
            if (args.Any(delegate(string a) { return a == "--companion-status"; }))
            {
                var cst = Companion.ReadStatus();
                var cse = Companion.ReadSettings(Companion.ActiveId);
                CliLogLine("companion enabled=" + (Companion.Enabled ? 1 : 0) + " active=" + Companion.ActiveId + " helper=" + (Companion.HelperAvailable ? 1 : 0) + " running=" + (cst.Running ? 1 : 0) + " holdsCursor=" + (Companion.HoldsCursor ? 1 : 0) + " mode=" + cse.Mode + " scale=" + cse.Scale + " hint=" + cse.Hint + " hintColor=" + cse.HintColor + " hintShape=" + cse.HintShape + " outline=" + cse.HintOutline + " fill=" + cse.HintFill + " toy=" + cse.Toy + " trail=" + cse.Trail + " sound=" + (cse.PawSound ? "on" : "off") + " yarn=" + (cse.PawYarn ? "on" : "off") + " state=" + cst.State + " fps=" + cst.Fps.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " wsMB=" + cst.WsMB.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " suspended=" + (cst.Suspended ? 1 : 0));
                Environment.Exit(0);
            }
            if (args.Any(delegate(string a) { return a == "--companion-list"; }))
            {
                var cl = Companion.List();
                CliLogLine("companion-list count=" + cl.Count);
                foreach (var e in cl) CliLogLine("  " + e.Id + " | " + e.Name + " | v" + e.Version + " | " + (e.Builtin ? "builtin" : "installed"));
                Environment.Exit(0);
            }
            {
                string cuse = GetArgValue(args, "--companion-use");
                if (cuse != null)
                {
                    IntPtr hw = FindMsgWindow();
                    if (hw != IntPtr.Zero)
                    {
                        Companion.WriteActive(cuse);
                        Companion.WriteEnabled(true);
                        Native.PostMessage(hw, MsgWindow.WM_APP_COMPANION_SWITCH, IntPtr.Zero, IntPtr.Zero);
                        CliLogLine("companion-use requested=" + cuse);
                        Environment.Exit(0);
                    }
                    Companion.SetActive(cuse);
                    CliLogLine("companion-use active=" + Companion.ActiveId);
                    Environment.Exit(0);
                }
            }
            {
                string cset = GetArgValue(args, "--companion-setting");
                if (cset != null)
                {
                    string cid = Companion.ActiveId;
                    var cs = Companion.ReadSettings(cid);
                    string toyAcc = null;
                    foreach (var kv in cset.Split(','))
                    {
                        int eq = kv.IndexOf('=');
                        if (eq <= 0)
                        {
                            string bare = kv.Trim().ToLowerInvariant();
                            if (toyAcc != null && (bare == "yarn" || bare == "paper" || bare == "bird" || bare == "butterfly" || bare == "mouse")) toyAcc += "," + bare;
                            continue;
                        }
                        string k = kv.Substring(0, eq).Trim().ToLowerInvariant(), v = kv.Substring(eq + 1).Trim().ToLowerInvariant();
                        if (k == "mode" && (v == "replace" || v == "follow")) cs.Mode = v;
                        else if (k == "hint" && (v == "off" || v == "on" || v == "auto" || v == "always")) cs.Hint = (v == "off") ? "off" : "on";
                        else if (k == "hintcolor" && (v == "default" || v == "custom" || v == "contrast")) cs.HintColor = v;
                        else if (k == "outline" && Companion.IsHexColor(v)) cs.HintOutline = v;
                        else if (k == "fill" && Companion.IsHexColor(v)) cs.HintFill = v;
                        else if (k == "scale") { int sc; if (int.TryParse(v, out sc)) cs.Scale = Math.Max(50, Math.Min(200, sc)); }
                        else if (k == "toy") { toyAcc = v; }
                        else if (k == "trail" && (v == "short" || v == "normal" || v == "long")) cs.Trail = v;
                        else if (k == "hintshape" && Companion.IsHintShape(v)) cs.HintShape = v;
                        else if (k == "coat" && Companion.IsCoat(v)) cs.Coat = v;
                        else if (k == "sound") cs.PawSound = (v == "on" || v == "1" || v == "true");
                        else if (k == "yarn") cs.PawYarn = (v == "on" || v == "1" || v == "true");
                    }
                    if (toyAcc != null) cs.Toy = Companion.NormalizeToyCsv(toyAcc);
                    Companion.SaveSettings(cid, cs);
                    IntPtr hw = FindMsgWindow();
                    if (hw != IntPtr.Zero) Native.PostMessage(hw, MsgWindow.WM_APP_COMPANION_CHG, IntPtr.Zero, IntPtr.Zero);
                    CliLogLine("companion-setting " + cid + " mode=" + cs.Mode + " scale=" + cs.Scale + " hint=" + cs.Hint + " hintColor=" + cs.HintColor + " hintShape=" + cs.HintShape + " outline=" + cs.HintOutline + " fill=" + cs.HintFill + " toy=" + cs.Toy + " trail=" + cs.Trail + " coat=" + cs.Coat + " sound=" + (cs.PawSound ? "on" : "off") + " yarn=" + (cs.PawYarn ? "on" : "off"));
                    Environment.Exit(0);
                }
            }
            if (args.Any(delegate(string a) { return a == "--self-check"; }))
            {
                try
                {
                    string[] scp = CfgSchemePaths();
                    int swant = GetCfgInt("DesiredSize", 0);
                    CliLogLine("self-check begin: theme=" + (GetCfgStr("SchemeName") ?? "-") + " desired=" + swant + " target=" + CursorLive.TargetPx(swant) + " dpiBucket=" + CursorLive.DpiBucket.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture));
                    CliLogLine("  companion: " + Companion.ActiveId + " enabled=" + (Companion.Enabled ? 1 : 0) + " running=" + (Companion.ReadStatus().Running ? 1 : 0) + " holdsCursor=" + (Companion.HoldsCursor ? 1 : 0) + " (" + Companion.StatusLine() + ")");
                    if (Companion.HoldsCursor)
                    {
                        CliLogLine("  companion holds hidden cursors -> cursor role check paused");
                        CliLogLine("self-check result=companion/ok");
                        Environment.Exit(0);
                    }
                    CursorLive.CheckResult scres = CursorLive.CheckAll(scp, swant);
                    foreach (string ln in scres.Lines) CliLogLine("  " + ln);
                    CliLogLine("self-check result=" + scres.Matched + "/" + CursorLive.RoleOrder.Length + (scres.AllOk ? " ok" : " FAIL"));
                    Environment.Exit(scres.AllOk ? 0 : 1);
                }
                catch (Exception ex) { CliLogLine("self-check ERR " + ex.Message); Environment.Exit(2); }
            }
            if (args.Any(delegate(string a) { return a == "--theme-list"; }))
            {
                try
                {
                    var list = Net.FetchThemeStore();
                    CliLogLine("theme-list count=" + list.Count);
                    foreach (var t in list) CliLogLine("  " + t.Id + " | " + t.Name + " | v" + t.Version + " | " + t.Size + " B");
                    Environment.Exit(0);
                }
                catch (Exception ex) { CliLogLine("theme-list ERR " + ex.Message); Environment.Exit(2); }
            }
            string argThemeInstall = GetArgValue(args, "--theme-install");
            if (argThemeInstall != null) { bool ok = CliInstallTheme(argThemeInstall); Environment.Exit(ok ? 0 : 1); }
            if (args.Any(delegate(string a) { return a == "--window"; }))
            {
                IntPtr hw = FindMsgWindow();
                if (hw != IntPtr.Zero) { Native.PostMessage(hw, MsgWindow.WM_APP_SHOW, IntPtr.Zero, IntPtr.Zero); return; }
            }
            if (args.Any(delegate(string a) { return a == "--flyout"; }))
            {
                IntPtr hw = FindMsgWindow();
                if (hw != IntPtr.Zero) { Native.PostMessage(hw, MsgWindow.WM_APP_FLYOUT, IntPtr.Zero, IntPtr.Zero); return; }
            }
            if (args.Any(delegate(string a) { return a == "--store"; }))
            {
                IntPtr hw = FindMsgWindow();
                if (hw != IntPtr.Zero) { Native.PostMessage(hw, MsgWindow.WM_APP_STORE, IntPtr.Zero, IntPtr.Zero); return; }
            }
            if (args.Any(delegate(string a) { return a == "--comp-store"; }))
            {
                IntPtr hw = FindMsgWindow();
                if (hw != IntPtr.Zero) { Native.PostMessage(hw, MsgWindow.WM_APP_COMP_STORE, IntPtr.Zero, IntPtr.Zero); return; }
            }

            bool isNew = false;
            Mutex mtx = null;
            for (int attempt = 0; attempt < 25; attempt++)
            {
                mtx = new Mutex(true, "Local\\JadeCursorTray", out isNew);
                if (isNew) break;
                mtx.Dispose(); mtx = null;
                Thread.Sleep(160);
            }
            using (mtx)
            {
                if (!isNew || mtx == null) return;
                Ui.InitDpi();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                MigrateCfg();
                tray = new NotifyIcon();
                tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                tray.Text = AppName;
                tray.MouseClick += delegate(object s, MouseEventArgs e)
                {
                    if (e.Clicks > 1) return;   // double click opens the main window
                    TrayUi.ToggleFlyout();      // left or right click: the glass flyout (打开主窗口 / 主题库… / 检查更新 / 退出)
                };
                tray.MouseDoubleClick += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left) TrayUi.ShowMain();
                };
                tray.Visible = true;
                TrayWheelHook.Attach(tray, delegate(int delta) { StepSize(delta > 0 ? 1 : -1); });
                msgWin = new MsgWindow();
                guardTimer = new System.Windows.Forms.Timer();
                guardTimer.Interval = GuardIntervalMs;
                guardTimer.Tick += delegate { GuardTick(); };
                guardTimer.Start();
                // v4.0.0: self-update check (once ~6s after start, then every 24h) + UI marshal anchor
                Net.UiInvoker = new Control();
                var uiAnchor = Net.UiInvoker.Handle;
                var firstUpd = new System.Windows.Forms.Timer();
                firstUpd.Interval = 6000;
                firstUpd.Tick += delegate { firstUpd.Stop(); Net.CheckForUpdates(false); };
                firstUpd.Start();
                var updTimer = new System.Windows.Forms.Timer();
                updTimer.Interval = 24 * 3600 * 1000;
                updTimer.Tick += delegate { Net.CheckForUpdates(false); };
                updTimer.Start();
                Companion.Boot();
                if (args.Any(delegate(string a) { return a == "--apply"; })) ApplyDesired();
                UpdateTooltip();
                if (args.Any(delegate(string a) { return a == "--window"; })) TrayUi.ShowMain();
                else if (args.Any(delegate(string a) { return a == "--flyout"; })) TrayUi.ToggleFlyout();
                Application.Run();
            }
        }

        // ---------- CLI ----------
        static bool TryGetSetArg(string[] args, out int px)
        {
            px = 0;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--set" && i + 1 < args.Length && int.TryParse(args[i + 1], out px)) return true;
                if (args[i].StartsWith("--set=", StringComparison.Ordinal) && int.TryParse(args[i].Substring(6), out px)) return true;
            }
            return false;
        }
        static string GetArgValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == name && i + 1 < args.Length) return args[i + 1];
                if (args[i].StartsWith(name + "=", StringComparison.Ordinal)) return args[i].Substring(name.Length + 1);
            }
            return null;
        }
        static IntPtr FindMsgWindow()
        {
            IntPtr found = IntPtr.Zero;
            uint me = (uint)Process.GetCurrentProcess().Id;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint pid;
                Native.GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                var sb = new StringBuilder(64);
                Native.GetWindowText(h, sb, 64);
                if (sb.ToString() == MsgWndCaption) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }
        static void NotifyTrayRefresh()
        {
            IntPtr h = FindMsgWindow();
            if (h != IntPtr.Zero) Native.PostMessage(h, MsgWindow.WM_APP_REFRESH, IntPtr.Zero, IntPtr.Zero);
            UpdateTooltip();
        }
        static void CliSet(int px)
        {
            if (Array.IndexOf(Sizes, px) < 0) return;
            IntPtr h = FindMsgWindow();
            if (h != IntPtr.Zero) { Native.PostMessage(h, MsgWindow.WM_APP_SET, (IntPtr)px, IntPtr.Zero); return; }
            ApplySize(px);
        }
        public static void OnCliSet(int px)
        {
            if (Array.IndexOf(Sizes, px) < 0) return;
            if (ApplySize(px)) { Balloon("光标大小：" + px + " px", false); TrayUi.NotifyChanged(); }
        }
        // `--theme <slug|name>`: switch to an installed theme (works with or without the tray running).
        static bool CliSwitchTheme(string key)
        {
            UiTheme t = FindTheme(key);
            if (t == null) return false;
            bool ok = ApplySchemeByName(t.SchemeName, false, true);
            if (ok) NotifyTrayRefresh();
            return ok;
        }
        // `--remove <slug|name>`: remove an installed theme (restores the original cursors if it was active).
        static bool CliRemoveTheme(string key)
        {
            UiTheme t = FindTheme(key);
            if (t == null) return false;
            bool ok = RemoveTheme(t.Slug);
            if (ok) NotifyTrayRefresh();
            return ok;
        }
        static void CliLogLine(string s)
        {
            try { File.AppendAllText(Path.Combine(AppDir, "tray-cli.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n"); } catch { }
        }
        // `--theme-install <id|name>`: fetch themes.json -> download zip -> sha256 -> setup --install --noapply (hot, no switch, no restart).
        static bool CliInstallTheme(string key)
        {
            try
            {
                CliLogLine("theme-install begin: " + key);
                var list = Net.FetchThemeStore();
                Net.StoreTheme hit = null;
                foreach (var t in list)
                    if (string.Equals(t.Id, key, StringComparison.OrdinalIgnoreCase) || string.Equals(t.Name, key, StringComparison.OrdinalIgnoreCase)) { hit = t; break; }
                if (hit == null) { CliLogLine("theme not found: " + key); return false; }
                int px = ReadBaseSize(); if (Array.IndexOf(Sizes, px) < 0) px = 96;
                string msg; bool ok = Net.InstallTheme(hit, px, out msg);
                CliLogLine((ok ? "OK " : "FAIL ") + msg);
                return ok;
            }
            catch (Exception ex) { CliLogLine("ERR " + ex.Message); return false; }
        }

        // ---------- config ----------
        static RegistryKey OpenCfg(bool writable)
        {
            return writable ? Registry.CurrentUser.CreateSubKey(CfgKey) : Registry.CurrentUser.OpenSubKey(CfgKey);
        }
        static int GetCfgInt(string name, int def)
        {
            using (var k = OpenCfg(false))
            {
                if (k == null) return def;
                object v = k.GetValue(name);
                if (v == null) return def;
                try { return Convert.ToInt32(v); } catch { return def; }
            }
        }
        static string GetCfgStr(string name)
        {
            using (var k = OpenCfg(false))
            {
                if (k == null) return null;
                object v = k.GetValue(name);
                return v == null ? null : v.ToString();
            }
        }
        static void SetCfg(string name, object value)
        {
            using (var k = OpenCfg(true)) { k.SetValue(name, value); }
        }
        static void DelCfg(string name)
        {
            using (var k = OpenCfg(true)) { if (k.GetValue(name) != null) k.DeleteValue(name, false); }
        }

        // ---------- registry helpers ----------
        public static string[] ReadRolesPublic() { return ReadRoles(); }
        static string[] ReadRoles()
        {
            using (var ck = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
            {
                if (ck == null) return null;
                var res = new string[Roles.Length];
                bool any = false;
                for (int i = 0; i < Roles.Length; i++)
                {
                    res[i] = ck.GetValue(Roles[i]) as string;
                    if (!string.IsNullOrEmpty(res[i])) any = true;
                }
                return any ? res : null;
            }
        }
        static int ReadSchemeSource()
        {
            using (var ck = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
            {
                if (ck == null) return 0;
                object v = ck.GetValue("Scheme Source");
                if (v == null) return 0;
                try { return Convert.ToInt32(v); } catch { return 0; }
            }
        }
        static int ReadBaseSize()
        {
            using (var ck = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
            {
                if (ck == null) return 32;
                object v = ck.GetValue("CursorBaseSize");
                if (v == null) return 32;
                try { return Convert.ToInt32(v); } catch { return 32; }
            }
        }
        static int ReadAccCursorSize()
        {
            using (var ak = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility"))
            {
                if (ak == null) return -1;
                object v = ak.GetValue("CursorSize");
                if (v == null) return -1;
                try { return Convert.ToInt32(v); } catch { return -1; }
            }
        }
        static int ExpectAccSize(int px) { return (px - 32) / 16 + 1; }

        static string[] CfgSchemePaths()
        {
            string raw = GetCfgStr("SchemePaths");
            if (string.IsNullOrEmpty(raw)) return null;
            string[] parts = raw.Split('|');
            if (parts.Length != Roles.Length) return null;
            return parts;
        }
        static bool PathsEqual(string[] a, string[] b)
        {
            if (a == null || b == null || a.Length != Roles.Length || b.Length != Roles.Length) return false;
            for (int i = 0; i < Roles.Length; i++)
            {
                bool ae = string.IsNullOrEmpty(a[i]), be = string.IsNullOrEmpty(b[i]);
                if (ae || be) { if (ae != be) return false; continue; }
                if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }
        static string[] SchemePathsFromRaw(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string[] parts = raw.Split(',');
            if (parts.Length < Roles.Length) return null;
            var res = new string[Roles.Length];
            int filled = 0;
            for (int i = 0; i < Roles.Length; i++)
            {
                string p = parts[i].Trim();
                if (p.Length == 0) continue;
                if (p.IndexOf("main.cpl", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                res[i] = Environment.ExpandEnvironmentVariables(p);
                filled++;
            }
            return filled >= 10 ? res : null;
        }
        static RegistryKey SchemesKey(bool hklm)
        {
            return hklm
                ? Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Cursors\Schemes")
                : Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes");
        }
        static string FindSchemeNameForPaths(string[] target, bool hklm)
        {
            using (var k = SchemesKey(hklm))
            {
                if (k == null) return null;
                foreach (var name in k.GetValueNames())
                {
                    if (name.Length == 0) continue;
                    var paths = SchemePathsFromRaw(k.GetValue(name) as string);
                    if (PathsEqual(paths, target)) return name;
                }
            }
            return null;
        }
        static string FindSchemeNameForRoot(string root)
        {
            try
            {
                root = root.TrimEnd('\\');
                using (var k = SchemesKey(false))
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
        static string CurrentSchemeLabel()
        {
            string[] cur = ReadRoles();
            if (cur == null) return "未设置";
            string n = FindSchemeNameForPaths(cur, false);
            if (n != null) return n;
            n = FindSchemeNameForPaths(cur, true);
            if (n != null) return n;
            return ReadSchemeSource() == 2 ? "系统默认方案" : "自定义方案";
        }
        static int NearestIndex(int px)
        {
            int best = 0, bestD = int.MaxValue;
            for (int i = 0; i < Sizes.Length; i++)
            {
                int d = Math.Abs(Sizes[i] - px);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }
        public static void UpdateTooltipPublic() { UpdateTooltip(); }
        static void UpdateTooltip()
        {
            string s = AppName;
            int px = ReadBaseSize();
            if (px >= 32 && px <= 256) s = AppName + " · " + CurrentSchemeLabel() + " · " + px + " px";
            if (s.Length > 62) s = s.Substring(0, 62);
            if (tray != null) tray.Text = s;
        }
        static void Msg(string text)
        {
            GlassDialog.Info(text);
        }
        static void Balloon(string text, bool urgent)
        {
            if (tray == null) return;
            DateTime now = DateTime.UtcNow;
            if (urgent && (now - lastBalloonAt).TotalSeconds < 6) return;
            lastBalloonAt = now;
            try { tray.ShowBalloonTip(2200, AppName, text, ToolTipIcon.Info); } catch { }
        }

        // ---------- installed themes ----------
        public static List<UiTheme> UiInstalledThemes()
        {
            var res = new List<UiTheme>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(CfgKey + @"\Themes"))
                {
                    if (k != null)
                    {
                        foreach (var slug in k.GetSubKeyNames())
                        {
                            using (var s = k.OpenSubKey(slug))
                            {
                                if (s == null) continue;
                                res.Add(new UiTheme
                                {
                                    Slug = slug,
                                    Name = (s.GetValue("Name") as string) ?? slug,
                                    Version = (s.GetValue("Version") as string) ?? "",
                                    Root = (s.GetValue("Root") as string) ?? "",
                                    SchemeName = (s.GetValue("SchemeName") as string) ?? ((s.GetValue("Name") as string) ?? slug)
                                });
                            }
                        }
                    }
                }
            }
            catch { }
            if (res.Count == 0)
            {
                // discovery fallback for pre-v3 installs (no Themes registry yet, no writes)
                try
                {
                    string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    foreach (var d in Directory.GetDirectories(lad, LegacyRootPrefix + "*"))
                    {
                        if (!File.Exists(Path.Combine(d, "Arrow.cur"))) continue;
                        string slug = Path.GetFileName(d).Substring(LegacyRootPrefix.Length);
                        string scheme = FindSchemeNameForRoot(d);
                        if (scheme == null) continue;
                        res.Add(new UiTheme { Slug = slug, Name = scheme, Version = "", Root = d, SchemeName = scheme });
                    }
                }
                catch { }
            }
            res.Sort(delegate(UiTheme a, UiTheme b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            return res;
        }
        static UiTheme FindTheme(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            foreach (var t in UiInstalledThemes())
            {
                if (string.Equals(t.Slug, key, StringComparison.OrdinalIgnoreCase)) return t;
                if (string.Equals(t.Name, key, StringComparison.OrdinalIgnoreCase)) return t;
                if (string.Equals(t.SchemeName, key, StringComparison.OrdinalIgnoreCase)) return t;
            }
            return null;
        }
        static void MigrateCfg()
        {
            if (GetCfgStr("SchemePaths") != null) return;
            if (GetCfgInt("DesiredSize", 0) <= 0) return;
            string[] cur = ReadRoles();
            using (var k = SchemesKey(false))
            {
                if (k != null && cur != null)
                {
                    foreach (var name in k.GetValueNames())
                    {
                        if (name.Length == 0) continue;
                        var paths = SchemePathsFromRaw(k.GetValue(name) as string);
                        if (paths == null) continue;
                        if (PathsEqual(paths, cur))
                        {
                            SetCfg("SchemeName", name);
                            SetCfg("SchemeSource", 1);
                            SetCfg("SchemePaths", string.Join("|", paths));
                            return;
                        }
                    }
                }
            }
        }

        // ---------- native restore of the global original backup ----------
        static Dictionary<string, string> ParseFlatJson(string json)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(json, "\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:\\s*(?:\"((?:[^\"\\\\]|\\\\.)*)\"|(-?\\d+))"))
            {
                string k = m.Groups[1].Value.Replace("\\\\", "\u0001").Replace("\\\"", "\"").Replace("\\/", "/").Replace("\u0001", "\\");
                string v = m.Groups[2].Success
                    ? m.Groups[2].Value.Replace("\\\\", "\u0001").Replace("\\\"", "\"").Replace("\\/", "/").Replace("\u0001", "\\")
                    : m.Groups[3].Value;
                d[k] = v;
            }
            return d;
        }
        static bool RestoreOriginalBackupNative()
        {
            try
            {
                if (!File.Exists(BackupPath)) return false;
                var b = ParseFlatJson(File.ReadAllText(BackupPath, Encoding.UTF8));
                using (var ck = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
                {
                    foreach (var role in Roles)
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
                Native.SystemParametersInfo(Native.SPI_SETCURSORS, 0, IntPtr.Zero, 3);
                Native.SystemParametersInfo(Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                return true;
            }
            catch { return false; }
        }
        // Remove one installed theme. If it is the currently active scheme, restore the original cursors.
        static bool RemoveTheme(string slug)
        {
            try
            {
                string cfgSub = CfgKey + @"\Themes\" + slug;
                string schemeName = null, root = null;
                using (var k = Registry.CurrentUser.OpenSubKey(cfgSub))
                {
                    if (k == null) return false;
                    schemeName = (k.GetValue("SchemeName") as string) ?? (k.GetValue("Name") as string);
                    root = k.GetValue("Root") as string;
                }
                string[] schemePaths = null;
                if (!string.IsNullOrEmpty(schemeName))
                {
                    using (var sk = SchemesKey(false))
                    {
                        if (sk != null) schemePaths = SchemePathsFromRaw(sk.GetValue(schemeName) as string);
                    }
                }
                bool active = schemePaths != null && PathsEqual(ReadRoles(), schemePaths);
                if (active)
                {
                    RestoreOriginalBackupNative();
                    DelCfg("DesiredSize");
                    DelCfg("SchemePaths");
                    DelCfg("SchemeName");
                    DelCfg("SchemeSource");
                }
                if (!string.IsNullOrEmpty(schemeName))
                {
                    using (var sk = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes", true))
                        if (sk != null && sk.GetValue(schemeName) != null) sk.DeleteValue(schemeName, false);
                }
                try { Registry.CurrentUser.DeleteSubKeyTree(cfgSub, false); } catch { }
                try
                {
                    string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (!string.IsNullOrEmpty(root) && Directory.Exists(root) &&
                        Path.GetFileName(root).StartsWith(LegacyRootPrefix, StringComparison.OrdinalIgnoreCase) &&
                        Path.GetFullPath(root).StartsWith(Path.GetFullPath(lad), StringComparison.OrdinalIgnoreCase))
                        Directory.Delete(root, true);
                }
                catch { }
                UpdateTooltip();
                return true;
            }
            catch { return false; }
        }

        // ---------- apply ----------
        static void WriteSchemeRegistry(string[] paths, int src, string name)
        {
            using (var ck = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
            {
                for (int i = 0; i < Roles.Length; i++) ck.SetValue(Roles[i], paths[i] ?? "", RegistryValueKind.String);
                ck.SetValue("Scheme Source", src, RegistryValueKind.DWord);
            }
            if (src == 1 && !string.IsNullOrEmpty(name))
            {
                using (var sk = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors\Schemes"))
                {
                    sk.SetValue(name, string.Join(",", paths), RegistryValueKind.ExpandString);
                }
            }
        }
        public static bool ApplySize(int px, bool force = false)
        {
            if (Array.IndexOf(Sizes, px) < 0) return false;
            try
            {
                using (var ck = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
                {
                    ck.SetValue("CursorBaseSize", px, RegistryValueKind.DWord);
                }
                using (var ak = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Accessibility"))
                {
                    ak.SetValue("CursorSize", ExpectAccSize(px), RegistryValueKind.DWord);
                }
                if (force || !Companion.HoldsCursor)
                {
                    Native.SystemParametersInfo(Native.SPI_SETCURSORSIZE, 0, (IntPtr)px, 3);
                    Native.SystemParametersInfo(Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                    try
                    {
                        string[] sp = CfgSchemePaths();
                        if (sp == null) sp = ReadRoles();
                        bool fb;
                        CursorLive.EnsureLive(sp, px, out fb);
                    }
                    catch { }
                }
                SetCfg("DesiredSize", px);
                UpdateTooltip();
                return true;
            }
            catch { return false; }
        }
        public static bool ApplyDesired()
        {
            int want = GetCfgInt("DesiredSize", 0);
            if (want <= 0) return false;
            string[] sp = CfgSchemePaths();
            if (sp != null)
            {
                int src = GetCfgInt("SchemeSource", 1);
                WriteSchemeRegistry(sp, src, GetCfgStr("SchemeName"));
            }
            return ApplySize(want);
        }
        // Force a live cursor refresh even while a companion / preview claims to hold the cursors.
        public static void ApplyDesiredForce()
        {
            try
            {
                int want = GetCfgInt("DesiredSize", 0);
                if (want <= 0) want = ReadBaseSize();
                string[] sp = CfgSchemePaths();
                if (sp != null)
                {
                    int src = GetCfgInt("SchemeSource", 1);
                    WriteSchemeRegistry(sp, src, GetCfgStr("SchemeName"));
                }
                ApplySize(want, true);
            }
            catch { }
        }
        static bool StateOk()
        {
            int want = GetCfgInt("DesiredSize", 0);
            if (want <= 0) return true;
            if (ReadBaseSize() != want) return false;
            if (ReadAccCursorSize() != ExpectAccSize(want)) return false;
            string[] sp = CfgSchemePaths();
            if (sp != null)
            {
                if (ReadSchemeSource() != GetCfgInt("SchemeSource", 1)) return false;
                if (!PathsEqual(ReadRoles(), sp)) return false;
            }
            try
            {
                string[] spc = CfgSchemePaths();
                if (spc != null) { if (!CursorLive.CheckAll(spc, want).AllOk) return false; }
                else if (!CursorLive.LiveMatches(want)) return false;
            }
            catch { }
            return true;
        }

        static void StepSize(int dir)
        {
            int cur = GetCfgInt("DesiredSize", 0);
            if (cur <= 0) cur = ReadBaseSize();
            int idx = NearestIndex(cur);
            int ni = Math.Max(0, Math.Min(Sizes.Length - 1, idx + dir));
            if (ni == idx && Sizes[idx] == cur)
            {
                Balloon("已是" + (dir > 0 ? "最大" : "最小") + "档：" + Sizes[idx] + " px", false);
                return;
            }
            int px = Sizes[ni];
            if (ApplySize(px)) { Balloon("光标大小：" + px + " px" + (dir > 0 ? " ↑" : " ↓"), false); TrayUi.NotifyChanged(); }
        }

        // Core switch: apply a scheme (by registry name) and make it (plus current size) the guarded target.
        static bool ApplySchemeByName(string name, bool hklm, bool quiet)
        {
            try
            {
                string raw = null;
                using (var k = SchemesKey(hklm))
                {
                    if (k != null) raw = k.GetValue(name) as string;
                }
                string[] paths = SchemePathsFromRaw(raw);
                if (paths == null)
                {
                    if (!quiet) Msg("该方案不完整，无法切换。");
                    return false;
                }
                int src = hklm ? 2 : 1;
                using (var ck = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
                {
                    for (int i = 0; i < Roles.Length; i++)
                    {
                        ck.SetValue(Roles[i], paths[i] ?? "", RegistryValueKind.String);
                    }
                    ck.SetValue("Scheme Source", src, RegistryValueKind.DWord);
                }
                SetCfg("SchemeName", name);
                SetCfg("SchemeSource", src);
                SetCfg("SchemePaths", string.Join("|", paths));
                int px = ReadBaseSize();
                if (Array.IndexOf(Sizes, px) < 0) px = 96;
                ApplySize(px);
                UpdateTooltip();
                return true;
            }
            catch (Exception ex)
            {
                if (!quiet) Msg("切换方案失败：" + ex.Message);
                return false;
            }
        }
        public static List<SchemeEntry> UiListSchemes()
        {
            var res = new List<SchemeEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // 1) installed themes first
            foreach (var t in UiInstalledThemes())
            {
                if (string.IsNullOrEmpty(t.SchemeName)) continue;
                string raw = null;
                using (var k = SchemesKey(false))
                {
                    if (k != null) raw = k.GetValue(t.SchemeName) as string;
                }
                var paths = SchemePathsFromRaw(raw);
                if (paths == null) continue;
                if (!seen.Add(t.SchemeName)) continue;
                res.Add(new SchemeEntry { Name = t.SchemeName, Hklm = false, Paths = paths, IsTheme = true, Slug = t.Slug, Version = t.Version });
            }
            // 2) other HKCU schemes, then HKLM schemes
            foreach (bool hklm in new bool[] { false, true })
            {
                try
                {
                    using (var k = SchemesKey(hklm))
                    {
                        if (k == null) continue;
                        var names = new List<string>(k.GetValueNames());
                        names.Sort(StringComparer.OrdinalIgnoreCase);
                        foreach (var name in names)
                        {
                            if (name.Length == 0) continue;
                            var paths = SchemePathsFromRaw(k.GetValue(name) as string);
                            if (paths == null) continue;
                            if (!hklm && !seen.Add(name)) continue;
                            if (hklm && FindTheme(name) != null) continue;
                            res.Add(new SchemeEntry { Name = name, Hklm = hklm, Paths = paths, IsTheme = false });
                        }
                    }
                }
                catch { }
            }
            return res;
        }
        static void SelectScheme(string name, bool hklm)
        {
            ApplySchemeByName(name, hklm, false);
        }

        static void RestoreOriginal()
        {
            if (!File.Exists(BackupPath)) { Msg("未找到原始光标备份（%LOCALAPPDATA%\\JadeCursor\\backup-original.json）。"); return; }
            if (RestoreOriginalBackupNative())
            {
                DelCfg("DesiredSize");
                DelCfg("SchemeName");
                DelCfg("SchemeSource");
                DelCfg("SchemePaths");
                UpdateTooltip();
                Msg("已还原安装前的光标方案与大小。");
            }
            else Msg("还原失败。");
        }

        static string FindSetupExe()
        {
            string s = GetCfgStr("SetupExe");
            if (!string.IsNullOrEmpty(s) && File.Exists(s)) return s;
            string lad = Path.Combine(AppDir, "JadeCursorSetup.exe");
            if (File.Exists(lad)) return lad;
            string sib = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "JadeCursorSetup.exe");
            if (File.Exists(sib)) return sib;
            return null;
        }

        // ---------- session events / guard ----------
        public static void OnSessionEvent(string reason)
        {
            if (Companion.HoldsCursor) { TrayUi.NotifyChanged(); return; }
            int want = GetCfgInt("DesiredSize", 0);
            if (want <= 0) return;
            bool wasOk = StateOk();
            ApplyDesired();
            pendingVerifies = 2;
            nextVerifyAt = DateTime.UtcNow.AddMilliseconds(1200);
            pendingReason = reason;
            if (!wasOk) Balloon("已自动恢复光标 " + want + " px（" + reason + "）", true);
            TrayUi.NotifyChanged();
        }

        static void GuardTick()
        {
            if (Companion.HoldsCursor) return;
            int want = GetCfgInt("DesiredSize", 0);
            if (want <= 0) return;
            DateTime now = DateTime.UtcNow;
            if (pendingVerifies > 0 && now >= nextVerifyAt)
            {
                pendingVerifies--;
                nextVerifyAt = now.AddMilliseconds(1800);
                if (!StateOk())
                {
                    ApplyDesired();
                    if (StateOk())
                    {
                        Balloon("已自动恢复光标 " + want + " px" + (pendingReason != null ? "（" + pendingReason + "）" : ""), true);
                        TrayUi.NotifyChanged();
                    }
                }
                return;
            }
            if (!StateOk())
            {
                if (now < guardRetryAt) return;
                guardRetryAt = now.AddSeconds(4);
                ApplyDesired();
                if (StateOk())
                {
                    Balloon("已自动恢复光标 " + want + " px", true);
                    TrayUi.NotifyChanged();
                }
            }
        }

        // ---------- run key ----------
        public static bool UiRunValue()
        {
            using (var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                return rk != null && rk.GetValue(RunName) != null;
            }
        }
        public static void UiSetAutostart(bool on)
        {
            using (var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (rk == null) return;
                if (on)
                {
                    foreach (var name in rk.GetValueNames())
                        if (name.StartsWith("MousePointerTheme-", StringComparison.OrdinalIgnoreCase)) rk.DeleteValue(name, false);
                    rk.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray --apply", RegistryValueKind.String);
                }
                else if (rk.GetValue(RunName) != null) rk.DeleteValue(RunName, false);
            }
        }

        // ---------- hooks used by the UI (JadeCursorUi.cs) ----------
        public static int UiPx() { return ReadBaseSize(); }
        public static bool UiGuard { get { return true; } }
        public static void UiSetGuard(bool on) { }
        public static string UiSchemeLabel() { return CurrentSchemeLabel(); }
        public static bool UiSchemeSystem() { return ReadSchemeSource() == 2; }
        public static string UiCurrentArrowPath()
        {
            var cur = ReadRoles();
            return cur != null ? cur[0] : null;
        }
        public static void UiSelectScheme(SchemeEntry en)
        {
            if (en == null) return;
            SelectScheme(en.Name, en.Hklm);
            TrayUi.NotifyChanged();
        }
        public static bool UiSelectTheme(string slug)
        {
            var t = FindTheme(slug);
            if (t == null) return false;
            bool ok = ApplySchemeByName(t.SchemeName, false, true);
            TrayUi.NotifyChanged();
            return ok;
        }
        public static bool UiRemoveTheme(string slug)
        {
            bool ok = RemoveTheme(slug);
            TrayUi.NotifyChanged();
            return ok;
        }
        public static bool UiCanRestore() { return File.Exists(BackupPath); }
        // ---------- v4.4.0: store / detail / hot-reload helpers ----------
        public static UiTheme FindInstalledForStore(string id, string name)
        {
            foreach (var t in UiInstalledThemes())
            {
                bool hit = ((id ?? "").Length > 0 && t.Slug.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0)
                    || string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.SchemeName, name, StringComparison.OrdinalIgnoreCase);
                if (hit) return t;
            }
            return null;
        }
        public static string[] UiSchemePathsByName(string name, bool hklm)
        {
            string raw = null;
            using (var k = SchemesKey(hklm)) { if (k != null) raw = k.GetValue(name) as string; }
            return SchemePathsFromRaw(raw);
        }
        public static bool UiSchemeActive(string[] paths) { return PathsEqual(ReadRoles(), paths); }
        public static bool UiIsStoreThemeActive(Net.StoreTheme e)
        {
            var t = FindInstalledForStore(e.Id, e.Name);
            if (t == null) return false;
            var p = UiSchemePathsByName(t.SchemeName, false);
            return p != null && PathsEqual(ReadRoles(), p);
        }
        public static bool UiApplyStoreTheme(Net.StoreTheme e)
        {
            var t = FindInstalledForStore(e.Id, e.Name);
            if (t == null) return false;
            bool ok = ApplySchemeByName(t.SchemeName, false, true);
            TrayUi.NotifyChanged();
            return ok;
        }
        public static bool UiRemoveStoreTheme(Net.StoreTheme e)
        {
            var t = FindInstalledForStore(e.Id, e.Name);
            if (t == null) return false;
            bool ok = RemoveTheme(t.Slug);
            TrayUi.NotifyChanged();
            return ok;
        }
        public static void UiReapplyActive()
        {
            try { ApplyDesired(); } catch { }
            TrayUi.NotifyChanged();
        }
        public static void UiRestore() { RestoreOriginal(); TrayUi.NotifyChanged(); }
        public static string SelfCheckReport()
        {
            StringBuilder sb = new StringBuilder();
            string[] scp = CfgSchemePaths();
            int want = GetCfgInt("DesiredSize", 0);
            int target = want > 0 ? CursorLive.TargetPx(want) : 0;
            sb.AppendLine("方案：" + (GetCfgStr("SchemeName") ?? "-") + " · " + want + " → " + target + " px");
            sb.AppendLine("光标替身：" + Companion.ActiveId + (Companion.Enabled ? " 已开启" : " 已关闭") + " · " + Companion.StatusLine());
            if (Companion.HoldsCursor)
            {
                sb.AppendLine("替身正在替换光标（隐藏 17 槽），守护与光标校验已暂停");
                return sb.ToString();
            }
            if (scp == null) { sb.AppendLine("未安装主题"); return sb.ToString(); }
            CursorLive.CheckResult r = CursorLive.CheckAll(scp, want);
            foreach (var st in r.Roles)
                sb.AppendLine((st.Ok ? "✔ " : "✘ ") + st.Role + "  " + st.Live + (st.Ok ? "" : "  ≠ " + (st.Expect ?? "(无文件)")));
            sb.AppendLine(r.AllOk ? ("全部正常（" + r.Matched + "/" + CursorLive.RoleOrder.Length + "）") : ("异常 " + (CursorLive.RoleOrder.Length - r.Matched) + " 项：守护将自动修复"));
            return sb.ToString();
        }
        public static void UiSelfCheck()
        {
            string report;
            try { report = SelfCheckReport(); } catch (Exception ex) { report = "自检失败：" + ex.Message; }
            GlassDialog.Info(report);
        }
        public static string UiSetupExe() { return FindSetupExe(); }
        public static void UiOpenSetup()
        {
            string s = FindSetupExe();
            if (s == null) { Msg("未找到安装向导 JadeCursorSetup.exe。"); return; }
            try { Process.Start(s); } catch (Exception ex) { Msg("无法启动向导：" + ex.Message); }
        }
        public static void UiShowMain() { TrayUi.ShowMain(); }
        public static void UiNotify() { TrayUi.NotifyChanged(); }
        // ---------- v4.6.0: companion facade ----------
        public static void NotifyCompanionChanged() { try { TrayUi.NotifyChanged(); } catch { } }
        public static List<CompanionEntry> UiCompanionList() { return Companion.List(); }
        public static bool UiCompanionEnabled() { return Companion.Enabled; }
        public static string UiCompanionActive() { return Companion.ActiveId; }
        public static CompanionSettings UiCompanionSettings(string id) { return Companion.ReadSettings(id); }
        public static CompanionStatus UiCompanionStatus() { return Companion.ReadStatus(); }
        public static string UiCompanionStatusLine() { return Companion.StatusLine(); }
        public static bool UiCompanionHelperAvailable() { return Companion.AvailableFor(Companion.ActiveId); }
        public static void UiCompanionSetActive(string id) { Companion.SetActive(id); TrayUi.NotifyChanged(); }
        public static void UiCompanionAfterInstall(string id) { Companion.RestartIfActive(id); TrayUi.NotifyChanged(); }
        public static void UiCompanionSetEnabled(bool on) { Companion.SetEnabled(on); TrayUi.NotifyChanged(); }
        public static void UiCompanionSaveSettings(string id, CompanionSettings s) { Companion.SaveSettings(id, s); TrayUi.NotifyChanged(); }
        public static bool UiCompanionRemove(string id) { bool ok = Companion.Remove(id); TrayUi.NotifyChanged(); return ok; }
        // ---------- v5.2.0: gear settings dialog (startup modes) ----------
        const string SvcTaskName = "JadeCursorLogon";
        const string AdminTaskName = "JadeCursorAdmin";
        public static bool IsElevated()
        {
            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                    return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
        static bool TaskExists(string name)
        {
            try
            {
                var psi = new ProcessStartInfo { FileName = "schtasks.exe", Arguments = "/Query /TN \"" + name + "\"", UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return false;
                    p.WaitForExit(8000);
                    return p.HasExited && p.ExitCode == 0;
                }
            }
            catch { return false; }
        }
        static int RunTaskCmd(string name, bool create, bool highest, bool elevate)
        {
            string args;
            if (create)
                args = "/Create /TN \"" + name + "\" /TR \"\\\"" + Application.ExecutablePath + "\\\" --tray --apply\" /SC ONLOGON /F" + (highest ? " /RL HIGHEST" : "");
            else
                args = "/Delete /TN \"" + name + "\" /F";
            try
            {
                var psi = new ProcessStartInfo { FileName = "schtasks.exe", Arguments = args, UseShellExecute = elevate, CreateNoWindow = !elevate };
                if (elevate) { psi.Verb = "runas"; psi.WindowStyle = ProcessWindowStyle.Hidden; }
                using (var p = Process.Start(psi))
                {
                    if (p == null) return -1;
                    if (!p.WaitForExit(20000)) { try { p.Kill(); } catch { } return -1; }
                    return p.ExitCode;
                }
            }
            catch { return -1; }
        }
        public static bool UiServiceModeActive() { return TaskExists(SvcTaskName); }
        public static bool UiSetServiceMode(bool on)
        {
            RunTaskCmd(SvcTaskName, on, false, false);
            bool now = TaskExists(SvcTaskName);
            if (on != now && !IsElevated())
            {
                // creating a logon task for an admin account needs elevation on a standard desktop token
                RunTaskCmd(SvcTaskName, on, false, true);
                now = TaskExists(SvcTaskName);
            }
            return on ? now : !now;
        }
        public static bool UiAdminModeActive() { return TaskExists(AdminTaskName); }
        public static bool UiSetAdminStart(bool on)
        {
            bool elev = IsElevated();
            RunTaskCmd(AdminTaskName, on, on, !elev);
            return on ? TaskExists(AdminTaskName) : !TaskExists(AdminTaskName);
        }
        public static bool UiRestartAdmin()
        {
            try
            {
                var psi = new ProcessStartInfo { FileName = Application.ExecutablePath, Arguments = "--tray --apply --window --replace", UseShellExecute = true, Verb = "runas" };
                var p = Process.Start(psi);
                return p != null;
            }
            catch { return false; }
        }
        public static void UiCheckUpdates() { try { Net.CheckForUpdates(true); } catch { } }
        // ---------- v5.2.0: companion store cache / update from main list ----------
        static List<Net.StoreCompanion> compStore;
        static DateTime compStoreAt = DateTime.MinValue;
        static bool compStoreFetching;
        public static void UiEnsureCompanionStore()
        {
            if (compStoreFetching) return;
            if (compStore != null && (DateTime.UtcNow - compStoreAt).TotalSeconds < 180) return;
            compStoreFetching = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var got = Net.FetchCompanionStore();
                    if (got != null && got.Count > 0)
                    {
                        compStore = got;
                        compStoreAt = DateTime.UtcNow;
                        Net.Post(delegate { try { TrayUi.NotifyChanged(); } catch { } });
                    }
                }
                catch { }
                finally { compStoreFetching = false; }
            });
        }
        public static string UiCompanionNewerVersion(string id, string installed)
        {
            var list = compStore;
            if (list == null) return null;
            foreach (var c in list)
                if (string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase))
                    return Net.CompareVersion(c.Version, installed ?? "") > 0 ? c.Version : null;
            return null;
        }
        public static void UiCompanionInstallOrUpdate(string id, Action<bool, string> done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false; string msg = "";
                try
                {
                    var list = Net.FetchCompanionStore();
                    Net.StoreCompanion hit = null;
                    if (list != null) foreach (var c in list) if (string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase)) { hit = c; break; }
                    if (hit == null) msg = "未在替身库找到该替身：" + id;
                    else ok = Net.InstallCompanion(hit, out msg);
                    if (ok && list != null) { compStore = list; compStoreAt = DateTime.UtcNow; try { Companion.RestartIfActive(id); } catch { } }
                }
                catch (Exception ex) { msg = ex.Message; }
                Net.Post(delegate { try { NotifyCompanionChanged(); } catch { } if (done != null) done(ok, msg); });
            });
        }
        public static void OnCompanionOnMsg() { Companion.SetEnabled(true); TrayUi.NotifyChanged(); }
        public static void OnCompanionOffMsg() { Companion.SetEnabled(false); TrayUi.NotifyChanged(); }
        public static void UiExit()
        {
            try { if (tray != null) tray.Visible = false; } catch { }
            Application.Exit();
        }
    }
}
