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
    public class SchemeEntry
    {
        public string Name;
        public bool Hklm;
        public string[] Paths;
        public bool IsTheme;
        public string Slug;
        public string Version;
    }

    // Scrollable grid of scheme cards, each with a real preview rendered from the scheme's Arrow.cur.
    // Installed themes come first with a "主题" tag, version and a hover "移除" action.
    public class SchemeList : Control
    {
        public List<SchemeEntry> Items = new List<SchemeEntry>();
        public string[] CurrentRoles;
        public event Action<SchemeEntry> ApplyRequested;
        public event Action<SchemeEntry> RemoveRequested;
        public event Action<SchemeEntry> DetailRequested;
        int scroll; int hover = -1;
        int hoverKind = 0;
        readonly Dictionary<string, Bitmap> previews = new Dictionary<string, Bitmap>();
        const float CardH = 104f, Gap = 8f, RightGutter = 14f, MinCardW = 250f;

        public SchemeList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Color.FromArgb(13, 18, 30);
            TabStop = false;
            Cursor = CursorThemed.Hand;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Ui.PaintBackdropFor(this, e.Graphics); }
        public void SetItems(List<SchemeEntry> items, string[] currentRoles)
        {
            Items = items ?? new List<SchemeEntry>();
            CurrentRoles = currentRoles;
            scroll = 0;
            hover = -1;
            hoverKind = 0;
            Invalidate();
        }
        float GridW { get { return Math.Max(1f, Width / Ui.S - RightGutter); } }
        int Cols { get { float w = GridW; int c = (int)Math.Floor((w + Gap) / (MinCardW + Gap)); return Math.Max(1, c); } }
        float CardWidth { get { int c = Cols; return (GridW - (c - 1) * Gap) / c; } }
        int Rows { get { return (Items.Count + Cols - 1) / Cols; } }
        float ContentH { get { return Rows <= 0 ? 0f : Rows * CardH + (Rows - 1) * Gap; } }
        float ViewH { get { return Height / Ui.S; } }
        bool IsCurrent(SchemeEntry e)
        {
            if (CurrentRoles == null || e.Paths == null) return false;
            for (int i = 0; i < 17; i++)
            {
                bool a = string.IsNullOrEmpty(e.Paths[i]), b = string.IsNullOrEmpty(CurrentRoles[i]);
                if (a || b) { if (a != b) return false; continue; }
                if (!string.Equals(e.Paths[i], CurrentRoles[i], StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }
        // design-space card rect (x, y) for item i
        bool CardXY(int i, out float x, out float y)
        {
            int cols = Cols;
            x = (i % cols) * (CardWidth + Gap);
            y = (i / cols) * (CardH + Gap) - scroll;
            return true;
        }
        // explicit buttons on each card — [应用] (non-current) and [移除] (themes); rest of card = detail preview.
        public struct CardBtn { public string Label; public int Kind; public float X, Y, W, H; }
        List<CardBtn> CardButtons(int i)
        {
            var res = new List<CardBtn>();
            if (i < 0 || i >= Items.Count) return res;
            var e = Items[i];
            bool cur = IsCurrent(e);
            float w = 58f, h = 30f, y = CardH - 10f - h, gap = 8f;
            float x = CardWidth - 14f - w;
            if (!cur) { res.Add(new CardBtn { Label = "应用", Kind = 1, X = x, Y = y, W = w, H = h }); x -= (w + gap); }
            if (e.IsTheme) { res.Add(new CardBtn { Label = "移除", Kind = 2, X = x, Y = y, W = w, H = h }); }
            return res;
        }
        int HitCardBtn(int i, int px, int py)
        {
            if (i < 0) return 0;
            float cx, cy;
            CardXY(i, out cx, out cy);
            float dx = px / Ui.S - cx, dy = py / Ui.S - cy;
            foreach (var b in CardButtons(i))
                if (dx >= b.X && dx <= b.X + b.W && dy >= b.Y && dy <= b.Y + b.H) return b.Kind;
            return 0;
        }
        int IndexAt(int px, int py)
        {
            float lx = px / Ui.S, ly = py / Ui.S + scroll;
            if (lx < 0 || ly < 0 || lx > GridW) return -1;
            int col = (int)(lx / (CardWidth + Gap));
            if (col >= Cols) return -1;
            float cx = col * (CardWidth + Gap);
            if (lx - cx > CardWidth) return -1;
            int row = (int)(ly / (CardH + Gap));
            float cy = row * (CardH + Gap);
            if (ly - cy > CardH) return -1;
            int i = row * Cols + col;
            return i < Items.Count ? i : -1;
        }
        protected override void OnMouseEnter(EventArgs e) { Focus(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; hoverKind = 0; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = IndexAt(e.X, e.Y);
            int kind = HitCardBtn(i, e.X, e.Y);
            if (i != hover || kind != hoverKind) { hover = i; hoverKind = kind; Invalidate(); }
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            float max = Math.Max(0f, ContentH - ViewH);
            scroll = (int)Math.Max(0, Math.Min(max, scroll + (e.Delta > 0 ? -56 : 56)));
            hover = -1;
            hoverKind = 0;
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = IndexAt(e.X, e.Y);
            if (i < 0 || i >= Items.Count) return;
            int kind = HitCardBtn(i, e.X, e.Y);
            if (kind == 1)
            {
                if (!IsCurrent(Items[i]) && ApplyRequested != null) ApplyRequested(Items[i]);
                return;
            }
            if (kind == 2)
            {
                if (Items[i].IsTheme && RemoveRequested != null) RemoveRequested(Items[i]);
                return;
            }
            if (DetailRequested != null) DetailRequested(Items[i]);
        }
        Bitmap PreviewFor(SchemeEntry e)
        {
            string p = (e.Paths != null && e.Paths.Length > 0) ? e.Paths[0] : null;
            if (string.IsNullOrEmpty(p)) return null;
            Bitmap b;
            if (previews.TryGetValue(p, out b)) return b;
            b = Ui.LoadCursorBitmap(p, 96);
            previews[p] = b;
            return b;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.SetupGfx(g);
            int cols = Cols;
            float cw = CardWidth;
            float max = Math.Max(0f, ContentH - ViewH);
            if (scroll > max) scroll = (int)max;
            for (int i = 0; i < Items.Count; i++)
            {
                float x, y; CardXY(i, out x, out y);
                if (y + CardH < 0 || y > ViewH + 1) continue;
                var item = Items[i];
                bool cur = IsCurrent(item), hov = (i == hover);
                var r = Ui.R(x, y, cw, CardH);
                if (cur)
                {
                    Ui.FillRound(g, r, Color.FromArgb(40, 52, 211, 153), Ui.P(14));
                    Ui.StrokeRound(g, r, Color.FromArgb(190, 74, 222, 128), Ui.P(14), Math.Max(1.2f, 1.3f * Ui.S));
                }
                else Ui.Glass(g, r, Ui.P(14), 16, hov, false);
                // preview
                var box = Ui.R(x + 12, y + (CardH - 56) / 2f, 56, 56);
                Ui.FillRound(g, box, Color.FromArgb(46, 8, 12, 22), Ui.P(12));
                var bmp = PreviewFor(item);
                if (bmp != null)
                {
                    var dst = Ui.R(x + 18, y + (CardH - 56) / 2f + 6, 44, 44);
                    g.DrawImage(bmp, dst);
                }
                else Ui.Text(g, "?", Ui.F(16f, true), Ui.TextLo, box, StringAlignment.Center);
                // title
                float tx0 = x + 80, rightEdge = x + cw - 14;
                Ui.Text(g, item.Name, Ui.F(11.5f, cur), cur ? Color.White : Ui.TextHi, Ui.R(tx0, y + 10, rightEdge - tx0, 24), StringAlignment.Near, StringAlignment.Center, false);
                // tags row
                float tx = tx0, ty = y + 40;
                Font tf = Ui.F(9f, true);
                if (cur)
                {
                    string lbl = "使用中";
                    Ui.Chip(g, lbl, tf, Ui.P(tx), Ui.P(ty), Color.FromArgb(230, 52, 211, 153), Ui.AccentText);
                    tx += Ui.Measure(g, lbl, tf).Width / Ui.S + 8;
                }
                if (item.IsTheme)
                {
                    string lbl = "主题";
                    if (tx + Ui.Measure(g, lbl, tf).Width / Ui.S + 10 < rightEdge)
                    {
                        Ui.Chip(g, lbl, tf, Ui.P(tx), Ui.P(ty), Color.FromArgb(70, 251, 191, 36), Color.FromArgb(253, 230, 138));
                        tx += Ui.Measure(g, lbl, tf).Width / Ui.S + 8;
                    }
                    if (!string.IsNullOrEmpty(item.Version) && tx + 34 < rightEdge)
                        Ui.Text(g, "v" + item.Version, Ui.F(9f, false), Ui.TextLo, Ui.R(tx, ty + 1, rightEdge - tx, 20), StringAlignment.Near, StringAlignment.Center, false);
                }
                else
                {
                    string lbl = item.Hklm ? "系统" : "用户";
                    Ui.Chip(g, lbl, tf, Ui.P(tx), Ui.P(ty), Color.FromArgb(46, 255, 255, 255), Ui.TextMid);
                }
                // explicit action buttons (always visible): 应用 / 移除
                foreach (var b in CardButtons(i))
                {
                    var br = Ui.R(x + b.X, y + b.Y, b.W, b.H);
                    bool bh = hov && hoverKind == b.Kind;
                    if (b.Kind == 1)
                    {
                        Ui.FillRound(g, br, bh ? Color.FromArgb(110, 231, 183) : Color.FromArgb(46, 52, 211, 153), Ui.P(10));
                        Ui.StrokeRound(g, br, Color.FromArgb(120, 74, 222, 128), Ui.P(10), Math.Max(1f, Ui.S));
                        Ui.Text(g, b.Label, Ui.F(9.5f, bh), bh ? Ui.AccentText : Color.FromArgb(200, 167, 243, 208), br, StringAlignment.Center);
                    }
                    else
                    {
                        if (bh) Ui.FillRound(g, br, Color.FromArgb(170, 248, 113, 113), Ui.P(10));
                        else Ui.StrokeRound(g, br, Color.FromArgb(60, 255, 255, 255), Ui.P(10), Math.Max(1f, Ui.S));
                        Ui.Text(g, b.Label, Ui.F(9.5f, bh), bh ? Color.White : Color.FromArgb(215, 150, 150, 160), br, StringAlignment.Center);
                    }
                }
            }
            if (max > 0.5f)
            {
                float sbH = Math.Max(Ui.P(28), (Height - Ui.P(8)) * (ViewH / ContentH));
                float sbY = Ui.P(4) + (Height - Ui.P(8) - sbH) * (scroll / max);
                Ui.FillRound(g, new RectangleF(Width - Ui.P(9), sbY, Ui.P(5), sbH), Color.FromArgb(120, 255, 255, 255), Ui.P(2.5f));
            }
        }
    }

    // v4.4.0: Full-forms preview / theme detail window (opened by clicking the non-button area of a theme card).
    public class ThemeDetailForm : GlassForm
    {
        static ThemeDetailForm current;
        readonly int DW = 680, DH = 566;
        static readonly string[] Codes = { "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person" };
        static readonly string[] Names = { "正常选择", "帮助选择", "后台运行", "忙碌状态", "精确选择", "文本选择", "手写", "不可用", "垂直调整", "水平调整", "对角调整一", "对角调整二", "移动", "候选选择", "链接选择", "位置选择", "人员选择" };
        string title = "", ver = "", meta = "", summary = "", footer = "";
        List<Bitmap> bmps = new List<Bitmap>();
        bool hasPreview = false;
        float xClose = 634, yClose = 16;
        int hoverClose = 0;

        public static void ShowScheme(SchemeEntry en)
        {
            if (en == null) return;
            bool cur = false;
            try { cur = Program.UiSchemeActive(en.Paths); } catch { }
            string note;
            if (en.IsTheme) note = "主题" + (string.IsNullOrEmpty(en.Version) ? "" : " · v" + en.Version) + (cur ? " · 使用中" : "");
            else note = (en.Hklm ? "系统方案" : "用户方案") + (cur ? " · 使用中" : "");
            ShowDetail(en.Name, "", note, en.Paths, "");
        }
        public static void ShowStoreTheme(Net.StoreTheme e, string[] paths, string instVer, bool active)
        {
            if (e == null) return;
            string note = (instVer != null ? ("已装 v" + instVer + (active ? " · 使用中" : "")) : "未安装") + " · " + (e.Size / 1048576.0).ToString("0.0") + " MB";
            ShowDetail(e.Name, e.Version, note, (instVer != null && paths != null && paths.Length >= 17) ? paths : null, e.Summary);
        }
        public static void ShowDetail(string name, string version, string note, string[] paths, string summary)
        {
            if (current != null && !current.IsDisposed) { try { current.Close(); current.Dispose(); } catch { } }
            current = new ThemeDetailForm(name, version, note, summary, paths);
            current.Show();
            current.Activate();
            current.BringToFront();
        }

        ThemeDetailForm(string name, string version, string note, string summary, string[] paths)
        {
            Text = Program.AppName + " · 主题详情";
            corner = 20;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = ClientSize; MaximumSize = ClientSize;
            title = name ?? "";
            ver = string.IsNullOrEmpty(version) ? "" : ("v" + version);
            meta = note ?? "";
            this.summary = summary ?? "";
            if (paths != null && paths.Length >= 17)
            {
                hasPreview = true;
                for (int i = 0; i < 17; i++)
                {
                    Bitmap b = null;
                    try { if (!string.IsNullOrEmpty(paths[i]) && File.Exists(paths[i])) b = Ui.LoadCursorBitmap(paths[i], 72); } catch { }
                    bmps.Add(b);
                }
                footer = "17 形态预览";
            }
            else
            {
                footer = "";
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            Ui.Text(g, title, Ui.F(15f, true), Color.White, Ui.R(24, 12, DW - 100, 32), StringAlignment.Near);
            float x = 24, y = 48;
            if (ver.Length > 0)
            {
                Ui.Chip(g, ver, Ui.F(9f, true), Ui.P(x), Ui.P(y), Color.FromArgb(70, 52, 211, 153), Color.FromArgb(167, 243, 208));
                x += Ui.Measure(g, ver, Ui.F(9f, true)).Width / Ui.S + 12;
            }
            if (meta.Length > 0) Ui.Text(g, meta, Ui.F(9.5f, false), Ui.TextMid, Ui.R(x, y + 1, DW - x - 60, 22), StringAlignment.Near);
            if (summary.Length > 0) Ui.Text(g, summary, Ui.F(9.5f, false), Ui.TextMid, Ui.R(24, 76, DW - 48, 32), StringAlignment.Near, StringAlignment.Near, true);
            float gy = 112;
            if (hasPreview)
            {
                int cols = 6; float cw = (DW - 48) / (float)cols, ch = 118;
                for (int i = 0; i < 17; i++)
                {
                    float cx = 24 + (i % cols) * cw, cy = gy + (i / cols) * ch;
                    var box = Ui.R(cx + (cw - 84) / 2, cy, 84, 84);
                    Ui.FillRound(g, box, Color.FromArgb(46, 8, 12, 22), Ui.P(12));
                    if (bmps[i] != null) g.DrawImage(bmps[i], Ui.R(cx + (cw - 72) / 2, cy + 6, 72, 72));
                    else Ui.Text(g, "—", Ui.F(12f, false), Ui.TextLo, box, StringAlignment.Center);
                    Ui.Text(g, Names[i], Ui.F(9.5f, true), Ui.TextHi, Ui.R(cx, cy + 85, cw, 18), StringAlignment.Center);
                    Ui.Text(g, Codes[i], Ui.F(9f, false), Ui.TextLo, Ui.R(cx, cy + 101, cw, 16), StringAlignment.Center);
                }
            }
            else
            {
                var box = Ui.R(24, gy + 24, DW - 48, 236);
                Ui.Glass(g, box, Ui.P(16), 16, false, false);
                Ui.Text(g, "安装后可查看 17 形态预览", Ui.F(10.5f, true), Ui.TextMid, Ui.R(24, gy + 124, DW - 48, 24), StringAlignment.Center);
            }
            if (footer.Length > 0) Ui.Text(g, footer, Ui.F(9.5f, false), Ui.TextLo, Ui.R(24, DH - 38, DW - 80, 22), StringAlignment.Near);
            var cr = Ui.R(xClose, yClose, 26, 26);
            if (hoverClose == 1) Ui.FillRound(g, cr, Color.FromArgb(200, 239, 68, 68), Ui.P(13));
            using (var pen = new Pen(hoverClose == 1 ? Color.White : Ui.TextMid, Math.Max(1.4f, 1.5f * Ui.S)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float ccx = cr.X + cr.Width / 2f, ccy = cr.Y + cr.Height / 2f, k = Ui.P(5);
                g.DrawLine(pen, ccx - k, ccy - k, ccx + k, ccy + k);
                g.DrawLine(pen, ccx - k, ccy + k, ccx + k, ccy - k);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int nh = (e.X >= Ui.P(xClose) && e.X <= Ui.P(xClose + 26) && e.Y >= Ui.P(yClose) && e.Y <= Ui.P(yClose + 26)) ? 1 : 0;
            if (nh != hoverClose) { hoverClose = nh; Invalidate(); }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= Ui.P(xClose) && e.X <= Ui.P(xClose + 26) && e.Y >= Ui.P(yClose) && e.Y <= Ui.P(yClose + 26)) { Close(); return; }
            if (e.Y < Ui.P(50)) BeginDrag();
        }
    }

    // Shared small UI state helpers (icon, cached previews)
    static class TrayUiState
    {
        static Bitmap appIconBmp;
        static string previewKey; static Bitmap previewBmp;
        public static Bitmap AppIcon()
        {
            if (appIconBmp == null)
            {
                try
                {
                    using (var ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath)) appIconBmp = ico.ToBitmap();
                }
                catch { }
            }
            return appIconBmp;
        }
        public static Bitmap Preview(string path, int size)
        {
            string key = path + "|" + size;
            if (key == previewKey && previewBmp != null) return previewBmp;
            try { if (previewBmp != null) previewBmp.Dispose(); } catch { }
            previewBmp = Ui.LoadCursorBitmap(path, size);
            previewKey = key;
            return previewBmp;
        }
    }

    // ======================= Tray flyout (quick panel) =======================
    public class FlyoutForm : GlassForm
    {
        GlassSlider slider;
        GlassToggle compToggle;
        GlassButton btnMain, btnExit, btnStore, btnCheck;
        readonly List<GlassButton> chipBtns = new List<GlassButton>();
        int chipsH = 0;
        float xClose = 0, yClose = 0;
        bool hoverClose;
        readonly int DW = 340, BaseDH = 292;

        public FlyoutForm()
        {
            toolWindow = true;
            Text = Program.AppName;
            ShowInTaskbar = false;
            corner = 18;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(BaseDH));
            TopMost = true;

            slider = new GlassSlider();
            slider.Bounds = Ui.Ri(10, 76, DW - 20, 62);
            slider.ValueChanged += delegate { Program.ApplySize(slider.Pixels); RefreshState(); };
            Controls.Add(slider);

            btnMain = new GlassButton();
            btnMain.Kind = GlassButton.Kinds.Primary;
            btnMain.Text = "打开主窗口";
            btnMain.Bounds = Ui.Ri(16, 156, 150, 36);
            btnMain.Click += delegate { Hide(); Program.UiShowMain(); };
            Controls.Add(btnMain);

            btnExit = new GlassButton();
            btnExit.Kind = GlassButton.Kinds.Ghost;
            btnExit.Text = "退出";
            btnExit.Bounds = Ui.Ri(178, 156, 146, 36);
            btnExit.Click += delegate { Program.UiExit(); };
            Controls.Add(btnExit);

            compToggle = new GlassToggle();
            compToggle.Text = "光标替身";
            compToggle.Bounds = Ui.Ri(16, 204, DW - 32, 32);
            compToggle.CheckedChanged += delegate { if (!Program.UiSyncing) { Program.UiCompanionSetEnabled(compToggle.Checked); Program.UiNotify(); } };
            Controls.Add(compToggle);

            // v4.2.0: theme store + update check right inside the glass panel (no native menu)
            btnStore = new GlassButton();
            btnStore.Kind = GlassButton.Kinds.Ghost;
            btnStore.Text = "主题库…";
            btnStore.Bounds = Ui.Ri(16, 246, 150, 34);
            btnStore.Click += delegate { Hide(); ThemeStoreForm.ShowStore(); };
            Controls.Add(btnStore);

            btnCheck = new GlassButton();
            btnCheck.Kind = GlassButton.Kinds.Ghost;
            btnCheck.Text = "检查更新";
            btnCheck.Bounds = Ui.Ri(174, 246, 150, 34);
            btnCheck.Click += delegate { Hide(); Net.CheckForUpdates(true); };
            Controls.Add(btnCheck);

            Deactivate += delegate { if (Visible) Hide(); };
            RefreshState();
        }
        public void RefreshState()
        {
            Program.UiSyncing = true;
            try
            {
                int px = Program.UiPx();
                slider.SetIndexSilent(GlassSlider.IndexOfPixels(px));
                compToggle.SetCheckedSilent(Program.UiCompanionEnabled());
            }
            finally { Program.UiSyncing = false; }

            // one-tap theme chips (installed themes only; up to 4 in the flyout)
            var themes = Program.UiInstalledThemes();
            foreach (var b in chipBtns) { Controls.Remove(b); b.Dispose(); }
            chipBtns.Clear();
            chipsH = themes.Count > 0 ? 30 : 0;
            int dh = BaseDH + chipsH;
            if (ClientSize.Height != Ui.Pi(dh)) ClientSize = new Size(Ui.Pi(DW), Ui.Pi(dh));
            slider.Bounds = Ui.Ri(10, 76 + chipsH, DW - 20, 62);
            btnMain.Bounds = Ui.Ri(16, 156 + chipsH, 150, 36);
            btnExit.Bounds = Ui.Ri(178, 156 + chipsH, 146, 36);
            compToggle.Bounds = Ui.Ri(16, 204 + chipsH, DW - 32, 32);
            btnStore.Bounds = Ui.Ri(16, 246 + chipsH, 150, 34);
            btnCheck.Bounds = Ui.Ri(174, 246 + chipsH, 150, 34);
            string cur = Program.UiSchemeLabel();
            int x = 16, n = 0;
            foreach (var t in themes)
            {
                if (n >= 4) break;
                bool active = (string.Equals(cur, t.SchemeName, StringComparison.OrdinalIgnoreCase) || string.Equals(cur, t.Name, StringComparison.OrdinalIgnoreCase));
                int w = Math.Max(64, (int)(t.Name.Length * 13.5) + 30);
                var b = new GlassButton();
                b.Kind = active ? GlassButton.Kinds.Primary : GlassButton.Kinds.Ghost;
                b.Pill = true;
                b.Text = t.Name;
                b.Bounds = Ui.Ri(x, 70, w, 24);
                string slug = t.Slug;
                b.Click += delegate { Program.UiSelectTheme(slug); RefreshState(); };
                Controls.Add(b);
                chipBtns.Add(b);
                x += w + 8;
                n++;
            }
            Invalidate();
        }
        public void ShowNearCursor()
        {
            RefreshState();
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int x = Cursor.Position.X - Width / 2;
            int y = wa.Bottom - Height - Ui.Pi(8);
            if (Cursor.Position.Y < wa.Top + Height + Ui.Pi(40)) y = wa.Top + Ui.Pi(8);
            x = Math.Max(wa.Left + Ui.Pi(8), Math.Min(wa.Right - Width - Ui.Pi(8), x));
            Location = new Point(x, y);
            Show();
            Activate();
            BringToFront();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            var ic = TrayUiState.AppIcon();
            if (ic != null) g.DrawImage(ic, Ui.R(16, 13, 20, 20));
            Ui.Text(g, Program.AppName, Ui.F(10.5f, true), Ui.TextHi, Ui.R(44, 11, 180, 24), StringAlignment.Near);
            xClose = DW - 32; yClose = 10;
            var cr = Ui.R(xClose, yClose, 22, 22);
            if (hoverClose) Ui.FillRound(g, cr, Color.FromArgb(60, 255, 255, 255), Ui.P(11));
            using (var pen = new Pen(hoverClose ? Color.White : Ui.TextMid, Math.Max(1.4f, 1.5f * Ui.S)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float cx = cr.X + cr.Width / 2f, cy = cr.Y + cr.Height / 2f, k = Ui.P(4.5f);
                g.DrawLine(pen, cx - k, cy - k, cx + k, cy + k);
                g.DrawLine(pen, cx - k, cy + k, cx + k, cy - k);
            }
            string name = Program.UiSchemeLabel();
            Ui.Text(g, name, Ui.F(11f, true), Color.White, Ui.R(16, 42, 190, 26), StringAlignment.Near);
            int px = Program.UiPx();
            string pxTxt = px + " px";
            var psz = g.MeasureString(pxTxt, Ui.F(15f, true));
            Ui.Text(g, pxTxt, Ui.F(15f, true), Ui.Accent, new RectangleF(Width - psz.Width - Ui.P(16), Ui.P(40), psz.Width + Ui.P(2), Ui.P(28)), StringAlignment.Far);
            using (var pen = new Pen(Color.FromArgb(26, 255, 255, 255), Math.Max(1f, Ui.S)))
                g.DrawLine(pen, Ui.P(16), Ui.P(146 + chipsH), Width - Ui.P(16), Ui.P(146 + chipsH));
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool h = e.X >= Ui.P(xClose) && e.X <= Ui.P(xClose + 22) && e.Y >= Ui.P(yClose) && e.Y <= Ui.P(yClose + 22);
            if (h != hoverClose) { hoverClose = h; Cursor = h ? CursorThemed.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.X >= Ui.P(xClose) && e.X <= Ui.P(xClose + 22) && e.Y >= Ui.P(yClose) && e.Y <= Ui.P(yClose + 22)) { Hide(); return; }
            if (e.Button == MouseButtons.Left && e.Y < Ui.P(38)) { Hide(); BeginDrag(); }
        }
    }

    // ======================= Main window =======================
    public class MainForm : GlassForm
    {
        GlassSlider slider;
        GlassToggle autostart;
        GlassButton btnSetup, btnRestore, btnThemes, btnUpdates, btnSelf;
        SchemeList list;
        // pages (0 = 鼠标主题, 1 = 替身)
        int page = 0;
        GlassTabs tabs;
        CompanionList compList;
        GlassToggle compEnable;
        GlassButton btnCompStore, btnCompSelf, btnCompUpdates, btnHintStyle;
        GlassSegmented segMode, segHint, segToy, segTrail, segPawSound, segPawYarn;
        GlassRangeSlider compScale;
        GlassCard settingsCard;
        string compActId = Companion.BuiltinId;
        string curHintShape = "default", curHintColor = "default", curHintOutline = "#FF3B30", curHintFill = "#FFFFFF";
        readonly int DW = 900, DH = 680;
        // unified 24px outer grid, 12/16px section rhythm, list absorbs the remaining height
        const float MX = 24f;
        const float HeroY = 64f, HeroH = 100f;
        const float SetY = 176f, SetH = 152f;
        const float HeadY = 342f, HeadH = 34f;
        const float ListY = 384f, ListH = 216f;
        const float FootY = 612f, FootH = 40f;
        float xMin, yMin, xClose, yClose;
        bool hoverMin, hoverClose;
        Point lastMouse; bool dragging;
        Timer toastTimer;
        string toastText = null;
        DateTime toastUntil = DateTime.MinValue;

        public MainForm()
        {
            ShowInTaskbar = true;
            Text = Program.AppName;
            corner = 22;
            ClientSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MinimumSize = new Size(Ui.Pi(DW), Ui.Pi(DH));
            MaximumSize = new Size(Ui.Pi(DW), Ui.Pi(DH));

            settingsCard = new GlassCard();
            settingsCard.Bounds = Ui.Ri(MX, SetY, DW - MX * 2, SetH);
            settingsCard.PaintContent += PaintSettingsCard;
            Controls.Add(settingsCard);

            slider = new GlassSlider();
            slider.Bounds = Ui.Ri(116, 36, 704, 52);
            slider.ValueChanged += delegate { if (!Program.UiSyncing) { Program.ApplySize(slider.Pixels); Program.UiNotify(); } };
            settingsCard.Controls.Add(slider);

            list = new SchemeList();
            list.Bounds = Ui.Ri(MX, ListY, DW - MX * 2, ListH);
            list.ApplyRequested += delegate(SchemeEntry en)
            {
                Program.UiSelectScheme(en);
                RefreshState();
                ShowToast("已应用：" + Program.UiSchemeLabel() + " · " + Program.UiPx() + " px");
            };
            list.DetailRequested += delegate(SchemeEntry en)
            {
                ThemeDetailForm.ShowScheme(en);
            };
            list.RemoveRequested += delegate(SchemeEntry en)
            {
                bool cur = string.Equals(en.Name, Program.UiSchemeLabel(), StringComparison.OrdinalIgnoreCase);
                string msg = "移除「" + en.Name + "」？" + (cur ? "\n使用中：移除后还原原方案" : "");
                if (!GlassDialog.Confirm(this, msg)) return;
                if (Program.UiRemoveTheme(en.Slug))
                {
                    RefreshState();
                    ShowToast("已移除：" + en.Name);
                }
            };
            Controls.Add(list);

            autostart = new GlassToggle();
            autostart.Text = "登录时自动启动";
            autostart.Bounds = Ui.Ri(24, 104, 240, 32);
            autostart.CheckedChanged += delegate { if (!Program.UiSyncing) { Program.UiSetAutostart(autostart.Checked); Program.UiNotify(); } };
            settingsCard.Controls.Add(autostart);

            btnRestore = new GlassButton();
            btnRestore.Kind = GlassButton.Kinds.Ghost;
            btnRestore.Text = "还原安装前方案";
            btnRestore.Bounds = Ui.Ri(DW - MX - 168 - 12 - 156, FootY, 156, FootH);
            btnRestore.Click += delegate { Program.UiRestore(); RefreshState(); };
            Controls.Add(btnRestore);

            btnSetup = new GlassButton();
            btnSetup.Kind = GlassButton.Kinds.Primary;
            btnSetup.Text = "安装 / 卸载向导";
            btnSetup.Bounds = Ui.Ri(DW - MX - 168, FootY, 168, FootH);
            btnSetup.Click += delegate { Program.UiOpenSetup(); };
            Controls.Add(btnSetup);

            // header row buttons: right aligned with 104x34 targets (8px gaps)
            btnSelf = new GlassButton();
            btnSelf.Kind = GlassButton.Kinds.Ghost;
            btnSelf.Text = "自检";
            btnSelf.Bounds = Ui.Ri(DW - MX - 104 * 3 - 8 * 2, HeadY, 104, HeadH);
            btnSelf.Click += delegate { Program.UiSelfCheck(); };
            Controls.Add(btnSelf);

            btnThemes = new GlassButton();
            btnThemes.Kind = GlassButton.Kinds.Ghost;
            btnThemes.Text = "主题库";
            btnThemes.Bounds = Ui.Ri(DW - MX - 104 * 2 - 8, HeadY, 104, HeadH);
            btnThemes.Click += delegate { ThemeStoreForm.ShowStore(); };
            Controls.Add(btnThemes);

            btnUpdates = new GlassButton();
            btnUpdates.Kind = GlassButton.Kinds.Ghost;
            btnUpdates.Text = "检查更新";
            btnUpdates.Bounds = Ui.Ri(DW - MX - 104, HeadY, 104, HeadH);
            btnUpdates.Click += delegate { Net.CheckForUpdates(true); };
            Controls.Add(btnUpdates);

            tabs = new GlassTabs();
            tabs.Items = new string[] { "鼠标主题", "替身" };
            tabs.Bounds = Ui.Ri((DW - 236) / 2f, 14, 236, 36);
            tabs.SelectedChanged += delegate { if (Program.UiSyncing) return; page = tabs.SelectedIndex; ApplyPageVisibility(); RefreshState(); };
            Controls.Add(tabs);

            compList = new CompanionList();
            compList.Bounds = Ui.Ri(MX, ListY, DW - MX * 2, ListH);
            compList.ApplyRequested += delegate(int idx)
            {
                var items = compList.ItemsSnapshot();
                if (idx < 0 || idx >= items.Count) return;
                Program.UiCompanionSetActive(items[idx].Entry.Id);
                RefreshState();
                ShowToast("已应用：" + items[idx].Entry.Name);
            };
            compList.PreviewRequested += delegate(int idx)
            {
                var items = compList.ItemsSnapshot();
                if (idx < 0 || idx >= items.Count) return;
                CompanionPreviewForm.Show(this, items[idx].Entry);
                RefreshState();
            };
            Controls.Add(compList);

            btnCompSelf = new GlassButton();
            btnCompSelf.Kind = GlassButton.Kinds.Ghost;
            btnCompSelf.Text = "自检";
            btnCompSelf.Bounds = Ui.Ri(DW - MX - 104 * 3 - 8 * 2, HeadY, 104, HeadH);
            btnCompSelf.Click += delegate { Program.UiSelfCheck(); };
            Controls.Add(btnCompSelf);

            btnCompStore = new GlassButton();
            btnCompStore.Kind = GlassButton.Kinds.Ghost;
            btnCompStore.Text = "替身库";
            btnCompStore.Bounds = Ui.Ri(DW - MX - 104 * 2 - 8, HeadY, 104, HeadH);
            btnCompStore.Click += delegate { ThemeStoreForm.ShowStore(1); };
            Controls.Add(btnCompStore);

            btnCompUpdates = new GlassButton();
            btnCompUpdates.Kind = GlassButton.Kinds.Ghost;
            btnCompUpdates.Text = "检查更新";
            btnCompUpdates.Bounds = Ui.Ri(DW - MX - 104, HeadY, 104, HeadH);
            btnCompUpdates.Click += delegate { Net.CheckForUpdates(true); };
            Controls.Add(btnCompUpdates);

            // companion settings card: 3-row / 2-column grid (label col 24/448, control col 112/536)
            segMode = new GlassSegmented();
            segMode.Items = new string[] { "替换光标", "跟随光标" };
            segMode.Bounds = Ui.Ri(112, 36, 248, 32);
            segMode.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segMode);

            compScale = new GlassRangeSlider();
            compScale.Min = 50; compScale.Max = 200; compScale.Step = 5; compScale.Suffix = "%";
            compScale.Bounds = Ui.Ri(112, 72, 716, 36);
            compScale.ValueChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(compScale);

            segHint = new GlassSegmented();
            segHint.Items = new string[] { "关", "开" };
            segHint.Bounds = Ui.Ri(536, 36, 148, 32);
            segHint.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segHint);

            btnHintStyle = new GlassButton();
            btnHintStyle.Kind = GlassButton.Kinds.Ghost;
            btnHintStyle.Text = "圆环 · 默认";
            btnHintStyle.Bounds = Ui.Ri(112, 114, 300, 32);
            btnHintStyle.Click += delegate { OpenHintStyleDialog(); };
            settingsCard.Controls.Add(btnHintStyle);

            segToy = new GlassSegmented();
            segToy.Items = new string[] { "毛线球", "小老鼠", "纸团", "无" };
            segToy.Bounds = Ui.Ri(536, 114, 292, 32);
            segToy.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segToy);

            segTrail = new GlassSegmented();
            segTrail.Items = new string[] { "短", "标准", "长" };
            segTrail.Bounds = Ui.Ri(536, 114, 220, 32);
            segTrail.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segTrail);

            segPawSound = new GlassSegmented();
            segPawSound.Items = new string[] { "关", "开" };
            segPawSound.Bounds = Ui.Ri(112, 36, 148, 32);
            segPawSound.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segPawSound);

            segPawYarn = new GlassSegmented();
            segPawYarn.Items = new string[] { "关", "开" };
            segPawYarn.Bounds = Ui.Ri(536, 36, 148, 32);
            segPawYarn.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segPawYarn);

            compEnable = new GlassToggle();
            compEnable.Text = "启用光标替身";
            compEnable.Bounds = Ui.Ri(MX, FootY + 4, 230, 32);
            compEnable.CheckedChanged += delegate { if (!Program.UiSyncing) { Program.UiCompanionSetEnabled(compEnable.Checked); RefreshState(); } };
            Controls.Add(compEnable);

            toastTimer = new Timer();
            toastTimer.Interval = 120;
            toastTimer.Tick += delegate
            {
                if (toastText != null && DateTime.UtcNow > toastUntil) { toastText = null; toastTimer.Stop(); }
                Invalidate();
            };

            RefreshState();
            ApplyPageVisibility();
        }
        static Color ParseHexColor(string s, Color fb)
        {
            try { if (Companion.IsHexColor(s)) return ColorTranslator.FromHtml(s[0] == '#' ? s : "#" + s); } catch { }
            return fb;
        }
        static string HexOfColor(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        string ResolveHintShape(string id)
        {
            if (!string.IsNullOrEmpty(id) && id != "default") return id;
            string eng = "";
            try { foreach (var e in Program.UiCompanionList()) if (string.Equals(e.Id, compActId, StringComparison.OrdinalIgnoreCase)) eng = e.Engine ?? ""; } catch { }
            return GlassHintStyleForm.ResolveDefault(compActId, eng);
        }
        void UpdateHintStyleButton()
        {
            string shape = ResolveHintShape(curHintShape);
            string colTxt = curHintColor == "custom" ? "自定义" : (curHintColor == "contrast" ? "反差色" : "默认");
            btnHintStyle.Text = GlassHintStyleForm.LabelFor(shape) + " · " + colTxt;
        }
        void OpenHintStyleDialog()
        {
            if (Program.UiSyncing) return;
            string st = ResolveHintShape(curHintShape);
            string hc = curHintColor, ho = curHintOutline, hf = curHintFill;
            if (!GlassHintStyleForm.Pick(this, ref st, ref hc, ref ho, ref hf)) return;
            curHintShape = st; curHintColor = hc; curHintOutline = ho; curHintFill = hf;
            UpdateHintStyleButton();
            SaveCompanionSettings();
        }
        void SaveCompanionSettings()
        {
            string id = compActId ?? Companion.ActiveId;
            var s = Program.UiCompanionSettings(id);
            if (Companion.IsPawId(id))
            {
                s.Mode = "follow";
                s.Scale = compScale.Value;
                s.PawSound = segPawSound.SelectedIndex == 1;
                s.PawYarn = segPawYarn.SelectedIndex == 1;
                Program.UiCompanionSaveSettings(id, s);
                return;
            }
            s.Mode = segMode.SelectedIndex == 1 ? "follow" : "replace";
            s.Scale = compScale.Value;
            s.Hint = segHint.SelectedIndex == 0 ? "off" : "on";
            s.HintShape = string.IsNullOrEmpty(curHintShape) ? "default" : curHintShape;
            s.HintColor = curHintColor == "custom" ? "custom" : (curHintColor == "contrast" ? "contrast" : "default");
            s.HintOutline = curHintOutline;
            s.HintFill = curHintFill;
            if (string.Equals(id, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase))
                s.Toy = segToy.SelectedIndex == 0 ? "yarn" : (segToy.SelectedIndex == 1 ? "mouse" : (segToy.SelectedIndex == 2 ? "paper" : "none"));
            if (string.Equals(id, "little-fairy", StringComparison.OrdinalIgnoreCase))
                s.Trail = segTrail.SelectedIndex == 0 ? "short" : (segTrail.SelectedIndex == 2 ? "long" : "normal");
            Program.UiCompanionSaveSettings(id, s);
            UpdateHintStyleButton();
        }
        void ApplyCompanionSpecificVisibility()
        {
            bool p1 = page == 1;
            bool paw = p1 && Companion.IsPawId(compActId);
            bool cat = p1 && !paw && string.Equals(compActId, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase);
            bool fairy = p1 && !paw && string.Equals(compActId, "little-fairy", StringComparison.OrdinalIgnoreCase);
            segToy.Visible = cat;
            segTrail.Visible = fairy;
            segPawSound.Visible = paw;
            segPawYarn.Visible = paw;
            if (p1)
            {
                segMode.Visible = !paw;
                segHint.Visible = !paw;
                btnHintStyle.Visible = !paw;
            }
        }
        void ApplyPageVisibility()
        {
            bool p0 = page == 0;
            slider.Visible = p0;
            list.Visible = p0;
            autostart.Visible = p0;
            btnRestore.Visible = p0;
            btnThemes.Visible = p0;
            btnUpdates.Visible = p0;
            btnSelf.Visible = p0;
            btnSetup.Visible = true;
            compList.Visible = !p0;
            btnCompSelf.Visible = !p0;
            btnCompStore.Visible = !p0;
            btnCompUpdates.Visible = !p0;
            btnHintStyle.Visible = !p0;
            segMode.Visible = !p0;
            compScale.Visible = !p0;
            segHint.Visible = !p0;
            compEnable.Visible = !p0;
            if (!p0) ApplyCompanionSpecificVisibility();
            else { segToy.Visible = false; segTrail.Visible = false; segPawSound.Visible = false; segPawYarn.Visible = false; }
        }
        string CompanionStatusTail()
        {
            bool avail = Program.UiCompanionHelperAvailable();
            bool en = Program.UiCompanionEnabled();
            string st = !avail ? "未找到替身引擎" : (en ? Program.UiCompanionStatusLine() : "已关闭");
            if (avail && en)
            {
                string tail = st;
                if (tail.StartsWith("运行中")) tail = tail.Substring(3);
                tail = tail.TrimStart(' ', '·');
                if (tail.StartsWith("替换光标")) tail = tail.Substring(4);
                else if (tail.StartsWith("跟随光标")) tail = tail.Substring(4);
                else if (tail.StartsWith("replace")) tail = tail.Substring(7);
                else if (tail.StartsWith("follow")) tail = tail.Substring(6);
                tail = tail.TrimStart(' ', '·');
                st = tail;
            }
            return st;
        }
        void PaintCompanionPage(Graphics g)
        {
            string actName = Companion.BuiltinName, actSummary = "", actVer = "";
            bool actBuiltin = true;
            CompanionEntry actEntry = null;
            try
            {
                foreach (var e in Program.UiCompanionList())
                    if (string.Equals(e.Id, compActId, StringComparison.OrdinalIgnoreCase)) { actEntry = e; actName = e.Name; actSummary = e.Summary ?? ""; actVer = e.Version ?? ""; actBuiltin = e.Builtin; }
            }
            catch { }
            bool en = Program.UiCompanionEnabled();
            bool avail = Program.UiCompanionHelperAvailable();
            var hero = Ui.R(MX, HeroY, DW - MX * 2, HeroH);
            Ui.Glass(g, hero, Ui.P(18), 16, false, false);
            var pbox = Ui.R(MX + 14, HeroY + 8, 84, 84);
            if (actEntry != null) CompanionLogos.Draw(g, actEntry, pbox, Ui.P(14));
            else
            {
                Ui.FillRound(g, pbox, Color.FromArgb(52, 8, 12, 22), Ui.P(14));
                Ui.StrokeRound(g, pbox, Color.FromArgb(30, 255, 255, 255), Ui.P(14), Math.Max(1f, Ui.S));
            }
            float tx = MX + 114;
            Ui.Text(g, "当前生效替身", Ui.F(9.5f, false), Ui.TextLo, Ui.R(tx, HeroY + 8, 260, 16), StringAlignment.Near, StringAlignment.Center, false);
            Ui.Text(g, actName, Ui.F(17.5f, true), Color.White, Ui.R(tx, HeroY + 22, 460, 28), StringAlignment.Near, StringAlignment.Center, false);
            bool actPaw = Companion.IsPawId(compActId);
            string chip = actPaw ? "3D" : (actBuiltin ? "内置" : ("v" + actVer));
            Font cf = Ui.F(9f, false);
            float cy = HeroY + 56;
            Ui.Chip(g, chip, cf, Ui.P(tx), Ui.P(cy), (actBuiltin && !actPaw) ? Color.FromArgb(56, 52, 211, 153) : Color.FromArgb(56, 56, 189, 248), (actBuiltin && !actPaw) ? Color.FromArgb(167, 243, 208) : Color.FromArgb(186, 230, 253));
            float chipW = Ui.Measure(g, chip, cf).Width / Ui.S + 14f;
            string st = CompanionStatusTail();
            Ui.Text(g, st, Ui.F(9.5f, false), !avail ? Ui.Danger : (en ? Ui.TextMid : Color.FromArgb(253, 186, 116)), Ui.R(tx + chipW + 10, cy - 2, 460, 22), StringAlignment.Near, StringAlignment.Center, false);
            Ui.Text(g, actSummary, Ui.F(9f, false), Ui.TextLo, Ui.R(tx, HeroY + 79, DW - tx - MX - 180, 18), StringAlignment.Near, StringAlignment.Center, false);
            string big = en ? "运行中" : "已关闭";
            var bf = Ui.F(22f, true);
            var bsz = g.MeasureString(big, bf);
            Ui.Text(g, big, bf, en ? Ui.Accent : Ui.TextLo, new RectangleF(Width - bsz.Width - Ui.P(24), Ui.P(HeroY + 10), bsz.Width + Ui.P(4), Ui.P(36)), StringAlignment.Far);

            // list header (same right-aligned button slots as the theme page: 自检 / 替身库 / 检查更新)
            string title = "替身";
            Font tf = Ui.F(12.5f, true);
            Ui.Text(g, title, tf, Color.White, Ui.R(MX, HeadY, 140, HeadH), StringAlignment.Near, StringAlignment.Center, false);
            float tw = g.MeasureString(title, tf).Width / Ui.S;
            int cn = 0;
            try { cn = Program.UiCompanionList().Count; } catch { }
            Ui.Text(g, "共 " + cn + " 个", Ui.F(9.5f, false), Ui.TextLo, Ui.R(MX + tw + 10, HeadY, 220, HeadH), StringAlignment.Near, StringAlignment.Center, false);
        }
        void PaintSettingsCard(Graphics g)
        {
            if (page == 0)
            {
                Ui.Text(g, "光标设置", Ui.F(11.5f, true), Ui.TextHi, Ui.R(24, 10, 240, 24), StringAlignment.Near, StringAlignment.Center, false);
                Ui.Text(g, "光标大小", Ui.F(10.5f, true), Ui.TextHi, Ui.R(24, 36, 88, 52), StringAlignment.Near, StringAlignment.Center, false);
            }
            else
            {
                Ui.Text(g, "替身设置", Ui.F(11.5f, true), Ui.TextHi, Ui.R(24, 10, 240, 24), StringAlignment.Near, StringAlignment.Center, false);
                Font lf = Ui.F(10.5f, true);
                bool paw = Companion.IsPawId(compActId);
                if (paw)
                {
                    Ui.Text(g, "声音", lf, Ui.TextHi, Ui.R(24, 36, 84, 32), StringAlignment.Near, StringAlignment.Center, false);
                    Ui.Text(g, "大小", lf, Ui.TextHi, Ui.R(24, 72, 84, 36), StringAlignment.Near, StringAlignment.Center, false);
                    Ui.Text(g, "毛线球", lf, Ui.TextHi, Ui.R(448, 36, 84, 32), StringAlignment.Near, StringAlignment.Center, false);
                }
                else
                {
                    Ui.Text(g, "运行模式", lf, Ui.TextHi, Ui.R(24, 36, 84, 32), StringAlignment.Near, StringAlignment.Center, false);
                    Ui.Text(g, "热点提示", lf, Ui.TextHi, Ui.R(448, 36, 84, 32), StringAlignment.Near, StringAlignment.Center, false);
                    Ui.Text(g, "大小", lf, Ui.TextHi, Ui.R(24, 72, 84, 36), StringAlignment.Near, StringAlignment.Center, false);
                    Ui.Text(g, "热点样式", lf, Ui.TextHi, Ui.R(24, 114, 84, 32), StringAlignment.Near, StringAlignment.Center, false);
                    bool cat = string.Equals(compActId, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase);
                    bool fairy = string.Equals(compActId, "little-fairy", StringComparison.OrdinalIgnoreCase);
                    if (cat) Ui.Text(g, "玩具", lf, Ui.TextHi, Ui.R(448, 114, 84, 32), StringAlignment.Near, StringAlignment.Center, false);
                    else if (fairy) Ui.Text(g, "尾迹", lf, Ui.TextHi, Ui.R(448, 114, 84, 32), StringAlignment.Near, StringAlignment.Center, false);
                }
            }
        }
        void ShowToast(string s)
        {
            toastText = s;
            toastUntil = DateTime.UtcNow.AddMilliseconds(1800);
            toastTimer.Start();
            Invalidate();
        }
        public void RefreshState()
        {
            Program.UiSyncing = true;
            try
            {
                int px = Program.UiPx();
                slider.SetIndexSilent(GlassSlider.IndexOfPixels(px));
                autostart.SetCheckedSilent(Program.UiRunValue());
                btnSetup.Visible = true;
                list.SetItems(Program.UiListSchemes(), Program.ReadRolesPublic());
                btnRestore.Enabled = Program.UiCanRestore();
                // companion page state (common settings + per-companion settings bound to active companion)
                try
                {
                    var cl = Program.UiCompanionList();
                    bool cEn = Program.UiCompanionEnabled();
                    string cAct = Program.UiCompanionActive();
                    compActId = cAct;
                    var items = new List<CompanionList.Item>();
                    foreach (var e in cl)
                    {
                        var it = new CompanionList.Item();
                        it.Entry = e;
                        it.Active = cEn && string.Equals(e.Id, cAct, StringComparison.OrdinalIgnoreCase);
                        items.Add(it);
                    }
                    compList.SetItems(items);
                    compEnable.SetCheckedSilent(cEn);
                    var cs = Program.UiCompanionSettings(cAct);
                    segMode.SetSelectedSilent(cs.Mode == "follow" ? 1 : 0);
                    segHint.SetSelectedSilent(cs.Hint == "off" ? 0 : 1);
                    curHintShape = string.IsNullOrEmpty(cs.HintShape) ? "default" : cs.HintShape;
                    curHintColor = string.IsNullOrEmpty(cs.HintColor) ? "default" : cs.HintColor;
                    curHintOutline = string.IsNullOrEmpty(cs.HintOutline) ? "#FF3B30" : cs.HintOutline;
                    curHintFill = string.IsNullOrEmpty(cs.HintFill) ? "#FFFFFF" : cs.HintFill;
                    UpdateHintStyleButton();
                    segToy.SetSelectedSilent(cs.Toy == "yarn" ? 0 : (cs.Toy == "mouse" ? 1 : (cs.Toy == "paper" ? 2 : 3)));
                    segTrail.SetSelectedSilent(cs.Trail == "short" ? 0 : (cs.Trail == "long" ? 2 : 1));
                    segPawSound.SetSelectedSilent(cs.PawSound ? 1 : 0);
                    segPawYarn.SetSelectedSilent(cs.PawYarn ? 1 : 0);
                    compScale.SetValueSilent(cs.Scale);
                    ApplyPageVisibility();
                }
                catch { }
            }
            finally { Program.UiSyncing = false; }
            Invalidate();
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); RefreshState(); }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); RefreshState(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            PaintGlass(e.Graphics);
            var g = e.Graphics;
            var ic = TrayUiState.AppIcon();
            if (ic != null) g.DrawImage(ic, Ui.R(24, 18, 28, 28));
            Ui.Text(g, Program.AppName, Ui.F(15f, true), Color.White, Ui.R(60, 14, 300, 36), StringAlignment.Near, StringAlignment.Center, false);

            // window buttons
            xClose = DW - MX - 26; xMin = xClose - 12 - 26; yMin = 19; yClose = 19;
            var mr = Ui.R(xMin, yMin, 26, 26); var cr = Ui.R(xClose, yClose, 26, 26);
            if (hoverMin) Ui.FillRound(g, mr, Color.FromArgb(50, 255, 255, 255), Ui.P(13));
            if (hoverClose) Ui.FillRound(g, cr, Color.FromArgb(200, 239, 68, 68), Ui.P(13));
            using (var pen = new Pen(hoverMin ? Color.White : Ui.TextMid, Math.Max(1.4f, 1.5f * Ui.S)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float mx = mr.X + mr.Width / 2f, my = mr.Y + mr.Height / 2f;
                g.DrawLine(pen, mx - Ui.P(5), my, mx + Ui.P(5), my);
                float cx = cr.X + cr.Width / 2f, cy = cr.Y + cr.Height / 2f, k = Ui.P(5);
                g.DrawLine(pen, cx - k, cy - k, cx + k, cy + k);
                g.DrawLine(pen, cx - k, cy + k, cx + k, cy - k);
            }

            if (page == 0)
            {
                // hero card
                var hero = Ui.R(MX, HeroY, DW - MX * 2, HeroH);
                Ui.Glass(g, hero, Ui.P(18), 16, false, false);
                var pbox = Ui.R(MX + 14, HeroY + 8, 84, 84);
                Ui.FillRound(g, pbox, Color.FromArgb(52, 8, 12, 22), Ui.P(14));
                Ui.StrokeRound(g, pbox, Color.FromArgb(30, 255, 255, 255), Ui.P(14), Math.Max(1f, Ui.S));
                string arrowPath = Program.UiCurrentArrowPath();
                var pb = TrayUiState.Preview(arrowPath, 256);
                if (pb != null) g.DrawImage(pb, Ui.R(MX + 24, HeroY + 18, 64, 64));
                else Ui.Text(g, "—", Ui.F(18f, true), Ui.TextLo, pbox, StringAlignment.Center);
                float tx = MX + 114;
                Ui.Text(g, "当前光标方案", Ui.F(9.5f, false), Ui.TextLo, Ui.R(tx, HeroY + 8, 260, 16), StringAlignment.Near, StringAlignment.Center, false);
                Ui.Text(g, Program.UiSchemeLabel(), Ui.F(17.5f, true), Color.White, Ui.R(tx, HeroY + 22, 460, 28), StringAlignment.Near, StringAlignment.Center, false);
                bool sys = Program.UiSchemeSystem();
                string chip = sys ? "系统方案" : "用户方案";
                Font cf = Ui.F(9f, false);
                float cy = HeroY + 56;
                Ui.Chip(g, chip, cf, Ui.P(tx), Ui.P(cy), sys ? Color.FromArgb(60, 56, 189, 248) : Color.FromArgb(56, 52, 211, 153), sys ? Color.FromArgb(186, 230, 253) : Color.FromArgb(167, 243, 208));
                float chipW = Ui.Measure(g, chip, cf).Width / Ui.S + 14f;
                Ui.Text(g, "自动守护中", Ui.F(9.5f, false), Ui.TextMid, Ui.R(tx + chipW + 10, cy - 2, 300, 22), StringAlignment.Near, StringAlignment.Center, false);
                int px = Program.UiPx();
                string big = px + " px";
                var bf = Ui.F(26f, true);
                var bsz = g.MeasureString(big, bf);
                Ui.Text(g, big, bf, Ui.Accent, new RectangleF(Width - bsz.Width - Ui.P(24), Ui.P(HeroY + 8), bsz.Width + Ui.P(4), Ui.P(40)), StringAlignment.Far);
                string lvl = null;
                if (px == 32) lvl = "原始 · 系统标准"; else if (px == 64) lvl = "小"; else if (px == 96) lvl = "中"; else if (px == 128) lvl = "大"; else lvl = "第 " + (GlassSlider.IndexOfPixels(px) + 1) + " 档";
                Ui.Text(g, lvl, Ui.F(10f, false), Ui.TextMid, Ui.R(DW - MX - 180, HeroY + 54, 180, 22), StringAlignment.Far, StringAlignment.Center, false);

                // list header
                string title = "主题";
                Font tf = Ui.F(12.5f, true);
                Ui.Text(g, title, tf, Color.White, Ui.R(MX, HeadY, 140, HeadH), StringAlignment.Near, StringAlignment.Center, false);
                float tw = g.MeasureString(title, tf).Width / Ui.S;
                string cap = "共 " + list.Items.Count + " 个";
                Ui.Text(g, cap, Ui.F(9.5f, false), Ui.TextLo, Ui.R(MX + tw + 10, HeadY, 250, HeadH), StringAlignment.Near, StringAlignment.Center, false);
            }
            else
            {
                PaintCompanionPage(g);
            }

            // toast
            if (toastText != null)
            {
                var tf = Ui.F(10f, true);
                var ts = g.MeasureString(toastText, tf);
                float tw = ts.Width + Ui.P(36), th = Ui.P(36);
                float tx = (Width - tw) / 2f, ty = Ui.P(DH - 104);
                var trc = new RectangleF(tx, ty, tw, th);
                Ui.FillRound(g, trc, Color.FromArgb(242, 22, 28, 42), th / 2f);
                Ui.StrokeRound(g, trc, Color.FromArgb(170, 74, 222, 128), th / 2f, Math.Max(1f, 1.2f * Ui.S));
                Ui.Text(g, toastText, tf, Color.FromArgb(209, 250, 229), trc, StringAlignment.Center);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hm = InRect(e.X, e.Y, xMin, yMin, 26, 26), hc = InRect(e.X, e.Y, xClose, yClose, 26, 26);
            if (hm != hoverMin || hc != hoverClose) { hoverMin = hm; hoverClose = hc; Invalidate(); }
            if (dragging)
            {
                Location = new Point(Location.X + (e.X - lastMouse.X), Location.Y + (e.Y - lastMouse.Y));
            }
        }
        bool InRect(int x, int y, float rx, float ry, float rw, float rh)
        {
            return x >= Ui.P(rx) && x <= Ui.P(rx + rw) && y >= Ui.P(ry) && y <= Ui.P(ry + rh);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (InRect(e.X, e.Y, xClose, yClose, 26, 26)) { Hide(); return; }
            if (InRect(e.X, e.Y, xMin, yMin, 26, 26)) { WindowState = FormWindowState.Minimized; return; }
            if (e.Y < Ui.P(62)) { lastMouse = e.Location; dragging = true; }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
        }
    }

    // Coordinates the two windows for Program.
    static class TrayUi
    {
        static FlyoutForm flyout;
        static MainForm main;
        public static void ToggleFlyout()
        {
            if (flyout == null || flyout.IsDisposed) flyout = new FlyoutForm();
            if (flyout.Visible) { flyout.Hide(); return; }
            flyout.ShowNearCursor();
        }
        public static void ShowMain()
        {
            if (flyout != null && flyout.Visible) flyout.Hide();
            if (main == null || main.IsDisposed) main = new MainForm();
            if (!main.Visible) main.Show();
            if (main.WindowState == FormWindowState.Minimized) main.WindowState = FormWindowState.Normal;
            main.Activate();
            main.BringToFront();
            main.RefreshState();
        }
        public static void NotifyChanged()
        {
            try { if (flyout != null && !flyout.IsDisposed && flyout.Visible) flyout.RefreshState(); } catch { }
            try { if (main != null && !main.IsDisposed && main.Visible) main.RefreshState(); } catch { }
            Program.UpdateTooltipPublic();
        }
    }
}
