using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Companion-mode overlay layers for JadeCursorPaw:
// - PawCursors hides / restores the 17 system cursor slots (mouse theme suppressed while hint is on)
// - PawHintOverlay draws the hotspot hint marker (ring dot or four-point star with press charge effect)
// - PawToyOverlay draws a persistent desktop toy (yarn / mouse / paper) for the 3D cats
internal static class PawCursors
{
    static readonly uint[] OCR = { 32512, 32651, 32650, 32514, 32515, 32513, 32631, 32648, 32645, 32644, 32642, 32643, 32646, 32516, 32649, 32671, 32672 };
    static readonly string[] ROLES = { "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person" };

    [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr hcur, uint id);
    [DllImport("user32.dll")] static extern IntPtr CreateCursor(IntPtr hInst, int xHotSpot, int yHotSpot, int nWidth, int nHeight, byte[] pvANDPlane, byte[] pvXORPlane);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr hCursor);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr LoadImageW(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadCursorW(IntPtr hInstance, IntPtr lpCursorName);
    [DllImport("user32.dll")] static extern IntPtr CopyImage(IntPtr hImage, uint uType, int cx, int cy, uint fuFlags);
    [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);

    public static int HideAll()
    {
        var andp = new byte[128];
        for (int i = 0; i < andp.Length; i++) andp[i] = 0xFF;
        var xorp = new byte[128];
        int ok = 0;
        for (int i = 0; i < OCR.Length; i++)
        {
            IntPtr h = CreateCursor(IntPtr.Zero, 0, 0, 32, 32, andp, xorp);
            if (h == IntPtr.Zero) continue;
            if (SetSystemCursor(h, OCR[i])) ok++; else DestroyCursor(h);
        }
        return ok;
    }

    public static int RestoreAll()
    {
        int basePx = 32;
        string[] paths = new string[ROLES.Length];
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
            {
                if (k != null)
                {
                    object v = k.GetValue("CursorBaseSize");
                    if (v != null) basePx = Convert.ToInt32(v);
                    for (int i = 0; i < ROLES.Length; i++) paths[i] = k.GetValue(ROLES[i]) as string;
                }
            }
        }
        catch { }
        basePx = Math.Max(16, Math.Min(512, basePx));
        uint dpi = 96;
        try { dpi = GetDpiForSystem(); } catch { }
        double bucket = dpi >= 384 ? 4.0 : dpi >= 288 ? 3.0 : dpi >= 192 ? 2.0 : dpi >= 144 ? 1.5 : 1.0;
        int target = (int)Math.Round(basePx * bucket);
        SystemParametersInfoW(0x0057, 0, IntPtr.Zero, 0);
        int ok = 0;
        IntPtr user32 = GetModuleHandleW("user32.dll");
        for (int i = 0; i < ROLES.Length; i++)
        {
            IntPtr h = IntPtr.Zero;
            string p = paths[i];
            if (!String.IsNullOrEmpty(p) && File.Exists(p)) h = LoadImageW(IntPtr.Zero, p, 2, target, target, 0x10);
            if (h == IntPtr.Zero)
            {
                IntPtr stock = user32 != IntPtr.Zero ? LoadCursorW(user32, new IntPtr(OCR[i])) : IntPtr.Zero;
                if (stock != IntPtr.Zero) h = CopyImage(stock, 2, 0, 0, 0);
            }
            if (h == IntPtr.Zero) continue;
            if (SetSystemCursor(h, OCR[i])) ok++; else DestroyCursor(h);
        }
        return ok;
    }
}

// Shared layered-window plumbing for the small click-through overlays.
internal abstract class PawLayerForm : Form
{
    [StructLayout(LayoutKind.Sequential)]
    protected struct Header
    {
        public int size, width, height;
        public short planes, depth;
        public int format, length, x, y, used, important;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    protected struct Blend
    {
        public byte op, flags, opacity, alpha;
    }
    [DllImport("gdi32.dll")] protected static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] protected static extern IntPtr CreateDIBSection(IntPtr dc, ref Header info, uint usage, out IntPtr pixels, IntPtr file, int offset);
    [DllImport("gdi32.dll")] protected static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] protected static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] protected static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)] protected static extern bool UpdateLayeredWindow(IntPtr window, IntPtr target, ref Point topLeft, ref Size size, IntPtr dc, ref Point source, uint key, ref Blend blend, uint mode);
    [DllImport("user32.dll")] protected static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    [DllImport("user32.dll")] protected static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    protected IntPtr dc, dib, dibPixels, prevObj;
    protected int bufW, bufH;
    protected Bitmap bmp;
    protected Graphics bmpG;
    protected bool currentHide, affinityApplied;

    protected PawLayerForm(string text)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(-20000, -20000, 1, 1);
        AutoScaleMode = AutoScaleMode.None;
        Text = text;
    }
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000;
            return p;
        }
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; }
        base.WndProc(ref m);
    }
    protected void EnsureSurface(int w, int h)
    {
        if (w == bufW && h == bufH && dc != IntPtr.Zero) return;
        ReleaseSurface();
        bufW = w; bufH = h;
        dc = CreateCompatibleDC(IntPtr.Zero);
        var hdr = new Header { size = 40, width = w, height = -h, planes = 1, depth = 32 };
        dib = CreateDIBSection(dc, ref hdr, 0, out dibPixels, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) throw new Win32Exception();
        prevObj = SelectObject(dc, dib);
        bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, dibPixels);
        bmpG = Graphics.FromImage(bmp);
        bmpG.SmoothingMode = SmoothingMode.AntiAlias;
        bmpG.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }
    protected unsafe void ClearSurface()
    {
        if (dibPixels == IntPtr.Zero || bufW <= 0 || bufH <= 0) return;
        int total = bufW * bufH;
        long* p = (long*)dibPixels;
        int quads = total >> 1;
        while (quads-- > 0) *p++ = 0;
        if ((total & 1) != 0) *(int*)p = 0;
    }
    protected void ReleaseSurface()
    {
        if (bmpG != null) { bmpG.Dispose(); bmpG = null; }
        if (bmp != null) { bmp.Dispose(); bmp = null; }
        if (dc != IntPtr.Zero)
        {
            SelectObject(dc, prevObj);
            DeleteObject(dib);
            DeleteDC(dc);
            dc = IntPtr.Zero; dib = IntPtr.Zero; dibPixels = IntPtr.Zero;
        }
        bufW = bufH = 0;
    }
    public void SetCaptureHide(bool hide)
    {
        currentHide = hide;
        if (IsHandleCreated)
        {
            SetWindowDisplayAffinity(Handle, hide ? 0x11u : 0x00u);
            affinityApplied = true;
        }
    }
    public void HideOverlay() { if (Visible) Hide(); }
    public void RaiseTop() { if (IsHandleCreated) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
    protected void Present(Point origin, int w, int h)
    {
        var size = new Size(w, h);
        var src = Point.Empty;
        var blend = new Blend { opacity = 255, alpha = 1 };
        UpdateLayeredWindow(Handle, IntPtr.Zero, ref origin, ref size, dc, ref src, 0, ref blend, 2);
        if (!Visible) { Show(); RaiseTop(); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) ReleaseSurface();
        base.Dispose(disposing);
    }
}

