using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using JadeUi;

namespace JadeCursor
{
    // Hotspot hint style picker: two clean styles only — ring (dot) and a crisp four-point star.
    public class GlassHintStyleForm : GlassForm
    {
        class StyleDef { public string Id, Label; public bool Star; }
        static readonly StyleDef[] Styles = new StyleDef[]
        {
            new StyleDef { Id = "ring", Label = "圆环" },
            new StyleDef { Id = "star", Label = "四芒星", Star = true },
        };
        readonly int DW = 460, DH = 420;
        string styleId = "ring";
        int hoverTile = -1;
        GlassSegmented segColor;
        GlassColorSwatch swOutline, swFill;
        GlassButton btnOk, btnCancel;

        public static string LabelFor(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "default") return "圆环";
            foreach (var s in Styles) if (s.Id == id) return s.Label;
            return "圆环";
        }
        public static string ResolveDefault(string companionId, string engine)
        {
            return "ring";
        }
        static Color ParseHex(string s, Color fb)
        {
            try { if (Companion.IsHexColor(s)) return ColorTranslator.FromHtml(s[0] == '#' ? s : "#" + s); } catch { }
            return fb;
        }
        static string HexOf(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        public static bool Pick(IWin32Window owner, ref string style, ref string hintColor, ref string outlineHex, ref string fillHex)
        {
            using (var f = new GlassHintStyleForm())
            {
                f.styleId = string.Equals(style, "star", StringComparison.OrdinalIgnoreCase) ? "star" : "ring";
                f.segColor.SetSelectedSilent(hintColor == "custom" ? 1 : (hintColor == "contrast" ? 2 : 0));
                f.swOutline.Value = ParseHex(outlineHex, Color.FromArgb(255, 59, 48));
                f.swFill.Value = ParseHex(fillHex, Color.White);
                f.UpdateSwatchVisibility();
                f.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                var dr = owner != null ? f.ShowDialog(owner) : f.ShowDialog();
                if (dr == DialogResult.OK)
                {
                    style = f.styleId;
                    hintColor = f.segColor.SelectedIndex == 1 ? "custom" : (f.segColor.SelectedIndex == 2 ? "contrast" : "default");
                    outlineHex = HexOf(f.swOutline.Value);
                    fillHex = HexOf(f.swFill.Value);
                    return true;
                }
                return false;
            }
        }

        public GlassHintStyleForm()
        {
            Text = "热点提示样式";
            corner = 20;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = ClientSize; MaximumSize = ClientSize;
            segColor = new GlassSegmented();
            segColor.Items = new string[] { "默认", "自定义", "反差色" };
            segColor.Bounds = Ui.Ri(88, 238, 200, 32);
            segColor.SelectedChanged += delegate { UpdateSwatchVisibility(); Invalidate(); };
            Controls.Add(segColor);
            swOutline = new GlassColorSwatch();
            swOutline.Label = "轮廓";
            swOutline.Bounds = Ui.Ri(300, 238, 70, 32);
            swOutline.Click += delegate
            {
                Color c;
                if (GlassColorPicker.Pick(this, swOutline.Value, out c)) { swOutline.Value = c; Invalidate(); }
            };
            Controls.Add(swOutline);
            swFill = new GlassColorSwatch();
            swFill.Label = "填充";
            swFill.Bounds = Ui.Ri(378, 238, 70, 32);
            swFill.Click += delegate
            {
                Color c;
                if (GlassColorPicker.Pick(this, swFill.Value, out c)) { swFill.Value = c; Invalidate(); }
            };
            Controls.Add(swFill);
            btnCancel = new GlassButton();
            btnCancel.Kind = GlassButton.Kinds.Ghost;
            btnCancel.Text = "取消";
            btnCancel.Bounds = Ui.Ri(DW - 24 - 104, DH - 20 - 38, 104, 38);
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);
            btnOk = new GlassButton();
            btnOk.Kind = GlassButton.Kinds.Primary;
            btnOk.Text = "确定";
            btnOk.Bounds = Ui.Ri(DW - 24 - 104 - 12 - 132, DH - 20 - 38, 132, 38);
            btnOk.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnOk);
        }
        void UpdateSwatchVisibility()
        {
            bool custom = segColor.SelectedIndex == 1;
            swOutline.Visible = custom;
            swFill.Visible = custom;
        }
        RectangleF TileRect(int i)
        {
            return new RectangleF(Ui.P(32 + i * 204), Ui.P(58), Ui.P(192), Ui.P(158));
        }
        static GraphicsPath StarPath(float cx, float cy, float ro, float ri)
        {
            var pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 4.0;
                float r = (i % 2 == 0) ? ro : ri;
                pts[i] = new PointF(cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r);
            }
            var p = new GraphicsPath();
            p.AddPolygon(pts);
            return p;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            Ui.Text(g, "热点提示样式", Ui.F(14.5f, true), Color.White, Ui.R(24, 12, 260, 32), StringAlignment.Near, StringAlignment.Center, false);
            bool customCol = segColor.SelectedIndex == 1;
            Color fil = customCol ? swFill.Value : Color.White;
            for (int i = 0; i < Styles.Length; i++)
            {
                var st = Styles[i];
                Color col = customCol ? swOutline.Value : (st.Star ? Color.FromArgb(205, 228, 255) : Color.FromArgb(255, 59, 48));
                var r = TileRect(i);
                bool sel = st.Id == styleId;
                Ui.Glass(g, r, Ui.P(14), 16, sel || hoverTile == i, false);
                if (sel) Ui.StrokeRound(g, r, Color.FromArgb(180, 52, 211, 153), Ui.P(14), Math.Max(1.6f, 1.3f * Ui.S));
                float cx = r.X + r.Width / 2f, cy = r.Y + Ui.P(58);
                if (st.Star)
                {
                    using (var b = new SolidBrush(Color.FromArgb(26, col.R, col.G, col.B))) g.FillEllipse(b, cx - Ui.P(40), cy - Ui.P(40), Ui.P(80), Ui.P(80));
                    using (var b = new SolidBrush(Color.FromArgb(44, fil.R, fil.G, fil.B))) g.FillEllipse(b, cx - Ui.P(25), cy - Ui.P(25), Ui.P(50), Ui.P(50));
                    using (var sp = StarPath(cx, cy, Ui.P(34), Ui.P(8.6f)))
                    {
                        using (var b = new SolidBrush(fil)) g.FillPath(b, sp);
                        using (var p = new Pen(col, Math.Max(2.2f, 2.8f * Ui.S)) { LineJoin = LineJoin.Round }) g.DrawPath(p, sp);
                    }
                    using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, cx - Ui.P(4), cy - Ui.P(4), Ui.P(8), Ui.P(8));
                }
                else
                {
                    using (var b = new SolidBrush(Color.FromArgb(28, col.R, col.G, col.B))) g.FillEllipse(b, cx - Ui.P(30), cy - Ui.P(30), Ui.P(60), Ui.P(60));
                    using (var b = new SolidBrush(fil)) g.FillEllipse(b, cx - Ui.P(13), cy - Ui.P(13), Ui.P(26), Ui.P(26));
                    using (var p = new Pen(col, Math.Max(2.2f, 3.2f * Ui.S))) g.DrawEllipse(p, cx - Ui.P(13), cy - Ui.P(13), Ui.P(26), Ui.P(26));
                }
                Ui.Text(g, st.Label, Ui.F(10f, sel), sel ? Color.White : Ui.TextMid, new RectangleF(r.X, r.Y + Ui.P(122), r.Width, Ui.P(24)), StringAlignment.Center);
            }
            Ui.Text(g, "配色", Ui.F(10.5f, true), Ui.TextHi, Ui.R(32, 238, 48, 32), StringAlignment.Near, StringAlignment.Center, false);
            if (segColor.SelectedIndex == 2)
                Ui.Text(g, "自动反差", Ui.F(9.5f, false), Ui.TextLo, Ui.R(300, 238, 148, 32), StringAlignment.Near, StringAlignment.Center, false);
            Ui.Text(g, "点击或长按四芒星有蓄力光效", Ui.F(9.2f, false), Ui.TextLo, Ui.R(32, 300, DW - 64, 24), StringAlignment.Near, StringAlignment.Center, false);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int nh = -1;
            for (int i = 0; i < Styles.Length; i++) if (TileRect(i).Contains(e.Location)) nh = i;
            if (nh != hoverTile) { hoverTile = nh; Cursor = nh >= 0 ? CursorThemed.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hoverTile = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.Y < Ui.P(48)) { BeginDrag(); return; }
            for (int i = 0; i < Styles.Length; i++)
            {
                if (TileRect(i).Contains(e.Location)) { styleId = Styles[i].Id; Invalidate(); return; }
            }
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            else if (e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; Close(); }
        }
    }
}
