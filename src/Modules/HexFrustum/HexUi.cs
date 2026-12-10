using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using FsUnfold;
using Sheet;

namespace HexFrustum
{
    class PreviewPanel : Panel
    {
        public Result Res;
        public int Sel; // 0 全部 1 整面 2 门面 3 俯视
        float k = 1f, topPad;
        public PreviewPanel() { DoubleBuffered = true; BackColor = Color.White; ResizeRedraw = true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            k = Math.Max(1f, g.DpiX / 96f);
            topPad = 0;
            if (Res == null || !Res.Ok)
            {
                Legend(g, Res == null ? "" : "参数有误：" + Res.Error, Brushes.Firebrick);
                return;
            }
            if (Sel == 3) DrawPlan(g);
            else DrawPieces(g);
        }

        void Legend(Graphics g, string text, Brush b)
        {
            float w = Math.Max(40f, ClientSize.Width - 12f * k);
            SizeF sz = g.MeasureString(text, Font, (int)w);
            g.DrawString(text, Font, b, new RectangleF(6f * k, 4f * k, w, sz.Height + 2f));
            topPad = sz.Height + 8f * k;
        }

        void Fit(double x0, double y0, double x1, double y1, out double sc, out double ox, out double oy)
        {
            double m = 16 * k;
            double w = Math.Max(1, x1 - x0), h = Math.Max(1, y1 - y0);
            double aw = Math.Max(10, ClientSize.Width - 2 * m), ah = Math.Max(10, ClientSize.Height - 2 * m - topPad);
            sc = Math.Min(aw / w, ah / h);
            ox = m + (aw - w * sc) / 2 - x0 * sc;
            oy = m + topPad + (ah - h * sc) / 2 + y1 * sc;
        }

        bool Want(Piece p)
        {
            if (Sel <= 0) return true;
            if (Sel == 1) return p.Group == "整面";
            if (Sel == 2) return p.Group == "门左" || p.Group == "门中" || p.Group == "门右";
            return true;
        }