internal sealed class PawHintOverlay : PawLayerForm
{
    public static bool DemoMode;
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr hdc, int x, int y);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);

    Color outline = Color.FromArgb(255, 59, 48), fill = Color.White;
    double lastBgAt = -10;
    Point lastBgPos;
    bool starDown;
    float starCharge, starPulse = 1f;
    double lastStarT = -1;

    public PawHintOverlay() : base("JadeCursorPawHint") { }

    static Color ParseHex(string s, Color fb)
    {
        try
        {
            if (String.IsNullOrEmpty(s)) return fb;
            string t = s.Trim();
            if (t.StartsWith("#")) t = t.Substring(1);
            if (t.Length != 6) return fb;
            return Color.FromArgb(Convert.ToInt32(t.Substring(0, 2), 16), Convert.ToInt32(t.Substring(2, 2), 16), Convert.ToInt32(t.Substring(4, 2), 16));
        }
        catch { return fb; }
    }
    static Color SampleBg(int cx, int cy)
    {
        IntPtr hdc = GetDC(IntPtr.Zero);
        if (hdc == IntPtr.Zero) return Color.Black;
        long sr = 0, sg = 0, sb = 0, n = 0;
        try
        {
            float rad = 15f;
            for (int k = 0; k < 12; k++)
            {
                double a = k * (Math.PI * 2 / 12.0) + 0.26;
                int x = cx + (int)Math.Round(rad * Math.Cos(a));
                int y = cy + (int)Math.Round(rad * Math.Sin(a));
                uint c = GetPixel(hdc, x, y);
                if (c != 0xFFFFFFFF)
                {
                    sb += c & 0xFF; sg += (c >> 8) & 0xFF; sr += (c >> 16) & 0xFF; n++;
                }
            }
        }
        finally { ReleaseDC(IntPtr.Zero, hdc); }
        if (n == 0) return Color.Black;
        return Color.FromArgb((int)(sr / n), (int)(sg / n), (int)(sb / n));
    }
    void ResolveContrast(Color bg)
    {
        float r = bg.R, g = bg.G, b = bg.B;
        float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
        float luma = 0.299f * r + 0.587f * g + 0.114f * b;
        float sat = mx - mn;
        if (luma < 90f && sat < 70f) { outline = Color.White; fill = Color.White; }
        else if (luma > 170f && sat < 70f) { outline = Color.Black; fill = Color.White; }
        else
        {
            int ir = 255 - (int)r, ig = 255 - (int)g, ib = 255 - (int)b;
            float fl = 0.299f * ir + 0.587f * ig + 0.114f * ib;
            outline = fl > 128f ? Color.Black : Color.White;
            fill = Color.FromArgb(ir, ig, ib);
        }
    }
    static PointF[] StarPoints(float cx, float cy, float ro, float ri)
    {
        var pts = new PointF[8];
        for (int i = 0; i < 8; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 4.0;
            float r = (i % 2 == 0) ? ro : ri;
            pts[i] = new PointF(cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r);
        }
        return pts;
    }
    void DrawStar(float cx, float cy, float dpi)
    {
        float ch = Math.Max(0f, Math.Min(1f, starCharge));
        float k = 1f + 0.38f * ch;
        float ro = 10.5f * dpi * k;
        float ri = 2.7f * dpi * (1f + 0.28f * ch);
        float glowR = ro * (1.5f + 0.55f * ch);
        for (int gi = 0; gi < 9; gi++)
        {
            float t = gi / 8f;
            float rad = glowR * (1.85f - 1.15f * t);
            int ga = (int)((0.018f + 0.055f * t) * (1.0f + 1.1f * ch) * 255f);
            using (var gb = new SolidBrush(Color.FromArgb(Math.Min(255, ga), fill)))
                bmpG.FillEllipse(gb, cx - rad, cy - rad, rad * 2f, rad * 2f);
        }
        var pts = StarPoints(cx, cy, ro, ri);
        int mr = (int)(fill.R + (255 - fill.R) * 0.55f * ch), mg = (int)(fill.G + (255 - fill.G) * 0.55f * ch), mb = (int)(fill.B + (255 - fill.B) * 0.55f * ch);
        using (var b = new SolidBrush(Color.FromArgb((int)((0.95f + 0.05f * ch) * 255), mr, mg, mb)))
            bmpG.FillPolygon(b, pts);
        using (var pen = new Pen(Color.FromArgb(245, outline), Math.Max(1.6f, (1.7f + 0.5f * ch) * dpi)) { LineJoin = LineJoin.Round })
            bmpG.DrawPolygon(pen, pts);
        using (var b = new SolidBrush(Color.FromArgb(235, Color.White))) bmpG.FillEllipse(b, cx - 1.25f * dpi - 0.5f * ch * dpi, cy - 1.25f * dpi - 0.5f * ch * dpi, (2.5f + ch) * dpi, (2.5f + ch) * dpi);
        if (starPulse >= 0f && starPulse < 1f)
        {
            float pr = ro * (1.15f + 1.55f * starPulse);
            int pa = (int)((1f - starPulse) * 0.55f * 255);
            using (var pen = new Pen(Color.FromArgb(pa, outline), Math.Max(1f, 1.5f * dpi * (1f - 0.4f * starPulse))))
                bmpG.DrawEllipse(pen, cx - pr, cy - pr, pr * 2f, pr * 2f);
        }
    }

    public void Step(Point cursor, double time, float dpi, string colorMode, string outlineHex, string fillHex, string shape, string style, bool hideFromCapture)
    {
        if (!IsHandleCreated) CreateHandle();
        if (!affinityApplied || currentHide != hideFromCapture) SetCaptureHide(hideFromCapture);
        bool isStar = string.Equals(shape, "star", StringComparison.OrdinalIgnoreCase);
        if (colorMode == "custom")
        {
            outline = ParseHex(outlineHex, Color.FromArgb(255, 59, 48));
            fill = ParseHex(fillHex, Color.White);
        }
        else if (colorMode == "contrast")
        {
            bool moved = Math.Abs(cursor.X - lastBgPos.X) > 3 || Math.Abs(cursor.Y - lastBgPos.Y) > 3;
            if (moved || time - lastBgAt >= 0.15)
            {
                lastBgAt = time; lastBgPos = cursor;
                ResolveContrast(SampleBg(cursor.X, cursor.Y));
            }
        }
        else if (isStar) { outline = Color.FromArgb(205, 228, 255); fill = Color.White; }
        else { outline = Color.FromArgb(255, 59, 48); fill = Color.White; }
        float d = Math.Max(1f, dpi);
        int box = (int)Math.Round(112 * d);
        int ox = cursor.X - box / 2, oy = cursor.Y - box / 2;
        EnsureSurface(box, box);
        ClearSurface();
        float cx = box / 2f, cy = box / 2f;
        if (isStar)
        {
            double dt = lastStarT < 0 ? 0.016 : Math.Min(0.05, Math.Max(0.0, time - lastStarT));
            lastStarT = time;
            bool ldown = DemoMode ? (((time % 8.0) >= 1.0 && (time % 8.0) < 4.0)) : (GetAsyncKeyState(0x01) < 0);
            if (ldown)
            {
                if (!starDown) { starDown = true; starCharge = 0f; starPulse = 1f; }
                starCharge = Math.Min(1f, starCharge + (float)(dt / 0.75));
            }
            else
            {
                if (starDown) { starDown = false; starPulse = 0f; }
                if (starCharge > 0f) starCharge = Math.Max(0f, starCharge - (float)(dt / 0.18));
                if (starPulse < 1f) starPulse = Math.Min(1f, starPulse + (float)(dt / 0.34));
            }
            DrawStar(cx, cy, d);
        }
        else
        {
            float k = d;
            float r = 6.4f * k;
            using (var halo = new Pen(Color.FromArgb(30, outline), 3.4f * k)) bmpG.DrawEllipse(halo, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(Color.FromArgb(245, outline), 1.45f * k)) bmpG.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
        }
        Present(new Point(ox, oy), box, box);
    }
}

// Persistent desktop toys for the 3D cats: yarn ball / crumpled paper ball / alive 3D bird / alive 3D butterfly.
// One overlay window per toy kind (all click-through, always on top).
internal sealed class PawToyOverlay : PawLayerForm
{
    readonly string kind;
    public PawToyOverlay(string kind) : base("JadeCursorPawToy_" + kind) { this.kind = kind; }

    // crumpled paper ball state (set by Desktop.cs each tick)
    public float PaperRoll, PaperBob, PaperSq;
    // bird animation state (set by Desktop.cs each tick)
    public int BirdDir = 1;
    public float BirdPitch, BirdRoll, BirdFlap, BirdFold = 1f, BirdTail, BirdTailFan = .3f;
    public float BirdPeck, BirdLook, BirdBlink, BirdCrest, BirdStepPh, BirdStepAmt;
    public bool BirdGrounded = true;
    public float BirdH;
    public float BirdYaw, BirdFlapA = 0.1f;
    public sealed class Fea { public float X, Y, Vx, Vy, Vr, Rot, Life, Max, Size; }
    public readonly List<Fea> Feathers = new List<Fea>();
    // butterfly state
    public int FlitDir = 1, FlitPal, FlitState;
    public float FlitSize = 1f, FlitH, FlitT, FlitFlapPh, FlitFlapAmp = 1f, FlitTilt, FlitRoll;
    public float FlitYaw, FlitPitch, FlitRollB;
    public sealed class Dust { public float X, Y, Vx, Vy, Life, Max, R; }
    public readonly List<Dust> Dusts = new List<Dust>();

