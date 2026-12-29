using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JadeUi
{
    // Shared "liquid glass" UI kit for 光标管家 (tray app) and 安装向导 (setup wizard).
    // Design units are 96-dpi pixels; Ui.S scales them from the real system DPI so the UI stays crisp at 150%.
    public static class Ui
    {
        public static float S = 1f;
        public static readonly Color TextHi = Color.FromArgb(244, 246, 250);
        public static readonly Color TextMid = Color.FromArgb(170, 181, 198);
        public static readonly Color TextLo = Color.FromArgb(122, 134, 152);
        public static readonly Color Accent = Color.FromArgb(74, 222, 128);
        public static readonly Color Accent2 = Color.FromArgb(45, 212, 191);
        public static readonly Color AccentText = Color.FromArgb(6, 37, 28);
        public static readonly Color Sky = Color.FromArgb(56, 189, 248);
        public static readonly Color Amber = Color.FromArgb(245, 158, 11);
        public static readonly Color Danger = Color.FromArgb(248, 113, 113);
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        public static void InitDpi()
        {
            try { SetProcessDPIAware(); } catch { }
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) S = g.DpiX / 96f; } catch { S = 1f; }
            if (S < 0.5f || S > 4f) S = 1f;
        }
        public static float P(float v) { return v * S; }
        public static int Pi(float v) { return (int)Math.Round(v * S); }
        public static RectangleF R(float x, float y, float w, float h) { return new RectangleF(x * S, y * S, w * S, h * S); }
        public static Point Pt(float x, float y) { return new Point(Pi(x), Pi(y)); }
        public static Rectangle Ri(float x, float y, float w, float h) { return new Rectangle((int)Math.Round(x * S), (int)Math.Round(y * S), (int)Math.Round(w * S), (int)Math.Round(h * S)); }

        public static Font F(float pt, bool bold) { return F(pt, bold ? FontStyle.Bold : FontStyle.Regular); }
        public static Font F(float pt, FontStyle st)
        {
            string key = pt.ToString("0.##") + "/" + ((int)st);
            Font f;
            if (!fonts.TryGetValue(key, out f))
            {
                f = new Font("Microsoft YaHei", pt, st, GraphicsUnit.Point);
                fonts[key] = f;
            }
            return f;
        }
        public static void SetupGfx(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        // ---------- shapes ----------
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            float d = rad * 2f;
            var p = new GraphicsPath();
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
        public static void FillRound(Graphics g, RectangleF r, Color c, float rad)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }
        public static void StrokeRound(Graphics g, RectangleF r, Color c, float rad, float width)
        {
            using (var p = Round(r, rad)) using (var pen = new Pen(c, width)) g.DrawPath(pen, p);
        }
        // translucent white glass card
        public static void Glass(Graphics g, RectangleF r, float rad, int alpha, bool hover, bool disabled)
        {
            int a = disabled ? Math.Max(6, alpha - 6) : (hover ? alpha + 12 : alpha);
            FillRound(g, r, Color.FromArgb(a, 255, 255, 255), rad);
            StrokeRound(g, r, Color.FromArgb(Math.Min(255, a + 14), 255, 255, 255), rad, Math.Max(1f, S));
        }
        static void Glow(Graphics g, float cx, float cy, float d, Color c)
        {
            var r = new RectangleF(cx - d / 2f, cy - d / 2f, d, d);
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(r);
                using (var pg = new PathGradientBrush(p))
                {
                    pg.CenterColor = c;
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, c.R, c.G, c.B) };
                    g.FillPath(pg, p);
                }
            }
        }
        public static void Backdrop(Graphics g, int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, w + 1, h + 1), Color.FromArgb(15, 21, 38), Color.FromArgb(9, 15, 24), 38f))
                g.FillRectangle(b, 0, 0, w, h);
            Glow(g, w * 0.10f, h * -0.02f, w * 0.62f, Color.FromArgb(70, 52, 211, 153));
            Glow(g, w * 0.98f, h * 0.28f, w * 0.62f, Color.FromArgb(60, 56, 189, 248));
            Glow(g, w * 0.32f, h * 1.08f, w * 0.66f, Color.FromArgb(46, 245, 158, 11));
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, 1, (int)(h * 0.42f) + 1), Color.FromArgb(22, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                g.FillRectangle(b, 0, 0, w, h * 0.42f);
        }

        // ---------- text ----------
        public static void Text(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x * S, y * S);
        }
        public static void Text(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment al)
        {
            Text(g, s, f, c, r, al, StringAlignment.Center, false);
        }
        public static void Text(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment al, StringAlignment ln, bool wrap)
        {
            using (var sf = new StringFormat())
            using (var b = new SolidBrush(c))
            {
                sf.Alignment = al;
                sf.LineAlignment = ln;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = wrap ? 0 : StringFormatFlags.NoWrap;
                if (!wrap) sf.FormatFlags |= StringFormatFlags.NoClip;
                g.DrawString(s, f, b, r, sf);
            }
        }
        public static SizeF Measure(Graphics g, string s, Font f)
        {
            return g.MeasureString(s, f);
        }
        // small pill tag (e.g. "系统方案" / "使用中")
        public static void Chip(Graphics g, string s, Font f, float x, float y, Color bg, Color fg)
        {
            var sz = g.MeasureString(s, f);
            float w = sz.Width + 14 * S, h = sz.Height + 2 * S;
            var r = new RectangleF(x, y, w, h);
            FillRound(g, r, bg, h / 2f);
            Text(g, s, f, fg, r, StringAlignment.Center);
        }
        // chip width in design units (keeps sibling chips from crowding)
        public static float ChipW(Graphics g, string s, Font f) { return (g.MeasureString(s, f).Width + 14 * S) / S; }

        // Paint the owning GlassForm's backdrop translated into a child control's coordinates
        // (used as opaque OnPaintBackground so controls never rely on fragile pseudo-transparency).
        public static void PaintBackdropFor(Control c, Graphics g)
        {
            SetupGfx(g);
            var f = c.FindForm();
            if (f == null) { g.Clear(Color.FromArgb(12, 17, 30)); return; }
            try
            {
                Point po = f.PointToScreen(Point.Empty);
                Point pc = c.PointToScreen(Point.Empty);
                int dx = pc.X - po.X, dy = pc.Y - po.Y;
                g.TranslateTransform(-dx, -dy);
                Backdrop(g, f.Width, f.Height);
                var card = c.Parent as GlassCard;
                if (card != null)
                {
                    Point pk = card.PointToScreen(Point.Empty);
                    float kx = pk.X - po.X, ky = pk.Y - po.Y;
                    var cr = new RectangleF(kx + 0.5f, ky + 0.5f, card.Width - 1f, card.Height - 1f);
                    Glass(g, cr, P(18), card.Alpha, false, false);
                }
                g.TranslateTransform(dx, dy);
            }
            catch { g.Clear(Color.FromArgb(12, 17, 30)); }
        }

        // ---------- cursor preview ----------
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadImage(IntPtr hinst, string name, uint type, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon, int cx, int cy, int istep, IntPtr hbr, uint flags);
        public static Bitmap LoadCursorBitmap(string path, int size)
        {
            if (string.IsNullOrEmpty(path) || size <= 0) return null;
            try
            {
                if (!File.Exists(path)) return null;
                IntPtr h = LoadImage(IntPtr.Zero, path, 2 /*IMAGE_CURSOR*/, size, size, 0x10 /*LR_LOADFROMFILE*/);
                if (h == IntPtr.Zero) return null;
                try
                {
                    var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.Transparent);
                        IntPtr hdc = g.GetHdc();
                        try { DrawIconEx(hdc, 0, 0, h, size, size, 0, IntPtr.Zero, 3 /*DI_NORMAL*/); }
                        finally { g.ReleaseHdc(hdc); }
                        g.Flush();
                    }
                    return bmp;
                }
                finally { DestroyCursor(h); }
            }
            catch { return null; }
        }
    }

    // Borderless rounded dark-glass form with native drop shadow and drag helper.
    public class GlassForm : Form
    {
        protected int corner = 20;
        protected bool toolWindow = false;
        public GlassForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(12, 17, 30);
            ShowInTaskbar = false;
            KeyPreview = true;
            Font = Ui.F(9f, false);
        }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
                if (toolWindow) cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW
                return cp;
            }
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegionShape();
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            UpdateRegionShape();
        }
        void UpdateRegionShape()
        {
            if (Width <= 0 || Height <= 0) return;
            using (var p = Ui.Round(new RectangleF(0, 0, Width, Height), Ui.P(corner)))
            {
                var old = Region;
                Region = new Region(p);
                if (old != null) old.Dispose();
            }
        }
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        protected void BeginDrag()
        {
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Ui.SetupGfx(e.Graphics);
            Ui.Backdrop(e.Graphics, Width, Height);
        }
        protected void PaintGlass(Graphics g)
        {
            Ui.SetupGfx(g);
        }
    }

    // Translucent glass section card that can host child controls (their backdrops include the card glass).
    public class GlassCard : Control
    {
        public int Alpha = 14;
        public Action<Graphics> PaintContent;
        public GlassCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            TabStop = false;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Ui.Glass(g, r, Ui.P(18), Alpha, false, false);
            if (PaintContent != null) PaintContent(g);
        }
    }

    // Flat translucent button: Primary (jade gradient) / Ghost / Danger / Link.
    public class GlassButton : Control
    {
        public enum Kinds { Primary, Ghost, Danger, Link }
        public Kinds Kind = Kinds.Ghost;
        public bool Pill = false;
        bool hover, press;
        public GlassButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
            AccessibleRole = AccessibleRole.PushButton;
        }
        protected override void OnTextChanged(EventArgs e) { AccessibleName = Text; base.OnTextChanged(e); }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; press = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { press = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { press = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            bool en = Enabled;
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float rad = Pill ? r.Height / 2f : Ui.P(11);
            Font f = Ui.F(9.5f, Kind == Kinds.Primary);
            bool down = press && en;
            if (Kind == Kinds.Primary)
            {
                Color c1 = en ? (hover ? Color.FromArgb(110, 231, 183) : Color.FromArgb(52, 211, 153)) : Color.FromArgb(70, 110, 105);
                Color c2 = en ? (hover ? Color.FromArgb(103, 232, 249) : Color.FromArgb(45, 212, 191)) : Color.FromArgb(64, 100, 110);
                if (down) { c1 = Color.FromArgb(34, 197, 140); c2 = Color.FromArgb(32, 190, 180); }
                using (var p = Ui.Round(r, rad))
                using (var b = new LinearGradientBrush(new RectangleF(0, 0, Math.Max(2f, Width), Math.Max(2f, Height)), c1, c2, 0f))
                    g.FillPath(b, p);
                Ui.Text(g, Text, f, en ? Ui.AccentText : Color.FromArgb(200, 215, 220), new RectangleF(0, 0, Width, Height), StringAlignment.Center);
            }
            else if (Kind == Kinds.Danger)
            {
                int a = en ? (hover ? 84 : 46) : 22;
                Ui.FillRound(g, r, Color.FromArgb(a, 248, 113, 113), rad);
                Ui.StrokeRound(g, r, Color.FromArgb(en ? 130 : 60, 248, 113, 113), rad, Math.Max(1f, Ui.S));
                Ui.Text(g, Text, f, en ? Color.FromArgb(254, 202, 202) : Color.FromArgb(150, 150, 150), new RectangleF(0, 0, Width, Height), StringAlignment.Center);
            }
            else if (Kind == Kinds.Link)
            {
                Ui.Text(g, Text, f, en ? (hover ? Color.FromArgb(134, 239, 172) : Ui.Accent) : Ui.TextLo, new RectangleF(0, 0, Width, Height), StringAlignment.Center);
            }
            else
            {
                Ui.Glass(g, r, rad, 18, hover && en, !en);
                Ui.Text(g, Text, f, en ? Ui.TextHi : Ui.TextLo, new RectangleF(0, 0, Width, Height), StringAlignment.Center);
            }
        }
    }

    // Pill toggle switch with label text and a small slide animation.
    public class GlassToggle : Control
    {
        bool on; float anim; bool hover;
        Timer tm;
        public event EventHandler CheckedChanged;
        public GlassToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
            AccessibleRole = AccessibleRole.CheckButton;
            tm = new Timer();
            tm.Interval = 15;
            tm.Tick += delegate
            {
                float target = on ? 1f : 0f;
                float d = target - anim;
                if (Math.Abs(d) < 0.04f) { anim = target; tm.Stop(); }
                else anim += d * 0.35f;
                Invalidate();
            };
        }
        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                tm.Start();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }
        public void SetCheckedSilent(bool v) { on = v; anim = v ? 1f : 0f; Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { AccessibleName = Text; base.OnTextChanged(e); }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) Checked = !on;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            bool en = Enabled;
            string label = Text ?? "";
            Font lf = Ui.F(10f, false);
            // label + switch directly after the text (no long empty gap)
            float sw = Ui.P(46), sh = Ui.P(24);
            float lw = label.Length > 0 ? g.MeasureString(label, lf).Width : 0f;
            float swX = label.Length > 0 ? lw + Ui.P(10) : Width - sw - Ui.P(2);
            if (swX + sw + Ui.P(2) > Width) swX = Math.Max(0f, Width - sw - Ui.P(2));
            Ui.Text(g, label, lf, en ? Ui.TextHi : Ui.TextLo, new RectangleF(0, 0, Math.Max(1f, swX - Ui.P(6)), Height), StringAlignment.Near);
            var r = new RectangleF(swX, (Height - sh) / 2f, sw, sh);
            Color track = Color.FromArgb(en ? 34 : 20, 255, 255, 255);
            if (en)
            {
                if (on)
                {
                    Color c1 = Color.FromArgb(52, 211, 153), c2 = Color.FromArgb(45, 212, 191);
                    using (var p = Ui.Round(r, sh / 2f))
                    using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y, Math.Max(2f, r.Width), Math.Max(2f, r.Height)), c1, c2, 0f))
                        g.FillPath(b, p);
                }
                else
                {
                    Ui.FillRound(g, r, Color.FromArgb(hover ? 44 : 30, 255, 255, 255), sh / 2f);
                    Ui.StrokeRound(g, r, Color.FromArgb(52, 255, 255, 255), sh / 2f, Math.Max(1f, Ui.S));
                }
            }
            else Ui.FillRound(g, r, track, sh / 2f);
            float kd = sh - Ui.P(6);
            float kx = r.X + Ui.P(3) + anim * (sw - kd - Ui.P(6));
            var knob = new RectangleF(kx, r.Y + Ui.P(3), kd, kd);
            using (var b = new SolidBrush(en ? Color.White : Color.FromArgb(150, 160, 170))) g.FillEllipse(b, knob);
            if (on && en)
                Ui.StrokeRound(g, new RectangleF(knob.X, knob.Y, knob.Width, knob.Height), Color.FromArgb(90, 6, 60, 45), kd / 2f, Math.Max(1f, Ui.S));
        }
    }

    // Cat coat swatches (built-in black/orange + CatCursor-Lite's 6 extra coats).
    public class GlassCoatPicker : Control
    {
        public static readonly string[] Keys = { "black", "orange", "calico", "ragdoll", "tabby", "siamese", "abyssinian", "blue" };
        public static readonly string[] Names = { "黑猫", "橘猫", "三花", "布偶", "狸花", "暹罗", "阿比", "蓝咪" };
        static readonly string[][] Tones = {
            new string[] { "#161815", "#414141", "#EAB73C" },
            new string[] { "#EE8E35", "#C55F14", "#FFF3D6" },
            new string[] { "#FFF4DF", "#ED9038", "#363138" },
            new string[] { "#FFF7EB", "#B99888", "#78D4FF" },
            new string[] { "#A38569", "#523B32", "#F2DDBB" },
            new string[] { "#EFCF9F", "#433439", "#7BDAFA" },
            new string[] { "#C4622D", "#783221", "#FFBC70" },
            new string[] { "#667C99", "#384B69", "#FFCA54" }
        };
        int selected, hoverIndex = -1;
        public event EventHandler SelectedChanged;
        public GlassCoatPicker()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
            AccessibleRole = AccessibleRole.ComboBox;
            AccessibleName = "毛色";
        }
        public string SelectedKey
        {
            get { return Keys[Math.Max(0, Math.Min(Keys.Length - 1, selected))]; }
            set
            {
                int idx = Array.IndexOf(Keys, (value ?? "").ToLowerInvariant());
                if (idx < 0) idx = 0;
                if (idx == selected) return;
                selected = idx; Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
        }
        public void SetSelectedSilent(string key)
        {
            int idx = Array.IndexOf(Keys, (key ?? "").ToLowerInvariant());
            selected = idx < 0 ? 0 : idx; Invalidate();
        }
        public static string LabelFor(string key)
        {
            int idx = Array.IndexOf(Keys, (key ?? "").ToLowerInvariant());
            return idx < 0 ? Names[0] : Names[idx];
        }
        int IndexAt(int x)
        {
            float gap = Ui.P(4), cell = (Width - gap * (Keys.Length - 1)) / Keys.Length;
            if (cell <= 1f) return 0;
            return Math.Max(0, Math.Min(Keys.Length - 1, (int)(x / (cell + gap))));
        }
        protected override void OnMouseMove(MouseEventArgs e) { int hi = IndexAt(e.X); if (hi != hoverIndex) { hoverIndex = hi; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) SelectedKey = Keys[IndexAt(e.X)];
        }
        static Color Hex(string h) { return ColorTranslator.FromHtml(h); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            float gap = Ui.P(4), cell = (Width - gap * (Keys.Length - 1)) / Keys.Length;
            float rad = Math.Min(cell * 0.5f - Ui.P(1), Ui.P(10));
            for (int i = 0; i < Keys.Length; i++)
            {
                float cx = i * (cell + gap) + cell * 0.5f, cy = Height * 0.5f;
                var circle = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);
                var t = Tones[i];
                Color baseC = Hex(t[0]), acc = Hex(t[1]);
                using (var b = new SolidBrush(baseC)) g.FillEllipse(b, circle);
                using (var clip = new GraphicsPath())
                {
                    clip.AddEllipse(circle);
                    var oldClip = g.Clip;
                    g.SetClip(clip, CombineMode.Intersect);
                    using (var ba = new SolidBrush(acc))
                    {
                        if (Keys[i] == "calico")
                        {
                            g.FillEllipse(ba, cx - rad * 0.15f, cy - rad * 1.05f, rad * 1.35f, rad * 1.25f);
                            using (var b2 = new SolidBrush(Hex(t[2]))) g.FillEllipse(b2, cx - rad * 1.1f, cy + rad * 0.05f, rad * 1.1f, rad * 1.05f);
                        }
                        else if (Keys[i] == "ragdoll")
                        {
                            g.FillEllipse(ba, cx - rad * 0.95f, cy - rad * 0.95f, rad * 0.8f, rad * 0.8f);
                            g.FillEllipse(ba, cx + rad * 0.15f, cy - rad * 0.95f, rad * 0.8f, rad * 0.8f);
                        }
                        else if (Keys[i] == "siamese")
                        {
                            g.FillEllipse(ba, cx - rad * 0.75f, cy - rad * 0.2f, rad * 1.5f, rad * 1.35f);
                        }
                        else if (Keys[i] == "tabby" || Keys[i] == "abyssinian" || Keys[i] == "orange")
                        {
                            using (var pen = new Pen(acc, Math.Max(1.3f, Ui.P(1.6f)) * Ui.S * 0.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            {
                                g.DrawLine(pen, cx - rad * 0.45f, cy - rad * 0.55f, cx - rad * 0.15f, cy - rad * 0.15f);
                                g.DrawLine(pen, cx + rad * 0.05f, cy - rad * 0.65f, cx + rad * 0.35f, cy - rad * 0.2f);
                            }
                        }
                        else if (Keys[i] == "blue")
                        {
                            g.FillEllipse(ba, cx - rad, cy - rad * 0.9f, rad * 2f, rad * 0.8f);
                        }
                    }
                    g.Clip = oldClip;
                }
                using (var rim = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1f, Ui.S))) g.DrawEllipse(rim, circle);
                if (i == selected)
                {
                    using (var ring = new Pen(Ui.Accent, Math.Max(1.7f, Ui.P(2f))))
                        g.DrawEllipse(ring, cx - rad - Ui.P(2.2f), cy - rad - Ui.P(2.2f), (rad + Ui.P(2.2f)) * 2, (rad + Ui.P(2.2f)) * 2);
                }
                else if (i == hoverIndex)
                {
                    using (var ring = new Pen(Color.FromArgb(140, 255, 255, 255), Math.Max(1.2f, Ui.S))) g.DrawEllipse(ring, circle);
                }
            }
        }
    }

    // 15-step size slider (32..256 px) with tick dots, key labels and a glowing thumb.
    public class GlassSlider : Control
    {
        public static readonly int[] Sizes = { 32, 48, 64, 80, 96, 112, 128, 144, 160, 176, 192, 208, 224, 240, 256 };
        static readonly Dictionary<int, string> KeyNames = new Dictionary<int, string> { { 32, "原始" }, { 64, "小" }, { 96, "中" }, { 128, "大" } };
        int index = 4;
        bool dragging; bool hover;
        public event EventHandler ValueChanged;
        public GlassSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
            AccessibleRole = AccessibleRole.Slider;
            AccessibleName = "光标大小";
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        public int Index
        {
            get { return index; }
            set
            {
                int v = Math.Max(0, Math.Min(Sizes.Length - 1, value));
                if (v == index) return;
                index = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }
        public int Pixels { get { return Sizes[index]; } }
        public void SetIndexSilent(int value)
        {
            index = Math.Max(0, Math.Min(Sizes.Length - 1, value));
            Invalidate();
        }
        public static int IndexOfPixels(int px)
        {
            int best = 0, bd = int.MaxValue;
            for (int i = 0; i < Sizes.Length; i++)
            {
                int d = Math.Abs(Sizes[i] - px);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
        float Pad { get { return Ui.P(14); } }
        float TrackY { get { return Ui.P(22); } }
        float TrackH { get { return Ui.P(8); } }
        int IndexAt(int x)
        {
            float w = Math.Max(1f, Width - Pad * 2);
            float t = (x - Pad) / w;
            return Math.Max(0, Math.Min(Sizes.Length - 1, (int)Math.Round(t * (Sizes.Length - 1))));
        }
        protected override void OnMouseEnter(EventArgs e) { Focus(); hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                Index = IndexAt(e.X);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) Index = IndexAt(e.X);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
            Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // wheel intentionally ignored: size slider is drag-only
        }
        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right) return true;
            return base.IsInputKey(keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) Index = index - 1;
            else if (e.KeyCode == Keys.Right) Index = index + 1;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            float pad = Pad, x0 = pad, x1 = Width - pad;
            float ty = TrackY, th = TrackH;
            var track = new RectangleF(x0, ty, x1 - x0, th);
            Ui.FillRound(g, track, Color.FromArgb(34, 255, 255, 255), th / 2f);
            Ui.StrokeRound(g, track, Color.FromArgb(30, 255, 255, 255), th / 2f, Math.Max(1f, Ui.S));
            float frac = index / (float)(Sizes.Length - 1);
            float tx = x0 + frac * (x1 - x0);
            if (frac > 0.001f)
            {
                var fill = new RectangleF(x0, ty, Math.Max(th, tx - x0), th);
                using (var p = Ui.Round(fill, th / 2f))
                using (var b = new LinearGradientBrush(new RectangleF(x0, ty, Math.Max(2f, x1 - x0), Math.Max(2f, th)), Color.FromArgb(52, 211, 153), Color.FromArgb(45, 212, 191), 0f))
                    g.FillPath(b, p);
            }
            // tick dots
            using (var tb = new SolidBrush(Color.FromArgb(110, 255, 255, 255)))
            {
                for (int i = 0; i < Sizes.Length; i++)
                {
                    float txk = x0 + i / (float)(Sizes.Length - 1) * (x1 - x0);
                    float d = (i == index) ? Ui.P(0) : Ui.P(3);
                    if (d <= 0) continue;
                    g.FillEllipse(tb, txk - d / 2f, ty + th / 2f - d / 2f, d, d);
                }
            }
            // labels under key stops
            foreach (var kv in KeyNames)
            {
                int i = Array.IndexOf(Sizes, kv.Key);
                float txk = x0 + i / (float)(Sizes.Length - 1) * (x1 - x0);
                Color c = (i == index) ? Ui.Accent : Ui.TextLo;
                var lr = new RectangleF(txk - Ui.P(24), ty + th + Ui.P(10), Ui.P(48), Ui.P(18));
                Ui.Text(g, kv.Value, Ui.F(9f, i == index), c, lr, StringAlignment.Center);
            }
            // thumb
            float kd = Ui.P(20) + ((hover || dragging) ? Ui.P(2) : 0);
            var glow = new RectangleF(tx - kd * 0.95f, ty + th / 2f - kd * 0.95f, kd * 1.9f, kd * 1.9f);
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(glow);
                using (var pg = new PathGradientBrush(p))
                {
                    pg.CenterColor = Color.FromArgb(120, 52, 211, 153);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, 52, 211, 153) };
                    g.FillPath(pg, p);
                }
            }
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, tx - kd / 2f, ty + th / 2f - kd / 2f, kd, kd);
            Ui.StrokeRound(g, new RectangleF(tx - kd / 2f, ty + th / 2f - kd / 2f, kd, kd), Color.FromArgb(60, 15, 118, 110), kd / 2f, Math.Max(1f, Ui.S));
        }
    }

    // Segmented capsule tabs (e.g. 鼠标主题 | 光标替身)
    public class GlassTabs : Control
    {
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        string[] items = new string[0];
        int selected; int hoverIndex = -1;
        public event EventHandler SelectedChanged;
        public GlassTabs()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
        }
        public string[] Items { get { return items; } set { items = value ?? new string[0]; Invalidate(); } }
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = items.Length == 0 ? 0 : Math.Max(0, Math.Min(items.Length - 1, value));
                if (v == selected) return;
                selected = v; Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
        }
        public void SetSelectedSilent(int v) { selected = items.Length == 0 ? 0 : Math.Max(0, Math.Min(items.Length - 1, v)); Invalidate(); }
        int IndexAt(int x)
        {
            if (items.Length == 0) return 0;
            float w = Width / (float)items.Length;
            int i = (int)(x / w);
            return Math.Max(0, Math.Min(items.Length - 1, i));
        }
        protected override void OnMouseMove(MouseEventArgs e) { int hi = IndexAt(e.X); if (hi != hoverIndex) { hoverIndex = hi; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) SelectedIndex = IndexAt(e.X);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float rad = r.Height / 2f;
            Ui.FillRound(g, r, Color.FromArgb(26, 255, 255, 255), rad);
            Ui.StrokeRound(g, r, Color.FromArgb(46, 255, 255, 255), rad, Math.Max(1f, Ui.S));
            if (items.Length == 0) return;
            float segW = r.Width / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                var sr = new RectangleF(r.X + i * segW + Ui.P(2), r.Y + Ui.P(2), segW - Ui.P(4), r.Height - Ui.P(4));
                float srad = sr.Height / 2f;
                bool sel = (i == selected);
                if (sel)
                {
                    using (var p = Ui.Round(sr, srad))
                    using (var b = new LinearGradientBrush(new RectangleF(sr.X, sr.Y, Math.Max(2f, sr.Width), Math.Max(2f, sr.Height)), Color.FromArgb(52, 211, 153), Color.FromArgb(45, 212, 191), 0f))
                        g.FillPath(b, p);
                    Ui.Text(g, items[i], Ui.F(9.8f, true), Ui.AccentText, sr, StringAlignment.Center);
                }
                else
                {
                    if (i == hoverIndex) Ui.FillRound(g, sr, Color.FromArgb(26, 255, 255, 255), srad);
                    Ui.Text(g, items[i], Ui.F(9.8f, false), i == hoverIndex ? Color.White : Ui.TextMid, sr, StringAlignment.Center);
                }
            }
        }
    }

    // Segmented chips (e.g. 替换光标 | 跟随光标, 关 | 自动 | 常开)
    public class GlassSegmented : Control
    {
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        string[] items = new string[0];
        int selected; int hoverIndex = -1;
        public event EventHandler SelectedChanged;
        public GlassSegmented()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
        }
        public string[] Items { get { return items; } set { items = value ?? new string[0]; Invalidate(); } }
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = items.Length == 0 ? 0 : Math.Max(0, Math.Min(items.Length - 1, value));
                if (v == selected) return;
                selected = v; Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
        }
        public void SetSelectedSilent(int v) { selected = items.Length == 0 ? 0 : Math.Max(0, Math.Min(items.Length - 1, v)); Invalidate(); }
        int IndexAt(int x)
        {
            if (items.Length == 0) return 0;
            float gap = Ui.P(8);
            float segW = (Width - gap * (items.Length - 1)) / items.Length;
            if (segW <= 1f) return 0;
            int i = (int)(x / (segW + gap));
            return Math.Max(0, Math.Min(items.Length - 1, i));
        }
        protected override void OnMouseMove(MouseEventArgs e) { int hi = IndexAt(e.X); if (hi != hoverIndex) { hoverIndex = hi; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) SelectedIndex = IndexAt(e.X);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            if (items.Length == 0) return;
            float gap = Ui.P(8);
            float segW = (Width - gap * (items.Length - 1)) / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                var sr = new RectangleF(i * (segW + gap), 0.5f, segW, Height - 1f);
                float rad = Math.Min(Ui.P(11), sr.Height / 2f);
                if (i == selected)
                {
                    Ui.FillRound(g, sr, Color.FromArgb(48, 52, 211, 153), rad);
                    Ui.StrokeRound(g, sr, Color.FromArgb(165, 52, 211, 153), rad, Math.Max(1f, Ui.S));
                    Ui.Text(g, items[i], Ui.F(9.8f, true), Color.FromArgb(209, 250, 229), sr, StringAlignment.Center);
                }
                else
                {
                    if (i == hoverIndex) Ui.FillRound(g, sr, Color.FromArgb(26, 255, 255, 255), rad);
                    Ui.StrokeRound(g, sr, Color.FromArgb(42, 255, 255, 255), rad, Math.Max(1f, Ui.S));
                    Ui.Text(g, items[i], Ui.F(9.8f, false), i == hoverIndex ? Color.White : Ui.TextMid, sr, StringAlignment.Center);
                }
            }
        }
    }

    // Continuous range slider with min/max/step and a numeric readout on the right.
    public class GlassRangeSlider : Control
    {
        int min = 50, max = 200, step = 5, value = 100;
        string suffix = "%";
        bool dragging, hover;
        public event EventHandler ValueChanged;
        public string AccessibleNameText;
        public GlassRangeSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
            AccessibleRole = AccessibleRole.Slider;
        }
        public int Min { get { return min; } set { min = value; Invalidate(); } }
        public int Max { get { return max; } set { max = value; Invalidate(); } }
        public int Step { get { return step; } set { step = Math.Max(1, value); Invalidate(); } }
        public string Suffix { get { return suffix; } set { suffix = value ?? ""; Invalidate(); } }
        int Snap(int v)
        {
            if (max < min) return min;
            v = Math.Max(min, Math.Min(max, v));
            if (step > 0) { int n = (int)Math.Round((v - min) / (double)step); v = min + n * step; }
            return Math.Max(min, Math.Min(max, v));
        }
        public int Value
        {
            get { return value; }
            set
            {
                int v = Snap(value);
                if (v == this.value) return;
                this.value = v; Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }
        public void SetValueSilent(int v) { value = Snap(v); Invalidate(); }
        float PadL { get { return Ui.P(12); } }
        float PadR { get { return Ui.P(66); } }
        int ValueAt(int x)
        {
            float x0 = PadL, x1 = Math.Max(x0 + 1f, Width - PadR);
            float t = Math.Max(0f, Math.Min(1f, (x - x0) / (x1 - x0)));
            return Snap(min + (int)Math.Round(t * (max - min)));
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { dragging = true; Value = ValueAt(e.X); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) Value = ValueAt(e.X);
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragging = false; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // wheel intentionally ignored: scale slider is drag-only
        }
        protected override bool IsInputKey(Keys keyData) { if (keyData == Keys.Left || keyData == Keys.Right) return true; return base.IsInputKey(keyData); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) Value = value - step;
            else if (e.KeyCode == Keys.Right) Value = value + step;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            float x0 = PadL, x1 = Math.Max(x0 + 2f, Width - PadR);
            float th = Ui.P(8);
            float ty = Height / 2f - th / 2f;
            var track = new RectangleF(x0, ty, x1 - x0, th);
            Ui.FillRound(g, track, Color.FromArgb(34, 255, 255, 255), th / 2f);
            Ui.StrokeRound(g, track, Color.FromArgb(30, 255, 255, 255), th / 2f, Math.Max(1f, Ui.S));
            float frac = max > min ? (value - min) / (float)(max - min) : 0f;
            float tx = x0 + frac * (x1 - x0);
            if (frac > 0.001f)
            {
                var fill = new RectangleF(x0, ty, Math.Max(th, tx - x0), th);
                using (var p = Ui.Round(fill, th / 2f))
                using (var b = new LinearGradientBrush(new RectangleF(x0, ty, Math.Max(2f, x1 - x0), Math.Max(2f, th)), Color.FromArgb(52, 211, 153), Color.FromArgb(45, 212, 191), 0f))
                    g.FillPath(b, p);
            }
            float kd = Ui.P(20) + ((hover || dragging) ? Ui.P(2) : 0);
            var glow = new RectangleF(tx - kd * 0.95f, ty + th / 2f - kd * 0.95f, kd * 1.9f, kd * 1.9f);
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(glow);
                using (var pg = new PathGradientBrush(p))
                {
                    pg.CenterColor = Color.FromArgb(120, 52, 211, 153);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, 52, 211, 153) };
                    g.FillPath(pg, p);
                }
            }
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, tx - kd / 2f, ty + th / 2f - kd / 2f, kd, kd);
            Ui.StrokeRound(g, new RectangleF(tx - kd / 2f, ty + th / 2f - kd / 2f, kd, kd), Color.FromArgb(60, 15, 118, 110), kd / 2f, Math.Max(1f, Ui.S));
            Ui.Text(g, value + suffix, Ui.F(10f, true), Ui.TextHi, new RectangleF(Width - PadR + Ui.P(10), 0, PadR - Ui.P(12), Height), StringAlignment.Far);
        }
    }

    // Transparent container (no background erase, parent's glass shows through).
    public class GlassPanel : Panel
    {
        public GlassPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
    }

    // Scrollable read-only multi-line log drawn in the same glass style.
    public class GlassLog : Control
    {
        readonly List<string> lines = new List<string>();
        int scroll;
        bool hover;
        public GlassLog()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        public void Clear() { lines.Clear(); scroll = 0; Invalidate(); }
        public void Append(string s)
        {
            if (s == null) return;
            lines.Add(s);
            scroll = 0;
            Invalidate();
        }
        public new string Text { get { return string.Join("\r\n", lines.ToArray()); } }
        protected override void OnMouseEnter(EventArgs e) { Focus(); hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int total = lines.Count;
            int visible = VisibleLines();
            int max = Math.Max(0, total - visible);
            scroll = Math.Max(0, Math.Min(max, scroll + (e.Delta > 0 ? -2 : 2)));
            Invalidate();
        }
        int LineH { get { return Ui.Pi(18); } }
        int VisibleLines() { return Math.Max(1, (Height - Ui.Pi(20)) / LineH); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            var r = new RectangleF(0, 0, Width, Height);
            Ui.FillRound(g, r, Color.FromArgb(120, 8, 12, 22), Ui.P(12));
            Ui.StrokeRound(g, r, Color.FromArgb(34, 255, 255, 255), Ui.P(12), Math.Max(1f, Ui.S));
            int vis = VisibleLines();
            int total = lines.Count;
            int max = Math.Max(0, total - vis);
            int start = max - Math.Min(max, scroll);
            g.SetClip(Ui.R(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2));
            for (int i = 0; i < vis; i++)
            {
                int li = start + i;
                if (li >= total) break;
                string s = lines[li];
                Color c = s.StartsWith("!") ? Color.FromArgb(253, 186, 116) : Ui.TextMid;
                if (s.StartsWith("!")) s = s.Substring(1);
                Ui.Text(g, s, Ui.F(9.2f, false), c, new RectangleF(Ui.P(12), Ui.P(8) + i * LineH, Width - Ui.P(24), LineH), StringAlignment.Near);
            }
            g.ResetClip();
            if (max > 0)
            {
                float sbH = Math.Max(Ui.P(24), (Height - Ui.P(12)) * vis / (float)total);
                float sbY = Ui.P(6) + (Height - Ui.P(12) - sbH) * (1f - scroll / (float)max);
                Ui.FillRound(g, new RectangleF(Width - Ui.P(7), sbY, Ui.P(3), sbH), Color.FromArgb(hover ? 120 : 70, 255, 255, 255), Ui.P(2));
            }
        }
    }
    // v4.5.0: uniform liquid-glass dialog used everywhere instead of the native MessageBox.
    public class GlassDialog : GlassForm
    {
        string title = "", message = "";
        GlassButton btnOk, btnCancel;
        int DW = 420, DH = 200;

        static bool ShowCore(IWin32Window owner, string title, string message, string okText, string cancelText)
        {
            using (var d = new GlassDialog())
            {
                d.title = string.IsNullOrEmpty(title) ? "光标管家" : title;
                d.message = message ?? "";
                d.Text = d.title;
                d.Build(okText ?? "确定", cancelText);
                d.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                return owner != null ? d.ShowDialog(owner) == DialogResult.OK : d.ShowDialog() == DialogResult.OK;
            }
        }
        public static void Info(string message) { ShowCore(null, null, message, "确定", null); }
        public static void Info(IWin32Window owner, string title, string message) { ShowCore(owner, title, message, "确定", null); }
        public static bool Confirm(IWin32Window owner, string message, string okText = "确定", string cancelText = "取消") { return ShowCore(owner, null, message, okText, cancelText); }

        void Build(string okText, string cancelText)
        {
            corner = 18;
            float textH;
            using (var bmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bmp))
            {
                textH = g.MeasureString(message, Ui.F(10.5f, false), DW - 44).Height;
            }
            DH = 52 + (int)Math.Ceiling(textH) + 14 + 58;
            if (DH < 150) DH = 150;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = ClientSize; MaximumSize = ClientSize;
            btnOk = new GlassButton();
            btnOk.Kind = GlassButton.Kinds.Primary;
            btnOk.Text = okText;
            btnOk.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnOk);
            if (cancelText != null)
            {
                btnCancel = new GlassButton();
                btnCancel.Kind = GlassButton.Kinds.Ghost;
                btnCancel.Text = cancelText;
                btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                Controls.Add(btnCancel);
            }
            int bw = 92, bh = 32, gap = 10, y = DH - bh - 16;
            btnOk.Bounds = Ui.Ri(DW - 20 - bw, y, bw, bh);
            if (btnCancel != null) btnCancel.Bounds = Ui.Ri(DW - 20 - bw - gap - bw, y, bw, bh);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            Ui.Text(g, title, Ui.F(14f, true), Color.White, Ui.R(22, 14, DW - 60, 30), StringAlignment.Near);
            Ui.Text(g, message, Ui.F(10.5f, false), Ui.TextHi, Ui.R(22, 54, DW - 44, DH - 54 - 56), StringAlignment.Near, StringAlignment.Near, true);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y < Ui.P(46)) BeginDrag();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { DialogResult = btnCancel != null ? DialogResult.Cancel : DialogResult.OK; Close(); }
            else if (e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; Close(); }
        }
    }

    // Scheme-aware hand cursor: WinForms' stock Cursors.Hand is an embedded legacy hand bitmap and
    // does NOT follow the user's cursor scheme; LoadCursor(NULL, IDC_HAND) does.
    public static class CursorThemed
    {
        [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);
        static Cursor hand;
        public static Cursor Hand
        {
            get
            {
                if (hand == null)
                {
                    try
                    {
                        IntPtr h = LoadCursor(IntPtr.Zero, new IntPtr(32649));
                        if (h != IntPtr.Zero) hand = new Cursor(h);
                    }
                    catch { }
                    if (hand == null) hand = Cursors.Hand;
                }
                return hand;
            }
        }
    }

    // Live cursor verification + SetSystemCursor fallback. On Windows 11 builds affected by the
    // KB5120998 cursor regression SystemParametersInfo(SPI_SETCURSORSIZE) returns TRUE but nothing
    // changes and the scheme->slot reload keeps the nominal 32 px layer; reloading each role with
    // LoadImage(target) + SetSystemCursor applies the size for the current session.
    // v4.3.1: every role is verified by bitmap fingerprint (size + pixels), not just Arrow's size.
    public static class CursorLive
    {
        public static readonly string[] RoleOrder = { "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person" };
        static readonly uint[] OcrIds = { 32512, 32651, 32650, 32514, 32515, 32513, 32631, 32648, 32645, 32644, 32642, 32643, 32646, 32516, 32649, 32671, 32672 };
        [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public bool fIcon; public int xHotspot; public int yHotspot; public IntPtr hbmMask; public IntPtr hbmColor; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int bmType; public int bmWidth; public int bmHeight; public int bmWidthBytes; public ushort bmPlanes; public ushort bmBitsPixel; public IntPtr bmBits; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER { public uint biSize; public int biWidth; public int biHeight; public ushort biPlanes; public ushort biBitCount; public uint biCompression; public uint biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter; public uint biClrUsed; public uint biClrImportant; }
        [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr LoadImageW(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetSystemCursor(IntPtr hcur, uint id);
        [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr hcur);
        [DllImport("user32.dll")] static extern IntPtr CopyImage(IntPtr hImage, uint type, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO pii);
        [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr h, int c, out BITMAP bmp);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER bi, uint usage);
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
        static double? bucket;
        static readonly Dictionary<string, string> expectCache = new Dictionary<string, string>();

        public static double DpiBucket
        {
            get
            {
                if (bucket.HasValue) return bucket.Value;
                double b = 1.0;
                try { uint dpi = GetDpiForSystem(); if (dpi >= 384) b = 4.0; else if (dpi >= 288) b = 3.0; else if (dpi >= 192) b = 2.0; else if (dpi >= 144) b = 1.5; }
                catch { b = 1.0; }
                bucket = b;
                return b;
            }
        }
        public static int TargetPx(int basePx) { return (int)Math.Round(basePx * DpiBucket); }

        // "WxH:md5" for colour cursors, "mono WxH" for mask-only cursors.
        public static string Fingerprint(IntPtr hCursor)
        {
            if (hCursor == IntPtr.Zero) return "null";
            ICONINFO ii;
            if (!GetIconInfo(hCursor, out ii)) return "infoErr";
            try
            {
                if (ii.hbmColor != IntPtr.Zero)
                {
                    BITMAP b = new BITMAP();
                    if (GetObjectW(ii.hbmColor, Marshal.SizeOf(typeof(BITMAP)), out b) == 0) return "objErr";
                    int w = b.bmWidth, h = b.bmHeight;
                    BITMAPINFOHEADER bi = new BITMAPINFOHEADER();
                    bi.biSize = 40; bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32; bi.biCompression = 0;
                    byte[] buf = new byte[w * h * 4];
                    IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
                    int got = GetDIBits(dc, ii.hbmColor, 0, (uint)h, buf, ref bi, 0);
                    DeleteDC(dc);
                    if (got == 0) return "dibErr";
                    using (var md5 = System.Security.Cryptography.MD5.Create())
                    {
                        byte[] hsh = md5.ComputeHash(buf);
                        return w + "x" + h + ":" + BitConverter.ToString(hsh).Replace("-", "").Substring(0, 10);
                    }
                }
                if (ii.hbmMask != IntPtr.Zero)
                {
                    BITMAP bm = new BITMAP();
                    if (GetObjectW(ii.hbmMask, Marshal.SizeOf(typeof(BITMAP)), out bm) != 0) return "mono " + bm.bmWidth + "x" + (bm.bmHeight / 2);
                }
                return "empty";
            }
            catch { return "err"; }
            finally
            {
                if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
                if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
            }
        }

        public static string ExpectedFingerprint(string path, int targetPx)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            string key;
            try { key = path + "|" + targetPx + "|" + File.GetLastWriteTimeUtc(path).Ticks; } catch { return null; }
            lock (expectCache)
            {
                string v;
                if (expectCache.TryGetValue(key, out v)) return v;
            }
            IntPtr h = LoadImageW(IntPtr.Zero, path, 2, targetPx, targetPx, 0x10);
            if (h == IntPtr.Zero) return null;
            string fp = Fingerprint(h);
            DestroyCursor(h);
            lock (expectCache) expectCache[key] = fp;
            return fp;
        }

        public static string LiveFingerprint(int index)
        {
            try { return Fingerprint(LoadCursor(IntPtr.Zero, new IntPtr((long)OcrIds[index]))); }
            catch { return "err"; }
        }

        public class RoleStatus { public string Role; public uint Id; public string File; public string Live; public string Expect; public bool Ok; }
        public class CheckResult
        {
            public int Matched;
            public bool AllOk;
            public List<RoleStatus> Roles = new List<RoleStatus>();
            public List<string> Lines = new List<string>();
        }

        // v4.3.1: verify all 17 system cursor slots against the installed theme files (size + pixels).
        // v4.5.2: an empty path means the scheme leaves that role unset (stock system cursor, e.g. Windows Aero
        //         leaves Crosshair/IBeam empty) - treated as OK and reset to the stock cursor on apply.
        public static CheckResult CheckAll(string[] paths, int basePx)
        {
            CheckResult res = new CheckResult();
            int target = TargetPx(basePx);
            for (int i = 0; i < RoleOrder.Length; i++)
            {
                RoleStatus st = new RoleStatus();
                st.Role = RoleOrder[i];
                st.Id = OcrIds[i];
                st.File = (paths != null && i < paths.Length) ? paths[i] : null;
                st.Live = LiveFingerprint(i);
                if (string.IsNullOrEmpty(st.File))
                {
                    st.Expect = null;
                    st.Ok = true;
                }
                else
                {
                    st.Expect = ExpectedFingerprint(st.File, target);
                    st.Ok = st.Expect != null && string.Equals(st.Live, st.Expect, StringComparison.OrdinalIgnoreCase);
                }
                if (st.Ok) res.Matched++;
                res.Roles.Add(st);
                res.Lines.Add(st.Ok
                    ? "[ok] " + st.Role + " (" + st.Id + ") live=" + st.Live + " expect=" + (st.Expect ?? "(系统默认)")
                    : "[MISMATCH] " + st.Role + " (" + st.Id + ") live=" + st.Live + " expect=" + (st.Expect ?? "(no file)") + (st.File != null ? " file=" + Path.GetFileName(st.File) : ""));
            }
            res.AllOk = res.Matched == RoleOrder.Length;
            return res;
        }

        // Legacy size-only check for Arrow (used when no role paths are known yet).
        public static int ArrowLiveSize()
        {
            try
            {
                IntPtr h = LoadCursor(IntPtr.Zero, new IntPtr(32512));
                if (h == IntPtr.Zero) return 0;
                ICONINFO ii;
                if (!GetIconInfo(h, out ii)) return 0;
                int w = 0;
                if (ii.hbmColor != IntPtr.Zero)
                {
                    BITMAP b = new BITMAP();
                    if (GetObjectW(ii.hbmColor, Marshal.SizeOf(typeof(BITMAP)), out b) != 0) w = b.bmWidth;
                    DeleteObject(ii.hbmColor);
                }
                if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
                return w;
            }
            catch { return 0; }
        }
        public static bool LiveMatches(int basePx) { int t = TargetPx(basePx); return t > 0 && ArrowLiveSize() == t; }

        public static int ApplyViaSetSystemCursor(string[] paths, int basePx)
        {
            if (paths == null) return 0;
            int target = Math.Max(1, TargetPx(basePx));
            int ok = 0;
            for (int i = 0; i < RoleOrder.Length && i < paths.Length; i++)
            {
                string p = paths[i];
                if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue;
                try
                {
                    IntPtr h = LoadImageW(IntPtr.Zero, p, 2, target, target, 0x10);
                    if (h == IntPtr.Zero) continue;
                    if (SetSystemCursor(h, OcrIds[i])) ok++;
                    else { try { DestroyCursor(h); } catch { } }
                }
                catch { }
            }
            return ok;
        }

        // Fallback for "registry scheme" not reloading (default / uninstall): re-read HKCU roles and
        // reload them (stock system cursor for empty entries).
        public static int ApplyFromRegistry(int basePx)
        {
            string[] paths = new string[RoleOrder.Length];
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
                {
                    if (k != null)
                        for (int i = 0; i < RoleOrder.Length; i++)
                            paths[i] = k.GetValue(RoleOrder[i]) as string;
                }
            }
            catch { }
            int target = Math.Max(1, TargetPx(basePx));
            int ok = 0;
            for (int i = 0; i < RoleOrder.Length; i++)
            {
                try
                {
                    string p = paths[i];
                    IntPtr h = IntPtr.Zero;
                    if (!string.IsNullOrEmpty(p) && File.Exists(p)) h = LoadImageW(IntPtr.Zero, p, 2, target, target, 0x10);
                    else
                    {
                        IntPtr stock = LoadCursor(IntPtr.Zero, new IntPtr((long)OcrIds[i]));
                        if (stock != IntPtr.Zero) h = CopyImage(stock, 2, 0, 0, 0);
                    }
                    if (h == IntPtr.Zero) continue;
                    if (SetSystemCursor(h, OcrIds[i])) ok++;
                    else { try { DestroyCursor(h); } catch { } }
                }
                catch { }
            }
            return ok;
        }

        // Stock (scheme-independent) cursor for a role: loaded straight from the user32 resource table.
        static IntPtr StockCursor(uint id)
        {
            try
            {
                IntPtr hInst = GetModuleHandleW("user32.dll");
                if (hInst != IntPtr.Zero)
                {
                    IntPtr h = LoadCursor(hInst, new IntPtr((long)id));
                    if (h != IntPtr.Zero) return h;
                }
                return LoadCursor(IntPtr.Zero, new IntPtr((long)id));
            }
            catch { return IntPtr.Zero; }
        }
        // v4.5.2: roles left empty by a scheme (Windows Aero etc. leave Crosshair/IBeam unset) go back to the stock cursor.
        public static int ApplyStockForEmpty(string[] paths)
        {
            if (paths == null) return 0;
            int ok = 0;
            for (int i = 0; i < RoleOrder.Length && i < paths.Length; i++)
            {
                if (!string.IsNullOrEmpty(paths[i])) continue;
                try
                {
                    IntPtr stock = StockCursor(OcrIds[i]);
                    if (stock == IntPtr.Zero) continue;
                    IntPtr h = CopyImage(stock, 2, 0, 0, 0);
                    if (h == IntPtr.Zero) continue;
                    if (SetSystemCursor(h, OcrIds[i])) ok++;
                    else { try { DestroyCursor(h); } catch { } }
                }
                catch { }
            }
            return ok;
        }
        public static bool EnsureLive(string[] paths, int basePx, out bool usedFallback)
        {
            usedFallback = false;
            if (paths == null || paths.Length == 0) return LiveMatches(basePx);
            bool hasEmpty = false;
            for (int i = 0; i < paths.Length; i++) if (string.IsNullOrEmpty(paths[i])) { hasEmpty = true; break; }
            if (hasEmpty) ApplyStockForEmpty(paths);
            if (CheckAll(paths, basePx).AllOk) return true;
            usedFallback = ApplyViaSetSystemCursor(paths, basePx) > 0;
            return CheckAll(paths, basePx).AllOk;
        }
    }
}
