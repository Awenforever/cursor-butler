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
        const float CardW = 264f, CardH = 96f, Gap = 8f;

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
        int Cols { get { float w = Width / Ui.S; int c = (int)Math.Floor((w + Gap) / (CardW + Gap)); return Math.Max(1, c); } }
        int Rows { get { return (Items.Count + Cols - 1) / Cols; } }
        float ContentH { get { return Rows * (CardH + Gap); } }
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
            x = (i % cols) * (CardW + Gap);
            y = (i / cols) * (CardH + Gap) - scroll;
            return true;
        }
        // v4.4.0: explicit buttons on each card — [应用] (non-current) and [移除] (themes). Rest of the card = full-forms preview.
        public struct CardBtn { public string Label; public int Kind; public float X, Y, W, H; }
        List<CardBtn> CardButtons(int i)
        {
            var res = new List<CardBtn>();
            if (i < 0 || i >= Items.Count) return res;
            var e = Items[i];
            bool cur = IsCurrent(e);
            float w = 46f, h = 24f, y = 46f, gap = 4f;
            float x = CardW - 6f - w;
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
            float x = px / Ui.S, y = py / Ui.S + scroll;
            if (x < 0 || y < 0) return -1;
            int col = (int)(x / (CardW + Gap)), row = (int)(y / (CardH + Gap));
            if (col >= Cols) return -1;
            float cx = col * (CardW + Gap), cy = row * (CardH + Gap);
            if (x - cx > CardW || y - cy > CardH) return -1;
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
            scroll = (int)Math.Max(0, Math.Min(max, scroll + (e.Delta > 0 ? -50 : 50)));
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
            float max = Math.Max(0f, ContentH - ViewH);
            if (scroll > max) scroll = (int)max;
            for (int i = 0; i < Items.Count; i++)
            {
                float x, y; CardXY(i, out x, out y);
                if (y + CardH < 0 || y > ViewH + 1) continue;
                var item = Items[i];
                bool cur = IsCurrent(item), hov = (i == hover);
                var r = Ui.R(x, y, CardW, CardH - Gap);
                if (cur)
                {
                    Ui.FillRound(g, r, Color.FromArgb(40, 52, 211, 153), Ui.P(14));
                    Ui.StrokeRound(g, r, Color.FromArgb(190, 74, 222, 128), Ui.P(14), Math.Max(1.2f, 1.3f * Ui.S));
                }
                else Ui.Glass(g, r, Ui.P(14), 16, hov, false);
                // preview
                var box = Ui.R(x + 12, y + 13, 52, 52);
                Ui.FillRound(g, box, Color.FromArgb(46, 8, 12, 22), Ui.P(12));
                var bmp = PreviewFor(item);
                if (bmp != null)
                {
                    var dst = Ui.R(x + 17, y + 18, 42, 42);
                    g.DrawImage(bmp, dst);
                }
                else Ui.Text(g, "?", Ui.F(16f, true), Ui.TextLo, box, StringAlignment.Center);
                // name (up to 2 lines)
                Ui.Text(g, item.Name, Ui.F(9.4f, cur), cur ? Color.White : Ui.TextHi, Ui.R(x + 74, y + 9, CardW - 84, 36), StringAlignment.Near, StringAlignment.Near, true);
                // tags
                var btns = CardButtons(i);
                float btnZoneX = CardW;
                if (btns.Count > 0) btnZoneX = btns[btns.Count - 1].X;
                float tx = x + 74, ty = y + 52;
                if (cur) { Ui.Chip(g, "使用中", Ui.F(8f, true), Ui.P(tx), Ui.P(ty), Color.FromArgb(230, 52, 211, 153), Ui.AccentText); tx += Ui.Measure(g, "使用中", Ui.F(8f, true)).Width / Ui.S + 16; }
                if (item.IsTheme)
                {
                    if (tx + 30 < btnZoneX - 8) { Ui.Chip(g, "主题", Ui.F(8f, true), Ui.P(tx), Ui.P(ty), Color.FromArgb(70, 251, 191, 36), Color.FromArgb(253, 230, 138)); tx += Ui.Measure(g, "主题", Ui.F(8f, true)).Width / Ui.S + 16; }
                    if (!string.IsNullOrEmpty(item.Version) && tx + 30 < btnZoneX - 4)
                        Ui.Text(g, "v" + item.Version, Ui.F(8f, false), Ui.TextLo, Ui.R(tx, ty + 1, 48, 18), StringAlignment.Near);
                }
                else Ui.Chip(g, item.Hklm ? "系统" : "用户", Ui.F(8f, false), Ui.P(tx), Ui.P(ty), Color.FromArgb(46, 255, 255, 255), Ui.TextMid);
                // explicit action buttons (always visible): 应用 / 移除
                foreach (var b in btns)
                {
                    var br = Ui.R(x + b.X, y + b.Y, b.W, b.H);
                    bool bh = hov && hoverKind == b.Kind;
                    if (b.Kind == 1)
                    {
                        Ui.FillRound(g, br, bh ? Color.FromArgb(110, 231, 183) : Color.FromArgb(46, 52, 211, 153), Ui.P(9));
                        Ui.Text(g, b.Label, Ui.F(8.2f, bh), bh ? Ui.AccentText : Color.FromArgb(200, 167, 243, 208), br, StringAlignment.Center);
                    }
                    else
                    {
                        if (bh) Ui.FillRound(g, br, Color.FromArgb(170, 248, 113, 113), Ui.P(9));
                        Ui.Text(g, b.Label, Ui.F(8.2f, bh), bh ? Color.White : Color.FromArgb(215, 150, 150, 160), br, StringAlignment.Center);
                    }
                }
            }
            if (max > 0.5f)
            {
                float sbH = Math.Max(Ui.P(28), (Height - Ui.P(8)) * (ViewH / ContentH));
                float sbY = Ui.P(4) + (Height - Ui.P(8) - sbH) * (scroll / max);
                Ui.FillRound(g, new RectangleF(Width - Ui.P(5), sbY, Ui.P(4), sbH), Color.FromArgb(110, 255, 255, 255), Ui.P(2));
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
            Ui.Text(g, title, Ui.F(14f, true), Color.White, Ui.R(24, 14, DW - 100, 30), StringAlignment.Near);
            float x = 24, y = 48;
            if (ver.Length > 0)
            {
                Ui.Chip(g, ver, Ui.F(8f, true), Ui.P(x), Ui.P(y), Color.FromArgb(70, 52, 211, 153), Color.FromArgb(167, 243, 208));
                x += Ui.Measure(g, ver, Ui.F(8f, true)).Width / Ui.S + 12;
            }
            if (meta.Length > 0) Ui.Text(g, meta, Ui.F(8.5f, false), Ui.TextMid, Ui.R(x, y + 1, DW - x - 60, 20), StringAlignment.Near);
            if (summary.Length > 0) Ui.Text(g, summary, Ui.F(8.5f, false), Ui.TextMid, Ui.R(24, 74, DW - 48, 34), StringAlignment.Near, StringAlignment.Near, true);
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
                    Ui.Text(g, Names[i], Ui.F(8.5f, true), Ui.TextHi, Ui.R(cx, cy + 86, cw, 16), StringAlignment.Center);
                    Ui.Text(g, Codes[i], Ui.F(7f, false), Ui.TextLo, Ui.R(cx, cy + 100, cw, 14), StringAlignment.Center);
                }
            }
            else
            {
                var box = Ui.R(24, gy + 24, DW - 48, 236);
                Ui.Glass(g, box, Ui.P(16), 16, false, false);
                Ui.Text(g, "安装后可查看 17 形态预览", Ui.F(9.5f, true), Ui.TextMid, Ui.R(24, gy + 124, DW - 48, 24), StringAlignment.Center);
            }
            if (footer.Length > 0) Ui.Text(g, footer, Ui.F(8f, false), Ui.TextLo, Ui.R(24, DH - 36, DW - 80, 20), StringAlignment.Near);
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
        GlassToggle guard, compToggle;
        GlassButton btnMain, btnExit, btnStore, btnCheck;
        readonly List<GlassButton> chipBtns = new List<GlassButton>();
        int chipsH = 0;
        float xClose = 0, yClose = 0;
        bool hoverClose;
        readonly int DW = 340, BaseDH = 276;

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
            btnMain.Bounds = Ui.Ri(16, 156, 118, 34);
            btnMain.Click += delegate { Hide(); Program.UiShowMain(); };
            Controls.Add(btnMain);

            guard = new GlassToggle();
            guard.Text = "自动守护";
            guard.Bounds = Ui.Ri(206, 158, 122, 30);
            guard.CheckedChanged += delegate { if (!Program.UiSyncing) Program.UiSetGuard(guard.Checked); Program.UiNotify(); };
            Controls.Add(guard);

            btnExit = new GlassButton();
            btnExit.Kind = GlassButton.Kinds.Link;
            btnExit.Text = "退出";
            btnExit.Bounds = Ui.Ri(144, 160, 56, 26);
            btnExit.Click += delegate { Program.UiExit(); };
            Controls.Add(btnExit);

            // v4.2.0: theme store + update check right inside the glass panel (no native menu)
            btnStore = new GlassButton();
            btnStore.Kind = GlassButton.Kinds.Ghost;
            btnStore.Text = "主题库…";
            btnStore.Bounds = Ui.Ri(16, 196, 150, 30);
            btnStore.Click += delegate { Hide(); ThemeStoreForm.ShowStore(); };
            Controls.Add(btnStore);

            btnCheck = new GlassButton();
            btnCheck.Kind = GlassButton.Kinds.Ghost;
            btnCheck.Text = "检查更新";
            btnCheck.Bounds = Ui.Ri(174, 196, 150, 30);
            btnCheck.Click += delegate { Hide(); Net.CheckForUpdates(true); };
            Controls.Add(btnCheck);

            compToggle = new GlassToggle();
            compToggle.Text = "光标替身";
            compToggle.Bounds = Ui.Ri(16, 234, DW - 32, 30);
            compToggle.CheckedChanged += delegate { if (!Program.UiSyncing) { Program.UiCompanionSetEnabled(compToggle.Checked); Program.UiNotify(); } };
            Controls.Add(compToggle);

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
                guard.SetCheckedSilent(Program.UiGuard);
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
            btnMain.Bounds = Ui.Ri(16, 156 + chipsH, 118, 34);
            guard.Bounds = Ui.Ri(206, 158 + chipsH, 122, 30);
            btnExit.Bounds = Ui.Ri(144, 160 + chipsH, 56, 26);
            btnStore.Bounds = Ui.Ri(16, 196 + chipsH, 150, 30);
            btnCheck.Bounds = Ui.Ri(174, 196 + chipsH, 150, 30);
            compToggle.Bounds = Ui.Ri(16, 234 + chipsH, DW - 32, 30);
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
        GlassToggle guard, autostart;
        GlassButton btnSetup, btnRestore, btnThemes, btnUpdates, btnSelf;
        SchemeList list;
        // v4.6.0: pages (0 = 鼠标主题, 1 = 光标替身)
        int page = 0;
        GlassTabs tabs;
        CompanionList compList;
        GlassToggle compEnable;
        GlassButton btnCompStore, btnCompSelf, btnCompUpdates, btnHintStyle;
        GlassSegmented segMode, segHint, segToy, segTrail;
        GlassRangeSlider compScale;
        GlassCard settingsCard;
        string compActId = Companion.BuiltinId;
        string curHintShape = "default", curHintColor = "default", curHintOutline = "#FF3B30", curHintFill = "#FFFFFF";
        readonly int DW = 900, DH = 680;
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
            settingsCard.Bounds = Ui.Ri(20, 198, DW - 40, 150);
            settingsCard.PaintContent += PaintSettingsCard;
            Controls.Add(settingsCard);

            slider = new GlassSlider();
            slider.Bounds = Ui.Ri(120, 38, 560, 52);
            slider.ValueChanged += delegate { if (!Program.UiSyncing) { Program.ApplySize(slider.Pixels); Program.UiNotify(); } };
            settingsCard.Controls.Add(slider);

            list = new SchemeList();
            list.Bounds = Ui.Ri(20, 382, DW - 40, 202);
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

            guard = new GlassToggle();
            guard.Text = "自动守护";
            guard.Bounds = Ui.Ri(30, DH - 92, 300, 30);
            guard.CheckedChanged += delegate { if (!Program.UiSyncing) { Program.UiSetGuard(guard.Checked); Program.UiNotify(); } };
            Controls.Add(guard);

            autostart = new GlassToggle();
            autostart.Text = "登录时自动启动";
            autostart.Bounds = Ui.Ri(120, 100, 220, 30);
            autostart.CheckedChanged += delegate { if (!Program.UiSyncing) { Program.UiSetAutostart(autostart.Checked); Program.UiNotify(); } };
            settingsCard.Controls.Add(autostart);

            btnRestore = new GlassButton();
            btnRestore.Kind = GlassButton.Kinds.Ghost;
            btnRestore.Text = "还原安装前方案";
            btnRestore.Bounds = Ui.Ri(DW - 286, DH - 94, 128, 34);
            btnRestore.Click += delegate { Program.UiRestore(); RefreshState(); };
            Controls.Add(btnRestore);

            btnSetup = new GlassButton();
            btnSetup.Kind = GlassButton.Kinds.Primary;
            btnSetup.Text = "安装 / 卸载向导";
            btnSetup.Bounds = Ui.Ri(DW - 148, DH - 94, 128, 34);
            btnSetup.Click += delegate { Program.UiOpenSetup(); };
            Controls.Add(btnSetup);

            btnThemes = new GlassButton();
            btnThemes.Kind = GlassButton.Kinds.Ghost;
            btnThemes.Text = "主题库";
            btnThemes.Bounds = Ui.Ri(DW - 216, 350, 96, 26);
            btnThemes.Click += delegate { ThemeStoreForm.ShowStore(); };
            Controls.Add(btnThemes);

            btnUpdates = new GlassButton();
            btnUpdates.Kind = GlassButton.Kinds.Ghost;
            btnUpdates.Text = "检查更新";
            btnUpdates.Bounds = Ui.Ri(DW - 112, 350, 96, 26);
            btnUpdates.Click += delegate { Net.CheckForUpdates(true); };
            Controls.Add(btnUpdates);

            btnSelf = new GlassButton();
            btnSelf.Kind = GlassButton.Kinds.Ghost;
            btnSelf.Text = "自检";
            btnSelf.Bounds = Ui.Ri(DW - 320, 350, 96, 26);
            btnSelf.Click += delegate { Program.UiSelfCheck(); };
            Controls.Add(btnSelf);

            // v4.6.0: tabs + companion page controls
            tabs = new GlassTabs();
            tabs.Items = new string[] { "鼠标主题", "光标替身" };
            tabs.Bounds = Ui.Ri(360, 15, 228, 30);
            tabs.SelectedChanged += delegate { if (Program.UiSyncing) return; page = tabs.SelectedIndex; ApplyPageVisibility(); RefreshState(); };
            Controls.Add(tabs);

            compList = new CompanionList();
            compList.Bounds = Ui.Ri(20, 382, DW - 40, 202);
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
            btnCompSelf.Bounds = Ui.Ri(DW - 320, 350, 96, 26);
            btnCompSelf.Click += delegate { Program.UiSelfCheck(); };
            Controls.Add(btnCompSelf);

            btnCompStore = new GlassButton();
            btnCompStore.Kind = GlassButton.Kinds.Ghost;
            btnCompStore.Text = "替身库";
            btnCompStore.Bounds = Ui.Ri(DW - 216, 350, 96, 26);
            btnCompStore.Click += delegate { ThemeStoreForm.ShowStore(1); };
            Controls.Add(btnCompStore);

            btnCompUpdates = new GlassButton();
            btnCompUpdates.Kind = GlassButton.Kinds.Ghost;
            btnCompUpdates.Text = "检查更新";
            btnCompUpdates.Bounds = Ui.Ri(DW - 112, 350, 96, 26);
            btnCompUpdates.Click += delegate { Net.CheckForUpdates(true); };
            Controls.Add(btnCompUpdates);

            segMode = new GlassSegmented();
            segMode.Items = new string[] { "替换光标", "跟随光标" };
            segMode.Bounds = Ui.Ri(116, 32, 200, 32);
            segMode.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segMode);

            compScale = new GlassRangeSlider();
            compScale.Min = 50; compScale.Max = 200; compScale.Step = 5; compScale.Suffix = "%";
            compScale.Bounds = Ui.Ri(108, 70, 540, 44);
            compScale.ValueChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(compScale);

            segHint = new GlassSegmented();
            segHint.Items = new string[] { "关", "自动", "常开" };
            segHint.Bounds = Ui.Ri(492, 32, 220, 32);
            segHint.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segHint);

            btnHintStyle = new GlassButton();
            btnHintStyle.Kind = GlassButton.Kinds.Ghost;
            btnHintStyle.Text = "圆环 · 默认";
            btnHintStyle.Bounds = Ui.Ri(116, 114, 340, 32);
            btnHintStyle.Click += delegate { OpenHintStyleDialog(); };
            settingsCard.Controls.Add(btnHintStyle);

            segToy = new GlassSegmented();
            segToy.Items = new string[] { "毛线球", "小老鼠", "纸团", "无" };
            segToy.Bounds = Ui.Ri(564, 116, 296, 32);
            segToy.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segToy);

            segTrail = new GlassSegmented();
            segTrail.Items = new string[] { "短", "标准", "长" };
            segTrail.Bounds = Ui.Ri(564, 116, 200, 32);
            segTrail.SelectedChanged += delegate { if (!Program.UiSyncing) SaveCompanionSettings(); };
            settingsCard.Controls.Add(segTrail);

            compEnable = new GlassToggle();
            compEnable.Text = "启用光标替身";
            compEnable.Bounds = Ui.Ri(30, DH - 92, 300, 30);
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
            s.Mode = segMode.SelectedIndex == 1 ? "follow" : "replace";
            s.Scale = compScale.Value;
            s.Hint = segHint.SelectedIndex == 0 ? "off" : (segHint.SelectedIndex == 2 ? "always" : "auto");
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
            bool cat = p1 && string.Equals(compActId, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase);
            bool fairy = p1 && string.Equals(compActId, "little-fairy", StringComparison.OrdinalIgnoreCase);
            segToy.Visible = cat;
            segTrail.Visible = fairy;
        }
        void ApplyPageVisibility()
        {
            bool p0 = page == 0;
            slider.Visible = p0;
            list.Visible = p0;
            guard.Visible = p0;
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
            else { segToy.Visible = false; segTrail.Visible = false; }
        }
        void PaintCompanionPage(Graphics g)
        {
            // hero card (mirrors the theme page hero): active companion logo + name + summary + status
            string actName = "猫光标", actSummary = "", actVer = "";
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
            var cs = Program.UiCompanionSettings(compActId);
            var hero = Ui.R(20, 74, DW - 40, 116);
            Ui.Glass(g, hero, Ui.P(18), 16, false, false);
            var pbox = Ui.R(34, 84, 96, 96);
            if (actEntry != null) CompanionLogos.Draw(g, actEntry, pbox, Ui.P(16));
            else
            {
                Ui.FillRound(g, pbox, Color.FromArgb(52, 8, 12, 22), Ui.P(16));
                Ui.StrokeRound(g, pbox, Color.FromArgb(30, 255, 255, 255), Ui.P(16), Math.Max(1f, Ui.S));
            }
            Ui.Text(g, "当前生效替身", Ui.F(8.5f, false), Ui.TextLo, Ui.R(146, 86, 200, 18), StringAlignment.Near);
            Ui.Text(g, actName, Ui.F(15f, true), Color.White, Ui.R(146, 102, 360, 30), StringAlignment.Near);
            string chip = actBuiltin ? "内置" : ("v" + actVer);
            Ui.Chip(g, chip, Ui.F(8f, false), Ui.P(146), Ui.P(137), actBuiltin ? Color.FromArgb(56, 52, 211, 153) : Color.FromArgb(56, 56, 189, 248), actBuiltin ? Color.FromArgb(167, 243, 208) : Color.FromArgb(186, 230, 253));
            string st = !avail ? "未找到替身引擎" : (en ? Program.UiCompanionStatusLine() : "已关闭");
            if (avail && en)
            {
                string tail = st;
                if (tail.StartsWith("运行中")) tail = tail.Substring(3);
                tail = tail.TrimStart(' ', '·');
                if (tail.StartsWith("替换光标")) tail = tail.Substring(4); else if (tail.StartsWith("跟随光标")) tail = tail.Substring(4);
                tail = tail.TrimStart(' ', '·');
                st = tail;
            }
            Ui.Text(g, st, Ui.F(8.5f, false), !avail ? Ui.Danger : (en ? Ui.TextMid : Color.FromArgb(253, 186, 116)), Ui.R(204, 136, DW - 470, 20), StringAlignment.Near);
            Ui.Text(g, actSummary, Ui.F(8.2f, false), Ui.TextLo, Ui.R(146, 158, DW - 250, 18), StringAlignment.Near);
            string big = en ? "运行中" : "已关闭";
            var bf = Ui.F(20f, true);
            var bsz = g.MeasureString(big, bf);
            Ui.Text(g, big, bf, en ? Ui.Accent : Ui.TextLo, new RectangleF(Width - bsz.Width - Ui.P(38), Ui.P(84), bsz.Width + Ui.P(4), Ui.P(40)), StringAlignment.Far);
            string modeSub = cs.Mode == "follow" ? "跟随光标" : "替换光标";
            Ui.Text(g, modeSub, Ui.F(9.5f, false), Ui.TextMid, Ui.R(DW - 218, 132, 180, 20), StringAlignment.Far);

            // list header (same right-aligned button slots as the theme page: 自检 / 替身库 / 检查更新)
            string title = "光标替身";
            Ui.Text(g, title, Ui.F(11f, true), Color.White, Ui.R(24, 356, 140, 24), StringAlignment.Near);
            float tw = g.MeasureString(title, Ui.F(11f, true)).Width / Ui.S;
            int cn = 0;
            try { cn = Program.UiCompanionList().Count; } catch { }
            Ui.Text(g, "共 " + cn + " 个", Ui.F(8.5f, false), Ui.TextLo, Ui.R(24 + tw + 10, 360, 220, 18), StringAlignment.Near);
        }
        void PaintSettingsCard(Graphics g)
        {
            if (page == 0)
            {
                Ui.Text(g, "光标设置", Ui.F(10f, true), Ui.TextHi, Ui.R(18, 10, 140, 22), StringAlignment.Near);
                Ui.Text(g, "光标大小", Ui.F(9.5f, true), Ui.TextHi, Ui.R(24, 52, 100, 22), StringAlignment.Near);
            }
            else
            {
                Ui.Text(g, "替身设置", Ui.F(10f, true), Ui.TextHi, Ui.R(18, 10, 140, 22), StringAlignment.Near);
                Ui.Text(g, "运行模式", Ui.F(9.5f, true), Ui.TextHi, Ui.R(24, 38, 86, 22), StringAlignment.Near);
                Ui.Text(g, "热点提示", Ui.F(9.5f, true), Ui.TextHi, Ui.R(398, 38, 86, 22), StringAlignment.Near);
                Ui.Text(g, "大小", Ui.F(9.5f, true), Ui.TextHi, Ui.R(24, 82, 86, 22), StringAlignment.Near);
                Ui.Text(g, "热点样式", Ui.F(9.5f, true), Ui.TextHi, Ui.R(24, 124, 86, 22), StringAlignment.Near);
                bool cat = string.Equals(compActId, Companion.BuiltinId, StringComparison.OrdinalIgnoreCase);
                bool fairy = string.Equals(compActId, "little-fairy", StringComparison.OrdinalIgnoreCase);
                if (cat) Ui.Text(g, "玩具", Ui.F(9.5f, true), Ui.TextHi, Ui.R(496, 124, 64, 22), StringAlignment.Near);
                else if (fairy) Ui.Text(g, "尾迹", Ui.F(9.5f, true), Ui.TextHi, Ui.R(496, 124, 64, 22), StringAlignment.Near);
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
                guard.SetCheckedSilent(Program.UiGuard);
                autostart.SetCheckedSilent(Program.UiRunValue());
                btnSetup.Visible = true;
                list.SetItems(Program.UiListSchemes(), Program.ReadRolesPublic());
                btnRestore.Enabled = Program.UiCanRestore();
                // v4.7.0 companion page state (common settings + per-companion settings bound to active companion)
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
                    segHint.SetSelectedSilent(cs.Hint == "off" ? 0 : (cs.Hint == "always" ? 2 : 1));
                    curHintShape = string.IsNullOrEmpty(cs.HintShape) ? "default" : cs.HintShape;
                    curHintColor = string.IsNullOrEmpty(cs.HintColor) ? "default" : cs.HintColor;
                    curHintOutline = string.IsNullOrEmpty(cs.HintOutline) ? "#FF3B30" : cs.HintOutline;
                    curHintFill = string.IsNullOrEmpty(cs.HintFill) ? "#FFFFFF" : cs.HintFill;
                    UpdateHintStyleButton();
                    segToy.SetSelectedSilent(cs.Toy == "yarn" ? 0 : (cs.Toy == "mouse" ? 1 : (cs.Toy == "paper" ? 2 : 3)));
                    segTrail.SetSelectedSilent(cs.Trail == "short" ? 0 : (cs.Trail == "long" ? 2 : 1));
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
            if (ic != null) g.DrawImage(ic, Ui.R(24, 18, 26, 26));
            Ui.Text(g, Program.AppName, Ui.F(14f, true), Color.White, Ui.R(58, 14, 300, 34), StringAlignment.Near);

            // window buttons
            xMin = DW - 76; yMin = 20; xClose = DW - 44; yClose = 20;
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
            var hero = Ui.R(20, 74, DW - 40, 116);
            Ui.Glass(g, hero, Ui.P(18), 16, false, false);
            var pbox = Ui.R(34, 84, 96, 96);
            Ui.FillRound(g, pbox, Color.FromArgb(52, 8, 12, 22), Ui.P(16));
            Ui.StrokeRound(g, pbox, Color.FromArgb(30, 255, 255, 255), Ui.P(16), Math.Max(1f, Ui.S));
            string arrowPath = Program.UiCurrentArrowPath();
            var pb = TrayUiState.Preview(arrowPath, 256);
            if (pb != null) g.DrawImage(pb, Ui.R(44, 94, 76, 76));
            else Ui.Text(g, "—", Ui.F(18f, true), Ui.TextLo, pbox, StringAlignment.Center);
            Ui.Text(g, "当前光标方案", Ui.F(8.5f, false), Ui.TextLo, Ui.R(146, 86, 200, 18), StringAlignment.Near);
            Ui.Text(g, Program.UiSchemeLabel(), Ui.F(15f, true), Color.White, Ui.R(146, 102, 360, 30), StringAlignment.Near);
            bool sys = Program.UiSchemeSystem();
            Ui.Chip(g, sys ? "系统方案" : "用户方案", Ui.F(8f, false), Ui.P(146), Ui.P(137), sys ? Color.FromArgb(60, 56, 189, 248) : Color.FromArgb(56, 52, 211, 153), sys ? Color.FromArgb(186, 230, 253) : Color.FromArgb(167, 243, 208));
            string st = Program.UiGuard ? "自动守护中" : "自动守护已关闭";
            Ui.Text(g, st, Ui.F(8.5f, false), Program.UiGuard ? Ui.TextMid : Color.FromArgb(253, 186, 116), Ui.R(226, 136, 380, 20), StringAlignment.Near);
            int px = Program.UiPx();
            string big = px + " px";
            var bf = Ui.F(24f, true);
            var bsz = g.MeasureString(big, bf);
            Ui.Text(g, big, bf, Ui.Accent, new RectangleF(Width - bsz.Width - Ui.P(38), Ui.P(82), bsz.Width + Ui.P(4), Ui.P(46)), StringAlignment.Far);
            string lvl = null;
            if (px == 32) lvl = "原始 · 系统标准"; else if (px == 64) lvl = "小"; else if (px == 96) lvl = "中"; else if (px == 128) lvl = "大"; else lvl = "第 " + (GlassSlider.IndexOfPixels(px) + 1) + " 档";
            Ui.Text(g, lvl, Ui.F(9.5f, false), Ui.TextMid, Ui.R(DW - 218, 132, 180, 20), StringAlignment.Far);

            // list header
            string title = "光标方案与主题";
            Ui.Text(g, title, Ui.F(11f, true), Color.White, Ui.R(24, 356, 160, 24), StringAlignment.Near);
            float tw = g.MeasureString(title, Ui.F(11f, true)).Width / Ui.S;
            string cap = "共 " + list.Items.Count + " 个";
            Ui.Text(g, cap, Ui.F(8.5f, false), Ui.TextLo, Ui.R(24 + tw + 10, 360, 250, 18), StringAlignment.Near);
            }
            else
            {
                PaintCompanionPage(g);
            }

            // footer hint

            // toast
            if (toastText != null)
            {
                var tf = Ui.F(9.5f, true);
                var ts = g.MeasureString(toastText, tf);
                float tw = ts.Width + Ui.P(36), th = Ui.P(34);
                float tx = (Width - tw) / 2f, ty = Ui.P(DH - 58);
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
            if (e.Y < Ui.P(64)) { lastMouse = e.Location; dragging = true; }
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
