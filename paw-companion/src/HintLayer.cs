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

// Persistent desktop toy for the 3D cats (yarn ball / toy mouse / paper ball), click-through and always on top.
internal sealed class PawToyOverlay : PawLayerForm
{
    public PawToyOverlay() : base("JadeCursorPawToy") { }

    // bird animation state (set by Desktop.cs each tick)
    public int BirdDir = 1;
    public float BirdFlap, BirdPeck, BirdTilt;
    public float PaperAngle;
    public sealed class Fea { public float X, Y, Vx, Vy, Vr, Rot, Life, Max, Size; }
    public readonly List<Fea> Feathers = new List<Fea>();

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

    public void Step(Point center, float dpi, string toy, Rectangle? clipScreen)
    {
        if (String.IsNullOrEmpty(toy) || toy == "none") { HideOverlay(); return; }
        if (!IsHandleCreated) CreateHandle();
        float d = Math.Max(1f, dpi);
        bool isBird = toy == "bird";
        int box = (int)Math.Round((isBird ? 250 : 96) * d);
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
        if (isBird)
        {
            DrawFeathers(cx, cy, d);
            DrawBird(cx, cy, 25f * d);
        }
        else
        {
            using (var sb = new SolidBrush(Color.FromArgb(46, 0, 0, 0))) bmpG.FillEllipse(sb, cx - r * 1.05f, cy + r * 0.55f, r * 2.1f, r * 0.7f);
            if (toy == "paper") DrawPaper(cx, cy, r);
            else DrawYarn(cx, cy, r);
        }
        Present(new Point(ox, oy), box, box);
    }
    void DrawFeathers(float cx, float cy, float d)
    {
        for (int i = 0; i < Feathers.Count; i++)
        {
            var f = Feathers[i];
            float al = Math.Max(0f, Math.Min(1f, (f.Max - f.Life) / 0.5f));
            if (al <= 0.01f) continue;
            var st = bmpG.Save();
            bmpG.TranslateTransform(cx + f.X, cy + f.Y);
            bmpG.RotateTransform(f.Rot);
            float fs = f.Size;
            using (var b = new SolidBrush(Color.FromArgb((int)(248 * al), 248, 246, 240))) bmpG.FillEllipse(b, -fs, -fs * 0.42f, fs * 2f, fs * 0.84f);
            using (var pen = new Pen(Color.FromArgb((int)(180 * al), 140, 152, 174), Math.Max(0.8f, 1.05f * d)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                bmpG.DrawLine(pen, -fs * 0.9f, 0f, fs * 0.9f, 0f);
            bmpG.Restore(st);
        }
    }
    void DrawBird(float cx, float cy, float r)
    {
        float sf = r / 25f;
        var st = bmpG.Save();
        bmpG.TranslateTransform(cx, cy);
        if (BirdDir < 0) bmpG.ScaleTransform(-1f, 1f);
        bmpG.RotateTransform(BirdTilt * 57.3f);
        float flap = BirdFlap;
        Color outline = Color.White;
        float ow = 5.2f * sf * 1.35f;
        Action<GraphicsPath, Color> part = delegate(GraphicsPath gp, Color fill)
        {
            using (var pen = new Pen(outline, ow) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            using (var b = new SolidBrush(fill)) bmpG.FillPath(b, gp);
        };
        // tail feathers (behind)
        var ts = bmpG.Save();
        bmpG.TranslateTransform(-12.5f * sf, 2f * sf);
        bmpG.RotateTransform((-0.32f + flap * 0.14f) * 57.3f);
        for (int t = 0; t < 3; t++)
        {
            var s2 = bmpG.Save();
            bmpG.RotateTransform((t - 1) * 17f);
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(0, 0, -6 * sf, -5 * sf, -15 * sf, -3 * sf, -22 * sf, 0.5f * sf);
                gp.AddBezier(-22 * sf, 0.5f * sf, -15 * sf, 4 * sf, -6 * sf, 4 * sf, 0, 0);
                gp.CloseFigure();
                part(gp, t == 1 ? Color.FromArgb(47, 94, 158) : Color.FromArgb(59, 114, 184));
            }
            bmpG.Restore(s2);
        }
        bmpG.Restore(ts);
        // far wing
        DrawWing(-1.8f * sf, -2.4f * sf, sf, -flap * 1.18f - 0.12f, Color.FromArgb(47, 102, 172), Color.FromArgb(39, 80, 138), part);
        // legs
        using (var pen = new Pen(Color.FromArgb(240, 160, 64), 2.2f * sf) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            bmpG.DrawLine(pen, -2 * sf, 9 * sf, -3 * sf, 16 * sf);
            bmpG.DrawLine(pen, 4 * sf, 9 * sf, 4.5f * sf, 16 * sf);
            bmpG.DrawLine(pen, -3 * sf, 16 * sf, -7 * sf, 17.4f * sf);
            bmpG.DrawLine(pen, -3 * sf, 16 * sf, 1 * sf, 17.6f * sf);
            bmpG.DrawLine(pen, 4.5f * sf, 16 * sf, 1 * sf, 17.4f * sf);
            bmpG.DrawLine(pen, 4.5f * sf, 16 * sf, 8.5f * sf, 17.4f * sf);
        }
        // body
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(-15.5f * sf, -13.2f * sf, 31f * sf, 26.4f * sf);
            using (var pen = new Pen(outline, ow) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            using (var pg = new PathGradientBrush(gp))
            {
                pg.CenterPoint = new PointF(-3 * sf, -4 * sf);
                pg.CenterColor = Color.FromArgb(96, 164, 232);
                pg.SurroundColors = new[] { Color.FromArgb(58, 118, 198) };
                bmpG.FillPath(pg, gp);
            }
        }
        using (var b = new SolidBrush(Color.FromArgb(234, 244, 255))) bmpG.FillEllipse(b, -7.7f * sf, -3f * sf, 20.4f * sf, 15.2f * sf);
        // near wing
        DrawWing(0.4f * sf, -1.2f * sf, sf, flap * 1.18f + 0.10f, Color.FromArgb(62, 127, 203), Color.FromArgb(43, 94, 162), part);
        // head
        float hy = -11.6f * sf + (float)Math.Sin(BirdPeck * Math.PI * 0.5) * 5.2f * sf;
        float hx = 9.4f * sf + BirdPeck * 4.8f * sf;
        var hs = bmpG.Save();
        bmpG.TranslateTransform(hx, hy);
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(-9.6f * sf, -9.6f * sf, 19.2f * sf, 19.2f * sf);
            using (var pen = new Pen(outline, ow) { LineJoin = LineJoin.Round }) bmpG.DrawPath(pen, gp);
            using (var pg = new PathGradientBrush(gp))
            {
                pg.CenterPoint = new PointF(-3 * sf, -4 * sf);
                pg.CenterColor = Color.FromArgb(112, 178, 240);
                pg.SurroundColors = new[] { Color.FromArgb(74, 138, 212) };
                bmpG.FillPath(pg, gp);
            }
        }
        using (var b = new SolidBrush(Color.FromArgb(150, 255, 186, 198))) bmpG.FillEllipse(b, -4.2f * sf, 0.6f * sf, 5.2f * sf, 5.2f * sf);
        using (var b = new SolidBrush(Color.FromArgb(22, 34, 58))) bmpG.FillEllipse(b, 0.85f * sf, -3.15f * sf, 4.3f * sf, 4.3f * sf);
        using (var b = new SolidBrush(Color.White)) bmpG.FillEllipse(b, 2.9f * sf, -2.6f * sf, 1.55f * sf, 1.55f * sf);
        float bo = BirdPeck * 2.4f * sf;
        using (var b = new SolidBrush(Color.FromArgb(245, 164, 58)))
            bmpG.FillPolygon(b, new[] { new PointF(8.2f * sf, -0.7f * sf), new PointF(15.8f * sf + bo, 1.3f * sf), new PointF(8.4f * sf, 3.1f * sf) });
        using (var b = new SolidBrush(Color.FromArgb(217, 130, 42)))
            bmpG.FillPolygon(b, new[] { new PointF(8.3f * sf, 1.6f * sf), new PointF(14.6f * sf + bo, 2.2f * sf), new PointF(8.4f * sf, 3.3f * sf) });
        bmpG.Restore(hs);
        bmpG.Restore(st);
    }
    void DrawWing(float ox, float oy, float sf, float ang, Color colMain, Color colTip, Action<GraphicsPath, Color> part)
    {
        var st = bmpG.Save();
        bmpG.TranslateTransform(ox, oy);
        bmpG.RotateTransform(ang * 57.3f);
        for (int i = 0; i < 3; i++)
        {
            var s2 = bmpG.Save();
            bmpG.RotateTransform(-0.15f * 57.3f + i * 0.24f * 57.3f);
            float len = (17 - i * 2.0f) * sf;
            using (var gp = new GraphicsPath())
            {
                gp.AddBezier(0, -2 * sf, -len * 0.2f, -len * 0.55f, -len * 0.8f, -len * 0.45f, -len, 1.2f * sf);
                gp.AddBezier(-len, 1.2f * sf, -len * 0.7f, len * 0.2f, -len * 0.2f, len * 0.2f, 0, 3.2f * sf);
                gp.CloseFigure();
                part(gp, i == 2 ? colTip : colMain);
            }
            bmpG.Restore(s2);
        }
        bmpG.Restore(st);
    }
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
        // loose yarn tail
        using (var pen = new Pen(Color.FromArgb(230, 219, 39, 119), Math.Max(1.6f, r * 0.10f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            bmpG.DrawBezier(pen, cx + r * 0.82f, cy + r * 0.35f, cx + r * 1.2f, cy + r * 0.62f, cx + r * 1.12f, cy + r * 0.98f, cx + r * 1.45f, cy + r * 0.86f);
        }
    }
    // rotating crumpled paper ball: a 3D rolling sphere look (same physics as the yarn ball, paper material)
    void DrawPaper(float cx, float cy, float r)
    {
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(cx - r - 3f, cy - r - 3f, r * 2 + 6f, r * 2 + 6f);
            using (var b = new SolidBrush(Color.FromArgb(248, 246, 240))) bmpG.FillPath(b, gp);
        }
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(cx - r, cy - r, r * 2, r * 2);
            using (var pg = new PathGradientBrush(gp))
            {
                pg.CenterPoint = new PointF(cx - r * 0.3f, cy - r * 0.35f);
                pg.CenterColor = Color.FromArgb(245, 240, 230);
                pg.SurroundColors = new[] { Color.FromArgb(217, 206, 185) };
                bmpG.FillPath(pg, gp);
            }
            var st = bmpG.Save();
            bmpG.SetClip(gp);
            bmpG.TranslateTransform(cx, cy);
            bmpG.RotateTransform(PaperAngle * 57.3f);
            float pulse = 0.92f + 0.08f * (float)Math.Sin(PaperAngle * 2.1f);
            for (int i = 0; i + 2 < PaperTri.Length; i += 3)
            {
                Color col = (i * 7 % 3 == 0) ? Color.FromArgb(90, 137, 126, 105) : ((i * 5 % 3 == 0) ? Color.FromArgb(90, 250, 247, 240) : Color.FromArgb(80, 200, 190, 170));
                using (var b = new SolidBrush(col))
                {
                    var pts = new PointF[3];
                    for (int k = 0; k < 3; k++)
                    {
                        var v = PaperTri[i + k];
                        float px = (v[0] * 0.92f - v[2] * 0.38f) * r, py = (v[1] * pulse) * r;
                        pts[k] = new PointF(px, py);
                    }
                    bmpG.FillPolygon(b, pts);
                }
            }
            using (var penL = new Pen(Color.FromArgb(190, 176, 158, 130), Math.Max(1.2f, r * 0.08f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var penD = new Pen(Color.FromArgb(220, 168, 154, 128), Math.Max(1.4f, r * 0.11f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float px0 = 0, py0 = 0; bool has = false;
                for (int i = 0; i < PaperLine.Length; i++)
                {
                    var v = PaperLine[i];
                    float px = (v[0] * 0.92f - v[2] * 0.38f) * r, py = (v[1] * pulse) * r;
                    if (v[4] > 0.5f) { px0 = px; py0 = py; has = true; }
                    else if (has) { bmpG.DrawLine(v[3] > 0.5f ? penD : penL, px0, py0, px, py); px0 = px; py0 = py; }
                }
            }
            bmpG.Restore(st);
            using (var pen = new Pen(Color.FromArgb(183, 169, 140), Math.Max(1.5f, r * 0.095f))) bmpG.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
        }
    }
}
