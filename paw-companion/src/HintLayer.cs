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
            float k = d * 0.9f;
            float r = 5.8f * k;
            using (var halo = new Pen(Color.FromArgb(40, outline), 5.2f * k)) bmpG.DrawEllipse(halo, cx - r, cy - r, r * 2, r * 2);
            using (var fb = new SolidBrush(Color.FromArgb(240, fill))) bmpG.FillEllipse(fb, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(Color.FromArgb(250, outline), 2.1f * k)) bmpG.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
        }
        Present(new Point(ox, oy), box, box);
    }
}

// Persistent desktop toy for the 3D cats (yarn ball / toy mouse / paper ball), click-through and always on top.
internal sealed class PawToyOverlay : PawLayerForm
{
    public PawToyOverlay() : base("JadeCursorPawToy") { }

    public void Step(Point center, float dpi, string toy, Rectangle? clipScreen)
    {
        if (String.IsNullOrEmpty(toy) || toy == "none") { HideOverlay(); return; }
        if (!IsHandleCreated) CreateHandle();
        float d = Math.Max(1f, dpi);
        int box = (int)Math.Round(96 * d);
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
        using (var sb = new SolidBrush(Color.FromArgb(46, 0, 0, 0))) bmpG.FillEllipse(sb, cx - r * 1.05f, cy + r * 0.55f, r * 2.1f, r * 0.7f);
        if (toy == "mouse") DrawMouse(cx, cy, r);
        else if (toy == "paper") DrawPaper(cx, cy, r);
        else DrawYarn(cx, cy, r);
        Present(new Point(ox, oy), box, box);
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
    void DrawMouse(float cx, float cy, float r)
    {
        using (var tail = new Pen(Color.FromArgb(235, 244, 145, 170), Math.Max(2f, r * 0.12f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            bmpG.DrawBezier(tail, cx + r * 0.78f, cy + r * 0.12f, cx + r * 1.3f, cy + r * 0.2f, cx + r * 1.1f, cy + r * 0.75f, cx + r * 1.5f, cy + r * 0.62f);
        using (var b = new SolidBrush(Color.FromArgb(255, 196, 181, 253))) bmpG.FillEllipse(b, cx - r * 0.26f, cy - r * 1.1f, r * 0.52f, r * 0.56f);
        using (var b = new SolidBrush(Color.FromArgb(255, 196, 181, 253))) bmpG.FillEllipse(b, cx + r * 0.45f, cy - r * 1.16f, r * 0.56f, r * 0.6f);
        using (var b = new SolidBrush(Color.FromArgb(255, 221, 214, 254))) bmpG.FillEllipse(b, cx - r * 0.16f, cy - r * 1.02f, r * 0.32f, r * 0.34f);
        using (var b = new SolidBrush(Color.FromArgb(255, 221, 214, 254))) bmpG.FillEllipse(b, cx + r * 0.55f, cy - r * 1.08f, r * 0.36f, r * 0.38f);
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(cx - r, cy - r * 0.82f, r * 2f, r * 1.64f);
            using (var pg = new PathGradientBrush(gp))
            {
                pg.CenterPoint = new PointF(cx - r * 0.2f, cy - r * 0.35f);
                pg.CenterColor = Color.FromArgb(255, 209, 213, 219);
                pg.SurroundColors = new[] { Color.FromArgb(255, 107, 114, 128) };
                bmpG.FillPath(pg, gp);
            }
        }
        using (var b = new SolidBrush(Color.FromArgb(255, 31, 41, 55))) bmpG.FillEllipse(b, cx - r * 0.62f, cy - r * 0.38f, r * 0.26f, r * 0.26f);
        using (var b = new SolidBrush(Color.White)) bmpG.FillEllipse(b, cx - r * 0.56f, cy - r * 0.34f, r * 0.08f, r * 0.08f);
        using (var b = new SolidBrush(Color.FromArgb(255, 244, 114, 182))) bmpG.FillEllipse(b, cx - r * 0.98f, cy - r * 0.14f, r * 0.3f, r * 0.26f);
        using (var pen = new Pen(Color.FromArgb(190, 255, 255, 255), Math.Max(1f, r * 0.06f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            bmpG.DrawLine(pen, cx - r * 0.85f, cy - r * 0.02f, cx - r * 1.4f, cy - r * 0.14f);
            bmpG.DrawLine(pen, cx - r * 0.85f, cy + r * 0.08f, cx - r * 1.4f, cy + r * 0.2f);
        }
    }
    void DrawPaper(float cx, float cy, float r)
    {
        var pts = new[] {
            new PointF(cx + r * 0.95f, cy - r * 0.05f), new PointF(cx + r * 0.62f, cy - r * 0.66f), new PointF(cx + r * 0.02f, cy - r * 0.92f),
            new PointF(cx - r * 0.58f, cy - r * 0.72f), new PointF(cx - r * 0.94f, cy - r * 0.12f), new PointF(cx - r * 0.82f, cy + r * 0.55f),
            new PointF(cx - r * 0.25f, cy + r * 0.9f), new PointF(cx + r * 0.45f, cy + r * 0.8f), new PointF(cx + r * 0.9f, cy + r * 0.4f)
        };
        using (var b = new SolidBrush(Color.FromArgb(255, 244, 241, 234))) bmpG.FillPolygon(b, pts);
        using (var pen = new Pen(Color.FromArgb(255, 203, 195, 180), Math.Max(1.4f, r * 0.09f)) { LineJoin = LineJoin.Round }) bmpG.DrawPolygon(pen, pts);
        using (var pen = new Pen(Color.FromArgb(160, 160, 150, 132), Math.Max(1f, r * 0.06f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            bmpG.DrawLine(pen, cx - r * 0.42f, cy - r * 0.32f, cx + r * 0.05f, cy - r * 0.04f);
            bmpG.DrawLine(pen, cx + r * 0.05f, cy - r * 0.04f, cx + r * 0.48f, cy - r * 0.28f);
            bmpG.DrawLine(pen, cx - r * 0.18f, cy + r * 0.16f, cx + r * 0.32f, cy + r * 0.42f);
            bmpG.DrawLine(pen, cx - r * 0.5f, cy + r * 0.24f, cx - r * 0.14f, cy + r * 0.48f);
        }
    }
}
