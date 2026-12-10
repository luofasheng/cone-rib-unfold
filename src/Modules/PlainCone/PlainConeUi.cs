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

namespace PlainCone
{
    class PreviewPanel : Panel
    {
        public Result Res;
        public int Sel;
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
            if (Sel == 6) DrawPlan(g);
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
            if (Sel == 1) return p.Group == "扇形";
            if (Sel == 2) return p.Name.IndexOf("门洞") >= 0 && p.Group == "扇形";
            if (Sel == 3) return p.Group == "门板";
            if (Sel == 4) return p.Group == "弯条";
            if (Sel == 5) return p.Group == "竖条";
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
            string title = Sel == 1 ? "扇形" : Sel == 2 ? "开门洞的那片" : Sel == 3 ? "门板" : Sel == 4 ? "弯条" : Sel == 5 ? "竖条" : "全部零件";
            Legend(g, title + "　" + Res.Summary + "　黑切割 蓝孔 红刻线", Brushes.Navy);
            double sc, ox, oy; Fit(x0, y0, x1, y1, out sc, out ox, out oy);
            using (Pen cut = new Pen(Color.Black, Math.Max(1f, k)))
            using (Pen hole = new Pen(Color.FromArgb(30, 70, 140), Math.Max(1f, k)))
            using (Pen tick = new Pen(Color.Firebrick, Math.Max(1f, k)))
            {
                foreach (Piece p in list)
                    foreach (Seg s in p.Segs)
                    {
                        Pen pen = tick;
                        if (s.Layer == "2") pen = tick;
                        else if (s.Kind == 3 && s.P.Count == 4) pen = hole;
                        else pen = cut;
                        DrawSeg(g, pen, s, p.OffX, p.OffY, sc, ox, oy);
                    }
            }
        }