        void DrawPieces(Graphics g)
        {
            List<Piece> list = new List<Piece>();
            foreach (Piece p in Res.Pieces) if (Want(p)) list.Add(p);
            if (list.Count == 0) { Legend(g, "这一档没有零件", Brushes.DimGray); return; }
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (Piece p in list)
                foreach (Seg s in p.Segs)
                {
                    double a = double.MaxValue, b = double.MaxValue, c = double.MinValue, d = double.MinValue;
                    s.Expand(ref a, ref b, ref c, ref d);
                    if (a > c) continue;
                    x0 = Math.Min(x0, a + p.OffX); y0 = Math.Min(y0, b + p.OffY);
                    x1 = Math.Max(x1, c + p.OffX); y1 = Math.Max(y1, d + p.OffY);
                }
            foreach (Note n in Res.Notes)
            {
                if (!NoteOn(list, n)) continue;
                x0 = Math.Min(x0, n.X); y0 = Math.Min(y0, n.Y);
                x1 = Math.Max(x1, n.X + 40); y1 = Math.Max(y1, n.Y + n.H);
            }
            string title = Sel == 1 ? "整面（每块都画，不标数量）" : Sel == 2 ? "开门面：左条 / 中片 / 右条" : "全部零件";
            Legend(g, title + "　" + Res.Summary + "　黑切割 红刻线 绿角度", Brushes.Navy);
            double sc, ox, oy; Fit(x0, y0, x1, y1, out sc, out ox, out oy);
            using (Pen cut = new Pen(Color.Black, Math.Max(1f, k)))
            using (Pen tick = new Pen(Color.Firebrick, Math.Max(1f, k)))
            using (Pen hole = new Pen(Color.FromArgb(30, 70, 140), Math.Max(1f, k)))
            {
                foreach (Piece p in list)
                    foreach (Seg s in p.Segs)
                    {
                        Pen pen = cut;
                        if (s.Kind == 0 && Len(s) <= 22) pen = tick;
                        else if (s.Kind == 3 && s.P.Count == 4) pen = hole;
                        DrawSeg(g, pen, s, p.OffX, p.OffY, sc, ox, oy);
                    }
            }
            using (Brush b = new SolidBrush(Color.DarkGreen))
            {
                foreach (Note n in Res.Notes)
                {
                    if (!NoteOn(list, n)) continue;
                    float px = (float)Math.Max(7.0, n.H * sc);
                    using (Font f = new Font(Font.FontFamily, px, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        string t = (n.Text ?? "").Replace("%%d", "°").Replace("%%D", "°");
                        g.DrawString(t, f, b, (float)(ox + n.X * sc), (float)(oy - (n.Y + n.H) * sc));
                    }
                }
            }
        }

        static bool NoteOn(List<Piece> list, Note n)
        {
            foreach (Piece p in list)
            {
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                foreach (Seg s in p.Segs)
                {
                    double a = double.MaxValue, b = double.MaxValue, c = double.MinValue, d = double.MinValue;
                    s.Expand(ref a, ref b, ref c, ref d);
                    if (a > c) continue;
                    if (a + p.OffX < x0) x0 = a + p.OffX;
                    if (b + p.OffY < y0) y0 = b + p.OffY;
                    if (c + p.OffX > x1) x1 = c + p.OffX;
                    if (d + p.OffY > y1) y1 = d + p.OffY;
                }
                if (n.X >= x0 - 8 && n.X <= x1 + 4 && n.Y >= y0 - 8 && n.Y <= y1 + 4)
                    return true;
            }
            return false;
        }

        static double Len(Seg s)
        {
            double dx = s.B.X - s.A.X, dy = s.B.Y - s.A.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        static void DrawSeg(Graphics g, Pen pen, Seg s, double dx, double dy, double sc, double ox, double oy)
        {
            if (s.Kind == 0)
            {
                g.DrawLine(pen, (float)(ox + (s.A.X + dx) * sc), (float)(oy - (s.A.Y + dy) * sc),
                    (float)(ox + (s.B.X + dx) * sc), (float)(oy - (s.B.Y + dy) * sc));
                return;
            }
            if (s.Kind != 3) return;
            int n = s.P.Count;
            for (int i = 0; i < (s.Closed ? n : n - 1); i++)
            {
                Pt a = s.P[i], b = s.P[(i + 1) % n];
                g.DrawLine(pen, (float)(ox + (a.X + dx) * sc), (float)(oy - (a.Y + dy) * sc),
                    (float)(ox + (b.X + dx) * sc), (float)(oy - (b.Y + dy) * sc));
            }
        }

        void DrawPlan(Graphics g)
        {
            if (Res.PlanBot.Count < 3) return;
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (Pt p in Res.PlanBot) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            Legend(g, "俯视（外圈下口，内圈上口，灰线是角切）　对边下 " + Model.Fmt(Res.Bot) + "  上 " + Model.Fmt(Res.Top), Brushes.Navy);
            double sc, ox, oy; Fit(x0, y0, x1, y1, out sc, out ox, out oy);
            using (Pen o = new Pen(Color.RoyalBlue, 2f * k)) DrawLoop(g, o, Res.PlanBot, sc, ox, oy);
            using (Pen inn = new Pen(Color.CornflowerBlue, k)) DrawLoop(g, inn, Res.PlanTop, sc, ox, oy);
            using (Pen cut = new Pen(Color.DimGray, k))
            {
                for (int i = 0; i + 1 < Res.PlanChamfer.Count; i += 2)
                {
                    Pt a = Res.PlanChamfer[i], b = Res.PlanChamfer[i + 1];
                    g.DrawLine(cut, (float)(ox + a.X * sc), (float)(oy - a.Y * sc), (float)(ox + b.X * sc), (float)(oy - b.Y * sc));
                }
            }
        }

        static void DrawLoop(Graphics g, Pen pen, List<Pt> pts, double sc, double ox, double oy)
        {
            for (int i = 0; i < pts.Count; i++)
            {
                Pt a = pts[i], b = pts[(i + 1) % pts.Count];
                g.DrawLine(pen, (float)(ox + a.X * sc), (float)(oy - a.Y * sc), (float)(ox + b.X * sc), (float)(oy - b.Y * sc));
            }
        }
    }

    class SettingsForm : Form
    {
        public Settings S;
        Dictionary<string, TextBox> tb = new Dictionary<string, TextBox>();
        CheckBox cbText, cbAngle;
        static readonly string[][] Groups = {
            new string[] { "筋", "ribMouth|筋口（压好后）|mm", "ribSlope|展开斜边|mm", "ribFlat|展开平台|mm", "ribRaise|平台抬高|mm", "tickLen|筋刻线长|mm", "tickExtra|大小头刻线外偏|mm" },
            new string[] { "耳朵", "earTipOut|端部再向外|mm", "earTipAlong|端部顺棱|mm", "earTick|棱端刻线|mm" },
            new string[] { "开门面", "midW|中片宽|mm", "doorGap|三片间隔|mm", "cutFromTop|切断线离顶|mm", "ctrlW|控制器口宽|mm", "ctrlH|控制器口高|mm", "midHemA|中片端平台|mm", "midHemB|中片端斜边|mm", "midRaise|中片端抬高|mm", "sideHemA|侧条内平台|mm", "sideHemB|侧条内斜边|mm", "sideRaise|侧条抬高|mm", "hemTick|折边刻线长|mm" },
            new string[] { "排版", "layoutGap|整面间距|mm", "angleH|角度字高|mm" },
        };

        public SettingsForm(Settings s, Font font)
        {
            S = s.Clone();
            Text = "六边锥台 / 直筒 设置"; Font = font; FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            try { Icon ic = Program.LoadAppIcon(); if (ic != null) Icon = ic; } catch { }
            int fh = font.Height;
            Panel scroll = new Panel(); scroll.Dock = DockStyle.Fill; scroll.AutoScroll = true;
            FlowLayoutPanel cols = new FlowLayoutPanel(); cols.AutoSize = true; cols.WrapContents = true; cols.Padding = new Padding(6);
            scroll.Controls.Add(cols);
            foreach (string[] grp in Groups)
            {
                GroupBox gb = new GroupBox(); gb.Text = grp[0]; gb.AutoSize = true; gb.Margin = new Padding(6);
                TableLayoutPanel t = new TableLayoutPanel(); t.AutoSize = true; t.ColumnCount = 3; t.Padding = new Padding(6, fh, 6, 6);
                int row = 0;
                for (int k = 1; k < grp.Length; k++)
                {
                    string[] p = grp[k].Split('|');
                    Label l = new Label(); l.Text = p[1]; l.AutoSize = true; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 4, 6, 2);
                    TextBox x = new TextBox(); x.Width = fh * 6; x.Text = Model.Fmt(S.Get(p[0])); x.TextAlign = HorizontalAlignment.Right;
                    Label u = new Label(); u.Text = p[2]; u.AutoSize = true; u.Anchor = AnchorStyles.Left;
                    t.Controls.Add(l, 0, row); t.Controls.Add(x, 1, row); t.Controls.Add(u, 2, row); row++;
                    tb[p[0]] = x;
                }
                if (grp[0] == "排版")
                {
                    cbAngle = new CheckBox(); cbAngle.Text = "上口两角标折弯角度（下口不标）"; cbAngle.AutoSize = true; cbAngle.Checked = S.angleOn;
                    t.Controls.Add(cbAngle, 0, row); t.SetColumnSpan(cbAngle, 3); row++;
                    cbText = new CheckBox(); cbText.Text = "DXF 写零件名（TEXT 层，切割时不要选这层）"; cbText.AutoSize = true; cbText.Checked = S.textOn;
                    t.Controls.Add(cbText, 0, row); t.SetColumnSpan(cbText, 3); row++;
                    Label note = new Label(); note.AutoSize = true; note.ForeColor = Color.DimGray; note.MaximumSize = new Size(fh * 36, 0);
                    note.Text = "筋展开固定是斜边—平台—斜边。大小头的刻线在筋中心两侧再外偏一格，直筒不偏。中片 10 和 25、侧条 15 和 35 是折边刻线。直筒不使用外偏。";
                    t.Controls.Add(note, 0, row); t.SetColumnSpan(note, 3);
                }
                gb.Controls.Add(t); cols.Controls.Add(gb);
            }
            FlowLayoutPanel bar = new FlowLayoutPanel(); bar.Dock = DockStyle.Bottom; bar.AutoSize = true; bar.FlowDirection = FlowDirection.RightToLeft; bar.Padding = new Padding(6);
            Button ok = new Button(); ok.Text = "确定"; ok.AutoSize = true; ok.Click += delegate { if (Collect()) { DialogResult = DialogResult.OK; Close(); } };
            Button cancel = new Button(); cancel.Text = "取消"; cancel.AutoSize = true; cancel.DialogResult = DialogResult.Cancel;
            Button def = new Button(); def.Text = "恢复默认"; def.AutoSize = true;
            def.Click += delegate
            {
                Settings d = new Settings();
                foreach (KeyValuePair<string, TextBox> kv in tb) kv.Value.Text = Model.Fmt(d.Get(kv.Key));
                cbText.Checked = d.textOn; cbAngle.Checked = d.angleOn;
            };
            bar.Controls.Add(ok); bar.Controls.Add(cancel); bar.Controls.Add(def);
            Controls.Add(scroll); Controls.Add(bar);
            AcceptButton = ok; CancelButton = cancel;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(wa.Width - 40, fh * 70), Math.Min(wa.Height - 80, fh * 32));
        }

