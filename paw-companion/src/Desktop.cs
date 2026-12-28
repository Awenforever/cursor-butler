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
    readonly PawToyOverlay toyYarnOv = new PawToyOverlay("yarn");
    readonly PawToyOverlay toyPaperOv = new PawToyOverlay("paper");
    readonly PawToyOverlay toyBirdOv = new PawToyOverlay("bird");
    readonly PawToyOverlay toyFlitOv = new PawToyOverlay("butterfly");
    static string companionToy = "yarn";
    static bool companionToyFromReg;
    static bool companionToyDirty;
    string lifeToy = "yarn", swatToy = "yarn";
    sealed class BallToy { public double X, Y, VX, VY; public bool Placed, Grabbed; }
    readonly BallToy toyYarnB = new BallToy();
    readonly BallToy toyPaperB = new BallToy();
    double toyRBase = 26.0;
    double toyAreaW = 1200, toyAreaH = 800;
    double lastInputSec = -1;
    Point lastRealPos;
    int lastRealButtons;
    string lifeMode = "off";
    bool lifeHideHint, lifeFastInit, lifeTuneArmed;
    double lifeScale = 1, observeDur = 55, lifeT = 0, findDur = 1.2, windT = 0.5, watchT = 0.7, stalkDur = 2.5, pauseT = 1.5, wakeAt = 0;
    double lifePlayLeft = 0, lifeAutoSwatAt = -9;
    double vpX = 0, vpY = 0, fixX = 0, fixY = 0, pawDestX = 0, pawDestY = 0;
    double pawAimX, pawAimY; bool pawAimInit;
    int swatSide, wanderLegs;
    // crumpled paper ball roll / bob / squash
    double paperRoll, paperRollV, paperBob, paperSq, paperPrevVY, paperLX, paperLY;
    bool paperSimInit;
    // alive 3D bird toy (area-local px; birdY = ground anchor, birdH = height above ground)
    bool birdPlaced;
    int birdState; // 0 perch, 1 takeoff, 2 fly, 3 caught
    double birdX, birdY, birdH, birdT, birdReact;
    double birdPeck, birdPeckT = .8, birdHopT, birdHopWait = 1.5, birdLookT = 2, birdLook, birdLookTarget, birdStepT = 2, birdStepPh, birdStepAmt;
    double birdBlinkT = 2, birdBlink, birdTail, birdCrest = 0, birdTailFan = .3, birdPitch, birdRoll = 0, birdFold = 1, birdGlide;
    double birdFlyT, birdFlyDur = 1, birdFlyMax = 60, birdCurve = 1, birdWob = 20, birdWobPh, birdSX, birdSY, birdSH, birdTX, birdTY;
    double birdNextFlyT = 1.8, birdChainLeft; bool birdAutoTakeoff;
    double birdHopSX, birdHopSY, birdHopTX, birdHopTY;
    double birdFlap, birdFlapPh;
    int birdDir = 1;
    double birdYaw, birdYawT, birdPrevYawT, birdFlapA = 0.1;
    double birdStruggleT, birdStruggleDur = 1.4, birdNextFeather;
    bool birdEscape;
    // alive 3D butterfly toy (never caught: flutter / bask / flee)
    bool flitPlaced;
    int flitState; // 0 flutter, 1 flee, 2 bask
    double flitX, flitY, flitH, flitTX, flitTY, flitTH, flitVX, flitVY, flitVH, flitT, flitDur = 1, flitPh;
    double flitFlapPh, flitFlapAmp = 1, flitGlide = 1, flitTilt, flitRoll, flitAlert, flitAlertLim = .3, flitBaskT = 6, flitSpeed = 85, flitFlee = 0, flitSize = 1;
    double flitYaw, flitYawT, flitPrevYawT, flitPitchF = -0.5;
    double flitCaughtT, flitCaughtDur = 1.2, flitCaughtFromX, flitCaughtFromY, flitCaughtFromH, flitCaughtNextDust;
    int flitDir = 1, flitPal;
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
                        string nt = NormToys(v.ToString());
                        if (nt != companionToy) { companionToy = nt; companionToyDirty = true; }
                        companionToyFromReg = true;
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
    static string NormToys(string raw)
    {
        if (raw == null) return "none";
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
        var list = new List<string>();
        if (y) list.Add("yarn");
        if (p) list.Add("paper");
        if (b) list.Add("bird");
        if (f) list.Add("butterfly");
        return list.Count == 0 ? "none" : String.Join(",", list.ToArray());
    }
    bool ToyOn(string k)
    {
        if (companionToy == k) return true;
        string[] arr = companionToy.Split(',');
        for (int i = 0; i < arr.Length; i++) if (arr[i] == k) return true;
        return false;
    }
    void PickLifeToy(bool preferDifferent)
    {
        var list = new List<string>();
        if (ToyOn("yarn")) list.Add("yarn");
        if (ToyOn("paper")) list.Add("paper");
        if (ToyOn("bird")) list.Add("bird");
        if (ToyOn("butterfly")) list.Add("butterfly");
        if (list.Count == 0) { lifeToy = "yarn"; return; }
        if (preferDifferent && list.Count > 1) list.Remove(lifeToy);
        lifeToy = list[lifeRng.Next(list.Count)];
        swatToy = lifeToy;
    }
    bool MaybeSwitchToy(double p)
    {
        int n = 0;
        if (ToyOn("yarn")) n++;
        if (ToyOn("paper")) n++;
        if (ToyOn("bird")) n++;
        if (ToyOn("butterfly")) n++;
        if (n < 2) return false;
        if (lifeRng.NextDouble() >= p) return false;
        PickLifeToy(true);
        LifeLog("toy=" + lifeToy);
        return true;
    }
    void ToyCenter(out double tx, out double ty)
    {
        if (lifeToy == "bird") { tx = birdX; ty = birdY; }
        else if (lifeToy == "butterfly") { tx = flitX; ty = flitY; }
        else if (lifeToy == "paper") { tx = toyPaperB.X; ty = toyPaperB.Y; }
        else { tx = toyYarnB.X; ty = toyYarnB.Y; }
    }
    double ToyReach()
    {
        if (lifeToy == "bird") return 84 * dpi;
        if (lifeToy == "butterfly") return 76 * dpi;
        return LifeReach();
    }
    double ToySpeed()
    {
        if (lifeToy == "bird" || lifeToy == "butterfly") return 0;
        BallToy b = lifeToy == "paper" ? toyPaperB : toyYarnB;
        return Math.Sqrt(b.VX * b.VX + b.VY * b.VY);
    }
    string NearestToy(double px, double py)
    {
        string best = ""; double bestD = 1e18;
        if (ToyOn("yarn") && toyYarnB.Placed) { double d = Math.Sqrt((px - toyYarnB.X) * (px - toyYarnB.X) + (py - toyYarnB.Y) * (py - toyYarnB.Y)) / (toyRBase * dpi + 26 * dpi); if (d < bestD) { bestD = d; best = "yarn"; } }
        if (ToyOn("paper") && toyPaperB.Placed) { double d = Math.Sqrt((px - toyPaperB.X) * (px - toyPaperB.X) + (py - toyPaperB.Y) * (py - toyPaperB.Y)) / (toyRBase * dpi + 26 * dpi); if (d < bestD) { bestD = d; best = "paper"; } }
        if (ToyOn("bird") && birdPlaced) { double d = Math.Sqrt((px - birdX) * (px - birdX) + (py - (birdY - birdH - 8 * dpi)) * (py - (birdY - birdH - 8 * dpi))) / (96 * dpi); if (d < bestD) { bestD = d; best = "bird"; } }
        if (ToyOn("butterfly") && flitPlaced) { double d = Math.Sqrt((px - flitX) * (px - flitX) + (py - (flitY - flitH - 6 * dpi)) * (py - (flitY - flitH - 6 * dpi))) / (86 * dpi); if (d < bestD) { bestD = d; best = "butterfly"; } }
        return best;
    }
    void HideToyOverlays() { toyYarnOv.HideOverlay(); toyPaperOv.HideOverlay(); toyBirdOv.HideOverlay(); toyFlitOv.HideOverlay(); }
    void RaiseToyOverlays() { toyYarnOv.RaiseTop(); toyPaperOv.RaiseTop(); toyBirdOv.RaiseTop(); toyFlitOv.RaiseTop(); }
    void DisposeToyOverlays() { toyYarnOv.Dispose(); toyPaperOv.Dispose(); toyBirdOv.Dispose(); toyFlitOv.Dispose(); }
    void BallStep(BallToy b, double dt, double aw, double ah, double r)
    {
        if (!b.Placed || b.Grabbed) return;
        b.X += b.VX * dt; b.Y += b.VY * dt;
        double fr = Math.Exp(-dt * 2.4);
        b.VX *= fr; b.VY *= fr;
        if (Math.Abs(b.VX) < 6) b.VX = 0;
        if (Math.Abs(b.VY) < 6) b.VY = 0;
        if (b.X < r) { b.X = r; b.VX = Math.Abs(b.VX) * 0.55; }
        if (b.X > aw - r) { b.X = aw - r; b.VX = -Math.Abs(b.VX) * 0.55; }
        if (b.Y < r) { b.Y = r; b.VY = Math.Abs(b.VY) * 0.55; }
        if (b.Y > ah - r) { b.Y = ah - r; b.VY = -Math.Abs(b.VY) * 0.55; }
    }
    void LifeLog(string s) { if (!companionPreview) CompanionLog("life " + s); }
    void SetPawPointer(Input input, double x, double y, double ax, double ay, double aw, double ah)
    {
        double m = 70 * dpi;
        vpX = Math.Max(m, Math.Min(aw - m, x)); vpY = Math.Max(m, Math.Min(ah - m, y));
        input.pointer = new Point((int)Math.Round(ax + vpX), (int)Math.Round(ay + vpY));
        input.press = 0; input.scroll = 0; input.grab = false; input.volume = 0;
    }
    void SetPawAimPointer(Input input, double tx, double ty, double speedPx, double dt, double cx, double cy, double ax, double ay, double aw, double ah)
    {
        if (!pawAimInit) { pawAimX = cx; pawAimY = cy; pawAimInit = true; }
        double dx = tx - pawAimX, dy = ty - pawAimY, d = Math.Sqrt(dx * dx + dy * dy);
        double step = Math.Max(12 * dpi, speedPx) * Math.Max(0.001, dt);
        if (d <= step) { pawAimX = tx; pawAimY = ty; } else { pawAimX += dx / d * step; pawAimY += dy / d * step; }
        SetPawPointer(input, pawAimX, pawAimY, ax, ay, aw, ah);
    }
    void StartPawChase(double cx, double cy)
    {
        lifeMode = "chase"; lifeT = 0; pawAimX = cx; pawAimY = cy; pawAimInit = true; LifeLog("chase");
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
        swatToy = lifeToy;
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
        if ((lifeToy == "bird" && birdState == 3) || (lifeToy == "butterfly" && flitState == 3)) return; // spellbound by the struggling catch
        lifeT += dt;
        double cx = kitten.x, cy = kitten.y;
        double tX0, tY0;
        ToyCenter(out tX0, out tY0);
        double bx = tX0 - cx, by = tY0 - cy, bd = Math.Sqrt(bx * bx + by * by) + 1e-6;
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
            if (idle >= observeDur / lifeScale && !toyYarnB.Grabbed && !toyPaperB.Grabbed && !Down(1))
            {
                PickLifeToy(false);
                pawAimInit = false;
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
        double reach = ToyReach();
        if (lifeMode == "find")
        {
            if (lifeT >= findDur) { lifeMode = "approach"; lifeT = 0; pawAimX = cx; pawAimY = cy; pawAimInit = true; }
            return;
        }
        if (lifeMode == "approach")
        {
            if (bd <= reach) { EnterPawWindup(cx, cy, ux, uy); return; }
            if ((lifeToy == "bird" || lifeToy == "butterfly") && bd > 250 * dpi) { StartPawChase(cx, cy); return; }
            SetPawAimPointer(input, tX0, tY0, 150 * dpi, dt, cx, cy, ax, ay, aw, ah);
            return;
        }
        if (lifeMode == "windup")
        {
            if (bd > reach + ((lifeToy == "bird" || lifeToy == "butterfly") ? 140 * dpi : 90 * dpi))
            {
                lifeMode = (lifeToy == "bird" || lifeToy == "butterfly") ? "chase" : "approach"; lifeT = 0;
                if (lifeMode == "chase") LifeLog("chase");
                return;
            }
            SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
            if (lifeToy == "bird")
            {
                if (birdState == 0 && lifeRng.NextDouble() < dt * 1.15) BirdScare();
                if (lifeT >= windT && bd <= reach + 30 * dpi) DoPawSwat(input, nowSec, cx, cy, ux, uy, bd, ax, ay);
                return;
            }
            if (lifeToy == "butterfly")
            {
                if (lifeT >= windT && bd <= reach + 50 * dpi) DoPawSwat(input, nowSec, cx, cy, ux, uy, bd, ax, ay);
                return;
            }
            if (lifeT >= windT)
            {
                double tv = ToySpeed();
                if (bd <= reach + 20 * dpi && tv < 260 * dpi) DoPawSwat(input, nowSec, cx, cy, ux, uy, bd, ax, ay);
                else if (bd > reach + 20 * dpi && tv < 120 * dpi) { lifeMode = "approach"; lifeT = 0; }
            }
            return;
        }
        if (lifeMode == "watch")
        {
            SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
            if (lifeToy == "bird" && birdState == 3) return;
            if (lifeT >= watchT)
            {
                lifeAutoSwatAt = -9;
                if (MaybeSwitchToy(0.06)) { StartPawChase(cx, cy); return; }
                double w = lifeRng.NextDouble();
                if (w < 0.50) StartPawChase(cx, cy);
                else if (w < 0.70) StartPawStalk(cx, cy);
                else if (w < 0.90) StartPawWander(aw, ah);
                else StartPawPause(cx, cy);
            }
            return;
        }
        if (lifeMode == "chase")
        {
            if (bd <= reach) { EnterPawWindup(cx, cy, ux, uy); return; }
            SetPawAimPointer(input, tX0, tY0, 255 * dpi, dt, cx, cy, ax, ay, aw, ah);
            if (bd > 640 * dpi && lifeT > 10) StartPawStalk(cx, cy);
            return;
        }
        if (lifeMode == "stalk" || lifeMode == "pause")
        {
            SetPawPointer(input, fixX, fixY, ax, ay, aw, ah);
            if (lifeT >= (lifeMode == "stalk" ? stalkDur : pauseT))
            {
                if (MaybeSwitchToy(0.06)) { StartPawChase(cx, cy); return; }
                double w = lifeRng.NextDouble();
                if (w < 0.56) StartPawChase(cx, cy);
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
                if (lifeRng.NextDouble() < 0.5) { PickLifeToy(true); LifeLog("toy=" + lifeToy); }
                lifeMode = "find"; lifeT = 0; findDur = LifeRnd(0.8, 1.5);
                lifePlayLeft = LifeRnd(14, 30) / lifeScale;
                LifeLog("wakeplay");
            }
            return;
        }
    }
    double LifeRng01() { return lifeRng.NextDouble(); }
    static double ClampD(double v, double a, double b) { return v < a ? a : v > b ? b : v; }
    static double NormAngle(double a) { while (a > Math.PI) a -= Math.PI * 2; while (a < -Math.PI) a += Math.PI * 2; return a; }
    void BirdReset()
    {
        double aw = toyAreaW, ah = toyAreaH;
        birdX = ClampD(aw * 0.76, 80 * dpi, Math.Max(81 * dpi, aw - 80 * dpi));
        birdY = ClampD(ah * 0.72, 120 * dpi, Math.Max(121 * dpi, ah - 70 * dpi));
        birdH = 0; birdState = 0; birdT = 0;
        birdDir = lifeRng.Next(2) == 0 ? 1 : -1;
        birdFlap = 0.06; birdFlapPh = 0; birdFold = 1; birdGlide = 1;
        birdPeck = 0; birdPeckT = LifeRnd(0.5, 1.8); birdHopT = 0; birdHopWait = 0; birdHopSX = birdX; birdHopSY = birdY; birdHopTX = birdX; birdHopTY = birdY;
        birdLookT = LifeRnd(1.0, 2.8); birdLook = 0; birdLookTarget = 0; birdStepT = LifeRnd(1.6, 3.6); birdStepPh = 0; birdStepAmt = 0;
        birdBlinkT = LifeRnd(1.5, 4.5); birdBlink = 0; birdTail = 0; birdCrest = 0; birdTailFan = 0.3;
        birdPitch = 0; birdRoll = 0; birdEscape = false; birdAutoTakeoff = false; birdChainLeft = 0; birdNextFlyT = LifeRnd(1.6, 3.8);
        double baseYaw = lifeRng.Next(2) == 0 ? 0 : Math.PI;
        birdYaw = baseYaw + LifeRnd(-0.75, 0.75); birdYawT = birdYaw; birdPrevYawT = birdYaw; birdFlapA = 0.1;
        birdStruggleT = 0; birdNextFeather = 0; birdStruggleDur = 1.4;
        toyBirdOv.Feathers.Clear();
    }
    void SpawnFeathers(int n, bool burst)
    {
        double K = dpi;
        double sx = birdX, sy = birdY - birdH - 8 * K;
        for (int i = 0; i < n; i++)
        {
            var f = new PawToyOverlay.Fea();
            double a = LifeRnd(0, Math.PI * 2), v = LifeRnd(40, 150) * K;
            f.X = (float)(sx + LifeRnd(-8, 8) * K); f.Y = (float)(sy - LifeRnd(0, 12) * K);
            f.Vx = (float)(Math.Cos(a) * v * (burst ? 1.5 : 0.6)); f.Vy = (float)(-LifeRnd(40, 140) * K);
            f.Rot = (float)LifeRnd(0, 360); f.Vr = (float)LifeRnd(-280, 280); f.Life = 0; f.Max = (float)LifeRnd(1.3, 2.5); f.Size = (float)(LifeRnd(4.6, 8.2) * K);
            if (toyBirdOv.Feathers.Count >= 48) toyBirdOv.Feathers.RemoveAt(0);
            toyBirdOv.Feathers.Add(f);
        }
    }
    void BirdScare(bool auto = false)
    {
        if (birdState != 0) return;
        birdState = 1; birdT = 0; birdReact = auto ? LifeRnd(0.16, 0.32) : LifeRnd(0.10, 0.26);
        birdHopT = 0; birdPeck = 0; birdGlide = 1; birdFold = 0.94; birdFlap = 0.3; birdFlapPh = 0; birdFlapA = 0.32; birdPitch = 0; birdRoll = 0;
        birdAutoTakeoff = auto;
        if (auto) birdNextFlyT = 999; else { birdChainLeft = 0; birdNextFlyT = LifeRnd(2.8, 6.4); }
        LifeLog(auto ? "bird takeoff" : "bird flush");
    }
    void BirdStartFly(bool escape)
    {
        double aw = toyAreaW, ah = toyAreaH, K = dpi;
        bool auto = !escape && birdAutoTakeoff;
        double sx = birdX, sy = birdY, sh = Math.Max(0, birdH);
        double cxp = kitten.x, cyp = kitten.y;
        double bxT = -1, byT = -1, best = -1e9;
        double mX = 60 * K, mTop = Math.Min(110 * K, ah * 0.35), mBot = 60 * K;
        for (int k = 0; k < 24; k++)
        {
            double tx = LifeRnd(mX, Math.Max(mX + 1, aw - mX));
            double ty = LifeRnd(mTop, Math.Max(mTop + 1, ah - mBot));
            double dSelf = Math.Sqrt((tx - sx) * (tx - sx) + (ty - sy) * (ty - sy));
            double dCat = Math.Sqrt((tx - cxp) * (tx - cxp) + (ty - cyp) * (ty - cyp));
            if (dSelf < (escape ? 230 : 155) * K || dSelf > (escape ? 840 : 680) * K) continue;
            double sc = escape ? dCat * 1.15 + LifeRnd(0, 120) * K : (auto ? dCat * 0.28 + LifeRnd(0, 240) * K : dCat * 0.85 + LifeRnd(0, 120) * K);
            if (sc > best) { best = sc; bxT = tx; byT = ty; }
        }
        if (bxT < 0) { int side = sx > aw * 0.5 ? -1 : 1; bxT = ClampD(sx + side * LifeRnd(180, 380) * K, mX, Math.Max(mX + 1, aw - mX)); byT = ClampD(sy + LifeRnd(-120, 120) * K, mTop, Math.Max(mTop + 1, ah - mBot)); }
        birdSX = sx; birdSY = sy; birdSH = sh; birdTX = bxT; birdTY = byT;
        double gd = Math.Sqrt((bxT - sx) * (bxT - sx) + (byT - sy) * (byT - sy));
        birdState = 2; birdT = 0; birdFlyT = 0;
        double spd = escape ? LifeRnd(520, 700) : (auto ? LifeRnd(310, 450) : LifeRnd(270, 420));
        birdFlyDur = Math.Min(2.5, Math.Max(0.62, gd / (spd * K)));
        birdFlyMax = (escape ? LifeRnd(96, 150) : LifeRnd(62, 118)) * K;
        birdAutoTakeoff = auto;
        birdCurve = (LifeRng01() < .5 ? -1 : 1) * LifeRnd(0.5, 1.4);
        birdWob = LifeRnd(16, 46) * K; birdWobPh = LifeRnd(0, Math.PI * 2); birdEscape = escape;
        birdGlide = 1; birdFold = 1; birdFlapPh = 0; birdPitch = 0; birdRoll = 0; birdTailFan = 0.95; birdCrest = -0.2; birdFlapA = 0.12;
        birdDir = bxT < sx ? -1 : 1;
        birdYawT = Math.Atan2((byT - sy) / 0.3746, bxT - sx); birdPrevYawT = birdYawT;
        LifeLog(escape ? "bird escape" : "bird fly");
    }
    void BirdCatch()
    {
        if (birdState == 3) return;
        birdState = 3; birdT = 0; birdStruggleT = 0; birdStruggleDur = LifeRnd(1.15, 1.8); birdNextFeather = 0; birdAutoTakeoff = false; birdChainLeft = 0;
        toyBirdOv.Feathers.Clear(); birdSX = birdX; birdSY = birdY; birdSH = birdH; birdPitch = 0; birdFold = 0; birdTailFan = 1; birdFlapA = 0.2;
        SpawnFeathers(12 + lifeRng.Next(7), true);
        LifeLog("bird caught");
    }
    void BirdSwipeHit(double px, double py, double nowSec, bool auto)
    {
        double K = dpi;
        double visx = birdX, visy = birdY - birdH - 8 * K;
        double dvis = Math.Sqrt((px - visx) * (px - visx) + (py - visy) * (py - visy));
        double dgr = Math.Sqrt((px - birdX) * (px - birdX) + (py - birdY) * (py - birdY));
        double dd = Math.Min(dvis, dgr);
        double catchR = 106 * K;
        if (birdState == 3) return;
        if (birdState == 0)
        {
            if (dd < catchR && lifeRng.NextDouble() < 0.15) { BirdCatch(); return; }
            if (dd < catchR + 46 * K) { SpawnFeathers(1 + lifeRng.Next(2), true); LifeLog("bird dodge"); BirdScare(); }
            return;
        }
        if (birdState == 1 || birdState == 2)
        {
            bool early = (birdState == 1 && birdT < 0.13) || (birdState == 2 && birdFlyT < 0.20);
            if (early && dd < catchR + 16 * K && lifeRng.NextDouble() < 0.28) { BirdCatch(); return; }
            if (dd < 82 * K && lifeRng.NextDouble() < 0.12) { BirdCatch(); return; }
            if (dd < catchR + 60 * K)
            {
                SpawnFeathers(2 + lifeRng.Next(3), true);
                LifeLog("bird dodge");
                if (birdState == 1) { birdH = Math.Max(birdH, 6 * K); BirdStartFly(true); }
                else { birdEscape = true; }
            }
            else if (birdState == 2 && dd < 92 * K) { SpawnFeathers(1, false); LifeLog("bird graze"); }
        }
    }
    void BirdStep(double dt)
    {
        double K = dpi, aw = toyAreaW, ah = toyAreaH;
        double cxp = kitten.x, cyp = kitten.y;
        for (int i = toyBirdOv.Feathers.Count - 1; i >= 0; i--)
        {
            var f = toyBirdOv.Feathers[i];
            f.Life += (float)dt;
            if (f.Life > f.Max) { toyBirdOv.Feathers.RemoveAt(i); continue; }
            f.Vy = (float)Math.Min(52 * K, f.Vy + 64 * K * dt);
            f.Vx *= (float)Math.Exp(-dt * 2.0);
            f.X += (float)((f.Vx + Math.Sin(f.Life * 5 + f.X * 0.05) * 24 * K) * dt);
            f.Y += (float)(f.Vy * dt);
            f.Rot += f.Vr * (float)dt;
        }
        birdT += dt;
        birdBlinkT -= dt;
        if (birdBlinkT <= 0) { birdBlinkT = LifeRnd(1.8, 4.6); birdBlink = 1; }
        if (birdBlink > 0) birdBlink = Math.Max(0, birdBlink - dt * 6.5);
        if (birdState == 0)
        {
            birdH = 0;
            birdPeckT -= dt; birdLookT -= dt; birdStepT -= dt; birdNextFlyT -= dt;
            if (birdHopT > 0) { birdHopT -= dt; double hp = Math.Min(1, 1 - Math.Max(0, birdHopT) / 0.28); double hs = hp * hp * (3 - 2 * hp); birdX = birdHopSX + (birdHopTX - birdHopSX) * hs; birdY = birdHopSY + (birdHopTY - birdHopSY) * hs; birdH = Math.Sin(hp * Math.PI) * 2.3 * K; if (birdHopT <= 0) { birdX = birdHopTX; birdY = birdHopTY; birdH = 0; } } else birdH = 0;
            if (birdPeck > 0) birdPeck = Math.Max(0, birdPeck - dt * 3.2);
            if (birdPeckT <= 0 && birdHopT <= 0) { birdPeckT = LifeRnd(1.6, 4.6); birdPeck = 1; }
            if (birdLookT <= 0) {
                birdLookT = LifeRnd(1.8, 4.6); birdLookTarget = (LifeRng01() - 0.5) * 2;
                if (LifeRng01() < 0.55) {
                    if (LifeRng01() < 0.8) {
                        if (LifeRng01() < .5) birdYawT = LifeRnd(-0.2, 0.8);
                        else birdYawT = Math.PI + LifeRnd(-0.8, 0.2);
                    } else birdYawT = LifeRnd(-Math.PI, Math.PI);
                    birdDir = Math.Cos(birdYawT) >= 0 ? 1 : -1;
                }
            }
            birdLook += (birdLookTarget - birdLook) * Math.Min(1, dt * 4.5);
            birdYaw += NormAngle(birdYawT - birdYaw) * Math.Min(1, dt * 3.2);
            if (birdStepT <= 0 && birdHopT <= 0) {
                birdStepT = LifeRnd(2.4, 5.4); birdHopT = 0.30;
                double sl = LifeRnd(8, 20) * K;
                double nx2 = ClampD(birdX + Math.Cos(birdYaw) * sl, 50 * K, Math.Max(51 * K, aw - 50 * K));
                double ny2 = ClampD(birdY + Math.Sin(birdYaw) * sl * 0.3746, 90 * K, Math.Max(91 * K, ah - 50 * K));
                birdHopSX = birdX; birdHopSY = birdY; birdHopTX = nx2; birdHopTY = ny2;
            }
            birdStepAmt += ((birdHopT > 0 ? 1.0 : 0.0) - birdStepAmt) * Math.Min(1, dt * 9);
            birdStepPh += dt * 12 * birdStepAmt;
            birdFlap = 0.06 + Math.Sin(birdT * 1.7) * 0.015;
            birdFold = 1; birdGlide = 0;
            birdTailFan = 0.25 + Math.Sin(birdT * 1.3) * 0.05 + birdPeck * 0.15;
            birdPitch += (0 - birdPitch) * Math.Min(1, dt * 8);
            birdRoll += (0 - birdRoll) * Math.Min(1, dt * 8); birdFlapA = 0.08 + Math.Sin(birdT * 1.7) * 0.03; birdCrest = Math.Sin(birdT * 2.1) * 0.12;
            birdY = ClampD(birdY, 90 * K, Math.Max(91 * K, ah - 50 * K));
            if (Math.Sqrt((cxp - birdX) * (cxp - birdX) + (cyp - birdY) * (cyp - birdY)) < 118 * K) { BirdScare(false); return; }
            if (birdNextFlyT <= 0 && birdHopT <= 0) { if (birdChainLeft <= 0 && LifeRng01() < 0.36) birdChainLeft = 1; BirdScare(true); }
            return;
        }
        if (birdState == 1)
        {
            double tp = Math.Min(1, birdT / Math.Max(0.05, birdReact));
            birdFlapPh += dt * 30;
            birdFlap = Math.Sin(birdFlapPh); birdFold = 1 - 0.78 * tp; birdGlide = 1;
            birdH = Math.Max(birdH, tp * 9 * K);
            birdTailFan = 0.5 + tp * 0.5; birdPitch += (0.34 * tp - birdPitch) * Math.Min(1, dt * 10); birdRoll += (0 - birdRoll) * Math.Min(1, dt * 8); birdFlapA = 0.15 + Math.Sin(birdFlapPh) * 0.75; birdCrest = -tp * 0.25;
            if (birdT >= birdReact) BirdStartFly(false);
            return;
        }
        if (birdState == 3)
        {
            birdStruggleT += dt; birdFlapPh += dt * 44; birdFlap = Math.Sin(birdFlapPh);
            birdRoll = Math.Sin(birdStruggleT * 21) * 0.30; birdPitch = Math.Sin(birdStruggleT * 15) * 0.16;
            birdFold = 0; birdTailFan = 1; birdEscape = false; birdLook = 0; birdFlapA = 0.2 + Math.Sin(birdFlapPh) * 0.85;
            birdYaw += NormAngle(Math.PI * 0.5 - birdYaw) * Math.Min(1, dt * 2.2);
            double ck = Math.Min(1, birdStruggleT / 0.14), ck2 = ck * ck * (3 - 2 * ck);
            double hx2 = ClampD(cxp + Math.Sin(kitten.path.yaw) * 20 * K, 40 * K, Math.Max(41 * K, aw - 40 * K));
            double hy2 = ClampD(cyp + 10 * K, 80 * K, Math.Max(81 * K, ah - 40 * K));
            birdX = birdSX + (hx2 - birdSX) * ck2;
            birdY = birdSY + (hy2 - birdSY) * ck2;
            birdH = birdSH * (1 - ck2) + (24 * K + Math.Abs(Math.Sin(birdStruggleT * 17)) * 5 * K) * ck2;
            if (birdStruggleT >= birdNextFeather) { birdNextFeather = birdStruggleT + 0.12; SpawnFeathers(1 + lifeRng.Next(2), true); }
            if (birdStruggleT >= birdStruggleDur) { LifeLog("bird free"); SpawnFeathers(3, true); birdRoll = 0; birdPitch = 0; BirdStartFly(true); }
            return;
        }
        if (birdState == 2)
        {
            birdFlyT += dt;
            double ox = birdX, oy = birdY, oh = birdH;
            double u = Math.Min(1, birdFlyT / birdFlyDur), su = u * u * (3 - 2 * u);
            double dx = birdTX - birdSX, dy = birdTY - birdSY;
            double dl = Math.Sqrt(dx * dx + dy * dy) + 1e-6, px = -dy / dl, py = dx / dl;
            double env = Math.Sin(Math.Min(1, u * 1.15) * Math.PI);
            double wob = Math.Sin(u * Math.PI * 1.7 + birdWobPh) * birdWob * env * birdCurve;
            birdX = ClampD(birdSX + dx * su + px * wob, 40 * K, Math.Max(41 * K, aw - 40 * K));
            birdY = ClampD(birdSY + dy * su + py * wob, 80 * K, Math.Max(81 * K, ah - 40 * K));
            double climb = Math.Sin(Math.Min(1, u * 2.6) * Math.PI * 0.5), land = Math.Sin(Math.Min(1, (1 - u) * 2.8) * Math.PI * 0.5);
            birdH = Math.Max(0, birdSH * (1 - Math.Min(1, u * 3)) + birdFlyMax * climb * land + Math.Sin(birdFlyT * 7 + birdWobPh) * 2.2 * K);
            birdH = Math.Min(birdH, Math.Max(0, birdY - 30 * K));
            double glideT = (birdFlyDur > 1.1 && !birdEscape && u > 0.44 && u < 0.62) ? 0.12 : 1.0;
            birdGlide += (glideT - birdGlide) * Math.Min(1, dt * 9);
            birdFold += (0 - birdFold) * Math.Min(1, dt * 12);
            birdFlapPh += dt * (birdEscape ? 35 : 28);
            birdFlap = Math.Sin(birdFlapPh) * birdGlide;
            double ivx = (birdX - ox) / Math.Max(dt, 0.004), ivy = (birdY - oy) / Math.Max(dt, 0.004), ivh = (birdH - oh) / Math.Max(dt, 0.004);
            double iwz = ivy / 0.3746, gsp = Math.Sqrt(ivx * ivx + iwz * iwz);
            if (gsp > 22 * K) birdYawT = Math.Atan2(iwz, ivx);
            birdYaw += NormAngle(birdYawT - birdYaw) * Math.Min(1, dt * 6.5);
            double turnRate = NormAngle(birdYawT - birdPrevYawT) / Math.Max(dt, 0.004);
            birdPrevYawT = birdYawT;
            double rollT = ClampD(-turnRate * 0.14, -0.42, 0.42);
            birdRoll += (rollT - birdRoll) * Math.Min(1, dt * 5);
            double pitchT = ClampD(Math.Atan2(ivh, Math.Max(50 * K, Math.Sqrt(ivx * ivx + ivy * ivy))), -0.48, 0.48);
            if (u < 0.35) pitchT += 0.10;
            birdPitch += (pitchT - birdPitch) * Math.Min(1, dt * 7);
            birdFlapA = 0.12 + Math.Sin(birdFlapPh) * birdGlide * 1.05;
            birdTailFan = 0.85 + Math.Sin(birdFlyT * 6) * 0.12; birdCrest = -0.15;
            birdDir = Math.Cos(birdYaw) >= 0 ? 1 : -1;
            if (u > 0.86) { birdFold += (1 - birdFold) * Math.Min(1, dt * 10); birdFlap *= 0.55; birdFlapPh += dt * 6; }
            if (u >= 1)
            {
                birdState = 0; birdH = 0; birdT = 0; birdPitch = 0; birdRoll = 0; birdFold = 1; birdGlide = 0; birdFlapA = 0.1;
                birdStepT = LifeRnd(1.2, 3.2); birdPeckT = LifeRnd(0.6, 2.0); birdLookT = LifeRnd(0.9, 2.4); birdHopT = 0;
                if (birdAutoTakeoff) { birdAutoTakeoff = false; if (birdChainLeft > 0) { birdChainLeft--; birdNextFlyT = LifeRnd(0.22, 0.55); } else birdNextFlyT = LifeRnd(2.6, 6.4); }
                else { birdAutoTakeoff = false; birdNextFlyT = LifeRnd(2.8, 6.6); }
                LifeLog("bird perch");
            }
        }
    }

    // ---- alive 3D butterfly: flutters erratically, basks with slow wing fanning, dodges & flees; never caught ----
    void FlitReset()
    {
        double aw = toyAreaW, ah = toyAreaH, K = dpi;
        flitX = ClampD(aw * LifeRnd(0.25, 0.75), 80 * K, Math.Max(81 * K, aw - 80 * K));
        flitY = ClampD(ah * LifeRnd(0.30, 0.70), 110 * K, Math.Max(111 * K, ah - 90 * K));
        flitH = LifeRnd(36, 96) * K;
        flitH = Math.Min(flitH, Math.Max(8 * K, flitY - 30 * K));
        flitTX = flitX; flitTY = flitY; flitTH = flitH;
        flitVX = 0; flitVY = 0; flitVH = 0;
        flitState = 0; flitT = 0; flitDur = 1; flitPh = LifeRnd(0, Math.PI * 2); flitDir = LifeRng01() < .5 ? -1 : 1;
        flitFlapPh = LifeRnd(0, Math.PI * 2); flitFlapAmp = 1; flitGlide = 1; flitTilt = 0; flitRoll = 0;
        flitSpeed = LifeRnd(62, 108); flitFlee = 0; flitSize = LifeRnd(1.18, 1.42); flitPal = lifeRng.Next(3);
        flitBaskT = LifeRnd(4, 9); flitAlert = 0; flitAlertLim = LifeRnd(0.18, 0.5);
        flitYaw = LifeRnd(-Math.PI, Math.PI); flitYawT = flitYaw; flitPrevYawT = flitYaw; flitPitchF = -0.5; flitRoll = 0;
        toyFlitOv.Dusts.Clear();
    }
    void FlitPickTarget()
    {
        double K = dpi, aw = toyAreaW, ah = toyAreaH;
        double btx = flitX, bty = flitY, bth = 60 * K; bool found = false;
        for (int k = 0; k < 12; k++)
        {
            double ang = LifeRnd(0, Math.PI * 2), d = LifeRnd(150, 420) * K;
            double tx = ClampD(flitX + Math.Cos(ang) * d, 60 * K, Math.Max(61 * K, aw - 60 * K));
            double ty = ClampD(flitY + Math.Sin(ang) * d * 0.7, 110 * K, Math.Max(111 * K, ah - 70 * K));
            if (Math.Sqrt((tx - kitten.x) * (tx - kitten.x) + (ty - kitten.y) * (ty - kitten.y)) < 130 * K) continue;
            btx = tx; bty = ty; bth = LifeRnd(34, 120) * K; found = true; break;
        }
        if (!found) { int side = LifeRng01() < .5 ? -1 : 1; btx = ClampD(flitX + side * 220 * K, 60 * K, Math.Max(61 * K, aw - 60 * K)); bty = ClampD(flitY + LifeRnd(-80, 80) * K, 110 * K, Math.Max(111 * K, ah - 70 * K)); bth = LifeRnd(40, 110) * K; }
        flitTX = btx; flitTY = bty; flitTH = bth; flitDur = LifeRnd(1.1, 2.4); flitT = 0; flitAlert = 0;
        flitSpeed = LifeRnd(62, 108);
    }
    void FlitStartFlee()
    {
        double K = dpi, aw = toyAreaW, ah = toyAreaH;
        double fromX = flitX, fromY = flitY, btx = -1, bty = -1, best = -1e9;
        for (int k = 0; k < 16; k++)
        {
            double ang = LifeRnd(0, Math.PI * 2), d = LifeRnd(260, 620) * K;
            double tx = ClampD(fromX + Math.Cos(ang) * d, 60 * K, Math.Max(61 * K, aw - 60 * K));
            double ty = ClampD(fromY + Math.Sin(ang) * d * 0.75, 110 * K, Math.Max(111 * K, ah - 70 * K));
            double dc = Math.Sqrt((tx - kitten.x) * (tx - kitten.x) + (ty - kitten.y) * (ty - kitten.y));
            if (dc < 230 * K) continue;
            double sc = dc + LifeRnd(0, 120) * K;
            if (sc > best) { best = sc; btx = tx; bty = ty; }
        }
        if (btx < 0) { int s = fromX > aw * 0.5 ? -1 : 1; btx = ClampD(fromX + s * 320 * K, 60 * K, Math.Max(61 * K, aw - 60 * K)); bty = ClampD(fromY - 100 * K, 110 * K, Math.Max(111 * K, ah - 70 * K)); }
        flitState = 1; flitAlert = 0; flitTX = btx; flitTY = bty; flitTH = LifeRnd(110, 175) * K;
        flitDur = LifeRnd(1.0, 1.9); flitT = 0; flitSpeed = LifeRnd(300, 420);
        flitYawT = Math.Atan2((bty - fromY) / 0.3746, btx - fromX);
        if (btx < fromX - 4 * K) flitDir = -1; else if (btx > fromX + 4 * K) flitDir = 1;
        double fsy = flitY - flitH - 6 * K;
        for (int i = 0; i < 5; i++)
        {
            var d = new PawToyOverlay.Dust();
            d.X = (float)(flitX + LifeRnd(-6, 6) * K); d.Y = (float)(fsy + LifeRnd(-6, 6) * K);
            d.Vx = (float)(LifeRnd(-40, 40) * K); d.Vy = (float)(LifeRnd(-50, 10) * K);
            d.Life = 0; d.Max = (float)LifeRnd(0.35, 0.7); d.R = (float)(LifeRnd(1.2, 2.6) * K);
            if (toyFlitOv.Dusts.Count >= 24) toyFlitOv.Dusts.RemoveAt(0);
            toyFlitOv.Dusts.Add(d);
        }
        LifeLog("butterfly flee");
    }
    void FlitCatch()
    {
        if (flitState == 3) return;
        flitState = 3; flitCaughtT = 0; flitCaughtDur = LifeRnd(0.9, 1.45);
        flitCaughtFromX = flitX; flitCaughtFromY = flitY; flitCaughtFromH = flitH; flitCaughtNextDust = 0;
        double K = dpi;
        for (int i = 0; i < 7; i++)
        {
            var d = new PawToyOverlay.Dust();
            d.X = (float)(flitX + LifeRnd(-6, 6) * K); d.Y = (float)(flitY - flitH + LifeRnd(-6, 6) * K);
            d.Vx = (float)(LifeRnd(-50, 50) * K); d.Vy = (float)(LifeRnd(-60, 20) * K);
            d.Life = 0; d.Max = (float)LifeRnd(0.4, 0.8); d.R = (float)(LifeRnd(1.2, 2.8) * K);
            if (toyFlitOv.Dusts.Count >= 32) toyFlitOv.Dusts.RemoveAt(0);
            toyFlitOv.Dusts.Add(d);
        }
        LifeLog("butterfly caught");
    }
    void FlitSwipeHit(double px, double py)
    {
        if (flitState == 3) return;
        double K = dpi;
        double visy = flitY - flitH - 6 * K;
        double dvis = Math.Sqrt((px - flitX) * (px - flitX) + (py - visy) * (py - visy));
        double dg = Math.Sqrt((px - flitX) * (px - flitX) + (py - flitY) * (py - flitY));
        if (dvis < 92 * K || dg < 98 * K) {
            if (lifeRng.NextDouble() < 0.05) { FlitCatch(); return; }
            FlitStartFlee(); LifeLog("butterfly dodge");
        }
    }
    void FlitStep(double dt)
    {
        double K = dpi, aw = toyAreaW, ah = toyAreaH;
        flitT += dt;
        for (int di = toyFlitOv.Dusts.Count - 1; di >= 0; di--)
        {
            var d = toyFlitOv.Dusts[di]; d.Life += (float)dt;
            if (d.Life > d.Max) { toyFlitOv.Dusts.RemoveAt(di); continue; }
            d.X += (float)(d.Vx * dt); d.Y += (float)(d.Vy * dt); d.Vy += (float)(26 * K * dt);
        }
        flitX = ClampD(flitX, 46 * K, Math.Max(47 * K, aw - 46 * K));
        flitY = ClampD(flitY, 106 * K, Math.Max(107 * K, ah - 60 * K));
        double cd = Math.Sqrt((kitten.x - flitX) * (kitten.x - flitX) + (kitten.y - flitY) * (kitten.y - flitY));
        double scareR = (flitState == 2 ? 96 : 60) * K;
        if (flitState != 1)
        {
            if (cd < scareR) flitAlert += dt * (flitState == 2 ? 2.4 : 1.5);
            else flitAlert = Math.Max(0, flitAlert - dt * 1.8);
            if (flitAlert > flitAlertLim) { flitAlert = 0; FlitStartFlee(); }
        }
        if (flitState == 3)
        {
            flitCaughtT += dt; flitFlapPh += dt * 42; flitFlapAmp = 1;
            double ck = Math.Min(1, flitCaughtT / 0.14), ck2 = ck * ck * (3 - 2 * ck);
            double hx3 = ClampD(kitten.x + Math.Sin(kitten.path.yaw) * 18 * K, 40 * K, Math.Max(41 * K, aw - 40 * K));
            double hy3 = ClampD(kitten.y - 6 * K, 90 * K, Math.Max(91 * K, ah - 46 * K));
            flitX = flitCaughtFromX + (hx3 - flitCaughtFromX) * ck2;
            flitY = flitCaughtFromY + (hy3 - flitCaughtFromY) * ck2;
            flitH = flitCaughtFromH * (1 - ck2) + (34 * K + Math.Abs(Math.Sin(flitCaughtT * 22)) * 4 * K) * ck2;
            flitRoll = Math.Sin(flitCaughtT * 24) * 0.35; flitPitchF = Math.Sin(flitCaughtT * 17) * 0.18;
            flitYaw += NormAngle(0.9 - flitYaw) * Math.Min(1, dt * 4);
            if (flitCaughtT >= flitCaughtNextDust)
            {
                flitCaughtNextDust = flitCaughtT + 0.13;
                for (int cdi = 0; cdi < 2; cdi++)
                {
                    var d2 = new PawToyOverlay.Dust();
                    d2.X = (float)(flitX + LifeRnd(-5, 5) * K); d2.Y = (float)(flitY - flitH + LifeRnd(-5, 5) * K);
                    d2.Vx = (float)(LifeRnd(-40, 40) * K); d2.Vy = (float)(LifeRnd(-45, 5) * K);
                    d2.Life = 0; d2.Max = (float)LifeRnd(0.35, 0.7); d2.R = (float)(LifeRnd(1.1, 2.4) * K);
                    if (toyFlitOv.Dusts.Count >= 32) toyFlitOv.Dusts.RemoveAt(0);
                    toyFlitOv.Dusts.Add(d2);
                }
            }
            if (flitCaughtT >= flitCaughtDur) { LifeLog("butterfly free"); flitRoll = 0; flitPitchF = -0.4; flitState = 0; flitFlapAmp = 1; FlitStartFlee(); }
            return;
        }
        if (flitState == 2)
        {
            flitH += (3 * K - flitH) * Math.Min(1, dt * 4.5);
            flitFlapPh += dt * 2.6;
            flitFlapAmp += (0.45 - flitFlapAmp) * Math.Min(1, dt * 5);
            flitTilt = Math.Sin(flitT * 1.2) * 0.08;
            flitYaw += NormAngle(flitYawT - flitYaw) * Math.Min(1, dt * 6);
            flitPitchF += (-0.2 - flitPitchF) * Math.Min(1, dt * 4);
            flitRoll += (0 - flitRoll) * Math.Min(1, dt * 5);
            flitBaskT -= dt;
            if (flitBaskT <= 0) { flitState = 0; flitFlapAmp = 1; flitT = 0; FlitPickTarget(); LifeLog("butterfly takeoff"); }
            return;
        }
        double dx = flitTX - flitX, dy = flitTY - flitY, dh = flitTH - flitH;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        double sp = (flitState == 1 ? flitSpeed : flitSpeed * 0.85) * K;
        double desiredVx = dist > 1 ? (dx / dist) * sp : 0;
        double desiredVy = dist > 1 ? (dy / dist) * sp * 0.85 : 0;
        double wobA = (flitState == 1 ? 26 : 44) * K;
        double perpX = dist > 1 ? -dy / dist : 0, perpY = dist > 1 ? dx / dist : 0;
        double wob = Math.Sin(flitT * 6.7 + flitPh) * wobA;
        desiredVx += perpX * wob; desiredVy += perpY * wob * 0.6;
        double kk = 1 - Math.Exp(-dt * (flitState == 1 ? 6.5 : 3.6));
        flitVX += (desiredVx - flitVX) * kk;
        flitVY += (desiredVy - flitVY) * kk;
        flitVH += (dh * 2.2 - flitVH) * Math.Min(1, dt * 3.2);
        flitX = ClampD(flitX + flitVX * dt, 50 * K, Math.Max(51 * K, aw - 50 * K));
        flitY = ClampD(flitY + flitVY * dt, 106 * K, Math.Max(107 * K, ah - 64 * K));
        flitH = Math.Max(6 * K, flitH + flitVH * dt + Math.Sin(flitT * 5.1 + flitPh) * 16 * K * dt);
        flitH = Math.Min(flitH, Math.Max(8 * K, flitY - 30 * K));
        if (Math.Abs(flitVX) > 12 * K) flitDir = flitVX < 0 ? -1 : 1;
        flitRoll += (ClampD(flitVY * 0.004, -0.32, 0.32) - flitRoll) * Math.Min(1, dt * 5);
        flitTilt += (ClampD(-flitVY * 0.002, -0.2, 0.2) - flitTilt) * Math.Min(1, dt * 5);
        double hwx = flitVX, hwz = flitVY / 0.3746, hsp = Math.Sqrt(hwx * hwx + hwz * hwz);
        if (hsp > 14 * K) flitYawT = Math.Atan2(hwz, hwx);
        flitYaw += NormAngle(flitYawT - flitYaw) * Math.Min(1, dt * 9);
        double ftr = NormAngle(flitYawT - flitPrevYawT) / Math.Max(dt, 0.004);
        flitPrevYawT = flitYawT;
        double frollT = ClampD(-ftr * 0.16, -0.45, 0.45) + Math.Sin(flitT * 6.7 + flitPh) * 0.06;
        flitRoll += (frollT - flitRoll) * Math.Min(1, dt * 6);
        double fleanT = -(0.5 + 0.5 * Math.Min(1, hsp / (90 * K)));
        flitPitchF += (fleanT - flitPitchF) * Math.Min(1, dt * 5);
        double rate = flitState == 1 ? 26 : (14 + Math.Sin(flitT * 0.9 + flitPh) * 2.5);
        double gl = (flitState != 1 && Math.Sin(flitT * 1.3 + flitPh * 2) > 0.72) ? 0.35 : 1.0;
        flitGlide += (gl - flitGlide) * Math.Min(1, dt * (gl < 1 ? 6 : 3));
        flitFlapAmp += ((flitGlide > 0.8 ? 1.0 : 0.55) - flitFlapAmp) * Math.Min(1, dt * 4);
        flitFlapPh += dt * rate;
        if (flitState == 0)
        {
            if (dist < 34 * K || flitT > flitDur)
            {
                if (LifeRng01() < 0.28 && Math.Sqrt((kitten.x - flitX) * (kitten.x - flitX) + (kitten.y - flitY) * (kitten.y - flitY)) > 210 * K)
                {
                    flitState = 2; flitTY = ClampD(flitY + LifeRnd(-30, 30) * K, 110 * K, Math.Max(111 * K, ah - 70 * K)); flitTX = flitX; flitTH = 3 * K; flitT = 0; flitBaskT = LifeRnd(3.5, 8.5); flitFlee = 0; flitYawT = Math.PI * 0.5 + LifeRnd(-0.45, 0.45);
                    LifeLog("butterfly bask");
                }
                else FlitPickTarget();
            }
        }
        else if (flitState == 1)
        {
            if (dist < 48 * K || flitT > flitDur * 1.4) { flitState = 0; flitFlee = 0; flitT = 0; flitFlapAmp = 1; FlitPickTarget(); }
        }
    }
    static double Smooth01D(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
    static double PaperShape(double ang)
    {
        double a = ang % (Math.PI * 2); if (a < 0) a += Math.PI * 2;
        double flat = 1.0 + 0.028 * Math.Sin(a * 3.0 + 0.4) + 0.014 * Math.Sin(a * 5.0 + 2.1);
        if (a > 4.15 && a < 6.283)
        {
            double w = Smooth01D((a - 4.15) / 0.42) * Smooth01D((6.283 - a) / 0.36);
            if (w > 0.001)
            {
                double u = (a - 4.15) / 2.133;
                double steep = 1.0 - 0.30 * Math.Sin(u * Math.PI) + 0.07 * Math.Sin(u * Math.PI * 5.0 + 0.4) + 0.03 * Math.Sin(u * Math.PI * 11.0);
                return flat * (1 - w) + steep * w;
            }
        }
        return flat;
    }
    void PaperStep(BallToy b, double dt)
    {
        double r = toyRBase * dpi;
        if (!paperSimInit) { paperSimInit = true; paperRoll = LifeRnd(0, Math.PI * 2); paperLX = b.X; paperLY = b.Y; paperRollV = 0; paperBob = 0; paperSq = 0; paperPrevVY = 0; }
        double dxp = b.X - paperLX, dzp = b.Y - paperLY;
        double spd = Math.Sqrt(dxp * dxp + dzp * dzp) / Math.Max(dt, 0.004);
        paperLX = b.X; paperLY = b.Y;
        double rC = Math.Max(0.55, PaperShape(paperRoll));
        bool rolling = spd > 6 * dpi;
        if (rolling)
        {
            double rpx = Math.Max(5 * dpi, r * rC);
            double dirSign = Math.Abs(dxp) >= Math.Abs(dzp) ? (dxp >= 0 ? 1 : -1) : (dzp >= 0 ? -1 : 1);
            double w = spd / rpx;
            paperRollV += (w * dirSign - paperRollV) * Math.Min(1, dt * 12);
        }
        else paperRollV *= Math.Exp(-dt * 3.2);
        paperRoll += paperRollV * dt;
        double rNow = PaperShape(paperRoll);
        double targetBob = (rNow - 0.93) * r * 0.95;
        paperBob += (targetBob - paperBob) * Math.Min(1, dt * 15);
        double targetSq = rolling ? Math.Min(0.09, spd / (2400 * dpi)) + Math.Min(0.10, Math.Abs(paperRollV) / 26) : 0;
        paperSq += (targetSq - paperSq) * Math.Min(1, dt * 11);
        double vy = b.VY;
        if (paperPrevVY < -90 * dpi && vy > 40 * dpi) paperSq = Math.Min(0.26, paperSq + Math.Abs(vy) / (1500 * dpi));
        paperPrevVY = vy;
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
        if (companion) { CompanionReadHint(); if (companionToyFromReg) yarn = companionToy == "yarn"; PickLifeToy(false); }
        tray.Visible = !test && !companion;
        timer.Interval = 10;
        timer.Tick += Tick;
        Shown += Start;
        FormClosed += delegate
        {
            if (hintHeld) { PawCursors.RestoreAll(); hintHeld = false; }
            hintOverlay.HideOverlay();
            HideToyOverlays();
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
            DisposeToyOverlays();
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
                HideToyOverlays();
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
            if (companionToyDirty)
            {
                companionToyDirty = false;
                if (!ToyOn(lifeToy)) PickLifeToy(false);
                if (!ToyOn("yarn")) { toyYarnB.Placed = false; toyYarnB.Grabbed = false; toyYarnB.VX = 0; toyYarnB.VY = 0; }
                if (!ToyOn("paper")) { toyPaperB.Placed = false; toyPaperB.Grabbed = false; toyPaperB.VX = 0; toyPaperB.VY = 0; paperSimInit = false; }
                if (!ToyOn("bird")) { birdPlaced = false; }
                if (!ToyOn("butterfly")) { flitPlaced = false; }
                if (companionToy == "none") { lifeMode = "off"; lifeHideHint = false; HideToyOverlays(); }
                else if (lifeMode == "approach" || lifeMode == "chase" || lifeMode == "windup" || lifeMode == "watch") { lifeMode = "approach"; lifeT = 0; }
                if (lifeTuneArmed && companionToy != "none") { kitten.restLieAt = 1e9; kitten.restSleepAt = 1e9; }
                CompanionLog("toy=" + companionToy);
            }
            bool toyOn = !test && companion && companionToy != "none";
            double toyR = toyRBase * dpi;
            Rectangle vs = SystemInformation.VirtualScreen;
            int arX = companionPreview ? 0 : vs.Left, arY = companionPreview ? 0 : vs.Top;
            double aw0 = companionPreview ? companionPreviewW : Math.Max(1, vs.Width);
            double ah0 = companionPreview ? companionPreviewH : Math.Max(1, vs.Height);
            toyAreaW = aw0; toyAreaH = ah0;
            if (toyOn)
            {
                double nowSec = input.time;
                if (ToyOn("yarn") && !toyYarnB.Placed)
                {
                    toyYarnB.Placed = true; toyYarnB.Grabbed = false;
                    if (companionPreview) { toyYarnB.X = aw0 * 0.66; toyYarnB.Y = ah0 * 0.64; }
                    else { toyYarnB.X = screenPos.X - arX + 120 * dpi; toyYarnB.Y = screenPos.Y - arY + 36 * dpi; }
                    toyYarnB.X = Math.Max(toyR + 4, Math.Min(aw0 - toyR - 4, toyYarnB.X));
                    toyYarnB.Y = Math.Max(toyR + 4, Math.Min(ah0 - toyR - 4, toyYarnB.Y));
                    toyYarnB.VX = 0; toyYarnB.VY = 0;
                }
                if (ToyOn("paper") && !toyPaperB.Placed)
                {
                    toyPaperB.Placed = true; toyPaperB.Grabbed = false;
                    if (companionPreview) { toyPaperB.X = aw0 * 0.84; toyPaperB.Y = ah0 * 0.36; }
                    else { toyPaperB.X = screenPos.X - arX - 140 * dpi; toyPaperB.Y = screenPos.Y - arY - 40 * dpi; }
                    toyPaperB.X = Math.Max(toyR + 4, Math.Min(aw0 - toyR - 4, toyPaperB.X));
                    toyPaperB.Y = Math.Max(toyR + 4, Math.Min(ah0 - toyR - 4, toyPaperB.Y));
                    toyPaperB.VX = 0; toyPaperB.VY = 0; paperSimInit = false;
                }
                if (ToyOn("bird") && !birdPlaced) { birdPlaced = true; BirdReset(); }
                if (ToyOn("butterfly") && !flitPlaced) { flitPlaced = true; FlitReset(); }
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
                double ptrLX = input.pointer.X - arX, ptrLY = input.pointer.Y - arY;
                // user can grab & drag either ball with the left button while the cat is idle at the cursor
                if (Down(1) && lifeMode == "off")
                {
                    if (toyYarnB.Grabbed || toyPaperB.Grabbed)
                    {
                        BallToy gb = toyYarnB.Grabbed ? toyYarnB : toyPaperB;
                        gb.VX = (ptrLX - gb.X) / Math.Max(0.008, input.dt);
                        gb.VY = (ptrLY - gb.Y) / Math.Max(0.008, input.dt);
                        gb.X = ptrLX; gb.Y = ptrLY;
                    }
                    else
                    {
                        string near = NearestToy(ptrLX, ptrLY);
                        if (near == "yarn" || near == "paper")
                        {
                            BallToy gb = near == "paper" ? toyPaperB : toyYarnB;
                            double gd = Math.Sqrt((ptrLX - gb.X) * (ptrLX - gb.X) + (ptrLY - gb.Y) * (ptrLY - gb.Y));
                            if (gd < toyR + 16 * dpi) { gb.Grabbed = true; gb.VX = 0; gb.VY = 0; gb.X = ptrLX; gb.Y = ptrLY; }
                        }
                    }
                }
                else
                {
                    for (int bi = 0; bi < 2; bi++)
                    {
                        BallToy gb = bi == 0 ? toyYarnB : toyPaperB;
                        if (gb.Grabbed)
                        {
                            gb.Grabbed = false;
                            gb.VX = Math.Max(-1600 * dpi, Math.Min(1600 * dpi, gb.VX * 0.6));
                            gb.VY = Math.Max(-1600 * dpi, Math.Min(1600 * dpi, gb.VY * 0.6));
                        }
                    }
                }
                if (ToyOn("yarn")) BallStep(toyYarnB, input.dt, aw0, ah0, toyR);
                if (ToyOn("paper")) { BallStep(toyPaperB, input.dt, aw0, ah0, toyR); PaperStep(toyPaperB, input.dt); }
                if (ToyOn("bird")) BirdStep(input.dt);
                if (ToyOn("butterfly")) FlitStep(input.dt);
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
                bool autoHit = lifeAutoSwatAt >= 0 && input.time - lifeAutoSwatAt < 1.4 && lifeMode != "off" && lifeMode != "return";
                if (autoHit) lifeAutoSwatAt = -9;
                double hpX = input.pointer.X - arX, hpY = input.pointer.Y - arY;
                string target = autoHit ? lifeToy : NearestToy(hpX, hpY);
                if (String.IsNullOrEmpty(target)) target = swatToy;
                if (target == "bird")
                {
                    if (ToyOn("bird") && birdPlaced) BirdSwipeHit(hpX, hpY, input.time, autoHit);
                }
                else if (target == "butterfly")
                {
                    if (ToyOn("butterfly") && flitPlaced) FlitSwipeHit(hpX, hpY);
                }
                else
                {
                    if (target != "paper") target = "yarn";
                    BallToy bt = target == "paper" ? toyPaperB : toyYarnB;
                    bool ok = ToyOn(target) && bt.Placed;
                    if (!ok)
                    {
                        if (ToyOn("yarn") && toyYarnB.Placed) { target = "yarn"; bt = toyYarnB; ok = true; }
                        else if (ToyOn("paper") && toyPaperB.Placed) { target = "paper"; bt = toyPaperB; ok = true; }
                    }
                    if (ok)
                    {
                        double kdx = bt.X - hpX, kdy = bt.Y - hpY;
                        double kd = Math.Sqrt(kdx * kdx + kdy * kdy);
                        if (autoHit)
                        {
                            double ang = Math.Atan2(bt.Y - kitten.y, bt.X - kitten.x) + LifeRnd(-0.9, 0.9);
                            double sp = LifeRnd(520, 1650) * dpi;
                            bt.VX = Math.Cos(ang) * sp; bt.VY = Math.Sin(ang) * sp;
                            LifeLog("push:" + target + " sp=" + (int)(sp / dpi) + " ang=" + (int)(ang * 57.3));
                        }
                        else if (kd < 175 * dpi)
                        {
                            double nx = kd > 1 ? kdx / kd : 1, ny = kd > 1 ? kdy / kd : 0;
                            double sp = (560 + 170 * Math.Abs(Math.Sin(input.time * 3.1))) * dpi;
                            bt.VX = nx * sp + bt.VX * 0.25; bt.VY = ny * sp + bt.VY * 0.25;
                        }
                    }
                }
            }
            bool laserActive = !test && !paused && cursorToy == CursorToys.Laser && laserTrail;
            if (!test)
                laserOverlay.Step(input.pointer, input.time, dpi, laserActive, hideFromCapture);
            bool calm = (pose.state == "idle" || pose.state == "sit") && input.press == 0 && input.scroll == 0 && !input.grab;
            timer.Interval = test ? 1 : companion ? (pose.state == "sleep" ? 28 : 10) : laserActive ? 10 : pose.state == "sleep" ? 48 : calm ? 22 : 10;
            if (!test && input.time > raise && !studio.Visible)
            {
                // keep cat + toy + hint at the very top of the topmost band (taskbar / tray flyouts / topmost dialogs)
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
                if (companion)
                {
                    if (toyOn || companionToy != "none") RaiseToyOverlays();
                    hintOverlay.RaiseTop();
                }
                raise = input.time + 0.18;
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
                    Rectangle? clip = companionPreview ? new Rectangle(companionPreviewX, companionPreviewY, companionPreviewW, companionPreviewH) : (Rectangle?)null;
                    if (ToyOn("yarn") && toyYarnB.Placed)
                    {
                        double ycx = area.X + toyYarnB.X, ycy = area.Y + toyYarnB.Y;
                        toyYarnOv.Step(new Point((int)Math.Round(ycx), (int)Math.Round(ycy)), (float)ycx, (float)ycy, (float)dpi, clip);
                    }
                    else toyYarnOv.HideOverlay();
                    if (ToyOn("paper") && toyPaperB.Placed)
                    {
                        double pcx = area.X + toyPaperB.X, pcy = area.Y + toyPaperB.Y - paperBob;
                        toyPaperOv.PaperRoll = (float)paperRoll; toyPaperOv.PaperBob = (float)(paperBob / dpi); toyPaperOv.PaperSq = (float)paperSq;
                        toyPaperOv.Step(new Point((int)Math.Round(pcx), (int)Math.Round(pcy)), (float)pcx, (float)pcy, (float)dpi, clip);
                    }
                    else toyPaperOv.HideOverlay();
                    if (ToyOn("bird") && birdPlaced)
                    {
                        double bcx = area.X + birdX, bcy = area.Y + birdY - birdH - 8 * dpi;
                        toyBirdOv.BirdDir = birdDir; toyBirdOv.BirdPitch = (float)birdPitch; toyBirdOv.BirdRoll = (float)birdRoll; toyBirdOv.BirdYaw = (float)birdYaw; toyBirdOv.BirdFlapA = (float)birdFlapA;
                        toyBirdOv.BirdFlap = (float)birdFlap; toyBirdOv.BirdFold = (float)birdFold; toyBirdOv.BirdTail = (float)birdTail; toyBirdOv.BirdTailFan = (float)birdTailFan;
                        toyBirdOv.BirdPeck = (float)birdPeck; toyBirdOv.BirdLook = (float)birdLook; toyBirdOv.BirdBlink = (float)birdBlink; toyBirdOv.BirdCrest = (float)birdCrest;
                        toyBirdOv.BirdStepPh = (float)birdStepPh; toyBirdOv.BirdStepAmt = (float)birdStepAmt; toyBirdOv.BirdH = (float)birdH;
                        toyBirdOv.BirdGrounded = birdState == 0 || (birdState == 1 && birdT < 0.08);
                        toyBirdOv.Step(new Point((int)Math.Round(bcx), (int)Math.Round(bcy)), (float)bcx, (float)bcy, (float)dpi, clip);
                    }
                    else toyBirdOv.HideOverlay();
                    if (ToyOn("butterfly") && flitPlaced)
                    {
                        double fcx = area.X + flitX, fcy = area.Y + flitY - flitH - 6 * dpi;
                        toyFlitOv.FlitDir = flitDir; toyFlitOv.FlitPal = flitPal; toyFlitOv.FlitSize = (float)flitSize;
                        toyFlitOv.FlitH = (float)flitH; toyFlitOv.FlitT = (float)flitT; toyFlitOv.FlitFlapPh = (float)flitFlapPh; toyFlitOv.FlitFlapAmp = (float)flitFlapAmp;
                        toyFlitOv.FlitTilt = (float)flitTilt; toyFlitOv.FlitRoll = (float)flitRoll; toyFlitOv.FlitState = flitState;
                        toyFlitOv.FlitYaw = (float)flitYaw; toyFlitOv.FlitPitch = (float)flitPitchF; toyFlitOv.FlitRollB = (float)flitRoll;
                        toyFlitOv.Step(new Point((int)Math.Round(fcx), (int)Math.Round(fcy)), (float)fcx, (float)fcy, (float)dpi, clip);
                    }
                    else toyFlitOv.HideOverlay();
                }
                else HideToyOverlays();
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
                string tv = NormToys(args[++i]);
                companionToy = tv; companionToyFromReg = true;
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