    static readonly float[][] PaperTri = BuildPaperTri();
    static readonly float[][] PaperLine = BuildPaperLine();
    static float[][] BuildPaperTri()
    {
        var rr = new Random(20261227);
        Func<float[]> sph = delegate
        {
            float z = (float)(rr.NextDouble() * 2 - 1), a = (float)(rr.NextDouble() * Math.PI * 2), r = (float)Math.Sqrt(Math.Max(0, 1 - z * z));
            return new[] { r * (float)Math.Cos(a), z, r * (float)Math.Sin(a) };
        };
        var list = new List<float[]>();
        for (int i = 0; i < 14; i++)
        {
            var c = sph();
            for (int k = 0; k < 3; k++)
            {
                var q = sph();
                float dot = q[0] * c[0] + q[1] * c[1] + q[2] * c[2];
                if (dot < 0) { q[0] = -q[0]; q[1] = -q[1]; q[2] = -q[2]; }
                list.Add(new[] { c[0] * 0.55f + q[0] * 0.45f, c[1] * 0.55f + q[1] * 0.45f, c[2] * 0.55f + q[2] * 0.45f });
            }
        }
        return list.ToArray();
    }
    static float[][] BuildPaperLine()
    {
        var rr = new Random(77123);
        Func<float[]> sph = delegate
        {
            float z = (float)(rr.NextDouble() * 2 - 1), a = (float)(rr.NextDouble() * Math.PI * 2), r = (float)Math.Sqrt(Math.Max(0, 1 - z * z));
            return new[] { r * (float)Math.Cos(a), z, r * (float)Math.Sin(a) };
        };
        var list = new List<float[]>();
        for (int i = 0; i < 18; i++)
        {
            int n = 2 + rr.Next(3);
            float[] prev = sph();
            for (int k = 0; k < n; k++)
            {
                var q = sph();
                if (k > 0)
                {
                    q = new[] { prev[0] * 0.55f + q[0] * 0.45f, prev[1] * 0.55f + q[1] * 0.45f, prev[2] * 0.55f + q[2] * 0.45f };
                    float l = (float)Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2]) + 1e-6f;
                    q[0] /= l; q[1] /= l; q[2] /= l;
                }
                prev = q;
                list.Add(new[] { q[0], q[1], q[2], i % 3 == 0 ? 1f : 0f, k == 0 ? 1f : 0f });
            }
        }
        return list.ToArray();
    }
    static double Smooth01(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
    static double PaperShape(double ang)
    {
        double a = ang % (Math.PI * 2); if (a < 0) a += Math.PI * 2;
        double flat = 1.0 + 0.018 * Math.Sin(a * 3.0 + 0.4) + 0.009 * Math.Sin(a * 5.0 + 2.1) + 0.005 * Math.Sin(a * 7.0 + 0.8);
        if (a > 4.15 && a < 6.283)
        {
            double w = Smooth01((a - 4.15) / 0.42) * Smooth01((6.283 - a) / 0.36);
            if (w > 0.001)
            {
                double u = (a - 4.15) / 2.133;
                double steep = 1.0 - 0.13 * Math.Sin(u * Math.PI) + 0.040 * Math.Sin(u * Math.PI * 5.0 + 0.4) + 0.018 * Math.Sin(u * Math.PI * 11.0);
                return flat * (1 - w) + steep * w;
            }
        }
        return flat;
    }

    public void Step(Point center, float localCx, float localCy, float dpi, Rectangle? clipScreen)
    {
        if (!IsHandleCreated) CreateHandle();
        float d = Math.Max(1f, dpi);
        int box = (int)Math.Round((kind == "bird" ? 300 : kind == "butterfly" ? 280 : 104) * d);
        int ox = center.X - box / 2, oy = center.Y - box / 2;
        if (clipScreen.HasValue)
        {
            var win = new Rectangle(ox, oy, box, box);
            var inter = Rectangle.Intersect(win, clipScreen.Value);
            if (inter.Width <= 0 || inter.Height <= 0) { HideOverlay(); return; }
            Region = new Region(new Rectangle(inter.X - ox, inter.Y - oy, inter.Width, inter.Height));
        }
        else if (Region != null) Region = null;
        EnsureSurface(box, box);
        ClearSurface();
        float cx = box / 2f, cy = box / 2f, r = 25f * d;
        if (kind == "bird")
        {
            DrawBirdShadow(cx, cy, d, r);
            DrawFeathers(cx, cy, localCx, localCy, d);
            DrawBird(cx, cy, d);
        }
        else if (kind == "butterfly")
        {
            DrawFlitShadow(cx, cy, d, r);
            DrawDusts(cx, cy, localCx, localCy, d);
            DrawFlit(cx, cy, d);
        }
        else if (kind == "paper")
        {
            DrawPaperShadow(cx, cy, r, d);
            DrawPaper(cx, cy, r);
        }
        else
        {
            using (var sb = new SolidBrush(Color.FromArgb(46, 0, 0, 0))) bmpG.FillEllipse(sb, cx - r * 1.05f, cy + r * 0.55f, r * 2.1f, r * 0.7f);
            DrawYarn(cx, cy, r);
        }
        Present(new Point(ox, oy), box, box);
    }

    // ============================ feathers & dust ============================
    void DrawFeathers(float cx, float cy, float localCx, float localCy, float d)
    {
        for (int i = 0; i < Feathers.Count; i++)
        {
            var f = Feathers[i];
            float al = Math.Max(0f, Math.Min(1f, (f.Max - f.Life) / 0.5f));
            if (al <= 0.01f) continue;
            float px = cx + (f.X - localCx), py = cy + (f.Y - localCy);
            var st = bmpG.Save();
            bmpG.TranslateTransform(px, py);
            bmpG.RotateTransform(f.Rot);
            float fs = f.Size;
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(-fs, 0, -fs * 0.3f, -fs * 0.5f, fs * 0.4f, -fs * 0.35f, fs, 0);
                gp.AddBezier(fs, 0, fs * 0.4f, fs * 0.35f, -fs * 0.3f, fs * 0.5f, -fs, 0);
                gp.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb((int)(248 * al), 248, 246, 240))) bmpG.FillPath(b, gp);
                using (var pen = new Pen(Color.FromArgb((int)(190 * al), 201, 210, 224), 0.8f)) bmpG.DrawPath(pen, gp);
            }
            using (var pen = new Pen(Color.FromArgb((int)(190 * al), 140, 152, 174), Math.Max(0.8f, 1.05f * d)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                bmpG.DrawLine(pen, -fs * 0.88f, 0f, fs * 0.9f, 0f);
            bmpG.Restore(st);
        }
    }
    void DrawDusts(float cx, float cy, float localCx, float localCy, float d)
    {
        for (int i = 0; i < Dusts.Count; i++)
        {
            var p = Dusts[i];
            float al = Math.Max(0f, 1f - p.Life / Math.Max(0.05f, p.Max));
            if (al <= 0.02f) continue;
            float px = cx + (p.X - localCx), py = cy + (p.Y - localCy), rr = p.R * (0.6f + 0.4f * al);
            using (var b = new SolidBrush(Color.FromArgb((int)(190 * al), 255, 246, 214))) bmpG.FillEllipse(b, px - rr, py - rr, rr * 2f, rr * 2f);
        }
    }

    // ============================ shadow helpers ============================
    void DrawBirdShadow(float cx, float cy, float d, float r)
    {
        float gy = cy + BirdH + 8f * d;
        float sh = Math.Max(0f, 1f - BirdH / (90f * d));
        if (sh <= 0.01f) return;
        for (int i = 0; i < 4; i++)
        {
            float sr = (9 + i * 2.8f) * d * (0.45f + 0.55f * sh);
            using (var sb = new SolidBrush(Color.FromArgb((int)(26 * sh), 0, 0, 0))) bmpG.FillEllipse(sb, cx - sr, gy - sr * 0.34f, sr * 2f, sr * 0.68f);
        }
    }
    void DrawFlitShadow(float cx, float cy, float d, float r)
    {
        float gy = cy + FlitH + 6f * d;
        float shA = 0.11f * Math.Max(0.15f, 1f - FlitH / (150f * d));
        for (int i = 0; i < 3; i++)
        {
            float sr = (7 + i * 3f) * d;
            using (var sb = new SolidBrush(Color.FromArgb((int)(255 * shA), 0, 0, 0))) bmpG.FillEllipse(sb, cx - sr, gy - sr * 0.36f, sr * 2f, sr * 0.72f);
        }
    }
    void DrawPaperShadow(float cx, float cy, float r, float d)
    {
        float gy = cy + PaperBob * d + r * 0.06f;
        float shA = 0.11f * Math.Max(0.25f, 1f - (PaperBob * d) / (r * 3.2f));
        if (shA < 0) shA = 0;
        for (int si = 0; si < 5; si++)
        {
            float su = r * (1.14f - si * 0.12f) * (1f + PaperSq * 0.5f);
            using (var b = new SolidBrush(Color.FromArgb((int)(255 * shA), 0, 0, 0)))
                bmpG.FillEllipse(b, cx + r * 0.28f - su, gy - su * 0.3746f, su * 2f, su * 0.7492f);
        }
    }

    // ============================ alive 3D bird ============================
    void Part(GraphicsPath gp, Color fill, float ow)
    {
        using (var pen = new Pen(Color.White, ow) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
        using (var b = new SolidBrush(fill)) bmpG.FillPath(b, gp);
    }
    struct Pj { public float x, y, z, f; }
    delegate Pj ProjFn(double x, double y, double z);
    class BladeIt { public Pj r, t; public float w; public Color fill; public bool hasTip; public Color tip; }
    static void Rot3(double x, double y, double z, double yaw, double pitch, double roll, out double rx, out double ry, out double rz)
    {
        double cp = Math.Cos(pitch), sp = Math.Sin(pitch);
        double x1 = x * cp - y * sp, y1 = x * sp + y * cp, z1 = z;
        double cr = Math.Cos(roll), sr = Math.Sin(roll);
        double x2 = x1, y2 = y1 * cr - z1 * sr, z2 = y1 * sr + z1 * cr;
        double cy = Math.Cos(yaw), sy = Math.Sin(yaw);
        rx = x2 * cy - z2 * sy; ry = y2; rz = x2 * sy + z2 * cy;
    }
    static void RotInv3(double x, double y, double z, double yaw, double pitch, double roll, out double rx, out double ry, out double rz)
    {
        double cy = Math.Cos(yaw), sy = Math.Sin(yaw);
        double x1 = x * cy + z * sy, y1 = y, z1 = -x * sy + z * cy;
        double cr = Math.Cos(roll), sr = Math.Sin(roll);
        double x2 = x1, y2 = y1 * cr + z1 * sr, z2 = -y1 * sr + z1 * cr;
        double cp = Math.Cos(pitch), sp = Math.Sin(pitch);
        rx = x2 * cp + y2 * sp; ry = -x2 * sp + y2 * cp; rz = z2;
    }
    static Pj Proj3(double x, double y, double z, float cx, float cy, float K, double yaw, double pitch, double roll, double camD)
    {
        double rx, ry, rz;
        Rot3(x, y, z, yaw, pitch, roll, out rx, out ry, out rz);
        double yc = ry * 0.938 + rz * 0.347 * 0 - rz * 0.347;
        double zc = ry * 0.347 + rz * 0.938;
        double f = camD / Math.Max(36.0, camD - zc);
        Pj p;
        p.x = (float)(cx + rx * f * K); p.y = (float)(cy - yc * f * K); p.z = (float)zc; p.f = (float)f;
        return p;
    }
    GraphicsPath BladePath(Pj r, Pj t, float w)
    {
        float dx = t.x - r.x, dy = t.y - r.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len < 0.01f) len = 0.01f;
        float nx = -dy / len, ny = dx / len;
        var gp = new GraphicsPath();
        gp.AddBezier(r.x + nx * w * 0.26f, r.y + ny * w * 0.26f, r.x + dx * 0.5f + nx * w * 0.8f, r.y + dy * 0.5f + ny * w * 0.8f, r.x + dx * 0.5f + nx * w * 0.8f, r.y + dy * 0.5f + ny * w * 0.8f, t.x, t.y);
        gp.AddBezier(t.x, t.y, r.x + dx * 0.5f - nx * w * 0.8f, r.y + dy * 0.5f - ny * w * 0.8f, r.x + dx * 0.5f - nx * w * 0.8f, r.y + dy * 0.5f - ny * w * 0.8f, r.x - nx * w * 0.26f, r.y - ny * w * 0.26f);
        gp.CloseFigure();
        return gp;
    }
    void BladesWhite(List<BladeIt> list, float ol)
    {
        using (var pen = new Pen(Color.White, ol) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var b = new SolidBrush(Color.White))
        {
            for (int i = 0; i < list.Count; i++)
                using (var gp = BladePath(list[i].r, list[i].t, list[i].w)) { bmpG.DrawPath(pen, gp); bmpG.FillPath(b, gp); }
        }
    }
    void BladePaint(BladeIt it)
    {
        using (var gp = BladePath(it.r, it.t, it.w))
        using (var b = new SolidBrush(it.fill)) bmpG.FillPath(b, gp);
        if (it.hasTip)
        {
            float dx = it.t.x - it.r.x, dy = it.t.y - it.r.y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) return;
            float nx = -dy / len, ny = dx / len;
            Pj r = it.r, t = it.t; float w = it.w * 0.72f;
            float rx = r.x + dx * 0.64f, ry = r.y + dy * 0.64f, dx2 = t.x - rx, dy2 = t.y - ry;
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(rx + nx * w * 0.26f, ry + ny * w * 0.26f, rx + dx2 * 0.5f + nx * w * 0.72f, ry + dy2 * 0.5f + ny * w * 0.72f, rx + dx2 * 0.5f + nx * w * 0.72f, ry + dy2 * 0.5f + ny * w * 0.72f, t.x, t.y);
                gp.AddBezier(t.x, t.y, rx + dx2 * 0.5f - nx * w * 0.72f, ry + dy2 * 0.5f - ny * w * 0.72f, rx + dx2 * 0.5f - nx * w * 0.72f, ry + dy2 * 0.5f - ny * w * 0.72f, rx - nx * w * 0.26f, ry - ny * w * 0.26f);
                gp.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb((int)(0.88f * it.tip.A), it.tip.R, it.tip.G, it.tip.B))) bmpG.FillPath(b, gp);
            }
        }
    }
    void SphereFill(Pj p, float r, float K, Color col)
    {
        float rr = Math.Max(0.6f, r * K * p.f);
        using (var b = new SolidBrush(col)) bmpG.FillEllipse(b, p.x - rr, p.y - rr, rr * 2f, rr * 2f);
    }
    void DrawBird(float cx, float cy, float d)
    {
        float K = d;
        double yaw = BirdYaw, pitch = BirdPitch, roll = BirdRoll;
        ProjFn P = delegate(double x, double y, double z) { return Proj3(x, y, z, cx, cy, K, yaw, pitch, roll, 230); };
        bool open = BirdFold < 0.58f;
        var groups = new List<KeyValuePair<float, Action>>();
        groups.Add(new KeyValuePair<float, Action>(P(-15, 0.5, 0).z - 1.0f, delegate { DrawBirdTail3D(K, P); }));
        for (int s = -1; s <= 1; s += 2)
        {
            int side = s;
            float w1 = P(-6, open ? 6 : 3, side * (open ? 14 : 4)).z;
            float w2 = P(-1.5, 3, side * 3.2).z;
            groups.Add(new KeyValuePair<float, Action>((w1 + w2) * 0.5f, delegate { DrawBirdWing3D(K, P, side, open); }));
        }
        groups.Add(new KeyValuePair<float, Action>(P(0.5, -9, 0).z - 2.2f, delegate { DrawBirdLegs3D(K, P); }));
        groups.Add(new KeyValuePair<float, Action>(P(0, 0, 0).z, delegate { DrawBirdBody3D(K, P); }));
        groups.Add(new KeyValuePair<float, Action>(P(9.8, 9.8, 0).z + 0.9f, delegate { DrawBirdHead3D(K, P); }));
        groups.Sort(delegate(KeyValuePair<float, Action> a, KeyValuePair<float, Action> b) { return a.Key.CompareTo(b.Key); });
        for (int i = 0; i < groups.Count; i++) groups[i].Value();
    }
    void DrawBirdWing3D(float K, ProjFn P, int s, bool open)
    {
        double A = open ? (double)BirdFlapA : 0.0;
        Func<double, double, Pj> wp = delegate(double u, double x)
        {
            return P(-1.2 + x, 3.0 + u * Math.Sin(A), s * 3.2 + s * u * Math.Cos(A));
        };
        var list = new List<BladeIt>();
        if (!open)
        {
            Color fmain = s > 0 ? Color.FromArgb(67, 132, 206) : Color.FromArgb(56, 111, 184);
            Color ftip = s > 0 ? Color.FromArgb(44, 92, 158) : Color.FromArgb(35, 75, 133);
            Pj r0 = P(-1.4, 3.2, s * 4.7), t0 = P(-20.5, -2.6, s * 5.1);
            var o0 = new BladeIt { r = r0, t = t0, w = 5.1f * K * ((r0.f + t0.f) * 0.5f), fill = ftip };
            list.Add(o0);
            for (int i = 0; i < 4; i++)
            {
                Pj rp = P(-2.0 - i * 1.7, 3.1 - i * 1.5, s * (4.8 - i * 0.05));
                Pj tp = P(-19.8 + i * 3.2, -1.0 + i * 1.6, s * (5.0 - i * 0.05));
                list.Add(new BladeIt { r = rp, t = tp, w = 3.9f * K * ((rp.f + tp.f) * 0.5f), fill = i % 2 == 1 ? fmain : ftip });
            }
            Pj r1 = P(-1.8, 2.6, s * 4.9), t1 = P(-9.5, 1.5, s * 5.1);
            list.Add(new BladeIt { r = r1, t = t1, w = 4.2f * K * ((r1.f + t1.f) * 0.5f), fill = s > 0 ? Color.FromArgb(106, 166, 232) : Color.FromArgb(68, 121, 191) });
            BladesWhite(list, 3.0f * K);
            for (int j = 0; j < list.Count; j++) BladePaint(list[j]);
            return;
        }
        Color main = s > 0 ? Color.FromArgb(62, 127, 203) : Color.FromArgb(46, 100, 170);
        Color main2 = s > 0 ? Color.FromArgb(53, 110, 184) : Color.FromArgb(38, 83, 148);
        Color tipC = s > 0 ? Color.FromArgb(39, 80, 138) : Color.FromArgb(30, 66, 124);
        Color bodyC = s > 0 ? Color.FromArgb(88, 150, 222) : Color.FromArgb(59, 111, 180);
        for (int j = 3; j >= 0; j--)
        {
            double fan = 1.05 + j * 0.16; double len = 12.5 - j * 0.8;
            double rU = 2.2 + j * 1.4, rX = -0.6 - j * 0.2;
            double tU = rU + Math.Cos(fan) * len, tX = rX - Math.Sin(fan) * len;
            Pj rp = wp(rU, rX), tp = wp(tU, tX);
            list.Add(new BladeIt { r = rp, t = tp, w = 3.9f * K * ((rp.f + tp.f) * 0.5f), fill = s > 0 ? Color.FromArgb(76, 140, 212) : Color.FromArgb(47, 98, 166) });
        }
        double[] plen = new double[] { 19.5, 20.5, 20.0, 18.5, 16.5, 14.0 };
        for (int k = 5; k >= 0; k--)
        {
            double fan2 = 0.16 + k * 0.155, len2 = plen[k];
            double r2U = 8.2 + (5 - k) * 0.35, r2X = -1.8 - (5 - k) * 0.3;
            double t2U = r2U + Math.Cos(fan2) * len2, t2X = r2X - Math.Sin(fan2) * len2;
            Pj rp = wp(r2U, r2X), tp = wp(t2U, t2X);
            list.Add(new BladeIt { r = rp, t = tp, w = (float)(4.7 - k * 0.12) * K * ((rp.f + tp.f) * 0.5f), fill = k % 2 == 1 ? main : main2, hasTip = true, tip = tipC });
        }
        BladesWhite(list, 3.4f * K);
        for (int j = 0; j < list.Count; j++) BladePaint(list[j]);
        for (int v = 0; v < 5; v++)
        {
            Pj ap = wp(1.6 + v * 1.8, 0.2 + v * 0.15);
            float rr = 2.5f * K * ap.f;
            using (var b = new SolidBrush(Color.White)) bmpG.FillEllipse(b, ap.x - rr - 1.4f * K, ap.y - rr - 1.4f * K, rr * 2f + 2.8f * K, rr * 2f + 2.8f * K);
            SphereFill(ap, 2.5f, K, bodyC);
        }
        Pj hp0 = wp(2.4, 1.4), hp1 = wp(8.4, 1.0);
        using (var pen = new Pen(Color.FromArgb(115, 255, 255, 255), 1.6f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            bmpG.DrawLine(pen, hp0.x, hp0.y, hp1.x, hp1.y);
    }
    void DrawBirdTail3D(float K, ProjFn P)
    {
        float fan = BirdTailFan, lift = Math.Max(-0.28f, Math.Min(0.36f, BirdTail * 0.45f));
        Pj bp = P(-10.2, 0.4, 0);
        SphereFill(bp, 4.6f, K, Color.FromArgb(63, 126, 200));
        var list = new List<BladeIt>();
        for (int i = 4; i >= 0; i--)
        {
            double t = (i - 2) / 2.0;
            double ang = t * (0.16 + fan * 0.46);
            double len = 20.5 - Math.Abs(t) * 2.8;
            double dX = -Math.Cos(ang) * Math.Cos(lift), dY = Math.Sin(lift) + 0.04, dZ = Math.Sin(ang);
            Pj root = P(-11.8, 0.6, 0), tip = P(-11.8 + dX * len, 0.6 + dY * len, dZ * len);
            list.Add(new BladeIt { r = root, t = tip, w = 4.4f * K * ((root.f + tip.f) * 0.5f), fill = i % 2 == 0 ? Color.FromArgb(53, 111, 182) : Color.FromArgb(45, 98, 166), hasTip = true, tip = Color.FromArgb(31, 67, 122) });
        }
        BladesWhite(list, 3.2f * K);
        for (int j = 0; j < list.Count; j++)
        {
            BladePaint(list[j]);
            using (var pen = new Pen(Color.FromArgb(128, 210, 230, 255), 0.9f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                bmpG.DrawLine(pen, list[j].r.x, list[j].r.y, list[j].t.x, list[j].t.y);
        }
    }
    void DrawBirdLegs3D(float K, ProjFn P)
    {
        bool grounded = BirdGrounded && !(BirdFold < 0.2f && BirdH > 12 * K);
        if (grounded)
        {
            float l1 = Math.Max(0f, (float)Math.Sin(BirdStepPh)) * 2.2f * BirdStepAmt;
            float l2 = Math.Max(0f, (float)Math.Sin(BirdStepPh + Math.PI)) * 2.2f * BirdStepAmt;
            for (int pass = 0; pass < 2; pass++)
            {
                Color col = pass == 0 ? Color.White : Color.FromArgb(239, 156, 60);
                using (var pen = new Pen(col, pass == 0 ? 4.0f * K : 1.9f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float lift = side > 0 ? l1 : l2;
                        Pj hip = P(0.6, -6.2, side * 2.7), foot = P(2.2, -12.8 + lift * 0.5, side * 2.9);
                        bmpG.DrawLine(pen, hip.x, hip.y, foot.x, foot.y);
                        Pj tF = P(5.6, -13.2 + lift * 0.5, side * 2.9), tS = P(2.6, -13.8 + lift * 0.5, side * 4.8), tB = P(-0.6, -12.8 + lift * 0.5, side * 2.6);
                        pen.Width = pass == 0 ? 3.2f * K : 1.5f * K;
                        bmpG.DrawLine(pen, foot.x, foot.y, tF.x, tF.y);
                        bmpG.DrawLine(pen, foot.x, foot.y, tS.x, tS.y);
                        bmpG.DrawLine(pen, foot.x, foot.y, tB.x, tB.y);
                    }
                }
            }
        }
        else
        {
            for (int pass = 0; pass < 2; pass++)
            {
                Color col = pass == 0 ? Color.White : Color.FromArgb(232, 149, 58);
                using (var pen = new Pen(col, pass == 0 ? 3.4f * K : 1.6f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Pj hp = P(0.2, -6.4, side * 2.2), kp = P(-3.4, -7.2, side * 2.3), fp = P(-5.6, -8.4, side * 2.2);
                        bmpG.DrawLine(pen, hp.x, hp.y, kp.x, kp.y);
                        bmpG.DrawLine(pen, kp.x, kp.y, fp.x, fp.y);
                    }
                }
            }
        }
    }
    void DrawBirdHead3D(float K, ProjFn P)
    {
        double pkS = Math.Max(0, Math.Min(1, BirdPeck)), pk = Math.Sin(pkS * Math.PI);
        double Hx = 9.8 + pk * 1.5, Hy = 9.8 - pk * 9.2 - BirdPeck * 1.2;
        double look = BirdLook * 0.28 * (1 - 0.8 * pk), cl = Math.Cos(look), sl = Math.Sin(look);
        Func<double, double, double, Pj> hw = delegate(double x, double y, double z) { return P(Hx + x * cl + z * sl, Hy + y, -x * sl + z * cl); };
        Func<double, double, double, double[]> hn = delegate(double x, double y, double z)
        {
            double[] n = new double[3]; n[0] = x * cl + z * sl; n[1] = y; n[2] = -x * sl + z * cl; return n;
        };
        Pj Pc = P(Hx, Hy, 0);
        // crest
        var crestList = new List<BladeIt>();
        Color[] crestCol = new Color[] { Color.FromArgb(78, 144, 218), Color.FromArgb(63, 126, 198), Color.FromArgb(78, 144, 218) };
        for (int i = 0; i < 3; i++)
        {
            Pj rp = hw(-2.2 + i * 0.9, 7.0, -0.9 + i * 0.9);
            Pj tp = hw(-5.4 - i * 1.1, 12.2 - i * 0.6 + BirdCrest * 2, -1.4 + i * 1.4);
            crestList.Add(new BladeIt { r = rp, t = tp, w = 3.8f * K * ((rp.f + tp.f) * 0.5f), fill = crestCol[i] });
        }
        BladesWhite(crestList, 2.6f * K);
        for (int i = 0; i < crestList.Count; i++) BladePaint(crestList[i]);
        // head sphere
        float hr = 7.8f * K * Pc.f;
        using (var b = new SolidBrush(Color.White)) bmpG.FillEllipse(b, Pc.x - hr - 2.6f * K, Pc.y - hr - 2.6f * K, hr * 2f + 5.2f * K, hr * 2f + 5.2f * K);
        using (var b = new SolidBrush(Color.FromArgb(88, 160, 232))) bmpG.FillEllipse(b, Pc.x - hr, Pc.y - hr, hr * 2f, hr * 2f);
        using (var b = new SolidBrush(Color.FromArgb(107, 68, 136, 214))) bmpG.FillEllipse(b, Pc.x - hr * 0.94f, Pc.y - hr * 0.98f, hr * 1.64f, hr * 1.64f);
        using (var b = new SolidBrush(Color.FromArgb(127, 187, 242))) bmpG.FillEllipse(b, Pc.x - hr * 0.52f, Pc.y - hr * 0.48f, hr * 1.32f, hr * 1.32f);
        using (var b = new SolidBrush(Color.FromArgb(76, 255, 255, 255))) bmpG.FillEllipse(b, Pc.x - hr * 0.66f, Pc.y - hr * 0.70f, hr * 0.68f, hr * 0.48f);
        // bib clipped
        double[] nBib = hn(0.65, -0.35, 0); double nbx, nby, nbz;
        Rot3(nBib[0], nBib[1], nBib[2], BirdYaw, BirdPitch, BirdRoll, out nbx, out nby, out nbz);
        if (nbz > -0.35)
        {
            Pj Pb = hw(3.0, -4.9, 0);
            var st0 = bmpG.Save();
            using (var hgp = new GraphicsPath()) { hgp.AddEllipse(Pc.x - hr + 0.3f * K, Pc.y - hr + 0.3f * K, hr * 2f - 0.6f * K, hr * 2f - 0.6f * K); bmpG.SetClip(hgp, CombineMode.Intersect); }
            using (var b = new SolidBrush(Color.FromArgb(235, 241, 248, 255)))
                bmpG.FillEllipse(b, Pb.x - 4.4f * K * Pb.f, Pb.y - 4.0f * K * Pb.f, 8.8f * K * Pb.f, 8.0f * K * Pb.f);
            bmpG.Restore(st0);
        }
        // cheeks
        for (int side = -1; side <= 1; side += 2)
        {
            double[] cn0 = hn(1.0, -0.4, side * 0.9); double cxr, cyr, czr;
            Rot3(cn0[0], cn0[1], cn0[2], BirdYaw, BirdPitch, BirdRoll, out cxr, out cyr, out czr);
            if (czr > -0.15)
            {
                Pj ch = hw(2.2, -1.6, side * 5.6);
                using (var b = new SolidBrush(Color.FromArgb(140, 255, 180, 192))) bmpG.FillEllipse(b, ch.x - 2f * K * ch.f, ch.y - 2f * K * ch.f, 4f * K * ch.f, 4f * K * ch.f);
            }
        }
        // beak
        Pj tipP = hw(18.0, 0.5, 0);
        double openM = 0.10 + BirdPeck * 0.16;
        bool beakFirst = tipP.z < Pc.z - 0.5f;
        if (beakFirst) DrawBirdBeak3D(K, hw, tipP, openM);
        // eyes
        for (int s2 = -1; s2 <= 1; s2 += 2)
        {
            double[] en0 = hn(6.0, 1.0, s2 * 4.2); double exr, eyr, ezr;
            Rot3(en0[0], en0[1], en0[2], BirdYaw, BirdPitch, BirdRoll, out exr, out eyr, out ezr);
            if (ezr > -0.12)
            {
                Pj ep = hw(6.0, 1.2, s2 * 4.2);
                float er = 2.5f * K * ep.f * (0.55f + 0.45f * Math.Max(0f, Math.Min(1f, (float)(ezr + 0.12))));
                using (var b = new SolidBrush(Color.FromArgb(18, 32, 58))) bmpG.FillEllipse(b, ep.x - er, ep.y - er, er * 2f, er * 2f);
                using (var b = new SolidBrush(Color.FromArgb(78, 59, 42))) bmpG.FillEllipse(b, ep.x - er * 0.72f, ep.y - er * 0.72f, er * 1.44f, er * 1.44f);
                using (var b = new SolidBrush(Color.FromArgb(14, 24, 46))) bmpG.FillEllipse(b, ep.x - er * 0.48f, ep.y - er * 0.48f, er * 1.08f, er * 1.08f);
                using (var b = new SolidBrush(Color.White)) bmpG.FillEllipse(b, ep.x + er * 0.14f, ep.y - er * 0.54f, er * 0.64f, er * 0.64f);
                using (var b = new SolidBrush(Color.FromArgb(190, 255, 255, 255))) bmpG.FillEllipse(b, ep.x - er * 0.36f, ep.y + er * 0.10f, er * 0.30f, er * 0.30f);
                if (BirdBlink > 0.12f)
                {
                    float lidH = Math.Min(1f, BirdBlink * 1.4f) * 2.9f * K;
                    var st1 = bmpG.Save();
                    using (var egp = new GraphicsPath()) { egp.AddEllipse(ep.x - er, ep.y - er, er * 2f, er * 2f); bmpG.SetClip(egp, CombineMode.Intersect); }
                    using (var b = new SolidBrush(Color.FromArgb(78, 147, 218)))
                        bmpG.FillRectangle(b, ep.x - er * 1.4f, ep.y - er * 1.4f, er * 2.8f, Math.Max(0f, er * 1.4f - er + lidH + er * 0.4f));
                    bmpG.Restore(st1);
                }
            }
        }
        if (!beakFirst) DrawBirdBeak3D(K, hw, tipP, openM);
    }
    void DrawBirdBeak3D(float K, Func<double, double, double, Pj> hw, Pj tipP, double openM)
    {
        Pj pt = hw(5.8, 3.0, 0), pb = hw(5.8, -2.2, 0), pr = hw(6.0, 0.2, 3.4), pl = hw(6.0, 0.2, -3.4);
        Pj lTp = hw(14.6, -1.6 - openM * 3.0, 0);
        using (var pen = new Pen(Color.White, 2.0f * K) { LineJoin = LineJoin.Round })
        using (var gp = new GraphicsPath())
        {
            gp.AddPolygon(new PointF[] { new PointF(pb.x, pb.y), new PointF(pl.x, pl.y), new PointF(lTp.x, lTp.y), new PointF(pr.x, pr.y) });
            bmpG.DrawPath(pen, gp);
            using (var b = new SolidBrush(Color.FromArgb(217, 130, 42))) bmpG.FillPath(b, gp);
        }
        using (var pen = new Pen(Color.White, 2.2f * K) { LineJoin = LineJoin.Round })
        using (var gp = new GraphicsPath())
        {
            float mx1 = (pt.x + tipP.x) / 2, my1 = (pt.y + tipP.y) / 2 - 1.2f * K;
            float mx2 = (pr.x + tipP.x) / 2, my2 = (pr.y + tipP.y) / 2 + 0.6f * K;
            float mx3 = (pl.x + tipP.x) / 2, my3 = (pl.y + tipP.y) / 2 + 0.6f * K;
            gp.AddBezier(pt.x, pt.y, mx1, my1, mx1, my1, tipP.x, tipP.y);
            gp.AddBezier(tipP.x, tipP.y, mx2, my2, mx2, my2, pr.x, pr.y);
            gp.AddLine(pr.x, pr.y, pl.x, pl.y);
            gp.AddBezier(pl.x, pl.y, mx3, my3, mx3, my3, tipP.x, tipP.y);
            gp.AddBezier(tipP.x, tipP.y, mx1, my1, mx1, my1, pt.x, pt.y);
            gp.CloseFigure();
            bmpG.DrawPath(pen, gp);
            using (var b = new SolidBrush(Color.FromArgb(246, 168, 62))) bmpG.FillPath(b, gp);
        }
    }
    void DrawBirdBody3D(float K, ProjFn P)
    {
        double rx = 14.5, ry = 10.6, rz = 10.2;
        double yaw = BirdYaw, pitch = BirdPitch, roll = BirdRoll;
        var pts = new PointF[40];
        for (int i = 0; i < 40; i++)
        {
            double th = i / 40.0 * Math.PI * 2;
            double dx = Math.Cos(th), dy = -Math.Sin(th);
            double lx, ly, lz;
            RotInv3(dx, dy, 0, yaw, pitch, roll, out lx, out ly, out lz);
            double den = Math.Sqrt(rx * rx * lx * lx + ry * ry * ly * ly + rz * rz * lz * lz);
            if (den < 1e-6) den = 1e-6;
            Pj p = P(-0.8 + rx * rx * lx / den, -0.4 + ry * ry * ly / den, rz * rz * lz / den);
            pts[i] = new PointF(p.x, p.y);
        }
        using (var gp = new GraphicsPath())
        {
            gp.AddPolygon(pts);
            using (var pen = new Pen(Color.White, 5.2f * K) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            using (var b = new SolidBrush(Color.FromArgb(76, 144, 216))) bmpG.FillPath(b, gp);
            var st = bmpG.Save();
            bmpG.SetClip(gp, CombineMode.Intersect);
            Pj pTop = P(-2.4, 4.2, 0);
            using (var b = new SolidBrush(Color.FromArgb(140, 59, 123, 196)))
                bmpG.FillEllipse(b, (float)(pTop.x - rx * K * pTop.f), (float)(pTop.y - ry * K * pTop.f * 0.62f), (float)(rx * K * pTop.f * 2f), (float)(ry * K * pTop.f * 1.24f));
            double[] nb = new double[] { 0.55, -0.55, 0.25 }; double nbx, nby, nbz;
            Rot3(nb[0], nb[1], nb[2], yaw, pitch, roll, out nbx, out nby, out nbz);
            if (nbz > -0.25)
            {
                float al = (float)Math.Max(0.15, Math.Min(1.0, (nbz + 0.25) * 1.25));
                Pj pb = P(5.0, -4.3, 0);
                for (int bi = 0; bi < 5; bi++)
                {
                    float bt = bi / 4f;
                    float brx = (10.6f - bi * 1.45f) * K * pb.f, bry = (9.4f - bi * 1.3f) * K * pb.f;
                    int a = (int)(255 * (0.16f + 0.72f * bt) * al);
                    using (var b = new SolidBrush(Color.FromArgb(a, (int)(214 + 30 * bt), (int)(230 + 18 * bt), (int)(248 + 6 * bt))))
                        bmpG.FillEllipse(b, pb.x + bi * 0.45f * K * pb.f - brx, pb.y - bi * 0.35f * K * pb.f - bry, brx * 2f, bry * 2f);
                }
            }
            else
            {
                Pj pR = P(-9.8, 0.6, 0);
                using (var b = new SolidBrush(Color.FromArgb(115, 63, 126, 200)))
                    bmpG.FillEllipse(b, pR.x - 6f * K * pR.f, pR.y - 4.6f * K * pR.f, 12f * K * pR.f, 9.2f * K * pR.f);
            }
            Pj hp = P(-4.2, 4.8, 0.8);
            using (var b = new SolidBrush(Color.FromArgb(56, 255, 255, 255)))
                bmpG.FillEllipse(b, hp.x - 5.6f * K * hp.f, hp.y - 2.8f * K * hp.f, 11.2f * K * hp.f, 5.6f * K * hp.f);
            bmpG.Restore(st);
        }
    }
    // ============================ alive 3D butterfly ============================
    sealed class FlitPalDef
    {
        public Color Top, TopD, Mid, Base, Edge, Spot, Acc, Body, BodyD;
        static Color Rgb(int v) { return Color.FromArgb(255, (v >> 16) & 255, (v >> 8) & 255, v & 255); }
        public FlitPalDef(int t, int td, int m, int e, int s, int a, int b, int bd)
        {
            Top = Rgb(t); TopD = Rgb(td); Mid = Rgb(m); Base = Rgb(td); Edge = Rgb(e);
            Spot = Rgb(s); Acc = Rgb(a); Body = Rgb(b); BodyD = Rgb(bd);
        }
    }
    static readonly FlitPalDef[] FlitPals = new FlitPalDef[]
    {
        new FlitPalDef(0x86C0FF, 0x67A2F0, 0xC4E2FF, 0x3E6FB2, 0xFFFFFF, 0xFFE9A8, 0x3B466B, 0x27304F),
        new FlitPalDef(0xFFB8D3, 0xF595BC, 0xFFDCEB, 0xB55882, 0xFFF8FC, 0xFFE2A0, 0x5A3C4B, 0x3B2733),
        new FlitPalDef(0xFFE27A, 0xF6C95C, 0xFFF2B8, 0xB4872E, 0xFFFDF2, 0xFFBC70, 0x4D3D2D, 0x31271D)
    };
    GraphicsPath FlitCurve(PointF[] pts)
    {
        var gp = new GraphicsPath();
        if (pts.Length >= 3) gp.AddClosedCurve(pts, 0.45f);
        else if (pts.Length == 2) { gp.AddLine(pts[0], pts[1]); gp.CloseFigure(); }
        return gp;
    }
    void DrawFlitWingSide(float Kf, FlitPalDef pal, Func<int, double, double, Pj> wp, int s)
    {
        double[][] foreUV = new double[][] { new double[]{1.5,2.2}, new double[]{7,5.6}, new double[]{15,7.0}, new double[]{24,5.4}, new double[]{26.5,1.8}, new double[]{21,-0.8}, new double[]{12,-2.0}, new double[]{3,-1.2} };
        double[][] hindUV = new double[][] { new double[]{1.5,-0.8}, new double[]{10,-1.6}, new double[]{18,-2.9}, new double[]{20.5,-7.2}, new double[]{14.5,-11.2}, new double[]{6.5,-10.6}, new double[]{2,-6.6}, new double[]{1.2,-3.0} };
        DrawFlitWingOne(Kf, pal, wp, s, foreUV, false);
        DrawFlitWingOne(Kf, pal, wp, s, hindUV, true);
    }
    PointF[] MapFlitUV(Func<int, double, double, Pj> wp, int s, double[][] uv, double sc, double ou, double ov)
    {
        var pts = new PointF[uv.Length];
        for (int i = 0; i < uv.Length; i++)
        {
            Pj p = wp(s, uv[i][0] * sc + ou, uv[i][1] * sc + ov);
            pts[i] = new PointF(p.x, p.y);
        }
        return pts;
    }
    void DrawFlitWingOne(float Kf, FlitPalDef pal, Func<int, double, double, Pj> wp, int s, double[][] uv, bool isHind)
    {
        PointF[] outer = MapFlitUV(wp, s, uv, 1.0, 0, 0);
        using (var gp = FlitCurve(outer))
        {
            using (var pen = new Pen(Color.White, 3.6f * Kf) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            using (var b = new SolidBrush(isHind ? pal.TopD : pal.Top)) bmpG.FillPath(b, gp);
            var cs = bmpG.Save();
            bmpG.SetClip(gp, CombineMode.Intersect);
            using (var pen = new Pen(pal.Edge, 6.2f * Kf) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            PointF[] inner = MapFlitUV(wp, s, uv, 0.7, 0.9, 0.2);
            using (var gp2 = FlitCurve(inner)) using (var b2 = new SolidBrush(pal.Mid)) bmpG.FillPath(b2, gp2);
            double[][][] veins = !isHind
                ? new double[][][] { new double[][]{ new double[]{2,0.2}, new double[]{24.0,4.0} }, new double[][]{ new double[]{2,0.2}, new double[]{25.6,1.6} }, new double[][]{ new double[]{2,0.2}, new double[]{21,-0.6} }, new double[][]{ new double[]{2,0.2}, new double[]{12,-1.7} }, new double[][]{ new double[]{2,0.2}, new double[]{8,4.8} } }
                : new double[][][] { new double[][]{ new double[]{1.6,-0.6}, new double[]{18,-3.4} }, new double[][]{ new double[]{1.6,-0.6}, new double[]{19.5,-7.8} }, new double[][]{ new double[]{1.6,-0.6}, new double[]{13,-10.2} }, new double[][]{ new double[]{1.6,-0.6}, new double[]{6,-9.4} } };
            using (var pen = new Pen(Color.FromArgb(82, 20, 30, 60), 1.15f * Kf) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int vi = 0; vi < veins.Length; vi++)
                {
                    Pj a = wp(s, veins[vi][0][0], veins[vi][0][1]), b = wp(s, veins[vi][1][0], veins[vi][1][1]);
                    bmpG.DrawLine(pen, a.x, a.y, b.x, b.y);
                }
            }
            if (!isHind)
            {
                FlitSpot(wp, s, 16.5, 3.2, 2.9, Kf, pal.Spot, pal.Acc);
                FlitSpot(wp, s, 10.0, 4.4, 2.2, Kf, pal.Spot, pal.Acc);
                FlitSpot(wp, s, 21.5, 2.4, 1.5, Kf, Color.FromArgb(158, 255, 255, 255), Color.Empty);
                FlitSpot(wp, s, 6.2, -0.2, 1.5, Kf, Color.FromArgb(90, 255, 255, 255), Color.Empty);
            }
            else
            {
                FlitSpot(wp, s, 10.0, -5.2, 2.5, Kf, pal.Spot, pal.Acc);
                FlitSpot(wp, s, 15.2, -7.4, 1.7, Kf, pal.Spot, pal.Acc);
                FlitSpot(wp, s, 6.5, -8.4, 1.2, Kf, Color.FromArgb(102, 255, 255, 255), Color.Empty);
            }
            bmpG.Restore(cs);
        }
    }
    void FlitSpot(Func<int, double, double, Pj> wp, int s, double u, double v, double rad, float Kf, Color col, Color col2)
    {
        Pj p = wp(s, u, v);
        float rr = (float)rad * Kf * p.f;
        using (var b = new SolidBrush(col)) bmpG.FillEllipse(b, p.x - rr, p.y - rr, rr * 2f, rr * 2f);
        if (col2 != Color.Empty)
        {
            float r2 = rr * 0.48f;
            using (var b = new SolidBrush(col2)) bmpG.FillEllipse(b, p.x - r2, p.y - r2, r2 * 2f, r2 * 2f);
        }
    }
    void DrawFlitBody3D(float Kf, FlitPalDef pal, ProjFn P)
    {
        if (FlitState == 2)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                Color col = pass == 0 ? Color.White : pal.BodyD;
                using (var pen = new Pen(col, pass == 0 ? 3.0f * Kf : 1.4f * Kf) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                for (int side = -1; side <= 1; side += 2)
                for (int li = 0; li < 3; li++)
                {
                    double ry = -0.2 - li * 1.7;
                    Pj a = P(0.2, ry, side * 2.5), b = P(1.4, ry - 1.4, side * 4.8), d = P(2.4, ry - 3.4, side * 5.8);
                    bmpG.DrawLine(pen, a.x, a.y, b.x, b.y);
                    bmpG.DrawLine(pen, b.x, b.y, d.x, d.y);
                }
            }
        }
        double[] sy = new double[] { -10.0, -7.6, -5.0, -2.3, 1.4, 8.0 };
        float[] sr = new float[] { 2.0f, 2.5f, 2.9f, 3.4f, 4.7f, 3.8f };
        Pj[] pp = new Pj[6];
        for (int i = 0; i < 6; i++) pp[i] = P(0, sy[i], 0);
        using (var b = new SolidBrush(Color.White))
        for (int i = 0; i < 6; i++)
        {
            float rr = sr[i] * Kf * pp[i].f + 2.3f * Kf;
            bmpG.FillEllipse(b, pp[i].x - rr, pp[i].y - rr, rr * 2f, rr * 2f);
        }
        int[] order = new int[] { 0, 1, 2, 3, 4, 5 };
        Array.Sort(order, delegate(int a, int b) { return pp[a].z.CompareTo(pp[b].z); });
        for (int oi = 0; oi < 6; oi++)
        {
            int i = order[oi];
            Color col = i == 0 || i == 2 ? pal.BodyD : pal.Body;
            SphereFill(pp[i], sr[i], Kf, col);
        }
        Pj ps = pp[4];
        using (var b = new SolidBrush(Color.FromArgb(51, 255, 255, 255)))
            bmpG.FillEllipse(b, ps.x - 3.0f * Kf * ps.f, ps.y - 3.2f * Kf * ps.f, 3.6f * Kf * ps.f, 3.6f * Kf * ps.f);
        double sway = Math.Sin((double)FlitT * 2.3) * 0.6;
        for (int side2 = -1; side2 <= 1; side2 += 2)
        {
            double[][] ap = new double[][] { new double[]{0.2,10.2,side2*1.2}, new double[]{0.9,13.8,side2*3.4+sway*0.3}, new double[]{1.8,17.0,side2*6.0+sway*0.6}, new double[]{2.6,19.2,side2*8.4+sway} };
            Pj[] pa = new Pj[4];
            for (int ai = 0; ai < 4; ai++) pa[ai] = P(ap[ai][0], ap[ai][1], ap[ai][2]);
            for (int pass2 = 0; pass2 < 2; pass2++)
            {
                Color col = pass2 == 0 ? Color.White : pal.BodyD;
                using (var pen = new Pen(col, pass2 == 0 ? 3.0f * Kf : 1.5f * Kf) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    for (int pi = 0; pi < 3; pi++) bmpG.DrawLine(pen, pa[pi].x, pa[pi].y, pa[pi + 1].x, pa[pi + 1].y);
                }
            }
            Pj tip = pa[3];
            float tr = 1.15f * Kf * tip.f;
            using (var b = new SolidBrush(Color.White)) bmpG.FillEllipse(b, tip.x - tr - 1.1f * Kf, tip.y - tr - 1.1f * Kf, tr * 2f + 2.2f * Kf, tr * 2f + 2.2f * Kf);
            using (var b = new SolidBrush(pal.BodyD)) bmpG.FillEllipse(b, tip.x - tr, tip.y - tr, tr * 2f, tr * 2f);
        }
        for (int side3 = -1; side3 <= 1; side3 += 2)
        {
            double exr, eyr, ezr;
            Rot3(2.4, 0.3, side3 * 2.3, FlitYaw, FlitPitch, FlitRollB, out exr, out eyr, out ezr);
            if (ezr > -0.15)
            {
                Pj ep = P(2.5, 8.4, side3 * 2.25);
                float er = 2.0f * Kf * ep.f * (0.6f + 0.4f * Math.Max(0f, Math.Min(1f, (float)(ezr + 0.15))));
                using (var b = new SolidBrush(Color.FromArgb(16, 23, 40))) bmpG.FillEllipse(b, ep.x - er, ep.y - er, er * 2f, er * 2f);
                using (var b = new SolidBrush(Color.White)) bmpG.FillEllipse(b, ep.x + er * 0.12f, ep.y - er * 0.54f, er * 0.64f, er * 0.64f);
            }
        }
    }
    void DrawFlit(float cx, float cy, float d)
    {
        var pal = FlitPals[((FlitPal < 0 ? 0 : FlitPal) % FlitPals.Length)];
        float Kf = d * 0.95f * FlitSize;
        double yaw = FlitYaw, pitch = FlitPitch, roll = FlitRollB;
        ProjFn P = delegate(double x, double y, double z) { return Proj3(x, y, z, cx, cy, Kf, yaw, pitch, roll, 130); };
        double A = FlitState == 2 ? (1.02 + 0.22 * Math.Sin(FlitFlapPh * 0.9)) : (FlitState == 3 ? (0.25 + (0.5 + 0.5 * Math.Sin(FlitFlapPh)) * 1.0) : (0.12 + (0.5 + 0.5 * Math.Sin(FlitFlapPh)) * 1.05 * (0.5 + 0.5 * FlitFlapAmp)));
        Func<int, double, double, Pj> WP = delegate(int s, double u, double v) { return P(v, 1.2 + u * Math.Sin(A), s * u * Math.Cos(A)); };
        float bz = P(0, 1.2, 0).z;
        int[] sides = new int[] { -1, 1 };
        if (WP(1, 12, 2).z < WP(-1, 12, 2).z) { sides[0] = 1; sides[1] = -1; }
        bool bodyDrawn = false;
        for (int k = 0; k < 2; k++)
        {
            int s = sides[k];
            if (!bodyDrawn && WP(s, 12, 2).z > bz + 0.2f) { DrawFlitBody3D(Kf, pal, P); bodyDrawn = true; }
            DrawFlitWingSide(Kf, pal, WP, s);
        }
        if (!bodyDrawn) DrawFlitBody3D(Kf, pal, P);
    }
    GraphicsPath BuildEllipse(float x, float y, float rx, float ry)
    {
        return BuildEllipse(x, y, rx, ry, 0f);
    }
    GraphicsPath BuildEllipse(float x, float y, float rx, float ry, float rot)
    {
        var gp = new GraphicsPath();
        gp.AddEllipse(-rx, -ry, rx * 2f, ry * 2f);
        if (rot != 0f)
        {
            var m = new Matrix();
            m.Rotate(rot * 57.29578f);
            gp.Transform(m);
            m.Dispose();
        }
        using (var tm = new Matrix())
        {
            tm.Translate(x, y);
            gp.Transform(tm);
        }
        return gp;
    }

    // ============================ yarn ball ============================
    void DrawYarn(float cx, float cy, float r)
    {
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(cx - r, cy - r, r * 2, r * 2);
            using (var pg = new PathGradientBrush(gp))
            {
                pg.CenterPoint = new PointF(cx - r * 0.35f, cy - r * 0.4f);
                pg.CenterColor = Color.FromArgb(255, 249, 168, 212);
                pg.SurroundColors = new[] { Color.FromArgb(255, 190, 24, 93) };
                bmpG.FillPath(pg, gp);
            }
            using (var pen = new Pen(Color.FromArgb(120, 131, 24, 67), Math.Max(1.2f, r * 0.075f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int i = -2; i <= 2; i++)
                {
                    float off = i * r * 0.34f;
                    var arc = new RectangleF(cx - r * 0.92f + off * 0.4f, cy - r * 0.92f - off * 0.25f, r * 1.84f, r * 1.84f);
                    bmpG.DrawArc(pen, arc, 205 + i * 9, 150);
                }
                bmpG.DrawArc(pen, cx - r * 0.98f, cy - r * 0.98f, r * 1.96f, r * 1.96f, -40, 120);
                bmpG.DrawArc(pen, cx - r * 0.98f, cy - r * 0.98f, r * 1.96f, r * 1.96f, 140, 110);
            }
            using (var b = new SolidBrush(Color.FromArgb(150, 255, 255, 255))) bmpG.FillEllipse(b, cx - r * 0.62f, cy - r * 0.66f, r * 0.42f, r * 0.26f);
        }
        using (var pen = new Pen(Color.FromArgb(230, 219, 39, 119), Math.Max(1.6f, r * 0.10f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            bmpG.DrawBezier(pen, cx + r * 0.82f, cy + r * 0.35f, cx + r * 1.2f, cy + r * 0.62f, cx + r * 1.12f, cy + r * 0.98f, cx + r * 1.45f, cy + r * 0.86f);
    }

    // ============================ crumpled paper ball ============================
    void ProjPaper(float x, float y, float z, float cosL, float sinL, float cosT, float sinT, float r, float cx, float cy, out float px, out float py, out bool vis)
    {
        float rx = x * cosL + z * sinL;
        float rz = -x * sinL + z * cosL;
        float ry = y * cosT - rz * sinT;
        float pv = y * sinT + rz * cosT;
        px = cx + rx * r * 0.94f;
        py = cy + ry * r * 0.94f;
        vis = pv > 0.02f;
    }
    void DrawPaper(float cx, float cy, float r)
    {
        float roll = PaperRoll, sq = PaperSq;
        float syS = 1f - sq * 0.9f, sxS = 1f + sq * 0.65f;
        GraphicsPath outline = PaperOutline(cx, cy, r, roll, sxS, syS, 1.0f, 72);
        using (var pen = new Pen(Color.White, r * 0.15f + 4.5f) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, outline);
        using (var pg = new PathGradientBrush(outline))
        {
            pg.CenterPoint = new PointF(cx - r * 0.28f * sxS, cy - r * 0.32f * syS);
            pg.CenterColor = Color.FromArgb(252, 251, 247);
            pg.SurroundColors = new[] { Color.FromArgb(228, 227, 222) };
            bmpG.FillPath(pg, outline);
        }
        var cs = bmpG.Save();
        bmpG.SetClip(outline, CombineMode.Intersect);
        // light & shade blobs
        var ls = bmpG.Save();
        bmpG.TranslateTransform(cx - r * 0.25f, cy - r * 0.3f); bmpG.RotateTransform(-34f);
        using (var b = new SolidBrush(Color.FromArgb(190, 255, 255, 252))) bmpG.FillEllipse(b, -r * 0.78f * sxS, -r * 0.5f * syS, r * 1.56f * sxS, r * 1.0f * syS);
        bmpG.Restore(ls);
        var ss = bmpG.Save();
        bmpG.TranslateTransform(cx + r * 0.35f, cy + r * 0.42f); bmpG.RotateTransform(23f);
        using (var b = new SolidBrush(Color.FromArgb(56, 128, 136, 154))) bmpG.FillEllipse(b, -r * 0.86f, -r * 0.5f, r * 1.72f, r * 1.0f);
        bmpG.Restore(ss);
        // bump wedges (uneven surface, rotates with roll)
        for (int b = 0; b < 10; b++)
        {
            double a0 = b / 10.0 * Math.PI * 2;
            double r0 = PaperShape(a0 - roll), r1 = PaperShape(a0 + Math.PI / 20 - roll), r2 = PaperShape(a0 + Math.PI / 10 - roll);
            bool higher = r1 > Math.Max(r0, r2);
            var pts = new PointF[4];
            pts[0] = new PointF(cx, cy);
            pts[1] = new PointF(cx + (float)Math.Cos(a0) * r * (float)r0 * sxS, cy + (float)Math.Sin(a0) * r * (float)r0 * syS);
            pts[2] = new PointF(cx + (float)Math.Cos(a0 + Math.PI / 20) * r * (float)r1 * sxS, cy + (float)Math.Sin(a0 + Math.PI / 20) * r * (float)r1 * syS);
            pts[3] = new PointF(cx + (float)Math.Cos(a0 + Math.PI / 10) * r * (float)r2 * sxS, cy + (float)Math.Sin(a0 + Math.PI / 10) * r * (float)r2 * syS);
            using (var b2 = new SolidBrush(higher ? Color.FromArgb(86, 255, 255, 250) : Color.FromArgb(40, 112, 120, 138))) bmpG.FillPolygon(b2, pts);
        }
        // rotating 3D crumple facets & lines (tumble with roll)
        float lon = roll, lat = 0.62f + 0.18f * (float)Math.Sin(roll * 0.5f);
        float cosL = (float)Math.Cos(lon), sinL = (float)Math.Sin(lon);
        float cosT = (float)Math.Cos(lat), sinT = (float)Math.Sin(lat);
        Color[] cols = new[]
        {
            Color.FromArgb(168, 252, 251, 247), Color.FromArgb(176, 232, 234, 240),
            Color.FromArgb(156, 202, 206, 218), Color.FromArgb(164, 242, 241, 236)
        };
        for (int i = 0; i + 2 < PaperTri.Length; i += 3)
        {
            float px0, py0, px1, py1, px2, py2; bool v0, v1, v2;
            var f0 = PaperTri[i]; var f1 = PaperTri[i + 1]; var f2 = PaperTri[i + 2];
            ProjPaper(f0[0], f0[1], f0[2], cosL, sinL, cosT, sinT, r, cx, cy, out px0, out py0, out v0);
            ProjPaper(f1[0], f1[1], f1[2], cosL, sinL, cosT, sinT, r, cx, cy, out px1, out py1, out v1);
            ProjPaper(f2[0], f2[1], f2[2], cosL, sinL, cosT, sinT, r, cx, cy, out px2, out py2, out v2);
            float mx = (f0[0] + f1[0] + f2[0]) / 3f, my = (f0[1] + f1[1] + f2[1]) / 3f, mz = (f0[2] + f1[2] + f2[2]) / 3f;
            float mpx, mpy; bool mv;
            ProjPaper(mx, my, mz, cosL, sinL, cosT, sinT, r, cx, cy, out mpx, out mpy, out mv);
            if (!mv) continue;
            using (var b2 = new SolidBrush(cols[(i / 3) % 4]))
                bmpG.FillPolygon(b2, new[] { new PointF(px0 * sxS + cx * (1 - sxS), py0 * syS + cy * (1 - syS)), new PointF(px1 * sxS + cx * (1 - sxS), py1 * syS + cy * (1 - syS)), new PointF(px2 * sxS + cx * (1 - sxS), py2 * syS + cy * (1 - syS)) });
        }
        using (var penL = new Pen(Color.FromArgb(176, 144, 146, 160), Math.Max(1.0f, r * 0.045f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var penD = new Pen(Color.FromArgb(206, 104, 108, 124), Math.Max(1.1f, r * 0.065f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            float px0 = 0, py0 = 0; bool has = false, any = false;
            for (int i = 0; i < PaperLine.Length; i++)
            {
                var v = PaperLine[i];
                float px, py; bool vis;
                ProjPaper(v[0], v[1], v[2], cosL, sinL, cosT, sinT, r, cx, cy, out px, out py, out vis);
                float qx = px * sxS + cx * (1 - sxS), qy = py * syS + cy * (1 - syS);
                if (v[4] > 0.5f) { px0 = qx; py0 = qy; has = true; any = vis; }
                else if (has && vis && any) { bmpG.DrawLine(v[3] > 0.5f ? penD : penL, px0, py0, qx, qy); px0 = qx; py0 = qy; }
                else if (!vis) { any = false; }
            }
        }
        bmpG.Restore(cs);
        using (var inner = PaperOutline(cx, cy, r, roll, sxS, syS, 0.985f, 72))
        using (var pen = new Pen(Color.FromArgb(158, 112, 116, 126), Math.Max(1.1f, r * 0.045f)) { LineJoin = LineJoin.Round })
            bmpG.DrawPath(pen, inner);
        outline.Dispose();
    }
    GraphicsPath PaperOutline(float cx, float cy, float r, float roll, float sxS, float syS, float scale, int N)
    {
        var gp = new GraphicsPath();
        var pts = new PointF[N];
        for (int i = 0; i < N; i++)
        {
            double a = i / (double)N * Math.PI * 2;
            double rr = r * PaperShape(a - roll) * scale;
            pts[i] = new PointF(cx + (float)Math.Cos(a) * (float)rr * sxS, cy + (float)Math.Sin(a) * (float)rr * syS);
        }
        gp.AddPolygon(pts);
        return gp;
    }
}
