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

namespace CornerHex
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
            if (Sel == 2) return p.Group == "角柱";
            if (Sel == 3) return p.Group == "封口片";
            if (Sel == 4) return p.Group == "门板";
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
            string title = Sel == 1 ? "大板（一块开门，五块没有门）" : Sel == 2 ? "角柱（6 根，尺寸不随直径变）" : Sel == 3 ? "封口片（每根上下各一块）" : Sel == 4 ? "门板（四角台阶，向内 10 的刻线）" : "全部零件";
            Legend(g, title + "　" + Res.Summary, Brushes.Navy);
            double sc, ox, oy; Fit(x0, y0, x1, y1, out sc, out ox, out oy);
            using (Pen cut = new Pen(Color.Black, Math.Max(1f, k)))
            using (Pen tick = new Pen(Color.Firebrick, Math.Max(1f, k)))
            using (Pen hole = new Pen(Color.FromArgb(30, 70, 140), Math.Max(1f, k)))
            {
                foreach (Piece p in list)
                    foreach (Seg s in p.Segs)
                    {
                        Pen pen = cut;
                        if (s.Kind == 2) pen = hole;
                        else if (s.Kind == 0 && Len(s) <= 3.5) pen = tick;
                        DrawSeg(g, pen, s, p.OffX, p.OffY, sc, ox, oy);
                    }
            }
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
            if (s.Kind == 2)
            {
                float cx = (float)(ox + (s.C.X + dx) * sc);
                float cy = (float)(oy - (s.C.Y + dy) * sc);
                float rr = (float)(s.R * sc);
                g.DrawEllipse(pen, cx - rr, cy - rr, rr * 2, rr * 2);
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
            if (Res.Plan.Count < 3) return;
            double R = Res.OuterCornerR;
            Legend(g, "俯视：外圆 " + Model.Fmt(Res.Diameter) + "，角柱外角在圆上。品红短线是样板里的 20，用途未知，不进 DXF。", Brushes.Navy);
            double sc, ox, oy; Fit(-R, -R, R, R, out sc, out ox, out oy);
            using (Pen circ = new Pen(Color.RoyalBlue, Math.Max(1f, k)))
            {
                float rr = (float)(R * sc);
                float cx = (float)ox, cy = (float)oy;
                g.DrawEllipse(circ, cx - rr, cy - rr, rr * 2, rr * 2);
            }
            using (Pen edge = new Pen(Color.Black, Math.Max(1f, k)))
            {
                for (int i = 0; i < Res.Plan.Count; i++)
                {
                    Pt a = Res.Plan[i], b = Res.Plan[(i + 1) % Res.Plan.Count];
                    g.DrawLine(edge, (float)(ox + a.X * sc), (float)(oy - a.Y * sc),
                        (float)(ox + b.X * sc), (float)(oy - b.Y * sc));
                }
            }
            using (Pen pink = new Pen(Color.MediumVioletRed, Math.Max(1f, k)))
            {
                for (int i = 0; i + 1 < Res.PlanPink.Count; i += 2)
                {
                    Pt a = Res.PlanPink[i], b = Res.PlanPink[i + 1];
                    g.DrawLine(pink, (float)(ox + a.X * sc), (float)(oy - a.Y * sc),
                        (float)(ox + b.X * sc), (float)(oy - b.Y * sc));
                }
            }
        }
    }

    class SettingsForm : Form
    {
        public Settings S;
        Dictionary<string, TextBox> tb = new Dictionary<string, TextBox>();
        CheckBox cbText;
        static readonly string[][] Groups = {
            new string[] { "大板和孔", "hem|折边|mm", "holeDia|孔径|mm", "holeFromEnd|孔离上下边|mm", "holeFromSide|孔离侧边|mm", "tickLen|刻线长|mm" },
            new string[] { "门洞", "doorW|门洞宽|mm", "doorH|门洞高|mm", "ctrlGap|控制器口离门洞|mm", "ctrlW|控制器口宽|mm", "ctrlH|控制器口高|mm" },
            new string[] { "门板（未确认）", "panelW|门板宽|mm", "panelH|门板高|mm", "stepRun|台阶斜边|mm", "stepFlat|台阶平台|mm", "tickOff|刻线间距|mm" },
            new string[] { "排版", "layoutGap|零件间距|mm" },
        };

        public SettingsForm(Settings s, Font font)
        {
            S = s.Clone();
            Text = "角柱六边筒 设置"; Font = font; FormBorderStyle = FormBorderStyle.Sizable;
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
                    cbText = new CheckBox(); cbText.Text = "DXF 写零件名（TEXT 层，切割时不要选这层）"; cbText.AutoSize = true; cbText.Checked = S.textOn;
                    t.Controls.Add(cbText, 0, row); t.SetColumnSpan(cbText, 3); row++;
                    Label note = new Label(); note.AutoSize = true; note.ForeColor = Color.DimGray; note.MaximumSize = new Size(fh * 36, 0);
                    note.Text = "角柱断面是固定的，不在这里改。门板宽高仍是 450×550。台阶斜边 10、平台 15 是样板去掉圆弧后的直线。刻线离外轮廓 10，和台阶之间是 15。";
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
                { MessageBox.Show(this, "这一项不是数字：" + kv.Key, "角柱六边筒"); kv.Value.Focus(); return false; }
                S.Set(kv.Key, v);
            }
            S.textOn = cbText.Checked;
            return true;
        }
    }

    /// <summary>角柱六边筒输入页。算法在 Model。</summary>
    class CornerHexPanel : UserControl
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        Settings set = new Settings();
        TextBox tD, tH, tN;
        ComboBox cbView;
        PreviewPanel preview;
        StatusStrip status; ToolStripStatusLabel stLabel;
        Result cur;
        bool loading = true;
        string lastDir;
        Timer deb;
        public bool Silent = false;

        string IniPath { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "CornerHex.ini"); } }

        public CornerHexPanel()
        {
            Font = Program.CjkFont(9f, FontStyle.Regular);
            Dock = DockStyle.Fill;
            int fh = Font.Height;
            tD = Tb(); tH = Tb(); tN = Tb();

            TableLayoutPanel grid = new TableLayoutPanel(); grid.AutoSize = true; grid.ColumnCount = 2;
            AddNamed(grid, 0, "外圆直径", tD, "成品高", tH);
            AddNamed(grid, 1, "边数", tN, "", null);

            Label hint = new Label(); hint.AutoSize = true; hint.MaximumSize = new Size(fh * 46, 0); hint.ForeColor = Color.DimGray;
            hint.Text = "外圆直径是角柱两个外角所在的圆。边数默认 6，可以改成 8 边等，范围 3 到 24。"
                + "每个角一根角柱，展开宽固定 297，直径和边数变了柱子也不变。大板数量等于边数，仍只有一块开门。"
                + "板身宽按直径、固定角柱和边数重算。六边、直径 2000 时约 852.472。"
                + "成品高是板身高，上下再各加折边（样板 20，板高 720）。"
                + "门洞 406×506 居中。控制器口在门洞右边 76，上边对齐，宽 55、高 88。边数改大以后如果这组口放不进板身，会提示，不挪位置。"
                + "门板四角是台阶，没有圆弧。斜边投影 10，平台 15。刻线沿四边向内平行 10，跟着台阶走。宽高和这些数在 F2。";

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Fill; left.AutoScroll = true; left.FlowDirection = FlowDirection.TopDown; left.WrapContents = false; left.Padding = new Padding(4);
            left.Controls.Add(grid); left.Controls.Add(hint);

            FlowLayoutPanel bar = new FlowLayoutPanel(); bar.Dock = DockStyle.Bottom; bar.AutoSize = true; bar.Padding = new Padding(6);
            Button bExp = new Button(); bExp.Text = "导出 DXF…"; bExp.AutoSize = true; bExp.Font = new Font(Font, FontStyle.Bold); bExp.Click += delegate { Export(); };
            Button bSet = new Button(); bSet.Text = "设置 (F2)"; bSet.AutoSize = true; bSet.Click += delegate { OpenSettings(); };
            Button bSample = new Button(); bSample.Text = "样板 2000/680"; bSample.AutoSize = true; bSample.Click += delegate { LoadSample(); };
            Button bAbout = new Button(); bAbout.Text = "说明"; bAbout.AutoSize = true; bAbout.Click += delegate { About(); };
            bar.Controls.Add(bExp); bar.Controls.Add(bSet); bar.Controls.Add(bSample); bar.Controls.Add(bAbout);

            TableLayoutPanel right = new TableLayoutPanel(); right.Dock = DockStyle.Fill; right.ColumnCount = 1; right.RowCount = 2; right.Margin = new Padding(8, 0, 0, 0);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            FlowLayoutPanel vbar = new FlowLayoutPanel(); vbar.AutoSize = true;
            Label vl = new Label(); vl.Text = "预览"; vl.AutoSize = true; vl.Margin = new Padding(3, 7, 4, 0);
            cbView = new ComboBox(); cbView.DropDownStyle = ComboBoxStyle.DropDownList; cbView.Width = fh * 16;
            cbView.Items.AddRange(new object[] { "全部零件", "大板", "角柱", "封口片", "门板", "俯视" });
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
            foreach (TextBox x in new TextBox[] { tD, tH, tN })
            {
                x.TextChanged += tch; x.Leave += flush;
                x.KeyDown += (ss, ee) => { if (ee.KeyCode == Keys.Enter) { ee.SuppressKeyPress = true; Flush(); } };
            }
            cbView.SelectedIndexChanged += delegate { preview.Sel = cbView.SelectedIndex; preview.Invalidate(); };

            Inputs init = new Inputs(); int view = 0;
            try { LoadIni(init, out view); } catch { }
            SetInputs(init);
            cbView.SelectedIndex = Math.Max(0, Math.Min(5, view));
            loading = false;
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

        void SetInputs(Inputs i)
        {
            bool old = loading; loading = true;
            tD.Text = Model.Fmt(i.D); tH.Text = Model.Fmt(i.H); tN.Text = i.N.ToString(IC);
            loading = old;
        }

        void LoadSample()
        {
            SetInputs(new Inputs());
            Recalc();
        }

        static double Num(TextBox t, out bool ok)
        {
            double v; ok = double.TryParse((t.Text ?? "").Trim(), NumberStyles.Float, IC, out v);
            t.BackColor = ok ? SystemColors.Window : Color.MistyRose;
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
            i.D = Num(tD, out ok); all &= ok;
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
                "角柱六边筒\n\n（FS钣金展开 模块）\n\n" +
                "输入外圆直径、成品高和边数。样板是直径 2000、成品高 680、六边。边数默认 6，可改，范围 3 到 24。\n" +
                "角柱两个外角落在外圆上，两侧壁竖直，相距 103，侧壁长 57。柱子不随直径变，也不随边数变。每个角一根。\n" +
                "板身宽：六边是 √(R² − 51.5²) − 57 − 103×√3/2。直径 2000 约 852.472，1800 约 752.325，2200 约 952.593。\n" +
                "边数不是 6 时，W = 2·y·sin(π/n) − 103·cos(π/n)，y 是侧壁内端到圆心的距离。大板数量等于边数，仍只有一块开门。\n" +
                "成品高是板身高。上下各加折边后板高 720（折边 20）。左右折边和四角缺口照样板，也是 20。\n\n" +
                "门洞 406×506，在板身上居中。边数变了，门洞尺寸仍照六边，没有另定。\n" +
                "控制器口在门洞右边 76，上边和门洞上边对齐，宽 55、高 88。样板里没画，按这组数画。\n" +
                "每个角一根角柱，展开宽 297，高随成品高。每根上下各一块封口片：底 106、顶 86、上两角斜切 20。封口片不随直径变。\n" +
                "柱子上的孔和对应大板折边上的孔对齐。\n\n" +
                "门板四角是台阶，没有圆弧。外廓 450×550。样板台阶片上的 R1 小圆弧按用户要求去掉，直线延长后相交：45° 投影 10，平台 15，平台离外角 25。刻线是单独的线，向内平行 10，到台阶还剩 15。四个角一样。用途和数量仍没单独确认。\n\n" +
                "DXF 为 AutoCAD 2000（AC1015，GBK）。图层 1 是轮廓、孔、门洞和刻线。重复件逐块画出。参数在 CornerHex.ini。\n" +
                "无界面导出：FsUnfold.exe --export-corner-hex <文件夹>\n\n" +
                Model.UnconfirmedNotes() + "\n" + Model.OtherSideNotes(),
                "关于 角柱六边筒", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Export()
        {
            Flush();
            if (inputBad) { MessageBox.Show(this, "有格子还不是数字，先改好再导出。", "角柱六边筒"); return; }
            if (cur == null || !cur.Ok) { MessageBox.Show(this, "参数有误，不能导出：" + (cur == null ? "" : cur.Error), "角柱六边筒"); return; }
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
                if (cur == null || !cur.Ok) throw new InvalidOperationException(cur == null ? "没有结果" : cur.Error);
                string fn = Path.Combine(dir, Model.FileName(i));
                Model.Save(cur, set, fn);
                if (Silent) return;
                lastDir = dir; SaveIni();
                stLabel.ForeColor = Color.DarkGreen; stLabel.Text = "已导出 " + Path.GetFileName(fn);
                MessageBox.Show(this, "已导出：\n" + fn, "角柱六边筒", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (Silent) { File.WriteAllText(Path.Combine(dir, "export_error.txt"), ex.ToString()); return; }
                MessageBox.Show(this, "导出失败：" + ex.Message, "角柱六边筒", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void SaveIni()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; 角柱六边筒 设置（可删，删了恢复默认）");
            sb.AppendLine("[输入]");
            sb.AppendLine("D=" + tD.Text.Trim());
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
            i.D = G(m, "D", i.D); i.H = G(m, "H", i.H); i.N = (int)G(m, "n", i.N);
            view = (int)G(m, "view", 0);
            string ld; if (m.TryGetValue("lastDir", out ld)) lastDir = ld;
            foreach (string k in Settings.Keys) set.Set(k, G(m, k, set.Get(k)));
            set.textOn = G(m, "textOn", 0) != 0;
        }

        static double G(Dictionary<string, string> m, string k, double def)
        { string v; double x; return m.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, IC, out x) ? x : def; }
    }
}
