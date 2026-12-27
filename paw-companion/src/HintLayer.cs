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

// Companion-mode hotspot hint support for JadeCursorPaw:
// - PawCursors hides / restores the 17 system cursor slots (mouse theme suppressed while hint is on)
// - PawHintOverlay draws the hint marker (laser dot ring or widget sprite) in a click-through layered window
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

internal sealed class PawHintOverlay : Form
{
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
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header info, uint usage, out IntPtr pixels, IntPtr file, int offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr target, ref Point topLeft, ref Size size, IntPtr dc, ref Point source, uint key, ref Blend blend, uint mode);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr hdc, int x, int y);

    static readonly Dictionary<string, Bitmap> sprites = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
    static readonly string[] ShapeIds = { "star-a", "star-b", "star-c", "star-d", "wand-a", "wand-b", "wand-c", "wand-d" };
    static readonly string[] ShapeRes = { "hint_star_0.png", "hint_star_1.png", "hint_star_2.png", "hint_star_3.png", "hint_wand_0.png", "hint_wand_1.png", "hint_wand_2.png", "hint_wand_3.png" };

    IntPtr dc, dib, dibPixels, prevObj;
    int bufW, bufH;
    Bitmap bmp;
    Graphics bmpG;
    bool currentHide, affinityApplied;
    Color outline = Color.FromArgb(255, 59, 48), fill = Color.White;
    double lastBgAt = -10;
    Point lastBgPos;

    public PawHintOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(-20000, -20000, 1, 1);
        AutoScaleMode = AutoScaleMode.None;
        Text = "JadeCursorPawHint";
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
    void EnsureSurface(int w, int h)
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
    unsafe void ClearSurface()
    {
        if (dibPixels == IntPtr.Zero || bufW <= 0 || bufH <= 0) return;
        int total = bufW * bufH;
        long* p = (long*)dibPixels;
        int quads = total >> 1;
        while (quads-- > 0) *p++ = 0;
        if ((total & 1) != 0) *(int*)p = 0;
    }
    void ReleaseSurface()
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
    public void RaiseTop()
    {
        if (IsHandleCreated) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    }

    static Bitmap SpriteFor(string shape)
    {
        Bitmap b;
        if (sprites.TryGetValue(shape ?? "", out b)) return b;
        string res = null;
        for (int i = 0; i < ShapeIds.Length; i++) if (string.Equals(ShapeIds[i], shape, StringComparison.OrdinalIgnoreCase)) { res = ShapeRes[i]; break; }
        if (res == null) { sprites[shape ?? ""] = null; return null; }
        try
        {
            using (var s = typeof(PawHintOverlay).Assembly.GetManifestResourceStream(res))
            {
                if (s == null) { sprites[shape ?? ""] = null; return null; }
                b = new Bitmap(s);
            }
        }
        catch { b = null; }
        sprites[shape ?? ""] = b;
        return b;
    }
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

    public void Step(Point cursor, double time, float dpi, string colorMode, string outlineHex, string fillHex, string shape, string style, bool hideFromCapture)
    {
        if (!IsHandleCreated) CreateHandle();
        if (!affinityApplied || currentHide != hideFromCapture) SetCaptureHide(hideFromCapture);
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
        else { outline = Color.FromArgb(255, 59, 48); fill = Color.White; }

        string eff = (String.IsNullOrEmpty(shape) || shape == "default") ? (style == "wand" ? "wand-d" : "ring") : shape;
        float d = Math.Max(1f, dpi);
        int box = (int)Math.Round(112 * d);
        int ox = cursor.X - box / 2, oy = cursor.Y - box / 2;
        EnsureSurface(box, box);
        ClearSurface();
        float cx = box / 2f, cy = box / 2f;
        Bitmap sp = SpriteFor(eff);
        if (sp != null)
        {
            float sz = 58f * d;
            float left = cx - 0.30f * sz, top = cy - 0.30f * sz;
            using (var ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                bmpG.DrawImage(sp, Rectangle.Round(new RectangleF(left, top, sz, sz)), 0, 0, sp.Width, sp.Height, GraphicsUnit.Pixel, ia);
            }
        }
        else
        {
            float k = d * 0.9f;
            float r = 5.8f * k;
            using (var halo = new Pen(Color.FromArgb(40, outline), 5.2f * k)) bmpG.DrawEllipse(halo, cx - r, cy - r, r * 2, r * 2);
            using (var fb = new SolidBrush(Color.FromArgb(240, fill))) bmpG.FillEllipse(fb, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(Color.FromArgb(250, outline), 2.1f * k)) bmpG.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
        }
        var origin = new Point(ox, oy);
        var size = new Size(box, box);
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
