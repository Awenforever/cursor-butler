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
    public static class HintSprites
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        public static Bitmap Get(string res)
        {
            if (string.IsNullOrEmpty(res)) return null;
            Bitmap b;
            if (cache.TryGetValue(res, out b) && b != null) return b;
            try
            {
                using (var s = typeof(HintSprites).Assembly.GetManifestResourceStream(res))
                {
                    if (s == null) return null;
                    using (var ms = new MemoryStream()) { s.CopyTo(ms); ms.Position = 0; b = new Bitmap(ms); }
                }
                cache[res] = b;
                return b;
            }
            catch { return null; }
        }
    }

    public class GlassHintStyleForm : GlassForm
    {
        class StyleDef { public string Id, Label, Res; public bool Ring; }
        static readonly StyleDef[] Styles = new StyleDef[]
        {
            new StyleDef { Id = "ring", Label = "圆环", Ring = true },
            new StyleDef { Id = "star-a", Label = "星芒·冰蓝", Res = "hint_star_0.png" },
            new StyleDef { Id = "star-b", Label = "星芒·暖金", Res = "hint_star_1.png" },
            new StyleDef { Id = "star-c", Label = "星芒·樱粉", Res = "hint_star_2.png" },
            new StyleDef { Id = "star-d", Label = "星芒·冰晶", Res = "hint_star_3.png" },
            new StyleDef { Id = "wand-a", Label = "仙女棒·金银", Res = "hint_wand_0.png" },
            new StyleDef { Id = "wand-b", Label = "仙女棒·粉紫", Res = "hint_wand_1.png" },
            new StyleDef { Id = "wand-c", Label = "仙女棒·藤蔓", Res = "hint_wand_2.png" },
            new StyleDef { Id = "wand-d", Label = "仙女棒·冰蓝", Res = "hint_wand_3.png" },
        };
        readonly int DW = 640, DH = 420;
        string styleId;
        GlassSegmented segColor;
        GlassColorSwatch swOutline, swFill;
        GlassButton btnOk, btnCancel;

        public static string LabelFor(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "default") return "默认";
            foreach (var s in Styles) if (s.Id == id) return s.Label;
            return id;
        }
        public static string ResolveDefault(string companionId, string engine)
        {
            bool fairy = string.Equals(companionId, "little-fairy", StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(engine) && engine.IndexOf("fairy", StringComparison.OrdinalIgnoreCase) >= 0);
            return fairy ? "wand-d" : "ring";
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
                f.styleId = (string.IsNullOrEmpty(style) || style == "default") ? "ring" : style;
                if (string.Equals(style, "default", StringComparison.OrdinalIgnoreCase)) f.styleId = "ring";
                if (!IsKnown(f.styleId)) f.styleId = "ring";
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
        static bool IsKnown(string id)
        {
            foreach (var s in Styles) if (s.Id == id) return true;
            return false;
        }
        StyleDef CurStyle { get { foreach (var s in Styles) if (s.Id == styleId) return s; return Styles[0]; } }

        public GlassHintStyleForm()
        {
            Text = "热点提示样式";
            corner = 20;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = ClientSize; MaximumSize = ClientSize;
            segColor = new GlassSegmented();
            segColor.Items = new string[] { "默认", "自定义", "反差色" };
            segColor.Bounds = Ui.Ri(100, 302, 210, 32);
            segColor.SelectedChanged += delegate { UpdateSwatchVisibility(); Invalidate(); };
            Controls.Add(segColor);
            swOutline = new GlassColorSwatch();
            swOutline.Label = "轮廓";
            swOutline.Bounds = Ui.Ri(322, 302, 74, 32);
            swOutline.Click += delegate
            {
                Color c;
                if (GlassColorPicker.Pick(this, swOutline.Value, out c)) { swOutline.Value = c; Invalidate(); }
            };
            Controls.Add(swOutline);
            swFill = new GlassColorSwatch();
            swFill.Label = "填充";
            swFill.Bounds = Ui.Ri(402, 302, 74, 32);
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
            int col = i % 5, row = i / 5;
            return new RectangleF(Ui.P(32 + col * 116), Ui.P(56 + row * 120), Ui.P(108), Ui.P(112));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            Ui.Text(g, "热点提示样式", Ui.F(14.5f, true), Color.White, Ui.R(24, 12, 260, 32), StringAlignment.Near, StringAlignment.Center, false);
            Color col = segColor.SelectedIndex == 1 ? swOutline.Value : Color.FromArgb(255, 59, 48);
            Color fil = segColor.SelectedIndex == 1 ? swFill.Value : Color.White;
            for (int i = 0; i < Styles.Length; i++)
            {
                var st = Styles[i];
                var r = TileRect(i);
                bool sel = st.Id == styleId;
                Ui.Glass(g, r, Ui.P(12), 16, sel, false);
                if (sel) Ui.StrokeRound(g, r, Color.FromArgb(160, 52, 211, 153), Ui.P(12), Math.Max(1.5f, 1.2f * Ui.S));
                float bx = r.X + (r.Width - Ui.P(76)) / 2f, by = r.Y + Ui.P(6);
                var box = new RectangleF(bx, by, Ui.P(76), Ui.P(76));
                if (st.Ring)
                {
                    float cx = box.X + box.Width / 2f, cy = box.Y + box.Height / 2f;
                    using (var b = new SolidBrush(Color.FromArgb(28, col.R, col.G, col.B))) g.FillEllipse(b, cx - Ui.P(26), cy - Ui.P(26), Ui.P(52), Ui.P(52));
                    using (var b = new SolidBrush(fil)) g.FillEllipse(b, cx - Ui.P(14), cy - Ui.P(14), Ui.P(28), Ui.P(28));
                    using (var p = new Pen(col, Math.Max(2.2f, 3.2f * Ui.S))) g.DrawEllipse(p, cx - Ui.P(14), cy - Ui.P(14), Ui.P(28), Ui.P(28));
                }
                else
                {
                    var img = HintSprites.Get(st.Res);
                    if (img != null)
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(img, box);
                    }
                }
                Ui.Text(g, st.Label, Ui.F(9.2f, sel), sel ? Color.White : Ui.TextMid, new RectangleF(r.X, r.Y + Ui.P(85), r.Width, Ui.P(22)), StringAlignment.Center);
            }
            Ui.Text(g, "配色", Ui.F(10.5f, true), Ui.TextHi, Ui.R(36, 302, 60, 32), StringAlignment.Near, StringAlignment.Center, false);
            if (segColor.SelectedIndex == 2)
                Ui.Text(g, "自动反差", Ui.F(9.5f, false), Ui.TextLo, Ui.R(528, 302, 80, 32), StringAlignment.Far, StringAlignment.Center, false);
        }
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
