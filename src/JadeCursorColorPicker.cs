using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using JadeUi;

namespace JadeCursor
{
    // Small rounded color chip used in the companion settings (opens GlassColorPicker on click).
    public class GlassColorSwatch : Control
    {
        Color value = Color.White;
        bool hover;
        public string Label = "";
        public Color Value
        {
            get { return value; }
            set { if (value != this.value) { this.value = value; Invalidate(); } }
        }
        public GlassColorSwatch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(13, 18, 30);
            Cursor = CursorThemed.Hand;
            TabStop = false;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float rad = Ui.P(10);
            Ui.FillRound(g, r, Color.FromArgb(hover ? 38 : 22, 255, 255, 255), rad);
            Ui.StrokeRound(g, r, Color.FromArgb(hover ? 96 : 54, 255, 255, 255), rad, Math.Max(1f, Ui.S));
            float d = Ui.P(18);
            float cx = Ui.P(10), cy = (Height - d) / 2f;
            using (var b = new SolidBrush(value)) g.FillEllipse(b, cx, cy, d, d);
            using (var pen = new Pen(Color.FromArgb(210, 255, 255, 255), Math.Max(1.2f, 1.3f * Ui.S))) g.DrawEllipse(pen, cx, cy, d, d);
            Ui.Text(g, Label, Ui.F(8.6f, false), Ui.TextHi, new RectangleF(cx + d + Ui.P(6), 0, Width - cx - d - Ui.P(8), Height), StringAlignment.Near);
        }
    }

    // Liquid-glass HSV color picker (saturation/value box + hue strip + preset palette).
    public class GlassColorPicker : GlassForm
    {
        int DW = 340, DH = 436;
        double hue = 0, sat = 1, val = 1;
        int drag = 0; // 1 = SV box, 2 = hue strip
        GlassButton btnOk, btnCancel;
        static readonly string[] Presets = new string[] {
            "#FF3B30", "#FF9500", "#FFCC00", "#34C759", "#00C7BE", "#32ADE6",
            "#007AFF", "#5856D6", "#AF52DE", "#FF2D55", "#FFFFFF", "#1C1C1E"
        };

        public static bool Pick(IWin32Window owner, Color initial, out Color result)
        {
            using (var d = new GlassColorPicker())
            {
                d.SetColor(initial);
                d.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                var dr = owner != null ? d.ShowDialog(owner) : d.ShowDialog();
                result = d.PickedColor;
                return dr == DialogResult.OK;
            }
        }
        public Color PickedColor { get { return HsvToColor(hue, sat, val); } }

        public GlassColorPicker()
        {
            Text = "选择颜色";
            corner = 18;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = ClientSize; MaximumSize = ClientSize;
            btnOk = new GlassButton();
            btnOk.Kind = GlassButton.Kinds.Primary;
            btnOk.Text = "确定";
            btnOk.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnOk);
            btnCancel = new GlassButton();
            btnCancel.Kind = GlassButton.Kinds.Ghost;
            btnCancel.Text = "取消";
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);
            int bw = 92, bh = 32, gap = 10, y = DH - bh - 16;
            btnOk.Bounds = Ui.Ri(DW - 20 - bw, y, bw, bh);
            btnCancel.Bounds = Ui.Ri(DW - 20 - bw - gap - bw, y, bw, bh);
        }

        void SetColor(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
            double h = 0, s = 0, v = mx;
            double d = mx - mn;
            if (mx > 0) s = d / mx;
            if (d > 1e-6)
            {
                if (mx == r) h = ((g - b) / d + (g < b ? 6 : 0)) * 60;
                else if (mx == g) h = ((b - r) / d + 2) * 60;
                else h = ((r - g) / d + 4) * 60;
            }
            hue = ((h % 360) + 360) % 360; sat = Math.Max(0, Math.Min(1, s)); val = Math.Max(0, Math.Min(1, v));
        }
        static Color HsvToColor(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360;
            double c = v * s, x = c * (1 - Math.Abs((h / 60.0) % 2 - 1)), m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return System.Drawing.Color.FromArgb(
                (int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255), (int)Math.Round((b + m) * 255));
        }
        RectangleF SvRect { get { return new RectangleF(Ui.P(24), Ui.P(64), Ui.P(DW - 48), Ui.P(168)); } }
        RectangleF HueRect { get { return new RectangleF(Ui.P(24), Ui.P(246), Ui.P(DW - 48), Ui.P(22)); } }
        RectangleF PresetRect(int i)
        {
            float w = Ui.P(22), gap = Ui.P(4.4f);
            int col = i % 12, row = i / 12;
            return new RectangleF(Ui.P(24) + col * (w + gap), Ui.P(304 + row * 28), w, w);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            Ui.Text(g, "选择颜色", Ui.F(12.5f, true), Color.White, Ui.R(22, 16, 200, 26), StringAlignment.Near);
            // current color preview + hex
            var cur = PickedColor;
            using (var b = new SolidBrush(cur)) g.FillEllipse(b, Ui.P(DW - 82), Ui.P(18), Ui.P(20), Ui.P(20));
            using (var pen = new Pen(Color.FromArgb(190, 255, 255, 255), Math.Max(1.2f, Ui.S))) g.DrawEllipse(pen, Ui.P(DW - 82), Ui.P(18), Ui.P(20), Ui.P(20));
            Ui.Text(g, "#" + cur.R.ToString("X2") + cur.G.ToString("X2") + cur.B.ToString("X2"), Ui.F(9f, false), Ui.TextMid, Ui.R(DW - 150, 20, 64, 20), StringAlignment.Far);
            // SV box
            var sr = SvRect;
            var hueCol = HsvToColor(hue, 1, 1);
            using (var b = new LinearGradientBrush(sr, Color.White, hueCol, LinearGradientMode.Horizontal)) g.FillRectangle(b, sr);
            var top = Color.FromArgb(0, 0, 0, 0); var bot = Color.FromArgb(255, 0, 0, 0);
            using (var b = new LinearGradientBrush(sr, top, bot, LinearGradientMode.Vertical)) g.FillRectangle(b, sr);
            using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), Math.Max(1f, Ui.S))) g.DrawRectangle(pen, sr.X, sr.Y, sr.Width, sr.Height);
            float mx = sr.X + (float)sat * sr.Width, my = sr.Y + (float)(1 - val) * sr.Height;
            using (var pen = new Pen(Color.White, Math.Max(2f, 2.2f * Ui.S))) g.DrawEllipse(pen, mx - Ui.P(7), my - Ui.P(7), Ui.P(14), Ui.P(14));
            using (var pen = new Pen(Color.FromArgb(160, 0, 0, 0), Math.Max(1f, Ui.S))) g.DrawEllipse(pen, mx - Ui.P(8), my - Ui.P(8), Ui.P(16), Ui.P(16));
            // hue strip
            var hr = HueRect;
            using (var b = new LinearGradientBrush(hr, Color.Red, Color.Red, LinearGradientMode.Horizontal))
            {
                var cb = new ColorBlend(7);
                cb.Colors = new Color[] { Color.FromArgb(255, 0, 0), Color.FromArgb(255, 255, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(0, 255, 255), Color.FromArgb(0, 0, 255), Color.FromArgb(255, 0, 255), Color.FromArgb(255, 0, 0) };
                cb.Positions = new float[] { 0f, 1f / 6, 2f / 6, 3f / 6, 4f / 6, 5f / 6, 1f };
                b.InterpolationColors = cb;
                g.FillRectangle(b, hr);
            }
            using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), Math.Max(1f, Ui.S))) g.DrawRectangle(pen, hr.X, hr.Y, hr.Width, hr.Height);
            float hx = hr.X + (float)(hue / 360.0) * hr.Width;
            using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, hx - Ui.P(2), hr.Y - Ui.P(4), Ui.P(4), hr.Height + Ui.P(8));
            using (var pen = new Pen(Color.FromArgb(170, 0, 0, 0), Math.Max(1f, Ui.S))) g.DrawRectangle(pen, hx - Ui.P(2), hr.Y - Ui.P(4), Ui.P(4), hr.Height + Ui.P(8));
            // presets
            for (int i = 0; i < Presets.Length; i++)
            {
                var pr = PresetRect(i);
                Color pc;
                try { pc = ColorTranslator.FromHtml(Presets[i]); } catch { pc = Color.White; }
                using (var b = new SolidBrush(pc)) g.FillRectangle(b, pr);
                using (var pen = new Pen(Color.FromArgb(100, 255, 255, 255), Math.Max(1f, Ui.S))) g.DrawRectangle(pen, pr.X, pr.Y, pr.Width, pr.Height);
            }
            Ui.Text(g, "饱和度 / 明度", Ui.F(8f, false), Ui.TextLo, Ui.R(24, 286, 150, 16), StringAlignment.Near);
            Ui.Text(g, "预设", Ui.F(8f, false), Ui.TextLo, Ui.R(DW - 90, 286, 66, 16), StringAlignment.Far);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.Y < Ui.P(46)) { BeginDrag(); return; }
            if (SvRect.Contains(e.Location)) { drag = 1; UpdateSv(e.Location); return; }
            if (HueRect.Contains(e.Location)) { drag = 2; UpdateHue(e.Location); return; }
            for (int i = 0; i < Presets.Length; i++)
            {
                if (PresetRect(i).Contains(e.Location))
                {
                    Color pc;
                    try { pc = ColorTranslator.FromHtml(Presets[i]); } catch { continue; }
                    SetColor(pc); Invalidate(); return;
                }
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag == 1) UpdateSv(e.Location);
            else if (drag == 2) UpdateHue(e.Location);
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = 0; }
        void UpdateSv(Point p)
        {
            var sr = SvRect;
            sat = Math.Max(0, Math.Min(1, (p.X - sr.X) / sr.Width));
            val = Math.Max(0, Math.Min(1, 1 - (p.Y - sr.Y) / sr.Height));
            Invalidate();
        }
        void UpdateHue(Point p)
        {
            var hr = HueRect;
            hue = Math.Max(0, Math.Min(359.9, (p.X - hr.X) / hr.Width * 360.0));
            Invalidate();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            else if (e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; Close(); }
        }
    }
}