        bool Collect()
        {
            foreach (KeyValuePair<string, TextBox> kv in tb)
            {
                double v;
                if (!double.TryParse(kv.Value.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                { MessageBox.Show(this, "这一项不是数字：" + kv.Key, "六边锥台 / 直筒"); kv.Value.Focus(); return false; }
                S.Set(kv.Key, v);
            }
            S.textOn = cbText.Checked; S.angleOn = cbAngle.Checked;
            return true;
        }
    }

    /// <summary>六边锥台 / 直筒输入页。算法在 Model。</summary>
    class HexPanel : UserControl
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        Settings set = new Settings();
        RadioButton rbTaper, rbTube;
        Label labTop, labBot;
        TextBox tTop, tBot, tH, tN, tRibs, tPitch, tCorner;
        ComboBox cbView;
        PreviewPanel preview;
        StatusStrip status; ToolStripStatusLabel stLabel;
        Result cur;
        bool loading = true;
        string lastDir;
        Timer deb;
        public bool Silent = false;

        string IniPath { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "HexFrustum.ini"); } }

        public HexPanel()
        {
            Font = Program.CjkFont(9f, FontStyle.Regular);
            Dock = DockStyle.Fill;
            int fh = Font.Height;
            tTop = Tb(); tBot = Tb(); tH = Tb(); tN = Tb(); tRibs = Tb(); tPitch = Tb(); tCorner = Tb();

            rbTaper = new RadioButton(); rbTaper.Text = "渐缩（大小头）"; rbTaper.AutoSize = true;
            rbTube = new RadioButton(); rbTube.Text = "直筒"; rbTube.AutoSize = true;
            Label mode = new Label(); mode.Text = "型式"; mode.AutoSize = true; mode.Font = new Font(Font, FontStyle.Bold); mode.ForeColor = Color.Navy; mode.Margin = new Padding(0, 6, 8, 0);
            FlowLayoutPanel fr = new FlowLayoutPanel(); fr.AutoSize = true;
            fr.Controls.Add(mode); fr.Controls.Add(rbTaper); fr.Controls.Add(rbTube);

            TableLayoutPanel grid = new TableLayoutPanel(); grid.AutoSize = true; grid.ColumnCount = 2;
            labTop = new Label(); labBot = new Label();
            AddPair(grid, 0, labTop, tTop, labBot, tBot);
            AddNamed(grid, 1, "垂直高", tH, "边数", tN);
            AddNamed(grid, 2, "筋数", tRibs, "筋间距", tPitch);
            AddNamed(grid, 3, "角切", tCorner, "", null);

            Label hint = new Label(); hint.AutoSize = true; hint.MaximumSize = new Size(fh * 46, 0); hint.ForeColor = Color.DimGray;
            hint.Text = "对边是平边到平边。垂直高按输入重算斜高。直筒只填一个对边，每面是长方形，压筋刻线不往外偏 8。"
                + "默认六边：5 个整面，1 个开门面拆成左条、中片、右条。筋按面中心对称。边数、筋数、间距、角切都能改。F2 里是刻线和中片那些固定尺寸。";

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Fill; left.AutoScroll = true; left.FlowDirection = FlowDirection.TopDown; left.WrapContents = false; left.Padding = new Padding(4);
            left.Controls.Add(fr); left.Controls.Add(grid); left.Controls.Add(hint);

            FlowLayoutPanel bar = new FlowLayoutPanel(); bar.Dock = DockStyle.Bottom; bar.AutoSize = true; bar.Padding = new Padding(6);
            Button bExp = new Button(); bExp.Text = "导出 DXF…"; bExp.AutoSize = true; bExp.Font = new Font(Font, FontStyle.Bold); bExp.Click += delegate { Export(); };
            Button bSet = new Button(); bSet.Text = "设置 (F2)"; bSet.AutoSize = true; bSet.Click += delegate { OpenSettings(); };
            Button bSample = new Button(); bSample.Text = "样板 1450/1600/690"; bSample.AutoSize = true; bSample.Click += delegate { LoadSample(); };
            Button bAbout = new Button(); bAbout.Text = "说明"; bAbout.AutoSize = true; bAbout.Click += delegate { About(); };
            bar.Controls.Add(bExp); bar.Controls.Add(bSet); bar.Controls.Add(bSample); bar.Controls.Add(bAbout);

            TableLayoutPanel right = new TableLayoutPanel(); right.Dock = DockStyle.Fill; right.ColumnCount = 1; right.RowCount = 2; right.Margin = new Padding(8, 0, 0, 0);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            FlowLayoutPanel vbar = new FlowLayoutPanel(); vbar.AutoSize = true;
            Label vl = new Label(); vl.Text = "预览"; vl.AutoSize = true; vl.Margin = new Padding(3, 7, 4, 0);
            cbView = new ComboBox(); cbView.DropDownStyle = ComboBoxStyle.DropDownList; cbView.Width = fh * 14;
            cbView.Items.AddRange(new object[] { "全部零件", "整面", "开门面", "俯视" });
            vbar.Controls.Add(vl); vbar.Controls.Add(cbView);
            preview = new PreviewPanel(); preview.Dock = DockStyle.Fill; preview.Font = Font; preview.BorderStyle = BorderStyle.FixedSingle;
            right.Controls.Add(vbar, 0, 0); right.Controls.Add(preview, 0, 1);

            TableLayoutPanel main = new TableLayoutPanel(); main.Dock = DockStyle.Fill; main.ColumnCount = 2; main.Padding = new Padding(6, 4, 6, 4);
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f)); main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54f));
            main.Controls.Add(left, 0, 0); main.Controls.Add(right, 1, 0);

            status = new StatusStrip(); stLabel = new ToolStripStatusLabel(); stLabel.Spring = true; stLabel.TextAlign = ContentAlignment.MiddleLeft; status.Items.Add(stLabel);
            Controls.Add(main); Controls.Add(bar); Controls.Add(status);

            deb = new Timer(); deb.Interval = 300; deb.Tick += delegate { deb.Stop(); Recalc(); };
            EventHandler tch = delegate { if (!loading) { deb.Stop(); deb.Start(); } };
            EventHandler flush = delegate { if (deb.Enabled) { deb.Stop(); Recalc(); } };
            foreach (TextBox x in new TextBox[] { tTop, tBot, tH, tN, tRibs, tPitch, tCorner })
            {
                x.TextChanged += tch; x.Leave += flush;
                x.KeyDown += (ss, ee) => { if (ee.KeyCode == Keys.Enter) { ee.SuppressKeyPress = true; Flush(); } };
            }
            rbTaper.CheckedChanged += delegate { if (!loading) { ApplyMode(); deb.Stop(); Recalc(); } };
            cbView.SelectedIndexChanged += delegate { preview.Sel = cbView.SelectedIndex; preview.Invalidate(); };

            Inputs init = new Inputs(); int view = 2;
            try { LoadIni(init, out view); } catch { }
            SetInputs(init);
            cbView.SelectedIndex = Math.Max(0, Math.Min(3, view));
            loading = false;
            ApplyMode();
            Recalc();
            Disposed += delegate { try { if (!Silent) SaveIni(); } catch { } };
        }

        public void Persist() { try { if (!Silent) SaveIni(); } catch { } }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F2) { OpenSettings(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        TextBox Tb() { TextBox t = new TextBox(); t.Width = Font.Height * 6; t.TextAlign = HorizontalAlignment.Right; return t; }

        void AddPair(TableLayoutPanel t, int row, Label labA, TextBox a, Label labB, TextBox b)
        {
            t.Controls.Add(Field(labA, a), 0, row);
            t.Controls.Add(Field(labB, b), 1, row);
        }

        void AddNamed(TableLayoutPanel t, int row, string n1, TextBox a, string n2, TextBox b)
        {
            Label l1 = new Label(); l1.Text = n1;
            t.Controls.Add(Field(l1, a), 0, row);
            if (b != null) { Label l2 = new Label(); l2.Text = n2; t.Controls.Add(Field(l2, b), 1, row); }
        }

        FlowLayoutPanel Field(Label l, TextBox box)
        {
            FlowLayoutPanel f = new FlowLayoutPanel(); f.AutoSize = true; f.WrapContents = false; f.Margin = new Padding(0, 2, 12, 2);
            l.AutoSize = true; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 6, 4, 2);
            Label u = new Label(); u.Text = "mm"; u.AutoSize = true; u.Margin = new Padding(2, 6, 0, 2);
            if (box == tN || box == tRibs) u.Text = "";
            f.Controls.Add(l); f.Controls.Add(box); f.Controls.Add(u);
            return f;
        }

        void ApplyMode()
        {
            bool tube = rbTube.Checked;
            labTop.Text = tube ? "上口（不用）" : "上口对边";
            labBot.Text = tube ? "对边" : "下口对边";
            tTop.ReadOnly = tube;
            tTop.BackColor = tube ? Color.Gainsboro : SystemColors.Window;
        }

        void SetInputs(Inputs i)
        {
            bool old = loading; loading = true;
            rbTaper.Checked = !i.Straight; rbTube.Checked = i.Straight;
            tTop.Text = Model.Fmt(i.Top); tBot.Text = Model.Fmt(i.Bot); tH.Text = Model.Fmt(i.H);
            tN.Text = i.N.ToString(IC); tRibs.Text = i.Ribs.ToString(IC);
            tPitch.Text = Model.Fmt(i.Pitch); tCorner.Text = Model.Fmt(i.Corner);
            loading = old;
            ApplyMode();
        }

        void LoadSample()
        {
            SetInputs(new Inputs());
            Recalc();
        }

        static double Num(TextBox t, out bool ok)
        {
            double v; ok = double.TryParse((t.Text ?? "").Trim(), NumberStyles.Float, IC, out v);
            if (!t.ReadOnly) t.BackColor = ok ? SystemColors.Window : Color.MistyRose;
            return v;
        }

        static int Whole(TextBox t, out bool ok)
        {
            double v; ok = double.TryParse((t.Text ?? "").Trim(), NumberStyles.Float, IC, out v);
            int n = (int)Math.Round(v);
            if (ok && Math.Abs(v - n) > 1e-6) ok = false;
            t.BackColor = ok ? SystemColors.Window : Color.MistyRose;
            return n;
        }

        Inputs Read(out string err)
        {
            err = null; Inputs i = new Inputs(); bool ok, all = true;
            i.Straight = rbTube.Checked;
            i.Top = Num(tTop, out ok); all &= ok || i.Straight;
            i.Bot = Num(tBot, out ok); all &= ok;
            i.H = Num(tH, out ok); all &= ok;
            i.N = Whole(tN, out ok); all &= ok;
            i.Ribs = Whole(tRibs, out ok); all &= ok;
            i.Pitch = Num(tPitch, out ok); all &= ok;
            i.Corner = Num(tCorner, out ok); all &= ok;
            if (i.Straight) i.Top = i.Bot;
            if (!all) err = "有输入不是数字（红底的格子）";
            return i;
        }

        void Flush() { if (deb != null && deb.Enabled) { deb.Stop(); Recalc(); } }
        bool inputBad;

        void Recalc()
        {
            if (deb != null) deb.Stop();
            ApplyMode();
            string err; Inputs i = Read(out err);
            inputBad = err != null;
            if (err != null && cur != null)
            {
                stLabel.ForeColor = Color.DarkOrange; stLabel.Text = "输入中：有格子还不是数字，图形保持上一次的结果";
                return;
            }
            Result r = err != null ? new Result() : Model.Build(i, set);
            if (err != null) r.Error = err;
            cur = r;
            preview.Res = r; preview.Invalidate();
            if (!r.Ok) { stLabel.ForeColor = Color.Firebrick; stLabel.Text = r.Error; return; }
            stLabel.ForeColor = r.Warnings.Count > 0 ? Color.DarkOrange : Color.DarkGreen;
            string warn = r.Warnings.Count > 0 ? r.Warnings[0] + "　" : "";
            stLabel.Text = warn + r.Summary;
        }

        void OpenSettings()
        {
            using (SettingsForm f = new SettingsForm(set, Font))
            {
                if (f.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    set = f.S; Recalc(); try { SaveIni(); } catch { }
                }
            }
        }

        void About()
        {
            MessageBox.Show(this,
                "六边锥台 / 直筒\n\n（FS钣金展开 模块）\n\n" +
                "输入上下口对边（平边到平边）和垂直高。斜高 = √(垂直高² + ((下口−上口)/2)²)，按输入重算，不沿用样板里高 700 留下的旧斜率。\n" +
                "直筒上下口一样大，只填一个对边，每面是长方形。直筒的压筋刻线不往外偏 8，大小头才偏。\n\n" +
                "每个面一块。默认六边：5 个整面，1 个开门面拆成左条、中片、右条，间隔 3 mm。中片宽默认 648。离顶边 150 有切断线，线上方开控制器口 55×85。\n" +
                "筋压好后口宽 24，展开画成 10-20-10，共 40。刻线在筋中心两侧，大小头间距 56，长 20。默认每面 3 条、间距 150，按面中心对称。\n" +
                "每个角切掉 100。耳朵宽不随边数变，都是角切 × sin(60°)，角切改了耳朵宽跟着变。角切 100 时是 86.6。\n" +
                "折弯角度 = 180° − 180°/边数，六边 150°。整面和中片标在上口两角，侧条只标在耳根上口的短刻线旁。\n\n" +
                "边数可以改。奇数边没有真正平行的两条边，对边按内切圆直径理解。中片在更窄的面上放不下时会收窄，状态栏会写。\n" +
                "DXF 为 AutoCAD 2000（AC1015，GBK）。图层 1 是轮廓、孔、切断线和刻线，TEXT 是角度字，切割时不要选 TEXT。\n" +
                "重复件逐块画出，不标数量。参数在 HexFrustum.ini。F2 打开设置。",
                "关于 六边锥台 / 直筒", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Export()
        {
            Flush();
            if (inputBad) { MessageBox.Show(this, "有格子还不是数字，先改好再导出。", "六边锥台 / 直筒"); return; }
            if (cur == null || !cur.Ok) { MessageBox.Show(this, "参数有误，不能导出：" + (cur == null ? "" : cur.Error), "六边锥台 / 直筒"); return; }
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "选择保存 DXF 的文件夹";
                string dir = lastDir;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Path.GetDirectoryName(Application.ExecutablePath);
                d.SelectedPath = dir;
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                ExportTo(d.SelectedPath);
            }
        }

        public void ExportTo(string dir)
        {
            try
            {
                string err; Inputs i = Read(out err);
                string fn = Path.Combine(dir, Model.FileName(i, cur));
                Model.Save(cur, set, fn);
                if (Silent) return;
                lastDir = dir; SaveIni();
                stLabel.ForeColor = Color.DarkGreen; stLabel.Text = "已导出 " + Path.GetFileName(fn);
                MessageBox.Show(this, "已导出：\n" + fn, "六边锥台 / 直筒", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (Silent) { File.WriteAllText(Path.Combine(dir, "export_error.txt"), ex.ToString()); return; }
                MessageBox.Show(this, "导出失败：" + ex.Message, "六边锥台 / 直筒", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void SaveIni()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; 六边锥台 / 直筒 设置（可删，删了恢复默认）");
            sb.AppendLine("[输入]");
            sb.AppendLine("straight=" + (rbTube.Checked ? 1 : 0));
            sb.AppendLine("top=" + tTop.Text.Trim()); sb.AppendLine("bot=" + tBot.Text.Trim());
            sb.AppendLine("H=" + tH.Text.Trim());
            sb.AppendLine("n=" + tN.Text.Trim()); sb.AppendLine("ribs=" + tRibs.Text.Trim());
            sb.AppendLine("pitch=" + tPitch.Text.Trim()); sb.AppendLine("corner=" + tCorner.Text.Trim());
            sb.AppendLine("view=" + Math.Max(0, cbView.SelectedIndex));
            if (!string.IsNullOrEmpty(lastDir)) sb.AppendLine("lastDir=" + lastDir);
            sb.AppendLine("[设置]");
            foreach (string k in Settings.Keys) sb.AppendLine(k + "=" + Model.Fmt(set.Get(k)));
            sb.AppendLine("textOn=" + (set.textOn ? 1 : 0));
            sb.AppendLine("angleOn=" + (set.angleOn ? 1 : 0));
            File.WriteAllText(IniPath, sb.ToString(), Encoding.UTF8);
        }

        void LoadIni(Inputs i, out int view)
        {
            view = 2;
            if (!File.Exists(IniPath)) return;
            Dictionary<string, string> m = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(IniPath, Encoding.UTF8))
            { int k = line.IndexOf('='); if (k > 0 && !line.TrimStart().StartsWith(";")) m[line.Substring(0, k).Trim()] = line.Substring(k + 1).Trim(); }
            i.Straight = G(m, "straight", 0) != 0;
            i.Top = G(m, "top", i.Top); i.Bot = G(m, "bot", i.Bot); i.H = G(m, "H", i.H);
            i.N = (int)G(m, "n", i.N); i.Ribs = (int)G(m, "ribs", i.Ribs);
            i.Pitch = G(m, "pitch", i.Pitch); i.Corner = G(m, "corner", i.Corner);
            view = (int)G(m, "view", 1);
            string ld; if (m.TryGetValue("lastDir", out ld)) lastDir = ld;
            foreach (string k in Settings.Keys) set.Set(k, G(m, k, set.Get(k)));
            set.textOn = G(m, "textOn", 0) != 0;
            set.angleOn = G(m, "angleOn", 1) != 0;
        }

        static double G(Dictionary<string, string> m, string k, double def)
        { string v; double x; return m.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, IC, out x) ? x : def; }
    }
}
