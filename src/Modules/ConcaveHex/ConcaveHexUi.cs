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

namespace ConcaveHex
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
            if (Sel == 5) DrawPlan(g);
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
            if (Sel == 1) return p.Group == "大板" || p.Group == "开门大板";
            if (Sel == 2) return p.Group == "开门大板";
            if (Sel == 3) return p.Group == "门板";
            if (Sel == 4) return p.Group == "弯条";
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
            string title = Sel == 1 ? "大板（一块开门，其余没有门）" : Sel == 2 ? "开门大板" : Sel == 3 ? "门板" : Sel == 4 ? "弯条（门洞上下、门板上下，各 2 根，数量未确认）" : "全部零件";
            Legend(g, title + "　" + Res.Summary, Brushes.Navy);
            double sc, ox, oy; Fit(x0, y0, x1, y1, out sc, out ox, out oy);
            using (Pen cut = new Pen(Color.Black, Math.Max(1f, k)))
            using (Pen tick = new Pen(Color.Firebrick, Math.Max(1f, k)))
            {
                foreach (Piece p in list)
                    foreach (Seg s in p.Segs)
                        DrawSeg(g, s.Layer == "2" ? tick : cut, s, p.OffX, p.OffY, sc, ox, oy);
            }
        }

        void DrawPlan(Graphics g)
        {
            double R = Res.Radius + Model.Corner;
            Legend(g, "俯视：对角 " + Model.Fmt(Res.Diag) + "，对边 " + Model.Fmt(Res.Flat)
                + "。角部平面 86.6，弧向内凹，弧高 50。不进 DXF。", Brushes.Navy);
            double sc, ox, oy; Fit(-R, -R, R, R, out sc, out ox, out oy);
            using (Pen edge = new Pen(Color.Black, Math.Max(1.4f, k)))
            using (Pen arc = new Pen(Color.RoyalBlue, Math.Max(1.4f, k)))
            using (Pen guide = new Pen(Color.DarkRed, Math.Max(1f, k)))
            {
                guide.DashStyle = DashStyle.Dash;
                foreach (Seg s in Res.Plan)
                    DrawSeg(g, s.Kind == 0 ? edge : arc, s, 0, 0, sc, ox, oy);
                if (Res.N % 2 == 0)
                {
                    g.DrawLine(guide, (float)(ox - Res.Radius * sc), (float)oy, (float)(ox + Res.Radius * sc), (float)oy);
                }
            }
        }

        void DrawSeg(Graphics g, Pen pen, Seg s, double dx, double dy, double sc, double ox, double oy)
        {
            if (s.Kind == 0)
            {
                g.DrawLine(pen, (float)(ox + (s.A.X + dx) * sc), (float)(oy - (s.A.Y + dy) * sc),
                    (float)(ox + (s.B.X + dx) * sc), (float)(oy - (s.B.Y + dy) * sc));
                return;
            }
            if (s.Kind != 3) return;
            int n = s.P.Count;
            int last = s.Closed ? n : n - 1;
            for (int i = 0; i < last; i++)
            {
                Pt a = s.P[i], b = s.P[(i + 1) % n];
                double bul = i < s.Bulge.Count ? s.Bulge[i] : 0;
                if (Math.Abs(bul) < 1e-12)
                {
                    g.DrawLine(pen, (float)(ox + (a.X + dx) * sc), (float)(oy - (a.Y + dy) * sc),
                        (float)(ox + (b.X + dx) * sc), (float)(oy - (b.Y + dy) * sc));
                    continue;
                }
                PointF[] poly = Tessellate(a, b, bul, dx, dy, sc, ox, oy);
                if (poly.Length >= 2) g.DrawLines(pen, poly);
            }
        }

        static PointF[] Tessellate(Pt a, Pt b, double bulge, double dx, double dy, double sc, double ox, double oy)
        {
            int steps = 24;
            PointF[] poly = new PointF[steps + 1];
            double theta = 4.0 * Math.Atan(bulge);
            double chordx = b.X - a.X, chordy = b.Y - a.Y;
            double len = Math.Sqrt(chordx * chordx + chordy * chordy);
            double radius = len * (1.0 + bulge * bulge) / (4.0 * Math.Abs(bulge));
            double mx = (a.X + b.X) / 2.0, my = (a.Y + b.Y) / 2.0;
            double nx = -chordy / len, ny = chordx / len;
            double half = len / 2.0;
            double sag = radius - Math.Sqrt(Math.Max(0, radius * radius - half * half));
            if (Math.Abs(theta) > Math.PI) sag = 2.0 * radius - sag;
            double sgn = bulge < 0 ? 1.0 : -1.0;
            double cx = mx + nx * sgn * (sag - radius);
            double cy = my + ny * sgn * (sag - radius);
            double a0 = Math.Atan2(a.Y - cy, a.X - cx);
            double sweep = theta;
            for (int i = 0; i <= steps; i++)
            {
                double t = a0 + sweep * i / steps;
                double x = cx + radius * Math.Cos(t);
                double y = cy + radius * Math.Sin(t);
                poly[i] = new PointF((float)(ox + (x + dx) * sc), (float)(oy - (y + dy) * sc));
            }
            return poly;
        }
    }

    class SettingsForm : Form
    {
        public Settings S;
        Dictionary<string, TextBox> tb = new Dictionary<string, TextBox>();
        CheckBox cbText;
        static readonly string[][] Groups = {
            new string[] { "接缝", "hem|接缝立边|mm", "notch|缺口长|mm", "tickLen|刻线长|mm" },
            new string[] { "门洞", "doorW|门洞宽|mm", "doorH|门洞高|mm", "ribKeep|右边留下|mm", "ribBend|折弯线离右边|mm", "ctrlGap|控制器口离门洞|mm", "ctrlW|控制器口宽|mm", "ctrlH|控制器口高|mm" },
            new string[] { "门板（未确认）", "panelW|门板宽|mm", "panelH|门板高|mm", "panelTickA|外刻线|mm", "panelTickB|内刻线|mm", "panelTickLen|刻线长|mm" },
            new string[] { "弯条（未确认）", "openArc|门洞弯条弧长|mm", "openStripW|门洞弯条名义宽|mm", "openStep|门洞弯条台阶|mm", "doorArc|门板弯条弧长|mm", "doorStripW|门板弯条名义宽|mm", "doorStep|门板弯条台阶|mm" },
            new string[] { "排版", "layoutGap|零件间距|mm" },
        };

        public SettingsForm(Settings s, Font font)
        {
            S = s.Clone();
            Text = "凹弧六边筒 设置"; Font = font; FormBorderStyle = FormBorderStyle.Sizable;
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
                    TextBox x = new TextBox(); x.Width = fh * 7; x.Text = Model.Fmt(S.Get(p[0])); x.TextAlign = HorizontalAlignment.Right;
                    Label u = new Label(); u.Text = p[2]; u.AutoSize = true; u.Anchor = AnchorStyles.Left;
                    t.Controls.Add(l, 0, row); t.Controls.Add(x, 1, row); t.Controls.Add(u, 2, row); row++;
                    tb[p[0]] = x;
                }
                if (grp[0] == "排版")
                {
                    cbText = new CheckBox(); cbText.Text = "DXF 写零件名（TEXT 层，切割时不要选这层）"; cbText.AutoSize = true; cbText.Checked = S.textOn;
                    t.Controls.Add(cbText, 0, row); t.SetColumnSpan(cbText, 3); row++;
                    Label note = new Label(); note.AutoSize = true; note.ForeColor = Color.DimGray; note.MaximumSize = new Size(fh * 36, 0);
                    note.Text = "弧高 50 和角部 86.6 是固定的，不在这里改。门洞、门板、弯条的尺寸是照样板取的，改了按改后的画。";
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
            ClientSize = new Size(Math.Min(wa.Width - 40, fh * 78), Math.Min(wa.Height - 80, fh * 32));
        }

        bool Collect()
        {
            foreach (KeyValuePair<string, TextBox> kv in tb)
            {
                double v;
                if (!double.TryParse(kv.Value.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                { MessageBox.Show(this, "这一项不是数字：" + kv.Key, "凹弧六边筒"); kv.Value.Focus(); return false; }
                S.Set(kv.Key, v);
            }
            S.textOn = cbText.Checked;
            return true;
        }
    }

    /// <summary>凹弧六边筒输入页。算法在 Model。</summary>
    class ConcaveHexPanel : UserControl
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        Settings set = new Settings();
        RadioButton rbDiag, rbFlat;
        TextBox tDiag, tFlat, tH, tN;
        ComboBox cbView;
        PreviewPanel preview;
        StatusStrip status; ToolStripStatusLabel stLabel;
        Result cur;
        bool loading = true;
        string lastDir;
        Timer deb;
        public bool Silent = false;

        string IniPath { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "ConcaveHex.ini"); } }

        public ConcaveHexPanel()
        {
            Font = Program.CjkFont(9f, FontStyle.Regular);
            Dock = DockStyle.Fill;
            int fh = Font.Height;
            tDiag = Tb(); tFlat = Tb(); tH = Tb(); tN = Tb();
            rbDiag = new RadioButton(); rbDiag.Text = "输入对角"; rbDiag.AutoSize = true; rbDiag.Checked = true;
            rbFlat = new RadioButton(); rbFlat.Text = "输入对边"; rbFlat.AutoSize = true;

            FlowLayoutPanel radios = new FlowLayoutPanel(); radios.AutoSize = true; radios.WrapContents = false;
            radios.Controls.Add(rbDiag); radios.Controls.Add(rbFlat);

            TableLayoutPanel grid = new TableLayoutPanel(); grid.AutoSize = true; grid.ColumnCount = 2;
            AddNamed(grid, 0, "对角", tDiag, "对边", tFlat);
            AddNamed(grid, 1, "大板高", tH, "边数", tN);

            Label hint = new Label(); hint.AutoSize = true; hint.MaximumSize = new Size(fh * 48, 0); hint.ForeColor = Color.DimGray;
            hint.Text = "对角是左右两个角部中点的距离，对边是上下两个面弦线的距离。填一个，另一个按正多边形算出来。"
                + "弧高 50、角部 86.6 固定，弦长随边宽变。边数默认 6，可以改成 8。大板数等于边数，只有一块开门。"
                + "高度是大板高。角部展开是台阶：从弧面起 10、10，然后 66.6 的平段，再 10、10，共 106.6。拼缝在平段正中。"
                + "上下口刻线长 4，离侧边 33.3、43.3、53.3。接缝两边各折 6，上下口留 6×20 的缺口。"
                + "样板是对角 1800、高 680、六边。门洞、门板、弯条的尺寸在 F2，没确认的按样板。";

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Fill; left.AutoScroll = true; left.FlowDirection = FlowDirection.TopDown; left.WrapContents = false; left.Padding = new Padding(4);
            left.Controls.Add(radios); left.Controls.Add(grid); left.Controls.Add(hint);

            FlowLayoutPanel bar = new FlowLayoutPanel(); bar.Dock = DockStyle.Bottom; bar.AutoSize = true; bar.Padding = new Padding(6);
            Button bExp = new Button(); bExp.Text = "导出 DXF…"; bExp.AutoSize = true; bExp.Font = new Font(Font, FontStyle.Bold); bExp.Click += delegate { Export(); };
            Button bSet = new Button(); bSet.Text = "设置 (F2)"; bSet.AutoSize = true; bSet.Click += delegate { OpenSettings(); };
            Button bSample = new Button(); bSample.Text = "样板 1800/680"; bSample.AutoSize = true; bSample.Click += delegate { LoadSample(); };
            Button bAbout = new Button(); bAbout.Text = "说明"; bAbout.AutoSize = true; bAbout.Click += delegate { About(); };
            bar.Controls.Add(bExp); bar.Controls.Add(bSet); bar.Controls.Add(bSample); bar.Controls.Add(bAbout);

            TableLayoutPanel right = new TableLayoutPanel(); right.Dock = DockStyle.Fill; right.ColumnCount = 1; right.RowCount = 2; right.Margin = new Padding(8, 0, 0, 0);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            FlowLayoutPanel vbar = new FlowLayoutPanel(); vbar.AutoSize = true;
            Label vl = new Label(); vl.Text = "预览"; vl.AutoSize = true; vl.Margin = new Padding(3, 7, 4, 0);
            cbView = new ComboBox(); cbView.DropDownStyle = ComboBoxStyle.DropDownList; cbView.Width = fh * 18;
            cbView.Items.AddRange(new object[] { "全部零件", "大板", "开门大板", "门板", "弯条", "俯视" });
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
            foreach (TextBox x in new TextBox[] { tDiag, tFlat, tH, tN })
            {
                x.TextChanged += tch; x.Leave += flush;
                x.KeyDown += (ss, ee) => { if (ee.KeyCode == Keys.Enter) { ee.SuppressKeyPress = true; Flush(); } };
            }
            rbDiag.CheckedChanged += delegate { if (!loading) { ApplyMode(); Flush(); } };
            cbView.SelectedIndexChanged += delegate { preview.Sel = cbView.SelectedIndex; preview.Invalidate(); };

            Inputs init = new Inputs(); int view = 0;
            try { LoadIni(init, out view); } catch { }
            SetInputs(init);
            cbView.SelectedIndex = Math.Max(0, Math.Min(5, view));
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

        TextBox Tb() { TextBox t = new TextBox(); t.Width = Font.Height * 7; t.TextAlign = HorizontalAlignment.Right; return t; }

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
            Label u = new Label(); u.Text = box == tN ? "" : "mm"; u.AutoSize = true; u.Margin = new Padding(2, 6, 0, 2);
            f.Controls.Add(l); f.Controls.Add(box); f.Controls.Add(u);
            return f;
        }

        void ApplyMode()
        {
            bool diag = rbDiag.Checked;
            tDiag.ReadOnly = !diag; tFlat.ReadOnly = diag;
            tDiag.BackColor = diag ? SystemColors.Window : Color.Gainsboro;
            tFlat.BackColor = diag ? Color.Gainsboro : SystemColors.Window;
        }

        void SetInputs(Inputs i)
        {
            bool old = loading; loading = true;
            rbDiag.Checked = i.UseDiag; rbFlat.Checked = !i.UseDiag;
            tDiag.Text = Model.Fmt(i.Diag); tFlat.Text = Model.Fmt(i.Flat);
            tH.Text = Model.Fmt(i.H); tN.Text = i.N.ToString(IC);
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
            i.UseDiag = rbDiag.Checked;
            i.Diag = Num(tDiag, out ok); all &= ok || !i.UseDiag;
            i.Flat = Num(tFlat, out ok); all &= ok || i.UseDiag;
            i.H = Num(tH, out ok); all &= ok;
            i.N = Whole(tN, out ok); all &= ok;
            if (!all) err = "有输入不是数字（红底的格子）";
            return i;
        }

        void Flush() { if (deb != null && deb.Enabled) { deb.Stop(); Recalc(); } }
        bool inputBad;

        void Recalc()
        {
            if (deb != null) deb.Stop();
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
            if (r.Ok)
            {
                bool old = loading; loading = true;
                if (i.UseDiag) tFlat.Text = Model.Fmt(r.Flat);
                else tDiag.Text = Model.Fmt(r.Diag);
                loading = old;
            }
            if (!r.Ok) { stLabel.ForeColor = Color.Firebrick; stLabel.Text = r.Error; return; }
            stLabel.ForeColor = Color.DarkGreen;
            stLabel.Text = r.Summary;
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
                "凹弧六边筒\n\n（FS钣金展开 模块）\n\n" +
                "输入对角或对边，填一个，另一个算出来。再加大板高和边数。样板是对角 1800、高 680、六边。\n\n" +
                Model.FormulaText() + "\n" +
                "大板数等于边数，只有一块开门。接缝两边各折 6 mm 成 90°，立起来对接，不搭接。上下口留 6×20 的缺口穿管子。\n" +
                "门洞靠右 70 宽的料留下，沿离门洞右边 35 和 70 的两道线折回去做加强筋。其余切掉。右边 88×55 是控制器口。\n" +
                "门板约 445.11×495，两侧刻线 10/25。弯条弧长 400 封门洞上下，395 封门板上下，上下各一根，每种 2 根。这个数量没有单独确认。\n\n" +
                "DXF 为 AutoCAD 2000（AC1015，GBK）。图层 1 是轮廓、开口和 4 mm 刻线，图层 2 是加强筋折弯线和门板刻线。参数在 ConcaveHex.ini。\n" +
                "无界面导出：FsUnfold.exe --export-concave-hex <文件夹>\n\n" +
                Model.UnconfirmedNotes() + "\n" + Model.OtherSideNotes(),
                "关于 凹弧六边筒", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Export()
        {
            Flush();
            if (inputBad) { MessageBox.Show(this, "有格子还不是数字，先改好再导出。", "凹弧六边筒"); return; }
            if (cur == null || !cur.Ok) { MessageBox.Show(this, "参数有误，不能导出：" + (cur == null ? "" : cur.Error), "凹弧六边筒"); return; }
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
                if (cur == null || !cur.Ok) throw new InvalidOperationException(cur == null ? "没有结果" : cur.Error);
                string fn = Path.Combine(dir, Model.FileName(cur));
                Model.Save(cur, set, fn);
                if (Silent) return;
                lastDir = dir; SaveIni();
                stLabel.ForeColor = Color.DarkGreen; stLabel.Text = "已导出 " + Path.GetFileName(fn);
                MessageBox.Show(this, "已导出：\n" + fn, "凹弧六边筒", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (Silent) { File.WriteAllText(Path.Combine(dir, "export_error.txt"), ex.ToString()); return; }
                MessageBox.Show(this, "导出失败：" + ex.Message, "凹弧六边筒", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void SaveIni()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; 凹弧六边筒 设置（可删，删了恢复默认）");
            sb.AppendLine("[输入]");
            sb.AppendLine("useDiag=" + (rbDiag.Checked ? 1 : 0));
            sb.AppendLine("diag=" + tDiag.Text.Trim());
            sb.AppendLine("flat=" + tFlat.Text.Trim());
            sb.AppendLine("H=" + tH.Text.Trim());
            sb.AppendLine("n=" + tN.Text.Trim());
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
            { int k = line.IndexOf('='); if (k > 0 && !line.TrimStart().StartsWith(";")) m[line.Substring(0, k).Trim()] = line.Substring(k + 1).Trim(); }
            i.UseDiag = G(m, "useDiag", 1) != 0;
            i.Diag = G(m, "diag", i.Diag); i.Flat = G(m, "flat", i.Flat);
            i.H = G(m, "H", i.H); i.N = (int)G(m, "n", i.N);
            view = (int)G(m, "view", 0);
            string ld; if (m.TryGetValue("lastDir", out ld)) lastDir = ld;
            foreach (string k in Settings.Keys) set.Set(k, G(m, k, set.Get(k)));
            set.textOn = G(m, "textOn", 0) != 0;
        }

        static double G(Dictionary<string, string> m, string k, double def)
        { string v; double x; return m.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, IC, out x) ? x : def; }
    }
}
