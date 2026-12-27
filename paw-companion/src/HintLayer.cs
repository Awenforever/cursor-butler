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
    public sealed class Fea { public float X, Y, Vx, Vy, Vr, Rot, Life, Max, Size; }
    public readonly List<Fea> Feathers = new List<Fea>();
    // butterfly state
    public int FlitDir = 1, FlitPal, FlitState;
    public float FlitSize = 1f, FlitH, FlitT, FlitFlapPh, FlitFlapAmp = 1f, FlitTilt, FlitRoll;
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
        double flat = 1.0 + 0.028 * Math.Sin(a * 3.0 + 0.4) + 0.014 * Math.Sin(a * 5.0 + 2.1);
        if (a > 4.15 && a < 6.283)
        {
            double w = Smooth01((a - 4.15) / 0.42) * Smooth01((6.283 - a) / 0.36);
            if (w > 0.001)
            {
                double u = (a - 4.15) / 2.133;
                double steep = 1.0 - 0.30 * Math.Sin(u * Math.PI) + 0.07 * Math.Sin(u * Math.PI * 5.0 + 0.4) + 0.03 * Math.Sin(u * Math.PI * 11.0);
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
    void DrawBird(float cx, float cy, float d)
    {
        float K = d;
        var st = bmpG.Save();
        bmpG.TranslateTransform(cx, cy);
        if (BirdDir < 0) bmpG.ScaleTransform(-1f, 1f);
        bmpG.RotateTransform((BirdPitch + BirdRoll * 0.55f) * 57.3f);
        float ow = 4.6f * K;
        float wingAng = BirdFlap * 1.12f - 0.06f;
        bool open = BirdFold < 0.58f;
        // tail fan
        var ts = bmpG.Save();
        bmpG.TranslateTransform(-13.2f * K, 1.4f * K);
        bmpG.RotateTransform((0.14f + BirdTail * 0.8f) * 57.3f);
        for (int i = 0; i < 5; i++)
        {
            float t = (i - 2) / 2f;
            var s2 = bmpG.Save();
            bmpG.RotateTransform(t * (0.18f + BirdTailFan * 0.38f) * 57.3f);
            float len = (21.5f - Math.Abs(t) * 3.2f) * K;
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(0, -2.2f * K, -len * 0.55f, -3.4f * K, -len * 0.88f, -2.4f * K, -len, 0.2f * K);
                gp.AddBezier(-len, 0.2f * K, -len * 0.88f, 3.2f * K, -len * 0.55f, 3.4f * K, 0, 2.6f * K);
                gp.CloseFigure();
                Part(gp, i % 2 == 0 ? Color.FromArgb(53, 111, 182) : Color.FromArgb(45, 98, 166), 4.2f * K);
            }
            using (var gp2 = new GraphicsPath())
            {
                gp2.AddBezier(-len * 0.72f, -1.9f * K, -len * 0.88f, -1.0f * K, -len, 0.2f * K, -len * 0.88f, 1.6f * K);
                gp2.AddBezier(-len * 0.88f, 1.6f * K, -len * 0.82f, 1.1f * K, -len * 0.76f, 0.7f * K, -len * 0.72f, 1.5f * K);
                gp2.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb(220, 31, 67, 122))) bmpG.FillPath(b, gp2);
            }
            using (var pen = new Pen(Color.FromArgb(140, 210, 230, 255), 0.9f * K)) bmpG.DrawLine(pen, -1.5f * K, 0.2f * K, -len * 0.86f, 0.1f * K);
            bmpG.Restore(s2);
        }
        using (var gp = BuildEllipse(1.2f * K, 0.2f * K, 5.6f * K, 4.0f * K))
            Part(gp, Color.FromArgb(71, 135, 207), 3.2f * K);
        bmpG.Restore(ts);
        // far wing
        if (open) { var w1 = bmpG.Save(); bmpG.TranslateTransform(-1.5f * K, -3.2f * K); DrawBirdWingOpen(K, wingAng - 0.14f, true); bmpG.Restore(w1); }
        else { var w1 = bmpG.Save(); bmpG.TranslateTransform(-1.5f * K, -3.2f * K); DrawBirdWingFolded(K, true); bmpG.Restore(w1); }
        // legs
        DrawBirdLegs(K);
        // body base (gradient) + layered shading
        using (var gp = BuildEllipse(0, 0, 16.0f * K, 13.0f * K, -0.06f))
        {
            using (var pen = new Pen(Color.White, 5.6f * K) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            using (var pg = new PathGradientBrush(gp))
            {
                pg.CenterPoint = new PointF(-2.5f * K, -3.5f * K);
                pg.CenterColor = Color.FromArgb(84, 148, 224);
                pg.SurroundColors = new[] { Color.FromArgb(59, 121, 196) };
                bmpG.FillPath(pg, gp);
            }
        }
        using (var b = new SolidBrush(Color.FromArgb(238, 246, 255))) bmpG.FillEllipse(b, -6.6f * K, -4.2f * K, 21.2f * K, 16.8f * K);
        using (var b = new SolidBrush(Color.FromArgb(220, 235, 250))) bmpG.FillEllipse(b, -1.0f * K, -5.6f * K, 14.8f * K, 12.4f * K);
        using (var b = new SolidBrush(Color.FromArgb(251, 246, 236))) bmpG.FillEllipse(b, 2.4f * K, -1.2f * K, 10.0f * K, 8.8f * K);
        using (var pen = new Pen(Color.FromArgb(120, 120, 150, 190), 1.05f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            bmpG.DrawArc(pen, 0.6f * K, -2.4f * K, 9.2f * K, 9.2f * K, 20, 50);
            bmpG.DrawArc(pen, -1.8f * K, 0.4f * K, 8.4f * K, 8.4f * K, 28, 48);
            bmpG.DrawArc(pen, 4.4f * K, 1.6f * K, 6.8f * K, 6.8f * K, 12, 48);
        }
        using (var b = new SolidBrush(Color.FromArgb(56, 255, 255, 255))) bmpG.FillEllipse(b, -10.2f * K, -9.0f * K, 12.4f * K, 5.2f * K);
        // near wing
        if (open) { var w2 = bmpG.Save(); bmpG.TranslateTransform(1.5f * K, -1.2f * K); DrawBirdWingOpen(K, wingAng + 0.06f, false); bmpG.Restore(w2); }
        else { var w2 = bmpG.Save(); bmpG.TranslateTransform(1.5f * K, -1.0f * K); DrawBirdWingFolded(K, false); bmpG.Restore(w2); }
        DrawBirdHead(K);
        bmpG.Restore(st);
    }
    void DrawBirdLegs(float K)
    {
        if (BirdGrounded)
        {
            float lift1 = Math.Max(0f, (float)Math.Sin(BirdStepPh)) * 2.2f * K * BirdStepAmt;
            float lift2 = Math.Max(0f, (float)Math.Sin(BirdStepPh + Math.PI)) * 2.2f * K * BirdStepAmt;
            for (int pass = 0; pass < 2; pass++)
            {
                using (var pen = new Pen(pass == 0 ? Color.White : Color.FromArgb(239, 156, 60), pass == 0 ? 4.2f * K : 2.0f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    bmpG.DrawLine(pen, -2.6f * K, 8.4f * K, -3.4f * K, 16.2f * K - lift1);
                    bmpG.DrawLine(pen, 3.6f * K, 8.4f * K, 4.4f * K, 16.2f * K - lift2);
                    pen.Width = pass == 0 ? 3.4f * K : 1.6f * K;
                    bmpG.DrawLine(pen, -3.4f * K, 16.2f * K - lift1, -7.8f * K, 17.0f * K - lift1);
                    bmpG.DrawLine(pen, -3.4f * K, 16.2f * K - lift1, -2.8f * K, 18.6f * K - lift1);
                    bmpG.DrawLine(pen, -3.4f * K, 16.2f * K - lift1, 0.8f * K, 17.6f * K - lift1);
                    bmpG.DrawLine(pen, 4.4f * K, 16.2f * K - lift2, 0.4f * K, 17.0f * K - lift2);
                    bmpG.DrawLine(pen, 4.4f * K, 16.2f * K - lift2, 5.4f * K, 18.6f * K - lift2);
                    bmpG.DrawLine(pen, 4.4f * K, 16.2f * K - lift2, 8.8f * K, 17.4f * K - lift2);
                }
            }
        }
        else
        {
            for (int pass = 0; pass < 2; pass++)
            {
                using (var pen = new Pen(pass == 0 ? Color.White : Color.FromArgb(232, 149, 58), pass == 0 ? 3.6f * K : 1.7f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    bmpG.DrawLine(pen, -1.0f * K, 10.2f * K, -4.6f * K, 13.0f * K);
                    bmpG.DrawLine(pen, -4.6f * K, 13.0f * K, -6.8f * K, 12.2f * K);
                    bmpG.DrawLine(pen, 2.2f * K, 10.2f * K, -1.2f * K, 13.4f * K);
                    bmpG.DrawLine(pen, -1.2f * K, 13.4f * K, -3.4f * K, 12.8f * K);
                }
            }
        }
    }
    void DrawBirdHead(float K)
    {
        float peck = BirdPeck, look = BirdLook;
        float hx = 9.6f * K + peck * 4.4f * K + look * 1.1f * K;
        float hy = -11.4f * K + (float)Math.Sin(peck * Math.PI * 0.5) * 5.0f * K;
        // crest tuft behind
        for (int i = 0; i < 3; i++)
        {
            var s2 = bmpG.Save();
            bmpG.TranslateTransform(hx + (-3.2f + i * 1.4f) * K, hy - 7.4f * K);
            bmpG.RotateTransform((-0.42f + i * 0.22f + BirdCrest * 0.06f) * 57.3f);
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(0, 2 * K, -1.4f * K, -3.4f * K, (-2.4f - i * 0.8f) * K, -5.8f * K, (-3.4f - i * 1.0f) * K, -7.2f * K + i * 1.0f * K);
                gp.AddBezier((-3.4f - i * 1.0f) * K, -7.2f * K + i * 1.0f * K, 1.2f * K, -4.4f * K, 2.0f * K, -0.8f * K, 2.2f * K, 1.6f * K);
                gp.CloseFigure();
                Part(gp, i == 1 ? Color.FromArgb(63, 126, 198) : Color.FromArgb(78, 144, 218), 3.4f * K);
            }
            bmpG.Restore(s2);
        }
        var hs = bmpG.Save();
        bmpG.TranslateTransform(hx, hy);
        bmpG.RotateTransform((peck * 0.30f + look * 0.05f) * 57.3f);
        using (var gp = BuildEllipse(0, 0, 9.7f * K, 9.7f * K, 0))
        {
            using (var pen = new Pen(Color.White, 5.2f * K) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            using (var pg = new PathGradientBrush(gp))
            {
                pg.CenterPoint = new PointF(-2.2f * K, -3.4f * K);
                pg.CenterColor = Color.FromArgb(98, 168, 236);
                pg.SurroundColors = new[] { Color.FromArgb(66, 132, 206) };
                bmpG.FillPath(pg, gp);
            }
        }
        using (var b = new SolidBrush(Color.FromArgb(127, 187, 242))) bmpG.FillEllipse(b, -4.8f * K, -1.8f * K, 13.2f * K, 10.4f * K);
        using (var b = new SolidBrush(Color.FromArgb(241, 248, 255))) bmpG.FillEllipse(b, -0.2f * K, 1.8f * K, 9.2f * K, 7.6f * K);
        using (var b = new SolidBrush(Color.FromArgb(140, 255, 180, 192))) bmpG.FillEllipse(b, -3.6f * K, 1.2f * K, 5.6f * K, 4.0f * K);
        using (var b = new SolidBrush(Color.FromArgb(64, 255, 255, 255))) bmpG.FillEllipse(b, -6.6f * K, -7.2f * K, 8.8f * K, 4.0f * K);
        // eye
        using (var b = new SolidBrush(Color.FromArgb(18, 32, 58))) bmpG.FillEllipse(b, 0.55f * K, -3.65f * K, 4.9f * K, 4.9f * K);
        using (var b = new SolidBrush(Color.FromArgb(78, 59, 42))) bmpG.FillEllipse(b, 1.25f * K, -2.95f * K, 3.5f * K, 3.5f * K);
        using (var b = new SolidBrush(Color.FromArgb(14, 24, 46))) bmpG.FillEllipse(b, 1.75f * K, -2.55f * K, 2.7f * K, 2.7f * K);
        using (var b = new SolidBrush(Color.White)) bmpG.FillEllipse(b, 2.85f * K, -2.65f * K, 1.6f * K, 1.6f * K);
        using (var b = new SolidBrush(Color.FromArgb(190, 255, 255, 255))) bmpG.FillEllipse(b, 1.3f * K, -1.1f * K, 0.72f * K, 0.72f * K);
        if (BirdBlink > 0.12f)
        {
            float lidH = 5.8f * K * Math.Min(1f, BirdBlink * 1.4f);
            var es = bmpG.Save();
            using (var egp = BuildEllipse(3.0f * K, -1.2f * K, 2.7f * K, 2.7f * K, 0)) bmpG.SetClip(egp, CombineMode.Intersect);
            using (var b = new SolidBrush(Color.FromArgb(78, 147, 218))) bmpG.FillRectangle(b, 0.1f * K, -4.2f * K, 5.8f * K, Math.Max(0f, 3.0f * K - lidH));
            using (var pen = new Pen(Color.FromArgb(35, 69, 111), 1.15f * K)) bmpG.DrawLine(pen, 0.2f * K, -1.2f * K - lidH, 5.8f * K, -1.2f * K - lidH);
            bmpG.Restore(es);
        }
        else
        {
            using (var pen = new Pen(Color.FromArgb(140, 30, 60, 100), 1.0f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                bmpG.DrawArc(pen, 0.2f * K, -4.0f * K, 5.6f * K, 5.6f * K, 195, 60);
        }
        // beak
        float openM = 0.10f + peck * 0.12f;
        using (var gp = new GraphicsPath())
        {
            gp.AddBezier(8.0f * K, -2.0f * K, 10.8f * K, -2.4f * K, 14.4f * K, -1.0f * K, 16.2f * K, 0.4f * K);
            gp.AddBezier(16.2f * K, 0.4f * K, 14.0f * K, 0.9f * K, 11.2f * K, 1.0f * K, 8.2f * K, 1.4f * K);
            gp.CloseFigure();
            Part(gp, Color.FromArgb(246, 168, 62), 3.6f * K);
        }
        using (var gp = new GraphicsPath())
        {
            gp.AddBezier(8.6f * K, -1.6f * K, 10.8f * K, -1.9f * K, 13.4f * K, -0.9f * K, 15.2f * K, 0.1f * K);
            gp.AddBezier(15.2f * K, 0.1f * K, 12.8f * K, -0.4f * K, 10.4f * K, -0.4f * K, 8.8f * K, -0.4f * K);
            gp.CloseFigure();
            using (var b = new SolidBrush(Color.FromArgb(178, 255, 236, 178))) bmpG.FillPath(b, gp);
        }
        using (var gp = new GraphicsPath())
        {
            gp.AddBezier(8.2f * K, 1.0f * K, 10.4f * K, 1.8f * K + openM * 2.2f * K, 12.6f * K, 1.4f * K + openM * 2.6f * K, 14.4f * K, 1.0f * K + openM * 2.6f * K);
            gp.AddBezier(14.4f * K, 1.0f * K + openM * 2.6f * K, 12.2f * K, 2.8f * K + openM * 2.0f * K, 10.0f * K, 3.2f * K + openM * 1.2f * K, 8.2f * K, 3.0f * K);
            gp.CloseFigure();
            Part(gp, Color.FromArgb(224, 140, 46), 3.0f * K);
        }
        if (openM > 0.14f)
        {
            using (var b = new SolidBrush(Color.FromArgb(122, 58, 30)))
                bmpG.FillPolygon(b, new[] { new PointF(8.4f * K, 1.2f * K), new PointF(13.4f * K, 1.2f * K + openM * 2.2f * K), new PointF(8.4f * K, 2.2f * K) });
        }
        using (var b = new SolidBrush(Color.FromArgb(138, 75, 22))) bmpG.FillEllipse(b, 9.0f * K, -1.22f * K, 0.84f * K, 0.84f * K);
        bmpG.Restore(hs);
    }
    void DrawBirdWingFolded(float K, bool far)
    {
        Color main = far ? Color.FromArgb(49, 103, 174) : Color.FromArgb(67, 132, 206);
        Color tip = far ? Color.FromArgb(35, 75, 133) : Color.FromArgb(44, 92, 158);
        for (int i = 0; i < 4; i++)
        {
            var s2 = bmpG.Save();
            bmpG.TranslateTransform((-2.2f - i * 1.6f) * K, (-3.6f + i * 1.75f) * K);
            bmpG.RotateTransform((0.16f + i * 0.06f) * 57.3f);
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(0, -2.6f * K, -3.8f * K, -4.2f * K, (-12f - i * 1.2f) * K, -3.0f * K, (-19f + i * 2.2f) * K, 0.6f * K);
                gp.AddBezier((-19f + i * 2.2f) * K, 0.6f * K, (-13f - i * 0.4f) * K, 2.4f * K, -5f * K, 3.0f * K, 0, 2.4f * K);
                gp.CloseFigure();
                Part(gp, i % 2 == 1 ? main : tip, 3.8f * K);
            }
            bmpG.Restore(s2);
        }
        using (var gp = BuildEllipse(-3.0f * K, -1.6f * K, 5.6f * K, 3.4f * K, 0.22f))
            Part(gp, far ? Color.FromArgb(60, 114, 185) : Color.FromArgb(94, 156, 226), 3.2f * K);
    }
    void DrawBirdWingOpen(float K, float ang, bool far)
    {
        var st = bmpG.Save();
        bmpG.RotateTransform(ang * 57.3f);
        Color main = far ? Color.FromArgb(46, 100, 170) : Color.FromArgb(62, 127, 203);
        Color main2 = far ? Color.FromArgb(38, 83, 148) : Color.FromArgb(53, 110, 184);
        Color tip = far ? Color.FromArgb(30, 66, 124) : Color.FromArgb(39, 80, 138);
        Color bodyC = far ? Color.FromArgb(59, 111, 180) : Color.FromArgb(88, 150, 222);
        // arm base teardrop
        using (var gp = new GraphicsPath())
        {
            gp.AddBezier(0.5f * K, -4.2f * K, 0.2f * K, -7.0f * K, -8f * K, -8.6f * K, -14.5f * K, -4.6f * K);
            gp.AddBezier(-14.5f * K, -4.6f * K, -17f * K, -1.6f * K, -15f * K, 2.6f * K, -12f * K, 3.2f * K);
            gp.AddBezier(-12f * K, 3.2f * K, -8f * K, 5.4f * K, -2f * K, 4.6f * K, 0.5f * K, 3.4f * K);
            gp.AddBezier(0.5f * K, 3.4f * K, 1.2f * K, 0.6f * K, 1.2f * K, -1.4f * K, 0.5f * K, -4.2f * K);
            gp.CloseFigure();
            Part(gp, main2, 4.2f * K);
        }
        // outer primaries
        for (int i = 0; i < 6; i++)
        {
            float a = -0.30f + i * 0.125f;
            float len = (23f - i * 1.35f) * K;
            float wdt = (3.9f - i * 0.18f) * K;
            var s2 = bmpG.Save();
            bmpG.TranslateTransform(-9.5f * K, -1.2f * K);
            bmpG.RotateTransform(a * 57.3f);
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(0, -wdt, -len * 0.2f, -wdt * 1.12f, -len * 0.55f, -wdt * 1.1f, -len, -wdt * 0.15f);
                gp.AddBezier(-len, -wdt * 0.15f, -len * 1.03f, wdt * 0.45f, -len * 0.95f, wdt * 0.8f, -len * 0.92f, wdt * 0.8f);
                gp.AddBezier(-len * 0.92f, wdt * 0.8f, -len * 0.5f, wdt * 1.05f, -len * 0.2f, wdt * 1.02f, 0, wdt);
                gp.CloseFigure();
                Part(gp, i % 2 == 1 ? main : main2, 3.8f * K);
            }
            using (var gp2 = new GraphicsPath())
            {
                gp2.AddBezier(-len * 0.68f, -wdt * 0.72f, -len * 0.8f, -wdt * 0.7f, -len * 0.94f, -wdt * 0.3f, -len, -wdt * 0.15f);
                gp2.AddBezier(-len, -wdt * 0.15f, -len * 0.98f, wdt * 0.4f, -len * 0.9f, wdt * 0.62f, -len * 0.86f, wdt * 0.7f);
                gp2.AddBezier(-len * 0.86f, wdt * 0.7f, -len * 0.82f, wdt * 0.2f, -len * 0.74f, -wdt * 0.1f, -len * 0.68f, -wdt * 0.2f);
                gp2.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb(220, tip))) bmpG.FillPath(b, gp2);
            }
            using (var pen = new Pen(Color.FromArgb(140, 228, 242, 255), 0.85f * K)) bmpG.DrawLine(pen, -1 * K, 0, -len * 0.86f, wdt * 0.05f);
            bmpG.Restore(s2);
        }
        // secondaries
        for (int s2 = 0; s2 < 4; s2++)
        {
            var ss = bmpG.Save();
            bmpG.TranslateTransform(-1.5f * K - s2 * 0.4f * K, 1.4f * K + s2 * 0.25f * K);
            bmpG.RotateTransform((0.28f + s2 * 0.16f) * 57.3f);
            float l2 = (12.5f - s2 * 0.9f) * K, w2 = 2.9f * K;
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(0, -w2, -l2 * 0.25f, -w2 * 1.15f, -l2 * 0.62f, -w2 * 1.05f, -l2, -w2 * 0.1f);
                gp.AddBezier(-l2, -w2 * 0.1f, -l2 * 0.86f, w2 * 0.58f, -l2 * 0.6f, w2 * 1.0f, 0, w2);
                gp.CloseFigure();
                Part(gp, far ? Color.FromArgb(47, 98, 166) : Color.FromArgb(76, 140, 212), 3.4f * K);
            }
            bmpG.Restore(ss);
        }
        // coverts along the arm
        for (int v = 0; v < 4; v++)
        {
            float px = -2.2f * K - v * 2.8f * K, py = -1.9f * K + v * 0.85f * K - Math.Max(0, v - 1) * 0.25f * K;
            float rx = (4.2f - v * 0.35f) * K, ry = (2.5f - v * 0.15f) * K;
            var sc = bmpG.Save();
            bmpG.TranslateTransform(px, py);
            bmpG.RotateTransform(-0.45f * 57.3f);
            using (var gp = new GraphicsPath()) { gp.AddEllipse(-rx, -ry, rx * 2f, ry * 2f); Part(gp, bodyC, 3.0f * K); }
            using (var b = new SolidBrush(far ? Color.FromArgb(47, 98, 168) : Color.FromArgb(71, 133, 204)))
                bmpG.FillEllipse(b, -(rx * 0.62f) - 0.2f * K + 0.4f * K, -(ry * 0.56f) + 0.5f * K, rx * 1.24f, ry * 1.12f);
            bmpG.Restore(sc);
        }
        using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), 1.6f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            bmpG.DrawBezier(pen, -1.5f * K, -4.4f * K, -4f * K, -6.4f * K, -9.6f * K, -6.8f * K, -13.6f * K, -4.4f * K);
        bmpG.Restore(st);
    }

    // ============================ alive 3D butterfly ============================
    sealed class FlitPalDef
    {
        public Color Top, Mid, Base, Edge, Spot, Acc, Body, BodyD;
        static Color Rgb(int v) { return Color.FromArgb(255, (v >> 16) & 255, (v >> 8) & 255, v & 255); }
        public FlitPalDef(int t, int td, int m, int e, int s, int a, int b, int bd)
        {
            Top = Rgb(t); Mid = Rgb(m); Base = Rgb(td); Edge = Rgb(e);
            Spot = Rgb(s); Acc = Rgb(a); Body = Rgb(b); BodyD = Rgb(bd);
        }
    }
    static readonly FlitPalDef[] FlitPals = new FlitPalDef[]
    {
        new FlitPalDef(0x5B8DF6, 0x3E6BD8, 0x9FBFFF, 0x1D2F6E, 0xDFF2FF, 0xFFD98A, 0x2F2B55, 0x1F1C3D),
        new FlitPalDef(0xF7A85C, 0xE2853A, 0xFFD08A, 0x6E3414, 0xFFF6DA, 0xFFF0A8, 0x3B2B24, 0x2A1D18),
        new FlitPalDef(0xC58CF0, 0xA56ADB, 0xE4C4FF, 0x472766, 0xFBF1FF, 0xFFE0EE, 0x33284A, 0x221A33)
    };
    GraphicsPath FlitWingPath(float S, float K, bool fore)
    {
        var gp = new GraphicsPath();
        if (fore)
        {
            gp.AddBezier(1.5f * K, -2.0f * K, 0.35f * S, -0.95f * S, 1.02f * S, -0.72f * S, 0.98f * S, -0.22f * S);
            gp.AddBezier(0.98f * S, -0.22f * S, 0.95f * S, 0.10f * S, 0.62f * S, 0.22f * S, 0.28f * S, 0.14f * S);
            gp.AddBezier(0.28f * S, 0.14f * S, 0.12f * S, 0.06f * S, 0.04f * S, -0.04f * S, 1.5f * K, 0.8f * K);
        }
        else
        {
            gp.AddBezier(1.2f * K, 2.0f * K, 0.30f * S, 0.05f * S, 0.86f * S, 0.05f * S, 0.88f * S, 0.42f * S);
            gp.AddBezier(0.88f * S, 0.42f * S, 0.86f * S, 0.82f * S, 0.44f * S, 0.98f * S, 0.22f * S, 0.72f * S);
            gp.AddBezier(0.22f * S, 0.72f * S, 0.10f * S, 0.56f * S, 0.04f * S, 0.42f * S, 1.2f * K, 1.2f * K);
        }
        gp.CloseFigure();
        return gp;
    }
    void DrawOneFlitWing(FlitPalDef pal, float K, float S, bool fore)
    {
        using (var gp = FlitWingPath(S, K, fore))
        {
            using (var pen = new Pen(Color.White, 3.5f * K) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            using (var b = new SolidBrush(pal.Top)) bmpG.FillPath(b, gp);
            var cs = bmpG.Save();
            bmpG.SetClip(gp, CombineMode.Intersect);
            using (var pen2 = new Pen(pal.Edge, 5.0f * K) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen2, gp);
            var ms = bmpG.Save();
            bmpG.ScaleTransform(0.74f, 0.78f);
            using (var gp2 = FlitWingPath(S, K, fore))
            {
                using (var b2 = new SolidBrush(pal.Mid)) bmpG.FillPath(b2, gp2);
            }
            bmpG.Restore(ms);
            if (fore)
            {
                float[][] ve = new float[][] { new[] { 0.92f, -0.5f }, new[] { 0.86f, -0.28f }, new[] { 0.68f, -0.08f }, new[] { 0.46f, 0.04f } };
                using (var pen = new Pen(Color.FromArgb(82, 20, 30, 60), 1.0f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    for (int i = 0; i < ve.Length; i++)
                        bmpG.DrawBezier(pen, 0.06f * S, -0.02f * S, ve[i][0] * S * 0.45f, ve[i][1] * S * 0.55f, ve[i][0] * S * 0.78f, ve[i][1] * S * 0.85f, ve[i][0] * S, ve[i][1] * S);
                }
                using (var b = new SolidBrush(pal.Spot)) { float z = 2.7f * K; bmpG.FillEllipse(b, 0.72f * S - z, -0.40f * S - z, z * 2, z * 2); }
                using (var b = new SolidBrush(pal.Acc)) { float z = 1.3f * K; bmpG.FillEllipse(b, 0.72f * S - z, -0.40f * S - z, z * 2, z * 2); }
                using (var b = new SolidBrush(Color.FromArgb(140, 255, 255, 255))) { float z = 1.7f * K; bmpG.FillEllipse(b, 0.50f * S - z, -0.20f * S - z, z * 2, z * 2); }
                using (var b = new SolidBrush(Color.FromArgb(100, 255, 255, 255))) { float z = 1.2f * K; bmpG.FillEllipse(b, 0.32f * S - z, -0.52f * S - z, z * 2, z * 2); }
            }
            else
            {
                float[][] vh = new float[][] { new[] { 0.70f, 0.36f }, new[] { 0.56f, 0.68f }, new[] { 0.36f, 0.6f } };
                using (var pen = new Pen(Color.FromArgb(76, 20, 30, 60), 0.9f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    for (int j = 0; j < vh.Length; j++)
                        bmpG.DrawBezier(pen, 0.08f * S, 0.16f * S, vh[j][0] * S * 0.5f, vh[j][1] * S * 0.55f, vh[j][0] * S * 0.8f, vh[j][1] * S * 0.85f, vh[j][0] * S, vh[j][1] * S);
                }
                using (var b = new SolidBrush(pal.Spot)) { float z = 2.3f * K; bmpG.FillEllipse(b, 0.50f * S - z, 0.50f * S - z, z * 2, z * 2); }
                using (var b = new SolidBrush(pal.Acc)) { float z = 1.15f * K; bmpG.FillEllipse(b, 0.50f * S - z, 0.50f * S - z, z * 2, z * 2); }
                using (var b = new SolidBrush(Color.FromArgb(115, 255, 255, 255))) { float z = 1.3f * K; bmpG.FillEllipse(b, 0.72f * S - z, 0.40f * S - z, z * 2, z * 2); }
            }
            bmpG.Restore(cs);
        }
    }
    void DrawFlit(float cx, float cy, float d)
    {
        var pal = FlitPals[((FlitPal < 0 ? 0 : FlitPal) % FlitPals.Length)];
        float K = d * 0.95f, S = 25f * FlitSize * K;
        var st = bmpG.Save();
        bmpG.TranslateTransform(cx, cy);
        bmpG.RotateTransform(FlitTilt * 0.6f * 57.3f);
        float A = 0.14f + (0.5f + 0.5f * (float)Math.Sin(FlitFlapPh)) * 1.10f * (0.55f + 0.45f * FlitFlapAmp);
        float ca = Math.Max(0.16f, (float)Math.Cos(A));
        float sa = (float)Math.Sin(A) * 0.88f;
        for (int side = -1; side <= 1; side += 2)
        {
            var ws = bmpG.Save();
            bmpG.ScaleTransform(side, 1f);
            using (var mx = new Matrix(ca, -sa, 0f, 1f, 0f, 0f)) bmpG.MultiplyTransform(mx);
            DrawOneFlitWing(pal, K, S, false);
            DrawOneFlitWing(pal, K, S, true);
            bmpG.Restore(ws);
        }
        // body on top
        for (int i = 0; i < 4; i++)
        {
            float rx = (3.6f - i * 0.55f) * K, ry = (2.4f - i * 0.18f) * K, by = (4.6f + i * 3.0f) * K;
            using (var gp = BuildEllipse(0, by, rx, ry, 0)) Part(gp, i % 2 == 1 ? pal.BodyD : pal.Body, 2.4f * K);
        }
        using (var gp = BuildEllipse(0, 0.6f * K, 4.6f * K, 5.4f * K, 0)) Part(gp, pal.Body, 2.8f * K);
        using (var b = new SolidBrush(Color.FromArgb(56, 255, 255, 255))) bmpG.FillEllipse(b, -3.6f * K, -4.4f * K, 5.6f * K, 7.6f * K);
        using (var gp = BuildEllipse(0, -6.4f * K, 3.7f * K, 3.7f * K, 0)) Part(gp, pal.Body, 2.6f * K);
        using (var b = new SolidBrush(Color.FromArgb(16, 23, 40)))
        {
            bmpG.FillEllipse(b, -4.1f * K, -8.9f * K, 3.8f * K, 3.8f * K);
            bmpG.FillEllipse(b, 0.3f * K, -8.9f * K, 3.8f * K, 3.8f * K);
        }
        using (var b = new SolidBrush(Color.White))
        {
            bmpG.FillEllipse(b, -3.4f * K, -8.3f * K, 1.4f * K, 1.4f * K);
            bmpG.FillEllipse(b, 1.0f * K, -8.3f * K, 1.4f * K, 1.4f * K);
        }
        float sway = (float)Math.Sin(FlitT * 2.3) * 0.6f * K;
        for (int pass = 0; pass < 2; pass++)
        {
            using (var pen = new Pen(pass == 0 ? Color.White : pal.BodyD, pass == 0 ? 3.0f * K : 1.6f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                bmpG.DrawBezier(pen, -1.6f * K, -9.2f * K, -2.8f * K, -11.4f * K, -5.2f * K, -14.0f * K, -8.6f * K + sway * 0.4f, -19.0f * K);
                bmpG.DrawBezier(pen, 1.6f * K, -9.2f * K, 2.8f * K, -11.4f * K, 5.2f * K, -14.0f * K, 8.6f * K + sway * 0.4f, -19.0f * K);
            }
        }
        using (var b = new SolidBrush(pal.BodyD))
        {
            float z = 1.15f * K;
            bmpG.FillEllipse(b, -8.9f * K + sway * 0.4f - z, -19.3f * K - z, z * 2, z * 2);
            bmpG.FillEllipse(b, 8.9f * K + sway * 0.4f - z, -19.3f * K - z, z * 2, z * 2);
        }
        if (FlitState == 2)
        {
            using (var pen = new Pen(pal.BodyD, 1.3f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int lg = 0; lg < 3; lg++)
                {
                    float ly = (0.4f + lg * 2.0f) * K;
                    bmpG.DrawLine(pen, -2.0f * K, ly, -5.4f * K, ly + 2.6f * K);
                    bmpG.DrawLine(pen, 2.0f * K, ly, 5.4f * K, ly + 2.6f * K);
                }
            }
        }
        bmpG.Restore(st);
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
        GraphicsPath outline = PaperOutline(cx, cy, r, roll, sxS, syS, 1.0f, 54);
        using (var pen = new Pen(Color.FromArgb(248, 246, 240), r * 0.16f + 5f) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, outline);
        using (var pg = new PathGradientBrush(outline))
        {
            pg.CenterPoint = new PointF(cx - r * 0.28f * sxS, cy - r * 0.32f * syS);
            pg.CenterColor = Color.FromArgb(247, 243, 233);
            pg.SurroundColors = new[] { Color.FromArgb(226, 216, 196) };
            bmpG.FillPath(pg, outline);
        }
        var cs = bmpG.Save();
        bmpG.SetClip(outline, CombineMode.Intersect);
        // light & shade blobs
        var ls = bmpG.Save();
        bmpG.TranslateTransform(cx - r * 0.25f, cy - r * 0.3f); bmpG.RotateTransform(-34f);
        using (var b = new SolidBrush(Color.FromArgb(150, 255, 253, 246))) bmpG.FillEllipse(b, -r * 0.78f * sxS, -r * 0.5f * syS, r * 1.56f * sxS, r * 1.0f * syS);
        bmpG.Restore(ls);
        var ss = bmpG.Save();
        bmpG.TranslateTransform(cx + r * 0.35f, cy + r * 0.42f); bmpG.RotateTransform(23f);
        using (var b = new SolidBrush(Color.FromArgb(56, 150, 132, 100))) bmpG.FillEllipse(b, -r * 0.86f, -r * 0.5f, r * 1.72f, r * 1.0f);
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
            using (var b2 = new SolidBrush(higher ? Color.FromArgb(76, 255, 252, 242) : Color.FromArgb(34, 122, 104, 74))) bmpG.FillPolygon(b2, pts);
        }
        // rotating 3D crumple facets & lines (tumble with roll)
        float lon = roll, lat = 0.62f + 0.18f * (float)Math.Sin(roll * 0.5f);
        float cosL = (float)Math.Cos(lon), sinL = (float)Math.Sin(lon);
        float cosT = (float)Math.Cos(lat), sinT = (float)Math.Sin(lat);
        Color[] cols = new[]
        {
            Color.FromArgb(160, 224, 214, 194), Color.FromArgb(170, 250, 246, 236),
            Color.FromArgb(150, 208, 196, 170), Color.FromArgb(156, 234, 226, 210)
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
        using (var penL = new Pen(Color.FromArgb(180, 156, 140, 108), Math.Max(1.1f, r * 0.06f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var penD = new Pen(Color.FromArgb(206, 148, 132, 100), Math.Max(1.2f, r * 0.085f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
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
        using (var inner = PaperOutline(cx, cy, r, roll, sxS, syS, 0.95f, 54))
        using (var pen = new Pen(Color.FromArgb(190, 150, 136, 108), Math.Max(1.2f, r * 0.12f)) { LineJoin = LineJoin.Round })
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