        void DrawPlan(Graphics g)
        {
            if (Res.Plan.Count < 4) return;
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (Pt p in Res.Plan) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            Legend(g, "正视（外径，不扣板厚）　上 " + Model.Fmt(Res.SmallD) + "  下 " + Model.Fmt(Res.BigD) + "  高 " + Model.Fmt(Res.H) + "  母线 " + Model.Fmt(Res.L), Brushes.Navy);
            double sc, ox, oy; Fit(x0, y0, x1, y1, out sc, out ox, out oy);
            using (Pen pen = new Pen(Color.RoyalBlue, 2f * k))
            {
                for (int i = 0; i < Res.Plan.Count; i++)
                {
                    Pt a = Res.Plan[i], b = Res.Plan[(i + 1) % Res.Plan.Count];
                    g.DrawLine(pen, (float)(ox + a.X * sc), (float)(oy - a.Y * sc), (float)(ox + b.X * sc), (float)(oy - b.Y * sc));
                }
            }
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
                double bul = i < s.Bulge.Count ? s.Bulge[i] : 0;
                if (Math.Abs(bul) < 1e-9)
                    g.DrawLine(pen, (float)(ox + (a.X + dx) * sc), (float)(oy - (a.Y + dy) * sc),
                        (float)(ox + (b.X + dx) * sc), (float)(oy - (b.Y + dy) * sc));
                else DrawBulge(g, pen, a, b, bul, dx, dy, sc, ox, oy);
            }
        }

        static void DrawBulge(Graphics g, Pen pen, Pt a, Pt b, double bul, double dx, double dy, double sc, double ox, double oy)
        {
            double dx0 = b.X - a.X, dy0 = b.Y - a.Y;
            double len = Math.Sqrt(dx0 * dx0 + dy0 * dy0);
            if (len < 1e-9) return;
            double theta = 4.0 * Math.Atan(bul);
            double R = len * (1.0 + bul * bul) / (4.0 * Math.Abs(bul));
            double mx = (a.X + b.X) / 2.0, my = (a.Y + b.Y) / 2.0;
            double nx = -dy0 / len, ny = dx0 / len;
            double sag = R - Math.Sqrt(Math.Max(0, R * R - (len / 2) * (len / 2)));
            if (Math.Abs(theta) > Math.PI) sag = 2 * R - sag;
            double sgn = bul < 0 ? 1 : -1;
            // 弓高在弦的凸侧，圆心在对面。和弓高同一侧时，扁弧会绕着错误的圆心画出去。
            double cx = mx - nx * (R - sag) * sgn;
            double cy = my - ny * (R - sag) * sgn;
            if (Math.Abs(Math.Abs(bul) - 1) < 1e-6) { cx = mx; cy = my; }
            double a0 = Math.Atan2(a.Y - cy, a.X - cx);
            // Graphics.DrawArc 要画整圆的外接矩形。半径上千像素时扁弧会画飞，改成按像素误差折线。
            double radiusPx = Math.Abs(R * sc);
            double maxStep = 0.25;
            if (radiusPx > 1)
            {
                double step = Math.Sqrt(4.0 / radiusPx);
                if (step < maxStep) maxStep = step;
                if (maxStep < 0.01) maxStep = 0.01;
            }
            int steps = (int)Math.Ceiling(Math.Abs(theta) / maxStep);
            if (steps < 2) steps = 2;
            if (steps > 360) steps = 360;
            float px = (float)(ox + (a.X + dx) * sc);
            float py = (float)(oy - (a.Y + dy) * sc);
            for (int i = 1; i <= steps; i++)
            {
                float qx, qy;
                if (i == steps)
                {
                    qx = (float)(ox + (b.X + dx) * sc);
                    qy = (float)(oy - (b.Y + dy) * sc);
                }
                else
                {
                    double t = a0 + theta * i / (double)steps;
                    double x = cx + R * Math.Cos(t);
                    double y = cy + R * Math.Sin(t);
                    qx = (float)(ox + (x + dx) * sc);
                    qy = (float)(oy - (y + dy) * sc);
                }
                g.DrawLine(pen, px, py, qx, qy);
                px = qx; py = qy;
            }
        }
    }

    class SettingsForm : Form
    {
        public Settings S;
        Dictionary<string, TextBox> tb = new Dictionary<string, TextBox>();
        CheckBox cbText;
        static readonly string[][] Groups = {
            new string[] { "接缝", "flange|折边宽（不扣折弯）|mm", "notchW|缺口宽|mm", "notchL|缺口长（沿母线）|mm" },
            new string[] { "门板", "doorShrink|门比门口小|mm", "doorLip|上下弧两端直边|mm", "tickLen|刻线长|mm", "tickPitch|第二条刻线离接点|mm" },
            new string[] { "弯条", "openStripW|门洞弯条宽|mm", "openLip|门洞弯条弧侧平头|mm", "doorStripW|门板弯条宽|mm", "doorStripLip|门板弯条弧侧平头|mm", "stripShoulder|直边两端内收|mm" },
            new string[] { "竖条与排版", "vertW|竖条宽（中线平分）|mm", "vertCount|竖条数量|", "gap|零件间距|mm" },
        };

        public SettingsForm(Settings s, Font font)
        {
            S = s.Clone();
            Text = "普通圆锥 设置"; Font = font; FormBorderStyle = FormBorderStyle.Sizable;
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
                if (grp[0] == "接缝")
                {
                    cbText = new CheckBox(); cbText.Text = "DXF 写零件名（TEXT 层，切割时不要选这层）"; cbText.AutoSize = true; cbText.Checked = S.textOn;
                    t.Controls.Add(cbText, 0, row); t.SetColumnSpan(cbText, 3); row++;
                    Label note = new Label(); note.AutoSize = true; note.ForeColor = Color.DimGray; note.MaximumSize = new Size(fh * 36, 0);
                    note.Text = "折边按这里的宽度画，不扣折弯量。缺口宽和折边宽都是 6 时，接缝是矩形缺口：沿母线让出缺口长，再垂直出去折边宽。两个数不一样时，端部多一个台阶。竖条长度跟门洞径向走，中线把宽度分成两半。";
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
                cbText.Checked = d.textOn;
            };
            bar.Controls.Add(ok); bar.Controls.Add(cancel); bar.Controls.Add(def);
            Controls.Add(scroll); Controls.Add(bar);
            AcceptButton = ok; CancelButton = cancel;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(wa.Width - 40, fh * 62), Math.Min(wa.Height - 80, fh * 28));
        }

        bool Collect()
        {
            foreach (KeyValuePair<string, TextBox> kv in tb)
            {
                double v;
                if (!double.TryParse(kv.Value.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                { MessageBox.Show(this, "这一项不是数字：" + kv.Key, "普通圆锥"); kv.Value.Focus(); return false; }
                S.Set(kv.Key, v);
            }
            S.textOn = cbText.Checked;
            return true;
        }
    }

    /// <summary>普通圆锥输入页。算法在 Model。</summary>
    class PlainConePanel : UserControl
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        Settings set = new Settings();
        RadioButton rbL, rbH;
        TextBox td, tD, tL, tH, tPieces, tDoorRad, tDoorW, tLeft, tBottom, tCtrlRad, tCtrlW, tGap;
        CheckBox cbDoor, cbCtrl;
        ComboBox cbView;
        PreviewPanel preview;
        StatusStrip status; ToolStripStatusLabel stLabel;
        Result cur;
        bool loading = true;
        string lastDir;
        Timer deb;
        public bool Silent = false;

        string IniPath { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "PlainCone.ini"); } }

        public PlainConePanel()
        {
            Font = Program.CjkFont(9f, FontStyle.Regular);
            Dock = DockStyle.Fill;
            int fh = Font.Height;

            td = Tb(); tD = Tb(); tL = Tb(); tH = Tb(); tPieces = Tb();
            tDoorRad = Tb(); tDoorW = Tb(); tLeft = Tb(); tBottom = Tb();
            tCtrlRad = Tb(); tCtrlW = Tb(); tGap = Tb();
            cbDoor = new CheckBox(); cbDoor.Text = "门"; cbDoor.AutoSize = true; cbDoor.Checked = true;
            cbCtrl = new CheckBox(); cbCtrl.Text = "控制器口"; cbCtrl.AutoSize = true; cbCtrl.Checked = true;

            rbL = new RadioButton(); rbL.Text = "输入母线长"; rbL.AutoSize = true;
            rbH = new RadioButton(); rbH.Text = "输入垂直高"; rbH.AutoSize = true;
            Label mode = new Label(); mode.Text = "驱动"; mode.AutoSize = true; mode.Font = new Font(Font, FontStyle.Bold); mode.ForeColor = Color.Navy; mode.Margin = new Padding(0, 6, 8, 0);
            FlowLayoutPanel fr = new FlowLayoutPanel(); fr.AutoSize = true;
            fr.Controls.Add(mode); fr.Controls.Add(rbL); fr.Controls.Add(rbH);

            TableLayoutPanel grid = new TableLayoutPanel(); grid.AutoSize = true; grid.ColumnCount = 2;
            AddPair(grid, 0, "小口外径", td, "大口外径", tD);
            AddPair(grid, 1, "母线长", tL, "垂直高", tH);
            grid.Controls.Add(Field("等分数", tPieces, "片"), 0, 2);
            AddPair(grid, 3, "门洞径向", tDoorRad, "门洞宽", tDoorW);
            AddPair(grid, 4, "左边距", tLeft, "下边距", tBottom);
            AddPair(grid, 5, "控制器径向", tCtrlRad, "控制器宽", tCtrlW);
            AddPair(grid, 6, "控制器离门洞", tGap, "", null);
            FlowLayoutPanel switches = new FlowLayoutPanel(); switches.AutoSize = true; switches.WrapContents = false;
            Label sw = new Label(); sw.Text = "开孔"; sw.AutoSize = true; sw.Font = new Font(Font, FontStyle.Bold); sw.ForeColor = Color.Navy; sw.Margin = new Padding(0, 6, 8, 0);
            switches.Controls.Add(sw); switches.Controls.Add(cbDoor); switches.Controls.Add(cbCtrl);

            Label hint = new Label(); hint.AutoSize = true; hint.MaximumSize = new Size(fh * 42, 0); hint.ForeColor = Color.DimGray;
            hint.Text = "直径是外径，母线是外表面母线，不扣板厚。填母线或垂直高其中一项，另一项按上下口外径算出。等分数把整圈平分，每片一样，默认 2。"
                + "门和控制器口默认都开，只开在其中一片上。门关掉后，门洞、门板、四条弯条、竖条和控制器口都不出。门开着时可以单独关掉控制器口。"
                + "左边距沿门洞外弧，从左侧接缝射线量到门洞左边（不是外侧 6 mm 折边）。下边距是门洞外弧离大口弧的径向距离，上边距不跟它对称。"
                + "门比门口小 7 mm：径向、宽度都减 7，上下左右各收一半。控制器口和门洞共用内弧，在门洞右侧，间距沿内弧量。";

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Fill; left.AutoScroll = true; left.FlowDirection = FlowDirection.TopDown; left.WrapContents = false; left.Padding = new Padding(4);
            left.Controls.Add(fr); left.Controls.Add(grid); left.Controls.Add(switches); left.Controls.Add(hint);

            FlowLayoutPanel bar = new FlowLayoutPanel(); bar.Dock = DockStyle.Bottom; bar.AutoSize = true; bar.Padding = new Padding(6);
            Button bExp = new Button(); bExp.Text = "导出 DXF…"; bExp.AutoSize = true; bExp.Font = new Font(Font, FontStyle.Bold); bExp.Click += delegate { Export(); };
            Button bSet = new Button(); bSet.Text = "设置 (F2)"; bSet.AutoSize = true; bSet.Click += delegate { OpenSettings(); };
            Button bSample = new Button(); bSample.Text = "样板 1000/1200/645"; bSample.AutoSize = true; bSample.Click += delegate { LoadSample(); };
            Button bAbout = new Button(); bAbout.Text = "说明"; bAbout.AutoSize = true; bAbout.Click += delegate { About(); };
            bar.Controls.Add(bExp); bar.Controls.Add(bSet); bar.Controls.Add(bSample); bar.Controls.Add(bAbout);

            TableLayoutPanel right = new TableLayoutPanel(); right.Dock = DockStyle.Fill; right.ColumnCount = 1; right.RowCount = 2; right.Margin = new Padding(8, 0, 0, 0);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            FlowLayoutPanel vbar = new FlowLayoutPanel(); vbar.AutoSize = true;
            Label vl = new Label(); vl.Text = "预览"; vl.AutoSize = true; vl.Margin = new Padding(3, 7, 4, 0);
            cbView = new ComboBox(); cbView.DropDownStyle = ComboBoxStyle.DropDownList; cbView.Width = fh * 12;
            cbView.Items.AddRange(new object[] { "全部零件", "扇形", "门洞片", "门板", "弯条", "竖条", "正视" });
            vbar.Controls.Add(vl); vbar.Controls.Add(cbView);
            preview = new PreviewPanel(); preview.Dock = DockStyle.Fill; preview.Font = Font; preview.BorderStyle = BorderStyle.FixedSingle;
            right.Controls.Add(vbar, 0, 0); right.Controls.Add(preview, 0, 1);

            TableLayoutPanel main = new TableLayoutPanel(); main.Dock = DockStyle.Fill; main.ColumnCount = 2; main.Padding = new Padding(6, 4, 6, 4);
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f)); main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            main.Controls.Add(left, 0, 0); main.Controls.Add(right, 1, 0);

            status = new StatusStrip(); stLabel = new ToolStripStatusLabel(); stLabel.Spring = true; stLabel.TextAlign = ContentAlignment.MiddleLeft; status.Items.Add(stLabel);
            Controls.Add(main); Controls.Add(bar); Controls.Add(status);

            deb = new Timer(); deb.Interval = 300; deb.Tick += delegate { deb.Stop(); Recalc(); };
            EventHandler tch = delegate { if (!loading) { deb.Stop(); deb.Start(); } };
            EventHandler flush = delegate { if (deb.Enabled) { deb.Stop(); Recalc(); } };
            foreach (TextBox x in new TextBox[] { td, tD, tL, tH, tPieces, tDoorRad, tDoorW, tLeft, tBottom, tCtrlRad, tCtrlW, tGap })
            {
                x.TextChanged += tch; x.Leave += flush;
                x.KeyDown += (ss, ee) => { if (ee.KeyCode == Keys.Enter) { ee.SuppressKeyPress = true; Flush(); } };
            }
            rbL.CheckedChanged += delegate { if (!loading) { ApplyMode(); deb.Stop(); Recalc(); } };
            cbDoor.CheckedChanged += delegate { DoorSwitch(); if (!loading) { deb.Stop(); Recalc(); } };
            cbCtrl.CheckedChanged += delegate { if (!loading) { deb.Stop(); Recalc(); } };
            cbView.SelectedIndexChanged += delegate { preview.Sel = cbView.SelectedIndex; preview.Invalidate(); };

            Inputs init = new Inputs(); int view = 0;
            try { LoadIni(init, out view); } catch { }
            SetInputs(init);
            cbView.SelectedIndex = Math.Max(0, Math.Min(6, view));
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

        void AddPair(TableLayoutPanel t, int row, string n1, TextBox a, string n2, TextBox b)
        {
            t.Controls.Add(Field(n1, a), 0, row);
            if (b != null) t.Controls.Add(Field(n2, b), 1, row);
        }

        FlowLayoutPanel Field(string name, TextBox box) { return Field(name, box, "mm"); }

        FlowLayoutPanel Field(string name, TextBox box, string unit)
        {
            FlowLayoutPanel f = new FlowLayoutPanel(); f.AutoSize = true; f.WrapContents = false; f.Margin = new Padding(0, 2, 12, 2);
            Label l = new Label(); l.Text = name; l.AutoSize = true; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 6, 4, 2);
            Label u = new Label(); u.Text = unit; u.AutoSize = true; u.Margin = new Padding(2, 6, 0, 2);
            f.Controls.Add(l); f.Controls.Add(box); f.Controls.Add(u);
            return f;
        }

        void DoorSwitch()
        {
            if (!cbDoor.Checked)
            {
                if (cbCtrl.Checked) cbCtrl.Checked = false;
                cbCtrl.Enabled = false;
            }
            else cbCtrl.Enabled = true;
        }

        void ApplyMode()
        {
            bool useL = rbL.Checked;
            tL.ReadOnly = !useL; tH.ReadOnly = useL;
            tL.BackColor = useL ? SystemColors.Window : Color.Gainsboro;
            tH.BackColor = useL ? Color.Gainsboro : SystemColors.Window;
        }

        void SetInputs(Inputs i)
        {
            bool old = loading; loading = true;
            rbL.Checked = i.UseL; rbH.Checked = !i.UseL;
            td.Text = Model.Fmt(i.d); tD.Text = Model.Fmt(i.D);
            tL.Text = Model.Fmt(i.L); tH.Text = Model.Fmt(i.H);
            tDoorRad.Text = Model.Fmt(i.doorRad); tDoorW.Text = Model.Fmt(i.doorW);
            tLeft.Text = Model.Fmt(i.doorLeft); tBottom.Text = Model.Fmt(i.doorBottom);
            tCtrlRad.Text = Model.Fmt(i.ctrlRad); tCtrlW.Text = Model.Fmt(i.ctrlW); tGap.Text = Model.Fmt(i.ctrlGap);
            tPieces.Text = i.Pieces.ToString(IC);
            cbDoor.Checked = i.DoorOn; cbCtrl.Checked = i.DoorOn && i.CtrlOn;
            DoorSwitch();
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
            t.BackColor = (t.ReadOnly ? Color.Gainsboro : (ok ? SystemColors.Window : Color.MistyRose));
            return v;
        }

        Inputs Read(out string err)
        {
            err = null; Inputs i = new Inputs(); bool ok, all = true;
            i.UseL = rbL.Checked;
            i.d = Num(td, out ok); all &= ok; i.D = Num(tD, out ok); all &= ok;
            i.L = Num(tL, out ok); all &= ok; i.H = Num(tH, out ok); all &= ok;
            i.doorRad = Num(tDoorRad, out ok); all &= ok; i.doorW = Num(tDoorW, out ok); all &= ok;
            i.doorLeft = Num(tLeft, out ok); all &= ok; i.doorBottom = Num(tBottom, out ok); all &= ok;
            i.ctrlRad = Num(tCtrlRad, out ok); all &= ok; i.ctrlW = Num(tCtrlW, out ok); all &= ok;
            i.ctrlGap = Num(tGap, out ok); all &= ok;
            int pcs;
            string ps = (tPieces.Text ?? "").Trim();
            bool pok = int.TryParse(ps, NumberStyles.Integer, IC, out pcs) && pcs >= 1;
            tPieces.BackColor = pok ? SystemColors.Window : Color.MistyRose;
            if (pok) i.Pieces = pcs;
            i.DoorOn = cbDoor.Checked;
            i.CtrlOn = cbDoor.Checked && cbCtrl.Checked;
            if (!pok) err = "等分数必须是大于等于 1 的整数";
            else if (!all) err = "有输入不是数字（红底的格子）";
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
            if (err != null && cur != null && err.IndexOf("等分数") < 0)
            {
                stLabel.ForeColor = Color.DarkOrange; stLabel.Text = "输入中：有格子还不是数字，图形保持上一次的结果";
                return;
            }
            Result r = err != null ? new Result() : Model.Build(i, set);
            if (err != null) r.Error = err;
            if (r.Ok)
            {
                bool old = loading; loading = true;
                if (i.UseL) tH.Text = Model.Fmt(r.H); else tL.Text = Model.Fmt(r.L);
                loading = old;
                ApplyMode();
            }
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
                "普通圆锥\n\n（FS钣金展开 模块）\n\n" +
                "按圆锥台公式展开。直径用外径，母线是外表面母线，不扣板厚。等分数默认 2，整圈平分，每片一样。\n" +
                "小口展开半径 Ri = 母线 × 小口半径 / (大口半径 − 小口半径)，大口半径 = Ri + 母线。\n" +
                "样板半径比这个公式大约小 3.27，那是按 1.0 板做的，这里不跟样板半径。\n\n" +
                "两侧各加立边折边，默认宽 6，按 6 画，不扣折弯。上下两头各一个缺口，默认宽 6、沿母线长 20。F2 里都能改。\n" +
                "两个宽度一样时，缺口是矩形：弧一直到接缝射线，再沿射线让出缺口长，然后垂直出去折边宽。\n\n" +
                "门洞宽是外弧弦长。左边距沿门洞外弧，从左侧接缝射线量（不是从外侧 6 mm 边量）。下边距是门洞外弧离大口弧的距离，上边距 = 母线 − 径向 − 下边距。\n" +
                "控制器口和门洞内弧在同一个圆上，画在门洞右侧，间距沿这条内弧量。控制器宽是内弧弦长。\n" +
                "门比门口小 7：径向减 7（上下各 3.5），宽度两侧沿弧各收 3.5。门板上下弧两端各有 25 的直边，四角各两条 15 的刻线。\n\n" +
                "门和控制器口默认都开，只开在其中一片上。门关掉后，门洞、门板、四条弯条、竖条和控制器口都不出。门开着时可以单独关掉控制器口，这时只去掉扇形上的控制器口。\n" +
                "门开着时导出：扇形（一片开门洞，控制器口开着再加控制器口）、门板 1、弯条 4（门洞上下、门板上下）、竖条 70×门洞径向，中线分成两个 35。重复件逐块画出。等分数放不下门洞时会提示，不画图。\n" +
                "DXF 为 AutoCAD 2000（AC1015，GBK）。图层 1 = 轮廓和孔，图层 2 = 门板刻线。\n" +
                "参数在 PlainCone.ini。F2 打开设置。",
                "关于 普通圆锥", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Export()
        {
            Flush();
            if (inputBad) { MessageBox.Show(this, "有格子还不是数字，先改好再导出。", "普通圆锥"); return; }
            if (cur == null || !cur.Ok) { MessageBox.Show(this, "参数有误，不能导出：" + (cur == null ? "" : cur.Error), "普通圆锥"); return; }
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
                string fn = Path.Combine(dir, Model.FileName(cur));
                Model.Save(cur, set, fn);
                if (Silent) return;
                lastDir = dir; SaveIni();
                stLabel.ForeColor = Color.DarkGreen; stLabel.Text = "已导出 " + Path.GetFileName(fn);
                MessageBox.Show(this, "已导出：\n" + fn, "普通圆锥", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (Silent) { File.WriteAllText(Path.Combine(dir, "export_error.txt"), ex.ToString()); return; }
                MessageBox.Show(this, "导出失败：" + ex.Message, "普通圆锥", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void SaveIni()
        {
            string err; Inputs i = Read(out err);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; 普通圆锥 设置（可删，删了恢复默认）");
            sb.AppendLine("[输入]");
            sb.AppendLine("useL=" + (rbL.Checked ? 1 : 0));
            sb.AppendLine("d=" + td.Text.Trim()); sb.AppendLine("D=" + tD.Text.Trim());
            sb.AppendLine("L=" + tL.Text.Trim()); sb.AppendLine("H=" + tH.Text.Trim());
            sb.AppendLine("doorRad=" + tDoorRad.Text.Trim()); sb.AppendLine("doorW=" + tDoorW.Text.Trim());
            sb.AppendLine("doorLeft=" + tLeft.Text.Trim()); sb.AppendLine("doorBottom=" + tBottom.Text.Trim());
            sb.AppendLine("ctrlRad=" + tCtrlRad.Text.Trim()); sb.AppendLine("ctrlW=" + tCtrlW.Text.Trim());
            sb.AppendLine("ctrlGap=" + tGap.Text.Trim());
            sb.AppendLine("pieces=" + tPieces.Text.Trim());
            sb.AppendLine("door=" + (cbDoor.Checked ? 1 : 0));
            sb.AppendLine("ctrl=" + (cbDoor.Checked && cbCtrl.Checked ? 1 : 0));
            sb.AppendLine("view=" + Math.Max(0, cbView.SelectedIndex));
            if (!string.IsNullOrEmpty(lastDir)) sb.AppendLine("lastDir=" + lastDir);
            sb.AppendLine("[设置]");
            foreach (string k in Settings.Keys) sb.AppendLine(k + "=" + Model.Fmt(set.Get(k)));
            sb.AppendLine("textOn=" + (set.textOn ? 1 : 0));
            File.WriteAllText(IniPath, sb.ToString(), Encoding.UTF8);
        }

        void LoadIni(Inputs i, out int view)
        {
            view = 0;
            if (!File.Exists(IniPath)) return;
            Dictionary<string, string> m = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(IniPath, Encoding.UTF8))
            { int k = line.IndexOf('='); if (k > 0 && !line.StartsWith(";")) m[line.Substring(0, k).Trim()] = line.Substring(k + 1).Trim(); }
            i.UseL = G(m, "useL", 1) != 0;
            i.d = G(m, "d", i.d); i.D = G(m, "D", i.D);
            i.L = G(m, "L", i.L); i.H = G(m, "H", i.H);
            i.doorRad = G(m, "doorRad", i.doorRad); i.doorW = G(m, "doorW", i.doorW);
            i.doorLeft = G(m, "doorLeft", i.doorLeft); i.doorBottom = G(m, "doorBottom", i.doorBottom);
            i.ctrlRad = G(m, "ctrlRad", i.ctrlRad); i.ctrlW = G(m, "ctrlW", i.ctrlW); i.ctrlGap = G(m, "ctrlGap", i.ctrlGap);
            int pcs = (int)G(m, "pieces", i.Pieces);
            if (pcs >= 1) i.Pieces = pcs;
            i.DoorOn = G(m, "door", 1) != 0;
            i.CtrlOn = G(m, "ctrl", 1) != 0;
            if (!i.DoorOn) i.CtrlOn = false;
            view = (int)G(m, "view", 0);
            string ld; if (m.TryGetValue("lastDir", out ld)) lastDir = ld;
            foreach (string k in Settings.Keys) set.Set(k, G(m, k, set.Get(k)));
            set.textOn = G(m, "textOn", 0) != 0;
        }

        static double G(Dictionary<string, string> m, string k, double def)
        { string v; double x; return m.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, IC, out x) ? x : def; }
    }
}
