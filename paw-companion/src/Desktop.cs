using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("JadeCursorPaw (PawCursor MIT)")]
[assembly: System.Reflection.AssemblyProduct("JadeCursorPaw")]
[assembly: System.Reflection.AssemblyVersion("1.5.4.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.5.4.0")]

partial class DesktopCat : Form
{
    [StructLayout(LayoutKind.Sequential)]
    struct CursorState
    {
        public int size, flags; public IntPtr cursor; public Point pos;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public int size, width, height;
        public short planes, depth;
        public int format, length, x, y, used, important;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        public byte op, flags, opacity, alpha;
    }
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorState c);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pt, int mode);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header info, uint usage, out IntPtr pixels, IntPtr file, int offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr target, ref Point topLeft, ref Size size, IntPtr dc, ref Point source, uint key, ref Blend blend, uint mode);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr z, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000;
            return p;
        }
    }
    protected override bool ShowWithoutActivation
    {
        get
        {
            return true;
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0xff)
            ReadWheel(m.LParam);
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == 1)
        {
            ToggleStudio();
            return;
        }
        if (m.Msg == 0x84)
        {
            m.Result = new IntPtr(-1);
            return;
        }
        base.WndProc(ref m);
    }
    IntPtr dc, dib, dibPixels, previous, monitor;
    Bitmap bitmap;
    Graphics bmpGraphics;
    readonly byte[] rawBuf = new byte[64];
    int side, selected = 1;
    Rectangle area;
    float scale, dpi = 1;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly EventWaitHandle quit;
    readonly NotifyIcon tray = new NotifyIcon();
    readonly StudioWindow studio = new StudioWindow();
    readonly LaserOverlay laserOverlay = new LaserOverlay();
    readonly Icon icon;
    readonly bool test;
    bool hotkeyRegistered, firstRun;
    [StructLayout(LayoutKind.Sequential)]
    struct Device
    {
        public ushort page, usage; public uint flags; public IntPtr target;
    }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Device[] dev, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header);
    void ReadWheel(IntPtr h)
    {
        uint offset = (uint)(8 + 2 * IntPtr.Size), len = 64;
        uint read = GetRawInputData(h, 0x10000003, rawBuf, ref len, offset);
        if (read == UInt32.MaxValue || read < offset + 8 || len > 64 || rawBuf[0] != 0)
            return;
        int pos = (int)offset + 4;
        if ((BitConverter.ToUInt16(rawBuf, pos) & 0x400) != 0)
        {
            wheel -= BitConverter.ToInt16(rawBuf, pos + 2);
            if (!test && timer.Interval > 10) timer.Interval = 10;
        }
    }

    static readonly string[] coats = { "黑猫", "橘猫", "白猫 · 灰心", "三花", "美短 · 银虎斑", "狸花", "暹罗猫", "奶牛猫", "布偶猫", "英短蓝猫", "金渐层", "银渐层" };
    static readonly string[] actions = { "idle", "walk", "run", "pawLeft", "pawRight", "pawBoth", "stretch", "loading", "roll", "meow", "purr360", "spinFall", "sit", "lieDown", "sleep", "wake" };
    static readonly int[] levels = { 0, 15, 35, 65, 100 };
    // ---- companion mode (cursor-butler integration) ----
    static bool companion;
    static int companionCoat, companionScalePct = 100, companionOwnerPid;
    static bool companionSound = true, companionYarn = true;
    static string companionStatus = "", companionLog = "", companionRegId = "";
    static DateTime companionStart = DateTime.MinValue, companionLastStatus = DateTime.MinValue, companionLastRegPoll = DateTime.MinValue;
    static long companionFrames;
    static string companionHint = "on", companionHintColor = "default", companionHintOutline = "#FF3B30", companionHintFill = "#FFFFFF", companionHintShape = "default", companionHintStyle = "ring";
    static bool companionPreview;
    static int companionPreviewX, companionPreviewY, companionPreviewW = 640, companionPreviewH = 350;
    static long companionPreviewHwnd;
    bool hintHeld;
    DateTime lastHideBoost = DateTime.MinValue;
    DateTime lastPreviewPoll = DateTime.MinValue;
    readonly PawHintOverlay hintOverlay = new PawHintOverlay();
    readonly PawToyOverlay toyOverlay = new PawToyOverlay();
    static string companionToy = "yarn";
    static bool companionToyFromReg;
    // persistent toy physics + autonomous life session (all toy / virtual-pointer coordinates are area-local pixels)
    bool toyPlaced, toyGrabbed;
    double toyX, toyY, toyVX, toyVY;
    double lastInputSec = -1;
    Point lastRealPos;
    int lastRealButtons;
    string lifeMode = "off";
    bool lifeHideHint, lifeFastInit, lifeTuneArmed;
    double lifeScale = 1, observeDur = 55, lifeT = 0, findDur = 1.2, windT = 0.5, watchT = 0.7, stalkDur = 2.5, pauseT = 1.5, wakeAt = 0;
    double lifePlayLeft = 0, lifeAutoSwatAt = -9;
    double vpX = 0, vpY = 0, fixX = 0, fixY = 0, pawDestX = 0, pawDestY = 0;
    int swatSide, wanderLegs;
    Random lifeRng = new Random();
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snap, ref PROCESSENTRY32W pe);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snap, ref PROCESSENTRY32W pe);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PROCESSENTRY32W { public uint dwSize; public uint cntUsage; public uint th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID; public uint cntThreads; public uint th32ParentProcessID; public int pcPriClassBase; public uint dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile; }
    static bool OwnerAlive(int pid)
    {
        IntPtr snap = CreateToolhelp32Snapshot(0x2, 0);
        if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return true;
        try
        {
            var pe = new PROCESSENTRY32W(); pe.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W));
            if (Process32FirstW(snap, ref pe))
                do { if ((int)pe.th32ProcessID == pid) return true; } while (Process32NextW(snap, ref pe));
            return false;
        }
        finally { CloseHandle(snap); }
    }
    readonly Effects effects;
    readonly HashSet<string> seen = new HashSet<string>();
    readonly string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PawCursor", "settings.txt");
    static readonly int TestFrames = 512 + 24 * coats.Length;
    bool paused, ready, drawing, started, yarn = true, hideFromCapture = true, laserTrail = true, toyReaction = true;
    int coat, lang, cursorToy, wheel, count, priorButtons, priorVol;
    string customCursorPath = "";
    double last, raise, lastVolume = -1;
    Point anchor;
    bool dragging;
    string demo = "";
    class Input
    {
        public Point pointer;
        public int press, scroll, volume, toy;
        public bool grab, busy, reset, toyReaction;
        public string demo;
        public double time, dt;
    }
    class Pose
    {
        public Point origin;
        public string state;
        public int hit;
        public bool voice;
        public PointF? ball;
    }
    StudioWindow.State BuildStudioState(float monitorDpi)
    {
        return new StudioWindow.State
        {
            Coat = coat,
            Size = selected,
            VolumeIndex = Math.Max(0, Array.IndexOf(levels, effects.Volume)),
            Lang = lang,
            CursorToy = cursorToy,
            Yarn = yarn,
            HideFromCapture = hideFromCapture,
            LaserTrail = laserTrail,
            ToyReaction = toyReaction,
            CustomCursorPath = customCursorPath,
            Paused = paused,
            Dpi = monitorDpi
        };
    }
    void ApplyCaptureAffinity()
    {
        if (test || !IsHandleCreated) return;
        // WDA_EXCLUDEFROMCAPTURE (0x11) hides the overlay from screenshots/recordings on Win10 2004+ & Win11.
        // Never fall back to WDA_MONITOR (0x01) which would paint a black box in captures.
        SetWindowDisplayAffinity(Handle, hideFromCapture ? 0x11u : 0x00u);
        laserOverlay.SetCaptureHide(hideFromCapture);
    }
    void ApplyCursorToy()
    {
        if (test) return;
        if (paused || cursorToy == CursorToys.Default)
        {
            CursorToys.Restore();
            laserOverlay.HideOverlay();
            return;
        }
        if (!CursorToys.Apply(cursorToy, customCursorPath, test))
        {
            cursorToy = CursorToys.Default;
            CursorToys.Restore();
            laserOverlay.HideOverlay();
        }
        else if (cursorToy != CursorToys.Laser || !laserTrail)
        {
            laserOverlay.HideOverlay();
        }
    }
    void PickCustomCursor()
    {
        if (test) return;
        bool wasTop = studio.TopMost;
        try
        {
            studio.TopMost = false;
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = Locale.Get(lang).CursorDialogTitle;
                dlg.Filter = "Cursor / Image (*.cur;*.ico;*.png)|*.cur;*.ico;*.png|All Files (*.*)|*.*";
                dlg.CheckFileExists = true;
                if (!String.IsNullOrEmpty(customCursorPath) && Directory.Exists(Path.GetDirectoryName(customCursorPath)))
                    dlg.InitialDirectory = Path.GetDirectoryName(customCursorPath);
                if (dlg.ShowDialog(studio) == DialogResult.OK)
                {
                    customCursorPath = dlg.FileName;
                    cursorToy = CursorToys.Custom;
                    ApplyCursorToy();
                    SaveOptions();
                    SyncStudio();
                }
            }
        }
        finally
        {
            if (!studio.IsDisposed) studio.TopMost = wasTop;
        }
    }
    static void CompanionLog(string msg)
    {
        try { if (!String.IsNullOrEmpty(companionLog)) File.AppendAllText(companionLog, DateTime.Now.ToString("HH:mm:ss.fff ") + msg + "\r\n"); } catch { }
    }
    void StartCompanionWatch()
    {
        CompanionLog("start pid=" + Process.GetCurrentProcess().Id + " coat=" + companionCoat + " scale=" + companionScalePct + " owner=" + companionOwnerPid);
        if (companionOwnerPid <= 0) return;
        var t = new Thread(delegate()
        {
            try
            {
                IntPtr h = OpenProcess(0x00100000, false, companionOwnerPid);
                if (h != IntPtr.Zero) { WaitForSingleObject(h, 0xFFFFFFFF); CloseHandle(h); }
                else
                {
                    // token/integrity mismatch can deny OpenProcess: fall back to a snapshot poll without handle access
                    CompanionLog("owner OpenProcess failed err=" + Marshal.GetLastWin32Error() + " -> polling");
                    while (OwnerAlive(companionOwnerPid)) Thread.Sleep(500);
                }
            }
            catch { }
            try
            {
                CompanionLog("owner exited -> close");
                if (IsHandleCreated) BeginInvoke((Action)delegate { Close(); });
            }
            catch { }
        });
        t.IsBackground = true;
        t.Start();
    }
    static bool IsHex6(string s)
    {
        if (String.IsNullOrEmpty(s)) return false;
        string t = s.Trim();
        if (t.StartsWith("#")) t = t.Substring(1);
        if (t.Length != 6) return false;
        for (int i = 0; i < 6; i++) { char c = t[i]; if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false; }
        return true;
    }
    static bool IsHintShape(string s)
    {
        return s == "default" || s == "ring" || s == "star";
    }
    static void CompanionReadHint()
    {
        if (String.IsNullOrEmpty(companionRegId)) { if (companionPreview) companionHint = "on"; return; }
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\JadeCursor\Companion\Settings\" + companionRegId))
            {
                if (k != null)
                {
                    object v = k.GetValue("HotspotHint");
                    if (v != null) companionHint = v.ToString().Trim().ToLowerInvariant() == "off" ? "off" : "on";
                    v = k.GetValue("HintColor");
                    if (v != null) { string c = v.ToString().Trim().ToLowerInvariant(); if (c == "default" || c == "custom" || c == "contrast") companionHintColor = c; }
                    v = k.GetValue("HintOutline");
                    if (v != null && IsHex6(v.ToString())) companionHintOutline = v.ToString().Trim().ToUpperInvariant();
                    v = k.GetValue("HintFill");
                    if (v != null && IsHex6(v.ToString())) companionHintFill = v.ToString().Trim().ToUpperInvariant();
                    v = k.GetValue("HintShape");
                    if (v != null) { string hs = v.ToString().Trim().ToLowerInvariant(); if (IsHintShape(hs)) companionHintShape = hs; }
                    v = k.GetValue("HintStyle");
                    if (v != null && v.ToString().Trim().Length > 0) companionHintStyle = v.ToString().Trim().ToLowerInvariant();
                    v = k.GetValue("Prop_toy");
                    if (v != null)
                    {
                        string t = v.ToString().Trim().ToLowerInvariant();
                        if (t == "yarn" || t == "mouse" || t == "paper" || t == "none") { companionToy = t; companionToyFromReg = true; }
                    }
                }
            }
        }
        catch { }
        if (companionPreview) companionHint = "on";
    }
    void CompanionPollSettings()
    {
        if (String.IsNullOrEmpty(companionRegId)) return;
        if ((DateTime.UtcNow - companionLastRegPoll).TotalMilliseconds < 400) return;
        companionLastRegPoll = DateTime.UtcNow;
        CompanionReadHint();
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\JadeCursor\Companion\Settings\" + companionRegId))
            {
                if (k == null) return;
                object sc = k.GetValue("Scale");
                if (sc != null)
                {
                    int v = Math.Max(50, Math.Min(200, Convert.ToInt32(sc)));
                    if (v != companionScalePct) { companionScalePct = v; ready = false; CompanionLog("settings scale=" + v); }
                }
                object sn = k.GetValue("PawSound");
                if (sn != null)
                {
                    bool on = Convert.ToInt32(sn) != 0;
                    if (on != companionSound) { companionSound = on; effects.SetVolume(on ? 35 : 0); CompanionLog("settings sound=" + (on ? 1 : 0)); }
                }
                object yn = k.GetValue("PawYarn");
                if (yn != null)
                {
                    bool on = Convert.ToInt32(yn) != 0;
                    if (on != companionYarn) { companionYarn = on; yarn = on; CompanionLog("settings yarn=" + (on ? 1 : 0)); }
                }
            }
        }
        catch { }
    }
    // ---- autonomous life (companion toy mode): observe -> find/approach -> swat/chase/stalk/wander -> tired -> sleep ... ----
    double LifeRnd(double a, double b) { return a + (b - a) * lifeRng.NextDouble(); }
    double LifeRest() { return 41.8 * scale * dpi; }
    double LifeRestDir(double ux, double uy) { const double dv = .374606593415912; return LifeRest() / Math.Sqrt(ux * ux + (uy / dv) * (uy / dv)); }
    double LifeArrive() { return LifeRest() * .75 + 26 * dpi; }
    double LifeReach() { return 26 * dpi + 96 * dpi; }
    void LifeLog(string s) { if (!companionPreview) CompanionLog("life " + s); }
    void SetPawPointer(Input input, double x, double y, double ax, double ay, double aw, double ah)
    {
        double m = 70 * dpi;
        vpX = Math.Max(m, Math.Min(aw - m, x)); vpY = Math.Max(m, Math.Min(ah - m, y));
        input.pointer = new Point((int)Math.Round(ax + vpX), (int)Math.Round(ay + vpY));
        input.press = 0; input.scroll = 0; input.grab = false; input.volume = 0;
    }
    void HoldPawPoint(double cx, double cy)
    {
        double yaw = kitten.path.yaw, ux = Math.Sin(yaw), uy = Math.Cos(yaw);
        double rest = LifeRestDir(ux, uy);
        fixX = cx + ux * rest; fixY = cy + uy * rest;
    }
    void EnterPawWindup(double cx, double cy, double ux, double uy)
    {
        lifeMode = "windup"; lifeT = 0; windT = LifeRnd(0.35, 0.75);
        fixX = cx + ux * LifeRestDir(ux, uy); fixY = cy + uy * LifeRestDir(ux, uy);
        LifeLog("windup");
    }
    void DoPawSwat(Input input, double nowSec, double cx, double cy, double ux, double uy, double bd, double ax, double ay)
    {
        double rest = LifeRestDir(ux, uy);
        double rp = Math.Min(bd, Math.Max(rest, bd - 70 * dpi));
        fixX = cx + ux * rp; fixY = cy + uy * rp;
        vpX = fixX; vpY = fixY;
        input.pointer = new Point((int)Math.Round(ax + vpX), (int)Math.Round(ay + vpY));
        input.press = (swatSide++ % 2 == 0) ? 1 : 2;
        lifeAutoSwatAt = nowSec; lifeMode = "watch"; lifeT = 0; watchT = LifeRnd(0.55, 1.15);
        LifeLog("swat press=" + input.press);
    }
    void StartPawStalk(double cx, double cy) { lifeMode = "stalk"; lifeT = 0; stalkDur = LifeRnd(2.2, 4.6); HoldPawPoint(cx, cy); LifeLog("stalk"); }
    void StartPawPause(double cx, double cy) { lifeMode = "pause"; lifeT = 0; pauseT = LifeRnd(0.7, 2.4); HoldPawPoint(cx, cy); LifeLog("pause"); }
    void StartPawWander(double aw, double ah)
    {
        lifeMode = "wander"; lifeT = 0;
        double m = 110 * dpi;
        for (int k = 0; k < 12; k++)
        {
            double tx = LifeRnd(m, Math.Max(m + 1, aw - m)), ty = LifeRnd(m, Math.Max(m + 1, ah - m));
            if (Math.Sqrt((tx - kitten.x) * (tx - kitten.x) + (ty - kitten.y) * (ty - kitten.y)) > 150 * dpi || k == 11) { pawDestX = tx; pawDestY = ty; break; }
        }
        LifeLog("wander");
    }
    void GoTired(double aw, double ah)
    {
        lifeMode = "tired"; lifeT = 0;
        double m = 130 * dpi;
        for (int k = 0; k < 14; k++)
        {
            double tx = LifeRnd(m, Math.Max(m + 1, aw - m)), ty = LifeRnd(m, Math.Max(m + 1, ah - m));
            if (Math.Sqrt((tx - kitten.x) * (tx - kitten.x) + (ty - kitten.y) * (ty - kitten.y)) > 190 * dpi || k == 13) { pawDestX = tx; pawDestY = ty; break; }
        }
        LifeLog("tired");
    }
    void PawLifeTick(Input input, double nowSec, double dt, double ax, double ay, double aw, double ah)
    {
        if (!lifeFastInit)
        {
            lifeFastInit = true;
            int lf = 0;
            if (int.TryParse(Environment.GetEnvironmentVariable("PAWCURSOR_LIFE_FAST"), out lf) && lf > 1) { lifeScale = lf; lifeRng = new Random(424242); }
        }
        if (!lifeTuneArmed) { lifeTuneArmed = true; kitten.restLieAt = 1e9; kitten.restSleepAt = 1e9; observeDur = LifeRnd(48, 78); }
        lifeT += dt;
        double cx = kitten.x, cy = kitten.y;
        double bx = toyX - cx, by = toyY - cy, bd = Math.Sqrt(bx * bx + by * by) + 1e-6;
        if (lifeMode == "return")
        {
            double rdx = input.pointer.X - ax - cx, rdy = input.pointer.Y - ay - cy;
            double rd = Math.Sqrt(rdx * rdx + rdy * rdy);
            if (rd <= LifeArrive() + 18 * dpi)
            {
                lifeMode = "off"; lifeHideHint = false; lifeT = 0; observeDur = LifeRnd(48, 78);
                LifeLog("arrived");
            }
            return; // Kitten follows the real pointer natively (visible run/walk over)
        }
        if (lifeMode == "off")
        {
            double idle = lastInputSec < 0 ? 0 : nowSec - lastInputSec;
            if (idle >= observeDur / lifeScale && !toyGrabbed && !Down(1))
            {
                lifeMode = "find"; lifeHideHint = true; lifeT = 0; findDur = LifeRnd(1.0, 1.8);
                lifePlayLeft = LifeRnd(240, 360) / lifeScale; swatSide = lifeRng.Next(2);
                LifeLog("start");
            }
            return;
        }
        bool inPlay = lifeMode == "find" || lifeMode == "approach" || lifeMode == "windup" || lifeMode == "watch" || lifeMode == "chase" || lifeMode == "stalk" || lifeMode == "wander" || lifeMode == "pause";
        if (inPlay)
        {
            lifePlayLeft -= dt;
            if (lifePlayLeft <= 0 && lifeMode != "windup") { GoTired(aw, ah); return; }
        }
        double ux = bx / bd, uy = by / bd;
        double reach = LifeReach();
        if (lifeMode == "find")
        {
            if (lifeT >= findDur) { lifeMode = "approach"; lifeT = 0; }
            return;
        }
        if (lifeMode == "approach")
        {
            if (bd <= reach) { EnterPawWindup(cx, cy, ux, uy); return; }
            SetPawPointer(input, toyX, toyY, ax, ay, aw, ah);
            return;
        }
        if (lifeMode == "windup")
        {
            if (bd > reach + 90 * dpi) { lifeMode = "approach"; lifeT = 0; return; }
            SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
            if (lifeT >= windT)
            {
                double tv = Math.Sqrt(toyVX * toyVX + toyVY * toyVY);
                if (bd <= reach + 20 * dpi && tv < 260 * dpi) DoPawSwat(input, nowSec, cx, cy, ux, uy, bd, ax, ay);
                else if (bd > reach + 20 * dpi && tv < 120 * dpi) { lifeMode = "approach"; lifeT = 0; }
            }
            return;
        }
        if (lifeMode == "watch")
        {
            SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
            if (lifeT >= watchT)
            {
                lifeAutoSwatAt = -9;
                double w = lifeRng.NextDouble();
                if (w < 0.50) { lifeMode = "chase"; lifeT = 0; LifeLog("chase"); }
                else if (w < 0.70) StartPawStalk(cx, cy);
                else if (w < 0.90) StartPawWander(aw, ah);
                else StartPawPause(cx, cy);
            }
            return;
        }
        if (lifeMode == "chase")
        {
            if (bd <= reach) { EnterPawWindup(cx, cy, ux, uy); return; }
            SetPawPointer(input, toyX, toyY, ax, ay, aw, ah);
            if (bd > 640 * dpi && lifeT > 10) StartPawStalk(cx, cy);
            return;
        }
        if (lifeMode == "stalk" || lifeMode == "pause")
        {
            SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
            if (lifeT >= (lifeMode == "stalk" ? stalkDur : pauseT))
            {
                double w = lifeRng.NextDouble();
                if (w < 0.56) { lifeMode = "chase"; lifeT = 0; LifeLog("chase"); }
                else if (w < 0.74) StartPawStalk(cx, cy);
                else if (w < 0.90) StartPawWander(aw, ah);
                else StartPawPause(cx, cy);
            }
            return;
        }
        if (lifeMode == "wander")
        {
            double wdx = pawDestX - cx, wdy = pawDestY - cy, wd = Math.Sqrt(wdx * wdx + wdy * wdy);
            if (wd <= LifeArrive()) { StartPawPause(cx, cy); return; }
            SetPawPointer(input, pawDestX, pawDestY, ax, ay, aw, ah);
            if (lifeT > 22) StartPawPause(cx, cy);
            return;
        }
        if (lifeMode == "tired")
        {
            double tdx = pawDestX - cx, tdy = pawDestY - cy, td = Math.Sqrt(tdx * tdx + tdy * tdy);
            if (td <= LifeArrive())
            {
                lifeMode = "tosleep"; lifeT = 0; lifeAutoSwatAt = -9;
                HoldPawPoint(cx, cy);
                SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
                kitten.restLieAt = 4.5; kitten.restSleepAt = 7.5;
                LifeLog("tosleep");
                return;
            }
            SetPawPointer(input, pawDestX, pawDestY, ax, ay, aw, ah);
            return;
        }
        if (lifeMode == "tosleep")
        {
            SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
            if (kitten.state == "sleep")
            {
                lifeMode = "sleep"; lifeT = 0; kitten.restLieAt = 9.0; kitten.restSleepAt = 12.5;
                wakeAt = nowSec + LifeRnd(35, 105) / lifeScale;
                LifeLog("sleep");
            }
            else if (lifeT > 14) { lifeMode = "sleep"; lifeT = 0; wakeAt = nowSec + LifeRnd(35, 105) / lifeScale; LifeLog("sleep-fb"); }
            return;
        }
        if (lifeMode == "sleep")
        {
            SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
            if (nowSec >= wakeAt)
            {
                if (lifeRng.NextDouble() < 0.65)
                {
                    double a = LifeRnd(0, Math.PI * 2), ux2 = Math.Cos(a), uy2 = Math.Sin(a);
                    double gap = LifeRestDir(ux2, uy2) + 46 * dpi;
                    fixX = cx + ux2 * gap; fixY = cy + uy2 * gap;
                    SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
                    kitten.restLieAt = 1e9; kitten.restSleepAt = 1e9;
                    lifeMode = "waking"; lifeT = 0; LifeLog("wake");
                }
                else wakeAt = nowSec + LifeRnd(35, 105) / lifeScale;
            }
            return;
        }
        if (lifeMode == "waking")
        {
            if (kitten.state == "idle" || kitten.state == "walk" || kitten.state == "sit" || lifeT > 10)
            {
                lifeMode = "find"; lifeT = 0; findDur = LifeRnd(0.8, 1.5);
                lifePlayLeft = LifeRnd(14, 30) / lifeScale;
                LifeLog("wakeplay");
            }
            return;
        }
    }
    void CompanionWriteStatus(Pose pose)
    {
        companionFrames++;
        if ((DateTime.UtcNow - companionLastStatus).TotalMilliseconds < 250) return;
        companionLastStatus = DateTime.UtcNow;
        if (String.IsNullOrEmpty(companionStatus)) return;
        try
        {
            double up = Math.Max(0.001, (DateTime.UtcNow - companionStart).TotalSeconds);
            double fps = companionFrames / up;
            double ws = 0;
            try { ws = Process.GetCurrentProcess().WorkingSet64 / 1048576.0; } catch { }
            var sb = new StringBuilder();
            sb.Append("pid=").Append(Process.GetCurrentProcess().Id).Append('\n');
            sb.Append("mode=follow\nscale=").Append(companionScalePct).Append("\nhint=").Append(companionPreview ? "on" : companionHint).Append("\nholdsCursor=").Append(hintHeld ? 1 : 0).Append("\nsuspended=0\nstate=").Append(pose.state).Append('\n');
            sb.Append("frames=").Append(companionFrames).Append("\nfps=").Append(fps.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("uptimeMs=").Append((long)(up * 1000)).Append("\nox=").Append(pose.origin.X).Append("\noy=").Append(pose.origin.Y).Append("\nwsMB=").Append(ws.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            string tmp = companionStatus + ".tmp";
            File.WriteAllText(tmp, sb.ToString());
            if (File.Exists(companionStatus)) File.Delete(companionStatus);
            File.Move(tmp, companionStatus);
        }
        catch { }
    }
    void SyncStudio()
    {
        tray.Text = Locale.Get(lang).TrayText;
        studio.SyncState(BuildStudioState(dpi));
    }
    void ToggleStudio()
    {
        if (test || companion || IsDisposed) return;
        if (studio.Visible)
        {
            studio.HidePanel();
            return;
        }
        Point pt = Cursor.Position;
        IntPtr mon = MonitorFromPoint(pt, 2);
        uint dx, dy;
        float monDpi = GetDpiForMonitor(mon, 0, out dx, out dy) == 0 ? dx / 96f : 1f;
        Rectangle work = Screen.FromPoint(pt).WorkingArea;
        studio.OpenNear(pt, work, BuildStudioState(monDpi));
    }
    void SaveOptions()
    {
        if (test || companion)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            string line1 = String.Join(",", coat, selected, effects.Volume, yarn ? 1 : 0, lang, hideFromCapture ? 1 : 0, cursorToy, laserTrail ? 1 : 0, toyReaction ? 1 : 0);
            string body = String.IsNullOrEmpty(customCursorPath) ? line1 : line1 + Environment.NewLine + customCursorPath;
            File.WriteAllText(config, body);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    void LoadOptions()
    {
        int volume = 35;
        lang = Locale.Detect();
        firstRun = !test && !companion && !File.Exists(config);
        string source = config;
        if (!File.Exists(source))
        {
            string dir = Path.GetDirectoryName(config);
            string prev = Path.Combine(dir, "options-independent.txt");
            string legacy = Path.Combine(dir, "options.txt");
            if (File.Exists(prev))
                source = prev;
            else if (File.Exists(legacy))
                source = legacy;
        }
        if (!test && !companion && File.Exists(source))
        {
            try
            {
                string[] lines = File.ReadAllLines(source);
                if (lines.Length > 0)
                {
                    int[] values = Array.ConvertAll(lines[0].Split(','), int.Parse);
                    if (values.Length >= 4 && values[0] >= 0 && values[0] < coats.Length && values[1] >= 0 && values[1] < 3 && Array.IndexOf(levels, values[2]) >= 0)
                    {
                        coat = values[0];
                        selected = values[1];
                        volume = values[2];
                        yarn = values[3] != 0;
                        if (source == config && values.Length >= 5 && values[4] >= 0 && values[4] < Locale.Count)
                            lang = values[4];
                        if (source == config && values.Length >= 6)
                            hideFromCapture = values[5] != 0;
                        if (source == config && values.Length >= 7 && values[6] >= 0 && values[6] < CursorToys.Count)
                            cursorToy = values[6];
                        if (source == config && values.Length >= 8)
                            laserTrail = values[7] != 0;
                        if (source == config && values.Length >= 9)
                            toyReaction = values[8] != 0;
                    }
                    if (source == config && lines.Length >= 2)
                    {
                        string p = lines[1].Trim();
                        if (File.Exists(p)) customCursorPath = p;
                        else if (cursorToy == CursorToys.Custom) cursorToy = CursorToys.Default;
                    }
                    else if (cursorToy == CursorToys.Custom)
                    {
                        cursorToy = CursorToys.Default;
                    }
                }
            }
            catch (Exception) {/* Invalid or unavailable settings use defaults. */}
        }
        if (companion)
        {
            coat = Math.Max(0, Math.Min(coats.Length - 1, companionCoat));
            selected = 1; hideFromCapture = false; cursorToy = CursorToys.Default; laserTrail = false; toyReaction = false; yarn = companionYarn;
            volume = companionSound ? 35 : 0;
        }
        effects.SetVolume(volume);
        tray.Text = Locale.Get(lang).TrayText;
    }
    DesktopCat(EventWaitHandle stop, bool testing)
    {
        test = testing;
        quit = stop;
        if (companion) companionStart = DateTime.UtcNow;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(-20000, -20000, 1, 1);
        AutoScaleMode = AutoScaleMode.None;
        Text = companion ? "JadeCursorPaw" : "PawCursor";
        icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Icon = icon;
        tray.MouseUp += delegate(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right)
                ToggleStudio();
        };
        tray.DoubleClick += delegate
        {
            Close();
        };

        effects = new Effects(test);
        studio.CoatPicked += id =>
        {
            coat = id;
            SaveOptions();
            SyncStudio();
        };
        studio.CursorPicked += id =>
        {
            cursorToy = id;
            ApplyCursorToy();
            SaveOptions();
            SyncStudio();
        };
        studio.CustomCursorRequested += delegate
        {
            PickCustomCursor();
        };
        studio.LaserTrailToggled += delegate
        {
            laserTrail = !laserTrail;
            if (!laserTrail) laserOverlay.HideOverlay();
            SaveOptions();
            SyncStudio();
        };
        studio.ToyReactionToggled += delegate
        {
            toyReaction = !toyReaction;
            SaveOptions();
            SyncStudio();
        };
        studio.ActionPicked += act =>
        {
            if (!paused) demo = act;
        };
        studio.SizePicked += id =>
        {
            selected = id;
            ready = false;
            SaveOptions();
            SyncStudio();
        };
        studio.VolumePicked += idx =>
        {
            effects.SetVolume(levels[idx]);
            SaveOptions();
            SyncStudio();
            if (!paused && idx != 0)
                demo = "meow";
        };
        studio.YarnToggled += delegate
        {
            yarn = !yarn;
            SaveOptions();
            SyncStudio();
        };
        studio.CaptureHideToggled += delegate
        {
            hideFromCapture = !hideFromCapture;
            ApplyCaptureAffinity();
            SaveOptions();
            SyncStudio();
        };
        studio.LangPicked += id =>
        {
            lang = id;
            SaveOptions();
            SyncStudio();
        };
        studio.PauseToggled += delegate
        {
            paused = !paused;
            ready = false;
            if (paused)
            {
                demo = "";
                Hide();
                effects.Stop();
                wheel = 0;
            }
            ApplyCursorToy();
            timer.Interval = paused ? 160 : 10;
            SyncStudio();
        };
        studio.QuitRequested += delegate
        {
            Close();
        };
        LoadOptions();
        if (companion) { CompanionReadHint(); if (companionToyFromReg) yarn = companionToy == "yarn"; }
        tray.Visible = !test && !companion;
        timer.Interval = 10;
        timer.Tick += Tick;
        Shown += Start;
        FormClosed += delegate
        {
            if (hintHeld) { PawCursors.RestoreAll(); hintHeld = false; }
            hintOverlay.HideOverlay();
            toyOverlay.HideOverlay();
            CursorToys.Restore();
            laserOverlay.HideOverlay();
            EndRenderer();
        };
    }
    async void Start(object sender, EventArgs args)
    {
        try
        {
            if (!test)
            {
                RegisterRawInputDevices(new[] { new Device { page = 1, usage = 2, flags = 0x100, target = Handle } }, 1, (uint)Marshal.SizeOf(typeof(Device)));
                if (!companion)
                {
                    hotkeyRegistered = RegisterHotKey(Handle, 1, 0x0001, 0x50); // Alt + P
                    ApplyCaptureAffinity();
                    ApplyCursorToy();
                }
                else StartCompanionWatch();
            }
            timer.Start();
            await BeginRenderer();
            started = true;
            if (firstRun)
            {
                SaveOptions();
                ToggleStudio();
            }
        }
        catch (Exception ex) { Fail(ex); }
    }
    void Fail(Exception ex)
    {
        if (IsDisposed)
            return;
        timer.Stop();
        count = -1;
        if (test)
            Console.Error.WriteLine(ex);
        else
            MessageBox.Show(ex.Message, "PawCursor");
        Close();
    }
    void Release()
    {
        if (bmpGraphics != null)
        {
            bmpGraphics.Dispose();
            bmpGraphics = null;
        }
        if (bitmap != null)
        {
            bitmap.Dispose();
            bitmap = null;
        }
        if (dc != IntPtr.Zero)
        {
            SelectObject(dc, previous);
            DeleteObject(dib);
            DeleteDC(dc);
            dc = IntPtr.Zero;
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CursorToys.Restore();
            if (hotkeyRegistered && IsHandleCreated)
            {
                UnregisterHotKey(Handle, 1);
                hotkeyRegistered = false;
            }
            timer.Dispose();
            effects.Dispose();
            tray.Visible = false;
            tray.Dispose();
            studio.Dispose();
            laserOverlay.Dispose();
            hintOverlay.Dispose();
            toyOverlay.Dispose();
            icon.Dispose();
            Release();
        }
        base.Dispose(disposing);
    }
    void CreateSurface()
    {
        scale = companion ? (companionScalePct / 100f * 1.16f) : new[] { .7f, 1.16f, 1.54f }[selected];
        int n = Math.Min(960, (int)Math.Ceiling(216 * scale * dpi));
        if (n == side)
            return;
        Release();
        side = n;
        dc = CreateCompatibleDC(IntPtr.Zero);
        var h = new Header { size = 40, width = n, height = -n, planes = 1, depth = 32 };
        dib = CreateDIBSection(dc, ref h, 0, out dibPixels, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero)
            throw new Win32Exception();
        previous = SelectObject(dc, dib);
        bitmap = new Bitmap(n, n, n * 4, PixelFormat.Format32bppPArgb, dibPixels);
        bmpGraphics = Graphics.FromImage(bitmap);
        bmpGraphics.SmoothingMode = SmoothingMode.AntiAlias;
        bmpGraphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
        bmpGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }
    unsafe void ClearDib()
    {
        if (dibPixels == IntPtr.Zero || side <= 0) return;
        int total = side * side;
        long* p = (long*)dibPixels;
        int quads = total >> 1;
        while (quads >= 8)
        {
            p[0] = 0; p[1] = 0; p[2] = 0; p[3] = 0;
            p[4] = 0; p[5] = 0; p[6] = 0; p[7] = 0;
            p += 8; quads -= 8;
        }
        while (quads-- > 0) *p++ = 0;
        if ((total & 1) != 0) *(int*)p = 0;
    }


    static bool Down(int button)
    {
        return GetAsyncKeyState(button) < 0;
    }
    Input Sample(CursorState cursor)
    {
        double now = clock.Elapsed.TotalSeconds;
        var input = new Input { pointer = cursor.pos, time = now, dt = Math.Max(.001, Math.Min(now - last, .06)), demo = demo, toy = cursorToy, toyReaction = toyReaction };
        demo = "";
        last = now;
        if (test)
        {
            input.time = 1 + count * .04;
            input.dt = .04;
            int tx = count <= 14 ? 200 + count * 8 : count < 30 ? 312 + (int)Math.Round((count - 14) * 21.125) : 650;
            input.pointer = new Point(tx, 410);
            if (count >= 262 && count < 292)
                input.pointer.X = 570 + (int)Math.Round(70 * Math.Sin((count - 262) * 1.05));
            input.press = count == 65 ? 1 : count == 84 ? 2 : count == 105 ? 3 : 0;
            input.scroll = count == 126 ? 120 : 0;
            if (count == 157)
                coat = 1;
            if (count == 330)
                input.demo = "spinFall";
            if (count == 37 || count == 345 || count == 467)
                input.volume = 1;
            input.grab = count >= 437 && count < 463;
            input.busy = count >= 482 && count < 502;
            if (count >= 512)
            {
                int index = count - 512;
                coat = (index / 24) % coats.Length;
                input.reset = index % 24 == 0;
                if (index % 24 == 2)
                    input.demo = "sit";
            }
            return input;
        }
        int buttons = (Down(1) ? 1 : 0) | (Down(2) ? 2 : 0) | (Down(4) ? 4 : 0);
        int edge = buttons & ~priorButtons;
        priorButtons = buttons;
        if (!companion && (edge & 4) != 0 && Down(0x12)) // Alt + Middle-Click opens Studio
        {
            ToggleStudio();
            wheel = 0;
            return input;
        }
        if ((edge & 1) != 0)
            anchor = cursor.pos;
        if ((buttons & 1) == 0)
            dragging = false;
        else if (Math.Abs(cursor.pos.X - anchor.X) + Math.Abs(cursor.pos.Y - anchor.Y) > 9 * dpi)
            dragging = true;
        bool overStudio = studio.Visible && studio.Bounds.Contains(cursor.pos);
        if (!overStudio)
        {
            input.press = edge >= 3 ? 3 : edge;
            input.grab = dragging && yarn;
            input.scroll = wheel;
        }
        wheel = 0;
        input.busy = cursor.cursor == Cursors.WaitCursor.Handle || cursor.cursor == Cursors.AppStarting.Handle;
        int vol = Down(0xAF) ? 1 : Down(0xAE) ? -1 : Down(0xAD) ? -2 : 0;
        if (vol != 0 && (priorVol != vol || now - lastVolume > .28))
        {
            input.volume = vol;
            lastVolume = now;
        }
        priorVol = vol;
        return input;
    }
    async void Tick(object sender, EventArgs args)
    {
        if (quit.WaitOne(0))
        {
            Close();
            return;
        }
        if (!started)
        {
            if (clock.Elapsed.TotalSeconds > 25)
                Fail(new TimeoutException(Locale.Get(lang).Timeout));
            return;
        }
        if (paused || drawing)
            return;
        drawing = true;
        try
        {
            if (companion) CompanionPollSettings();
            if (!test && companionPreview && companionPreviewHwnd != 0 && (DateTime.UtcNow - lastPreviewPoll).TotalMilliseconds >= 300)
            {
                lastPreviewPoll = DateTime.UtcNow;
                if (!IsWindow(new IntPtr(companionPreviewHwnd))) { Close(); return; }
            }
            var cursor = new CursorState { size = Marshal.SizeOf(typeof(CursorState)) };
            bool visible = GetCursorInfo(ref cursor) && cursor.flags == 1;
            if (!test && !visible)
            {
                if (Visible)
                    Hide();
                laserOverlay.HideOverlay();
                hintOverlay.HideOverlay();
                toyOverlay.HideOverlay();
                ready = false;
                effects.Stop();
                timer.Interval = 80;
                return;
            }
            Point screenPos = cursor.pos;
            bool previewInside = true;
            if (!test && companionPreview)
            {
                previewInside = screenPos.X >= companionPreviewX && screenPos.Y >= companionPreviewY && screenPos.X < companionPreviewX + companionPreviewW && screenPos.Y < companionPreviewY + companionPreviewH;
                int lx = Math.Max(0, Math.Min(companionPreviewW, screenPos.X - companionPreviewX));
                int ly = Math.Max(0, Math.Min(companionPreviewH, screenPos.Y - companionPreviewY));
                cursor.pos = new Point(lx, ly);
            }
            var input = Sample(cursor);
            if (companionPreview && !previewInside) { input.press = 0; input.scroll = 0; input.grab = false; input.volume = 0; }
            // ---- companion persistent toy + autonomous life (cat-cursor parity) ----
            bool toyOn = !test && companion && companionToy != "none";
            double toyR = 26.0 * dpi;
            Rectangle vs = SystemInformation.VirtualScreen;
            int arX = companionPreview ? 0 : vs.Left, arY = companionPreview ? 0 : vs.Top;
            double aw0 = companionPreview ? companionPreviewW : Math.Max(1, vs.Width);
            double ah0 = companionPreview ? companionPreviewH : Math.Max(1, vs.Height);
            if (toyOn)
            {
                double nowSec = input.time;
                if (!toyPlaced)
                {
                    toyPlaced = true;
                    if (companionPreview) { toyX = aw0 * 0.66; toyY = ah0 * 0.64; }
                    else { toyX = screenPos.X - arX + 120 * dpi; toyY = screenPos.Y - arY + 36 * dpi; }
                    toyX = Math.Max(toyR + 4, Math.Min(aw0 - toyR - 4, toyX));
                    toyY = Math.Max(toyR + 4, Math.Min(ah0 - toyR - 4, toyY));
                }
                int rb = (Down(1) ? 1 : 0) | (Down(2) ? 2 : 0) | (Down(4) ? 4 : 0);
                if (screenPos != lastRealPos || rb != lastRealButtons || lastInputSec < 0)
                {
                    bool hadInput = lastInputSec >= 0;
                    lastRealPos = screenPos; lastRealButtons = rb; lastInputSec = nowSec;
                    if (hadInput && lifeMode != "off" && lifeMode != "return")
                    {
                        lifeMode = "return"; lifeHideHint = false; lifeT = 0; lifeAutoSwatAt = -9;
                        if (lifeTuneArmed) { kitten.restLieAt = 1e9; kitten.restSleepAt = 1e9; }
                        LifeLog("return");
                    }
                }
                // user can grab and drag the toy with the left button while the cat is idle at the cursor
                double ptrLX = input.pointer.X - arX, ptrLY = input.pointer.Y - arY;
                double pdx = ptrLX - toyX, pdy = ptrLY - toyY;
                double pdist = Math.Sqrt(pdx * pdx + pdy * pdy);
                if (Down(1) && pdist < toyR + 16 * dpi && lifeMode == "off")
                {
                    if (!toyGrabbed) { toyGrabbed = true; toyVX = 0; toyVY = 0; }
                    toyVX = (ptrLX - toyX) / Math.Max(0.008, input.dt);
                    toyVY = (ptrLY - toyY) / Math.Max(0.008, input.dt);
                    toyX = ptrLX; toyY = ptrLY;
                }
                else if (toyGrabbed)
                {
                    toyGrabbed = false;
                    toyVX = Math.Max(-1600, Math.Min(1600, toyVX * 0.6));
                    toyVY = Math.Max(-1600, Math.Min(1600, toyVY * 0.6));
                }
                if (!toyGrabbed)
                {
                    toyX += toyVX * input.dt; toyY += toyVY * input.dt;
                    double fr = Math.Exp(-input.dt * 2.4);
                    toyVX *= fr; toyVY *= fr;
                    if (Math.Abs(toyVX) < 6) toyVX = 0;
                    if (Math.Abs(toyVY) < 6) toyVY = 0;
                    if (toyX < toyR) { toyX = toyR; toyVX = Math.Abs(toyVX) * 0.55; }
                    if (toyX > aw0 - toyR) { toyX = aw0 - toyR; toyVX = -Math.Abs(toyVX) * 0.55; }
                    if (toyY < toyR) { toyY = toyR; toyVY = Math.Abs(toyVY) * 0.55; }
                    if (toyY > ah0 - toyR) { toyY = ah0 - toyR; toyVY = -Math.Abs(toyVY) * 0.55; }
                }
                PawLifeTick(input, nowSec, input.dt, arX, arY, aw0, ah0);
            }
            var mon = MonitorFromPoint(screenPos, 2);
            input.reset |= !ready || mon != monitor;
            if (input.reset || count % 100 == 0)
            {
                monitor = mon;
                area = companionPreview ? new Rectangle(0, 0, companionPreviewW, companionPreviewH) : SystemInformation.VirtualScreen;
                uint dx, dy;
                dpi = !test && GetDpiForMonitor(mon, 0, out dx, out dy) == 0 ? dx / 96f : 1;
                CreateSurface();
            }
            ready = true;
            Pose pose = await Render(input);
            if (IsDisposed || paused || !ready)
                return;
            if (companion) CompanionWriteStatus(pose);
            effects.Step(pose.state, input.time, coat == 1, pose.hit, pose.voice);
            if (toyOn && pose.hit != 0)
            {
                double kdx = toyX - kitten.x, kdy = toyY - kitten.y;
                double kd = Math.Sqrt(kdx * kdx + kdy * kdy);
                if (lifeAutoSwatAt >= 0 && input.time - lifeAutoSwatAt < 1.4 && lifeMode != "off" && lifeMode != "return")
                {
                    lifeAutoSwatAt = -1;
                    double ang = Math.Atan2(kdy, kdx) + LifeRnd(-0.9, 0.9);
                    double sp = LifeRnd(520, 1750) * dpi;
                    toyVX = Math.Cos(ang) * sp; toyVY = Math.Sin(ang) * sp;
                    LifeLog("push sp=" + (int)(sp / dpi) + " ang=" + (int)(ang * 57.3));
                }
                else if (kd < 175 * dpi)
                {
                    double nx = kd > 1 ? kdx / kd : 1, ny = kd > 1 ? kdy / kd : 0;
                    double sp = 560 + 170 * Math.Abs(Math.Sin(input.time * 3.1));
                    toyVX = nx * sp + toyVX * 0.25; toyVY = ny * sp + toyVY * 0.25;
                }
            }
            bool laserActive = !test && !paused && cursorToy == CursorToys.Laser && laserTrail;
            if (!test)
                laserOverlay.Step(input.pointer, input.time, dpi, laserActive, hideFromCapture);
            bool calm = (pose.state == "idle" || pose.state == "sit") && input.press == 0 && input.scroll == 0 && !input.grab;
            timer.Interval = test ? 1 : companion ? (pose.state == "sleep" ? 28 : 10) : laserActive ? 10 : pose.state == "sleep" ? 48 : calm ? 22 : 10;
            if (!test && input.time > raise && !studio.Visible && pose.state != "roll")
            {
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
                if (companion) { hintOverlay.RaiseTop(); if (companionToy != "none") toyOverlay.RaiseTop(); }
                raise = input.time + 3.0;
            }
            var size = new Size(side, side);
            var src = Point.Empty;
            var blend = new Blend { opacity = (byte)(test ? 0 : 255), alpha = 1 };
            Point origin = pose.origin;
            if (!test && companionPreview)
            {
                origin = new Point(pose.origin.X + companionPreviewX, pose.origin.Y + companionPreviewY);
                var winRect = new Rectangle(origin, size);
                var stage = new Rectangle(companionPreviewX, companionPreviewY, companionPreviewW, companionPreviewH);
                var inter = Rectangle.Intersect(winRect, stage);
                if (inter.Width <= 0 || inter.Height <= 0) { if (Visible) Hide(); return; }
                Region = new Region(new Rectangle(inter.X - origin.X, inter.Y - origin.Y, inter.Width, inter.Height));
            }
            if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref origin, ref size, dc, ref src, 0, ref blend, 2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if (!Visible)
                Show();
            if (!test && companion)
            {
                bool hintEnabled = companionPreview || companionHint != "off";
                bool showHint = hintEnabled && !(toyOn && !companionPreview && lifeHideHint);
                if (hintEnabled)
                {
                    if (!hintHeld) { int hn = PawCursors.HideAll(); hintHeld = true; lastHideBoost = DateTime.UtcNow; CompanionLog("cursor hidden (hint " + hn + "/17)"); }
                    else if ((DateTime.UtcNow - lastHideBoost).TotalMilliseconds >= 450)
                    {
                        // keep re-asserting: Windows / external SPI_SETCURSORS callers can silently restore the theme cursor
                        lastHideBoost = DateTime.UtcNow; PawCursors.HideAll();
                    }
                    if (showHint)
                        hintOverlay.Step(screenPos, input.time, dpi, companionHintColor, companionHintOutline, companionHintFill, companionHintShape, companionHintStyle, hideFromCapture);
                    else
                        hintOverlay.HideOverlay();
                }
                else
                {
                    if (hintHeld) { PawCursors.RestoreAll(); hintHeld = false; CompanionLog("cursor restored (hint off)"); }
                    hintOverlay.HideOverlay();
                }
                if (toyOn)
                {
                    Point ts = new Point((int)Math.Round(area.X + toyX), (int)Math.Round(area.Y + toyY));
                    Rectangle? clip = companionPreview ? new Rectangle(companionPreviewX, companionPreviewY, companionPreviewW, companionPreviewH) : (Rectangle?)null;
                    toyOverlay.Step(ts, dpi, companionToy, clip);
                }
                else toyOverlay.HideOverlay();
            }
            if (test)
                VerifyFrame(pose);
            if (++count == TestFrames && test)
            {
                foreach (string key in actions)
                if (!seen.Contains(key))
                    throw new InvalidDataException("Missing action " + key);
                if (!seen.Contains("yarn"))
                    throw new InvalidDataException("No yarn");
                if (!seen.Contains("queued"))
                    throw new InvalidDataException("Lost a volume event during a fall");
                foreach (string name in Effects.Names)
                if (!effects.Tested.Contains(name))
                    throw new InvalidDataException("Missing cue " + name);
                foreach (int level in levels)
                    effects.SetVolume(level);
                MotionChecks.Verify();
                Locale.VerifyAll(coats.Length, 12);
                for (int toyId = 0; toyId < CursorToys.Custom; toyId++)
                {
                    int hx, hy;
                    using (var cb = CursorToys.RenderCursorBitmap(toyId, 48, out hx, out hy))
                    {
                        int alphaCount = 0;
                        for (int px = 0; px < cb.Width; px += 2)
                            for (int py = 0; py < cb.Height; py += 2)
                                if (cb.GetPixel(px, py).A > 120) alphaCount++;
                        if (alphaCount < 16 || hx < 0 || hx >= cb.Width || hy < 0 || hy >= cb.Height)
                            throw new InvalidDataException("Cursor toy bitmap invalid: " + toyId);
                    }
                }
                float[] testDpis = { 1f, 1.25f, 1.5f, 1.75f, 2f };
                for (int id = 0; id < Locale.Count; id++)
                {
                    using (var snap = studio.Snapshot(new StudioWindow.State { Coat = id % coats.Length, Size = 1, VolumeIndex = 2, Lang = id, CursorToy = (id + 1) % CursorToys.Custom, Yarn = true, HideFromCapture = true, LaserTrail = true, ToyReaction = true, Dpi = testDpis[id] }, id % 4, id % 2 == 1))
                    {
                        if (snap.Width < 700 || snap.GetPixel(snap.Width / 2, snap.Height / 2).A < 200)
                            throw new InvalidDataException("StudioWindow render failed for locale " + id);
                    }
                }
                Close();
            }
        }
        catch (Exception ex) { if (companion) CompanionLog("TICK EX " + ex.GetType().Name + ": " + ex.Message); Fail(ex); }
        finally { drawing = false; }
    }
    void VerifyFrame(Pose pose)
    {
        int expected = count == 69 ? 1 : count == 88 ? 2 : count == 110 ? 3 : 0;
        if (count >= 65 && count < 126 && pose.hit != expected)
            throw new InvalidDataException("Unexpected paw contact at frame " + count + ", got " + pose.hit);
        if (seen.Add(pose.state))
            Console.WriteLine(count + " " + pose.state);
        if (pose.ball.HasValue)
            seen.Add("yarn");
        if (count > 345 && count < 437 && pose.voice)
            seen.Add("queued");
        if (count >= 512 && (count - 512) % 24 == 22)
        {
            int painted = 0;
            for (int x = 0; x < side; x += 3)
            for (int y = 0; y < side; y += 3)
            if (bitmap.GetPixel(x, y).A > 200)
                painted++;
            if (painted < 90)
                throw new InvalidDataException("Empty coat " + coat);
        }
        string dir = Environment.GetEnvironmentVariable("PAWCURSOR_TEST_FRAMES");
        if (!String.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            bitmap.Save(Path.Combine(dir, count.ToString("D3") + ".png"), ImageFormat.Png);
        }
    }
    [STAThread]
    static int Main(string[] args)
    {
        bool test = args.Length == 1 && args[0] == "--test";
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a == "--companion") companion = true;
            else if (a == "--coat" && i + 1 < args.Length) int.TryParse(args[++i], out companionCoat);
            else if (a == "--scale" && i + 1 < args.Length) int.TryParse(args[++i], out companionScalePct);
            else if (a == "--sound" && i + 1 < args.Length) companionSound = args[++i] != "0";
            else if (a == "--yarn" && i + 1 < args.Length) companionYarn = args[++i] != "0";
            else if (a == "--toy" && i + 1 < args.Length)
            {
                string tv = args[++i].ToLowerInvariant();
                if (tv == "yarn" || tv == "mouse" || tv == "paper" || tv == "none") { companionToy = tv; companionToyFromReg = true; }
            }
            else if (a == "--status" && i + 1 < args.Length) companionStatus = args[++i];
            else if (a == "--log" && i + 1 < args.Length) companionLog = args[++i];
            else if (a == "--owner-pid" && i + 1 < args.Length) int.TryParse(args[++i], out companionOwnerPid);
            else if (a == "--reg-id" && i + 1 < args.Length) companionRegId = args[++i];
            else if (a == "--preview" && i + 4 < args.Length)
            {
                int.TryParse(args[i + 1], out companionPreviewX); int.TryParse(args[i + 2], out companionPreviewY);
                int.TryParse(args[i + 3], out companionPreviewW); int.TryParse(args[i + 4], out companionPreviewH);
                if (companionPreviewW < 64) companionPreviewW = 640;
                if (companionPreviewH < 64) companionPreviewH = 350;
                companionPreview = true; i += 4;
            }
            else if (a == "--preview-hwnd" && i + 1 < args.Length) long.TryParse(args[++i], out companionPreviewHwnd);
            else if (a == "--hint-demo") PawHintOverlay.DemoMode = true;
        }
        if (companionScalePct < 50 || companionScalePct > 200) companionScalePct = 100;
        try
        {
            try
            {
                SetProcessDpiAwarenessContext(new IntPtr(-4));
            }
            catch (EntryPointNotFoundException) { SetProcessDPIAware(); }
            bool created;
            using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, (test || companion) ? null : @"Local\PawCursor.Desktop.Exit", out created))
            {
                if (!created)
                {
                    quit.Set();
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                using (var app = new DesktopCat(quit, test))
                {
                    Application.Run(app);
                    if (test && app.count != TestFrames)
                        return 2;
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            if (test)
                Console.Error.WriteLine(ex);
            else
                MessageBox.Show(ex.Message, "PawCursor");
            return 1;
        }
        finally
        {
            CursorToys.Restore();
        }
    }
}
