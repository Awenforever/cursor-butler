using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using JadeUi;

namespace JadeCursor
{
    // Companion logo/preview image: embedded cat mascot for the builtin companion, preview.png/logo.png in the package for external ones.
    public static class CompanionLogos
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        public static Bitmap Get(CompanionEntry e)
        {
            if (e == null) return null;
            try
            {
                if (Companion.IsPawId(e.Id))
                {
                    int pi = Companion.PawIndex(e.Id);
                    string k = "paw:0:" + pi;
                    Bitmap pb;
                    if (cache.TryGetValue(k, out pb) && pb != null) return pb;
                    using (var s = typeof(CompanionLogos).Assembly.GetManifestResourceStream("paw_" + pi + ".png"))
                    {
                        if (s == null) return null;
                        using (var ms = new MemoryStream()) { s.CopyTo(ms); ms.Position = 0; pb = new Bitmap(ms); }
                    }
                    cache[k] = pb;
                    return pb;
                }
                if (e.Builtin && string.Equals(e.Id, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase))
                {
                    Bitmap b;
                    if (cache.TryGetValue("builtin:cat", out b) && b != null) return b;
                    using (var s = typeof(CompanionLogos).Assembly.GetManifestResourceStream("cat_logo.png"))
                    {
                        if (s == null) return null;
                        using (var ms = new MemoryStream()) { s.CopyTo(ms); ms.Position = 0; b = new Bitmap(ms); }
                    }
                    cache["builtin:cat"] = b;
                    return b;
                }
                string root = e.Root ?? "";
                if (root.Length == 0) return null;
                string[] cands = new[] { Path.Combine(root, "preview.png"), Path.Combine(root, "logo.png") };
                foreach (var p in cands)
                {
                    if (!File.Exists(p)) continue;
                    string k = e.Id + "|" + p + "|" + File.GetLastWriteTimeUtc(p).Ticks;
                    Bitmap b;
                    if (cache.TryGetValue(k, out b) && b != null) return b;
                    using (var fs = File.OpenRead(p))
                    using (var ms = new MemoryStream())
                    {
                        fs.CopyTo(ms); ms.Position = 0;
                        b = new Bitmap(ms);
                    }
                    cache[k] = b;
                    return b;
                }
            }
            catch { }
            return null;
        }
        public static void Draw(Graphics g, CompanionEntry e, RectangleF r, float radius)
        {
            Ui.FillRound(g, r, Color.FromArgb(52, 8, 12, 22), radius);
            Ui.StrokeRound(g, r, Color.FromArgb(30, 255, 255, 255), radius, Math.Max(1f, Ui.S));
            var img = Get(e);
            if (img == null) return;
            float pad = Math.Max(2f, Ui.P(4));
            var ir = new RectangleF(r.X + pad, r.Y + pad, r.Width - pad * 2, r.Height - pad * 2);
            var old = g.Save();
            try
            {
                using (var clip = Ui.Round(new RectangleF(r.X + Ui.P(2), r.Y + Ui.P(2), r.Width - Ui.P(4), r.Height - Ui.P(4)), Math.Max(1f, radius - Ui.P(2))))
                    g.SetClip(clip, CombineMode.Replace);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float iw = img.Width, ih = img.Height;
                float sc = Math.Min(ir.Width / iw, ir.Height / ih);
                float dw = iw * sc, dh = ih * sc;
                g.DrawImage(img, new RectangleF(ir.X + (ir.Width - dw) / 2f, ir.Y + (ir.Height - dh) / 2f, dw, dh));
            }
            catch { }
            finally { g.Restore(old); }
        }
    }

    // Interactive companion preview window: hosts a temporary helper overlay in follow mode over a stage area.
    public class CompanionPreviewForm : GlassForm
    {
        readonly int DW = 640, DH = 544;
        readonly CompanionEntry entry;
        Process helper;
        GlassButton btnClose, btnApply;

        public static void Show(IWin32Window owner, CompanionEntry e)
        {
            if (e == null) return;
            using (var f = new CompanionPreviewForm(e))
            {
                f.StartPosition = FormStartPosition.CenterParent;
                f.ShowDialog(owner);
            }
        }

        public CompanionPreviewForm(CompanionEntry e)
        {
            entry = e;
            Text = Program.AppName + " · 预览";
            corner = 20;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = ClientSize; MaximumSize = ClientSize;
            btnClose = new GlassButton();
            btnClose.Kind = GlassButton.Kinds.Ghost;
            btnClose.Text = "关闭";
            btnClose.Bounds = Ui.Ri(DW - 24 - 104, DH - 24 - 38, 104, 38);
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnClose);
            btnApply = new GlassButton();
            btnApply.Kind = GlassButton.Kinds.Primary;
            btnApply.Text = "应用此替身";
            btnApply.Bounds = Ui.Ri(DW - 24 - 104 - 12 - 140, DH - 24 - 38, 140, 38);
            btnApply.Click += delegate
            {
                try { Program.UiCompanionSetActive(entry.Id); } catch { }
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(btnApply);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!Companion.IsPawId(entry.Id)) StartPreview();
        }

        void StartPreview()
        {
            try
            {
                if (!Companion.HelperAvailable) return;
                Point o = PointToScreen(new Point(Ui.Pi(24), Ui.Pi(80)));
                int w = Ui.Pi(DW - 48), h = Ui.Pi(352);
                string log = Path.Combine(Program.AppDir, "companion-preview.log");
                string args = "--reg-id " + entry.Id + " --preview " + o.X + " " + o.Y + " " + w + " " + h
                    + " --preview-hwnd " + Handle.ToInt64()
                    + " --mode follow --hint on --owner-pid " + Process.GetCurrentProcess().Id
                    + " --log \"" + log + "\"";
                var psi = new ProcessStartInfo { FileName = Companion.HelperExe, Arguments = args, WorkingDirectory = Program.AppDir, UseShellExecute = false, CreateNoWindow = true };
                helper = Process.Start(psi);
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try
            {
                if (helper != null && !helper.HasExited)
                {
                    helper.Kill();
                    try { helper.WaitForExit(600); } catch { }
                }
            }
            catch { }
            helper = null;
            base.OnFormClosed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            CompanionLogos.Draw(g, entry, new RectangleF(Ui.P(24), Ui.P(12), Ui.P(48), Ui.P(48)), Ui.P(13));
            Ui.Text(g, "预览 · " + (entry.Name ?? ""), Ui.F(14.5f, true), Color.White, Ui.R(86, 11, 380, 30), StringAlignment.Near, StringAlignment.Center, false);
            string chip = entry.Builtin ? "内置" : ("v" + (entry.Version ?? ""));
            float nameW = g.MeasureString("预览 · " + (entry.Name ?? ""), Ui.F(14.5f, true)).Width / Ui.S;
            Ui.Chip(g, chip, Ui.F(9f, false), Ui.P(86 + nameW + 10), Ui.P(17), entry.Builtin ? Color.FromArgb(56, 52, 211, 153) : Color.FromArgb(56, 56, 189, 248), entry.Builtin ? Color.FromArgb(167, 243, 208) : Color.FromArgb(186, 230, 253));
            Ui.Text(g, entry.Summary ?? "", Ui.F(9.5f, false), Ui.TextMid, Ui.R(86, 43, DW - 86 - 24, 20), StringAlignment.Near, StringAlignment.Center, false);
            var sr = Ui.R(24, 80, DW - 48, 352);
            Ui.Glass(g, sr, Ui.P(18), 16, false, false);
            Ui.StrokeRound(g, sr, Color.FromArgb(38, 255, 255, 255), Ui.P(18), Math.Max(1f, Ui.S));
            // subtle stage atmosphere dots (behind the live companion overlay)
            var dots = new float[,] { { 0.12f, 0.2f, 1.6f }, { 0.24f, 0.72f, 1.2f }, { 0.42f, 0.16f, 1.0f }, { 0.66f, 0.82f, 1.5f }, { 0.82f, 0.26f, 1.2f }, { 0.9f, 0.68f, 1.0f }, { 0.55f, 0.55f, 0.9f } };
            using (var b = new SolidBrush(Color.FromArgb(60, 190, 220, 255)))
                for (int i = 0; i < dots.GetLength(0); i++)
                {
                    float x = sr.X + dots[i, 0] * sr.Width, y = sr.Y + dots[i, 1] * sr.Height, rr = Ui.P(dots[i, 2]);
                    g.FillEllipse(b, x - rr, y - rr, rr * 2, rr * 2);
                }
            if (Companion.IsPawId(entry.Id))
            {
                CompanionLogos.Draw(g, entry, new RectangleF(Ui.P(DW / 2 - 90), Ui.P(158), Ui.P(180), Ui.P(180)), Ui.P(26));
                Ui.Text(g, "PawCursor 3D 实时渲染 · 应用后在桌面与它互动", Ui.F(10.5f, true), Ui.TextHi, Ui.R(24, 382, DW - 48, 26), StringAlignment.Center, StringAlignment.Center, false);
                Ui.Text(g, "12 种 3D 毛绒花色 · 抚摸 / 拍击 / 翻滚 / 飞扑 / 猫叫音效（MIT）", Ui.F(9.5f, false), Ui.TextMid, Ui.R(24, 406, DW - 48, 22), StringAlignment.Center, StringAlignment.Center, false);
            }
            else
                Ui.Text(g, "移动鼠标 / 点击 / 滚轮 与它互动", Ui.F(9.5f, false), Ui.TextLo, Ui.R(28, 448, DW - 56, 22), StringAlignment.Near, StringAlignment.Center, false);
        }
    }
}
