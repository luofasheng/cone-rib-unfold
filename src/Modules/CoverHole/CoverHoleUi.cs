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

namespace Cover
{
    class PreviewPanel : Panel
    {
        public Result Res;
        public int Sel; // 0 俯视, 1 全部, 2 盖板, 3 边条, 4 花孔板, 5 中孔板, 6 小孔板
        float k = 1f, topPad;
        public PreviewPanel() { DoubleBuffered = true; BackColor = Color.White; ResizeRedraw = true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            k = Math.Max(1f, g.DpiX / 96f); topPad = 0;
            if (Res == null || !Res.Ok)
            {
                Legend(g, Res == null ? "" : "参数有误：" + Res.Error, Brushes.Firebrick);
                return;
            }
            if (Sel <= 0) DrawPlan(g);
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

        void DrawSeg(Graphics g, Pen pen, Seg s, double dx, double dy, double sc, double ox, double oy)
        {
            if (s.Kind == 0)
                g.DrawLine(pen, (float)(ox + (s.A.X + dx) * sc), (float)(oy - (s.A.Y + dy) * sc),
                    (float)(ox + (s.B.X + dx) * sc), (float)(oy - (s.B.Y + dy) * sc));
            else if (s.Kind == 2)
            {
                float cx = (float)(ox + (s.C.X + dx) * sc), cy = (float)(oy - (s.C.Y + dy) * sc), r = (float)(s.R * sc);
                if (r < 0.4f) { g.DrawRectangle(pen, cx, cy, 0.5f, 0.5f); return; }
                g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
            }
            else
            {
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
            // 圆心在弦中点再往回一个 (R - 弓高) ；半圆时圆心就是弦中点
            double cx = mx + nx * (R - sag) * sgn;
            double cy = my + ny * (R - sag) * sgn;
            // 上面的圆心公式对半圆（圆心=弦中点）成立。一般腰孔只用半圆。
            if (Math.Abs(Math.Abs(bul) - 1) < 1e-6) { cx = mx; cy = my; }
            float pcx = (float)(ox + (cx + dx) * sc), pcy = (float)(oy - (cy + dy) * sc), pr = (float)(R * sc);
            if (pr < 0.4f) return;
            double a0 = Math.Atan2(a.Y - cy, a.X - cx);
            double sweep = theta;
            // GDI 角度：x 轴向右，y 向下，所以取负
            g.DrawArc(pen, pcx - pr, pcy - pr, 2 * pr, 2 * pr, (float)(-a0 * 180 / Math.PI), (float)(-sweep * 180 / Math.PI));
        }

        Pen PenFor(Seg s, Dictionary<string, Pen> pens)
        {
            if (s.Layer == "MARK" || s.Layer == Model.Mark) return pens["mark"];
            if (s.Layer == "LOGO") return pens["logo"];
            if (s.Kind == 2 || (s.Kind == 3 && s.P.Count <= 6 && s.Layer == "1")) return pens["hole"];
            return pens["cut"];
        }

        void DrawPieces(Graphics g)
        {
            string group = Sel == 2 ? "盖板" : Sel == 3 ? "边条" : Sel == 4 ? "花孔板" : Sel == 5 ? "中孔板" : Sel == 6 ? "小孔板" : null;
            List<Piece> list = new List<Piece>();
            foreach (Piece p in Res.Pieces) if (group == null || p.Group == group) list.Add(p);
            if (list.Count == 0) { Legend(g, group + "：这一档没有零件（方形 / 矩形没有独立边条）", Brushes.DimGray); return; }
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
            Legend(g, (group == null ? "全部零件" : group) + "　" + Res.Summary + "　黑切割 蓝孔 红折弯记号 橙标志区", Brushes.Navy);
            double sc, ox, oy; Fit(x0, y0, x1, y1 + 8, out sc, out ox, out oy);
            Dictionary<string, Pen> pens = new Dictionary<string, Pen>();
            pens["cut"] = new Pen(Color.Black, Math.Max(1f, k));
            pens["hole"] = new Pen(Color.FromArgb(30, 70, 140), Math.Max(1f, k));
            pens["mark"] = new Pen(Color.Firebrick, Math.Max(1f, k));
            pens["logo"] = new Pen(Color.DarkOrange, Math.Max(1f, k)); pens["logo"].DashStyle = DashStyle.Dash;
            foreach (Piece p in list)
                foreach (Seg s in p.Segs) DrawSeg(g, PenFor(s, pens), s, p.OffX, p.OffY, sc, ox, oy);
            foreach (Pen p in pens.Values) p.Dispose();
        }

        void DrawPlan(Graphics g)
        {
            if (Res.PlanOut.Count < 3) return;
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (Pt p in Res.PlanOut) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            Legend(g, "俯视（蓝=成品外轮廓，灰=内圈）　" + Res.Summary, Brushes.Navy);
            double sc, ox, oy; Fit(x0, y0, x1, y1, out sc, out ox, out oy);
            using (Pen o = new Pen(Color.RoyalBlue, 2f * k))
                DrawLoop(g, o, Res.PlanOut, sc, ox, oy);
            using (Pen inn = new Pen(Color.DimGray, k))
                DrawLoop(g, inn, Res.PlanIn, sc, ox, oy);
        }

        static void DrawLoop(Graphics g, Pen pen, List<Pt> pts, double sc, double ox, double oy)
        {
            if (pts.Count < 2) return;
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
        CheckBox cbTick, cbText, cbLogo;
        static readonly string[][] Groups = {
            new string[] { "展开", "edgeOffset|成品外偏（每边）|mm", "flange|展开折边|mm", "notchExtra|横边多让|mm", "panelTrim|花孔板比边短|mm", "panelH|花孔板宽|mm", "gap|零件间距|mm", "groupGap|组间距|mm" },
            new string[] { "角部缺口", "notch9|直段 9|mm", "notch13|斜边投影 13|mm", "notch58|直段 58|mm", "notch24|斜边投影 24|mm", "notch39|直段 39|mm", "tickShort|折点短线|mm", "tickDiag|斜折点短线|mm", "tickLong|横边末段短线|mm", "tickL|内角 L 记号|mm" },
            new string[] { "螺丝孔", "screwInset|两孔离板端|mm", "screwPitch|三孔间距|mm", "screwTwoMin|板长≤此值则 1 孔|mm", "screwThreeEdge|边长超过则 3 孔|mm", "screwY|孔心离板底|mm", "screwSlotW|腰孔宽|mm", "screwSlotLen|腰孔总长|mm", "screwRoundD|圆孔直径|mm", "coverHoleD|盖板孔径|mm", "coverHoleFromInner|盖板孔离内角线|mm" },
            new string[] { "花孔", "slotPitch|长孔列距|mm", "slotW|长孔宽|mm", "slotLen|长孔总长|mm", "slotY1|下排孔心高|mm", "slotY2|上排孔心高|mm", "endSlotLen|端腰孔长|mm", "endSlotWid|端腰孔宽|mm", "endSlotFromEnd|端腰孔心离端|mm", "endSlotY1|端腰孔下心高|mm", "endSlotY2|端腰孔上心高|mm", "logoW|标志区宽|mm", "logoH|标志区高|mm", "smallHoleLen|标志上排孔总长|mm", "smallHoleMargin|上排孔离标志边|mm" },
            new string[] { "角上小孔板", "midW|中孔板宽|mm", "midH|中孔板高|mm", "midSlotLen|中间孔总长|mm", "midSlotPitch|中间孔距|mm", "midSlotN|中间孔个数|", "midSideX|两侧孔心离边|mm", "midSideLen|两侧孔总长|mm", "midSideDy|两侧孔离中线|mm", "smallW|小孔板宽|mm", "smallH|小孔板高|mm", "smallX|小孔板孔心离边|mm", "smallY1|小孔板下孔心|mm", "smallY2|小孔板上孔心|mm", "smallSlotLen|小孔板孔总长|mm" },
        };

        public SettingsForm(Settings s, Font font)
        {
            S = s.Clone();
            Text = "超市购物台 设置"; Font = font; FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            try { Icon ic = Program.LoadAppIcon(); if (ic != null) Icon = ic; } catch { }
            int fh = font.Height;
            Panel scroll = new Panel(); scroll.Dock = DockStyle.Fill; scroll.AutoScroll = true;
            FlowLayoutPanel cols = new FlowLayoutPanel(); cols.AutoSize = true; cols.WrapContents = true;
            cols.MaximumSize = new Size(fh * 72, 0); cols.Padding = new Padding(6);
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
                if (grp[0] == "展开")
                {
                    cbTick = new CheckBox(); cbTick.Text = "导出折弯短线（图层 0，和样板一样会切到）"; cbTick.AutoSize = true; cbTick.Checked = S.tickOn;
                    t.Controls.Add(cbTick, 0, row); t.SetColumnSpan(cbTick, 3); row++;
                    cbText = new CheckBox(); cbText.Text = "DXF 写零件名（TEXT 层，切割时不要选这层）"; cbText.AutoSize = true; cbText.Checked = S.textOn;
                    t.Controls.Add(cbText, 0, row); t.SetColumnSpan(cbText, 3); row++;
                    cbLogo = new CheckBox(); cbLogo.Text = "DXF 画标志区红框（LOGO 层，默认不画，避免被切）"; cbLogo.AutoSize = true; cbLogo.Checked = S.logoInDxf;
                    t.Controls.Add(cbLogo, 0, row); t.SetColumnSpan(cbLogo, 3); row++;
                    Label note = new Label(); note.AutoSize = true; note.ForeColor = Color.DimGray; note.MaximumSize = new Size(fh * 28, 0);
                    note.Text = "默认按样板 26-11-22。折边 143 是展开量，不要按剖面 150 重算。两个螺丝孔离两端各 95（740 的板孔距正好 550）。花孔板长 ≤ 400 只开正中 1 个；边长超过 1500 开 3 孔，中心左右各 550。";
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
                cbTick.Checked = d.tickOn; cbText.Checked = d.textOn; cbLogo.Checked = d.logoInDxf;
            };
            bar.Controls.Add(ok); bar.Controls.Add(cancel); bar.Controls.Add(def);
            Controls.Add(scroll); Controls.Add(bar);
            AcceptButton = ok; CancelButton = cancel;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(wa.Width - 40, fh * 74), Math.Min(wa.Height - 60, fh * 36));
        }

        bool Collect()
        {
            foreach (KeyValuePair<string, TextBox> kv in tb)
            {
                double v;
                if (!double.TryParse(kv.Value.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                { MessageBox.Show(this, "这一项不是数字：" + kv.Key, "超市购物台"); kv.Value.Focus(); return false; }
                S.Set(kv.Key, v);
            }
            S.tickOn = cbTick.Checked; S.textOn = cbText.Checked; S.logoInDxf = cbLogo.Checked;
            return true;
        }
    }

    /// <summary>超市购物台输入页。算法在 Model，这里只负责输入、预览和导出。</summary>
    class CoverPanel : UserControl
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        Settings set = new Settings();
        RadioButton rbRect, rbL, rbSlot, rbRound;
        TextBox tW, tH, tOb, tOr, tOsh, tOsv, tOtl, tOl, tD;
        Label lbInner;
        ComboBox cbView;
        PreviewPanel preview;
        StatusStrip status; ToolStripStatusLabel stLabel;
        FlowLayoutPanel lBox;
        Result cur;
        bool loading = true;
        string lastDir;
        Timer deb;
        public bool Silent = false;

        string IniPath { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "CoverHole.ini"); } }

        public CoverPanel()
        {
            Font = Program.CjkFont(9f, FontStyle.Regular);
            Dock = DockStyle.Fill;
            int fh = Font.Height;

            rbRect = new RadioButton(); rbRect.Text = "方形 / 矩形"; rbRect.AutoSize = true;
            rbL = new RadioButton(); rbL.Text = "L 形"; rbL.AutoSize = true;
            Label lt = new Label(); lt.Text = "形状"; lt.AutoSize = true; lt.Font = new Font(Font, FontStyle.Bold); lt.ForeColor = Color.Navy; lt.Margin = new Padding(0, 6, 8, 0);
            FlowLayoutPanel fr = new FlowLayoutPanel(); fr.AutoSize = true; fr.Dock = DockStyle.Top;
            fr.Controls.Add(lt); fr.Controls.Add(rbRect); fr.Controls.Add(rbL);

            tW = Tb(); tH = Tb(); tOb = Tb(); tOr = Tb(); tOsh = Tb(); tOsv = Tb(); tOtl = Tb(); tOl = Tb(); tD = Tb();
            TableLayoutPanel rect = new TableLayoutPanel(); rect.AutoSize = true; rect.ColumnCount = 4;
            AddField(rect, 0, "外宽", tW, "mm"); AddField(rect, 1, "外高", tH, "mm");
            lbInner = new Label(); lbInner.AutoSize = true; lbInner.ForeColor = Color.DimGray; lbInner.Margin = new Padding(0, 6, 0, 2);
            rect.Controls.Add(lbInner, 0, 2); rect.SetColumnSpan(lbInner, 4);

            lBox = new FlowLayoutPanel(); lBox.AutoSize = true; lBox.FlowDirection = FlowDirection.TopDown; lBox.WrapContents = false;
            Label hint = new Label(); hint.AutoSize = true; hint.MaximumSize = new Size(fh * 36, 0); hint.ForeColor = Color.DimGray;
            hint.Text = "六边都是成品外轮廓，从底边起顺时针：底、右、台阶横、台阶竖、上左、左。凸出的四边内圈 = 外尺 − 50；凹进去的台阶两边，外尺和内尺一样长。样板外尺寸 1280 / 560 / 630 / 290 / 650 / 850。";
            TableLayoutPanel lt6 = new TableLayoutPanel(); lt6.AutoSize = true; lt6.ColumnCount = 4;
            AddField(lt6, 0, "底（外）", tOb, "mm"); AddField(lt6, 1, "右（外）", tOr, "mm");
            AddField(lt6, 2, "台阶横（外）", tOsh, "mm"); AddField(lt6, 3, "台阶竖（外）", tOsv, "mm");
            AddField(lt6, 4, "上左（外）", tOtl, "mm"); AddField(lt6, 5, "左（外）", tOl, "mm");
            lBox.Controls.Add(hint); lBox.Controls.Add(lt6);

            rbSlot = new RadioButton(); rbSlot.Text = "腰孔 4×6.5（样板）"; rbSlot.AutoSize = true;
            rbRound = new RadioButton(); rbRound.Text = "圆孔"; rbRound.AutoSize = true;
            Label ld = new Label(); ld.Text = "φ"; ld.AutoSize = true; ld.Margin = new Padding(4, 6, 0, 0);
            Label lmm = new Label(); lmm.Text = "mm"; lmm.AutoSize = true; lmm.Margin = new Padding(2, 6, 0, 0);
            FlowLayoutPanel fs = new FlowLayoutPanel(); fs.AutoSize = true; fs.Dock = DockStyle.Top; fs.Padding = new Padding(0, 6, 0, 0);
            Label ls = new Label(); ls.Text = "螺丝孔"; ls.AutoSize = true; ls.Font = new Font(Font, FontStyle.Bold); ls.ForeColor = Color.Navy; ls.Margin = new Padding(0, 6, 8, 0);
            fs.Controls.Add(ls); fs.Controls.Add(rbSlot); fs.Controls.Add(rbRound); fs.Controls.Add(ld); fs.Controls.Add(tD); fs.Controls.Add(lmm);

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Fill; left.AutoScroll = true; left.FlowDirection = FlowDirection.TopDown; left.WrapContents = false; left.Padding = new Padding(4);
            left.Controls.Add(fr); left.Controls.Add(rect); left.Controls.Add(lBox); left.Controls.Add(fs);

            FlowLayoutPanel bar = new FlowLayoutPanel(); bar.Dock = DockStyle.Bottom; bar.AutoSize = true; bar.Padding = new Padding(6);
            Button bExp = new Button(); bExp.Text = "导出 DXF…"; bExp.AutoSize = true; bExp.Font = new Font(Font, FontStyle.Bold); bExp.Click += delegate { Export(); };
            Button bSet = new Button(); bSet.Text = "设置 (F2)"; bSet.AutoSize = true; bSet.Click += delegate { OpenSettings(); };
            Button bSq = new Button(); bSq.Text = "方形样板 800"; bSq.AutoSize = true; bSq.Click += delegate { LoadSample(false); };
            Button bLs = new Button(); bLs.Text = "L 形样板"; bLs.AutoSize = true; bLs.Click += delegate { LoadSample(true); };
            Button bAbout = new Button(); bAbout.Text = "说明"; bAbout.AutoSize = true; bAbout.Click += delegate { About(); };
            bar.Controls.Add(bExp); bar.Controls.Add(bSet); bar.Controls.Add(bSq); bar.Controls.Add(bLs); bar.Controls.Add(bAbout);

            TableLayoutPanel right = new TableLayoutPanel(); right.Dock = DockStyle.Fill; right.ColumnCount = 1; right.RowCount = 2; right.Margin = new Padding(8, 0, 0, 0);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            FlowLayoutPanel vbar = new FlowLayoutPanel(); vbar.AutoSize = true;
            Label vl = new Label(); vl.Text = "预览"; vl.AutoSize = true; vl.Margin = new Padding(3, 7, 4, 0);
            cbView = new ComboBox(); cbView.DropDownStyle = ComboBoxStyle.DropDownList; cbView.Width = fh * 12;
            cbView.Items.AddRange(new object[] { "俯视", "全部零件", "盖板", "边条", "花孔板", "中孔板", "小孔板" });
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
            foreach (TextBox x in new TextBox[] { tW, tH, tOb, tOr, tOsh, tOsv, tOtl, tOl, tD })
            {
                x.TextChanged += tch; x.Leave += flush;
                x.KeyDown += (ss, ee) => { if (ee.KeyCode == Keys.Enter) { ee.SuppressKeyPress = true; Flush(); } };
            }
            EventHandler ch = delegate { if (!loading) { deb.Stop(); Recalc(); } };
            rbRect.CheckedChanged += ch; rbL.CheckedChanged += ch; rbSlot.CheckedChanged += ch; rbRound.CheckedChanged += ch;
            cbView.SelectedIndexChanged += delegate { preview.Sel = cbView.SelectedIndex; preview.Invalidate(); };
            KeyDown += (s2, e2) => { if (e2.KeyCode == Keys.F2) { OpenSettings(); e2.Handled = true; } };

            Inputs init = new Inputs(); int view = 0;
            try { LoadIni(init, out view); } catch { }
            SetInputs(init);
            cbView.SelectedIndex = Math.Max(0, Math.Min(6, view));
            loading = false; Recalc();
            Disposed += delegate { try { if (!Silent) SaveIni(); } catch { } };
        }

        public void Persist() { try { if (!Silent) SaveIni(); } catch { } }

        TextBox Tb() { TextBox t = new TextBox(); t.Width = Font.Height * 5; t.TextAlign = HorizontalAlignment.Right; return t; }

        void AddField(TableLayoutPanel t, int row, string name, TextBox box, string unit)
        {
            int c = (row % 2) * 2; int r = row / 2;
            Label l = new Label(); l.Text = name; l.AutoSize = true; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 6, 4, 2);
            Label u = new Label(); u.Text = unit; u.AutoSize = true; u.Margin = new Padding(2, 6, 10, 2);
            // 每行两对：标签和输入框挤在一起，单位跟在框后。用 Flow 更稳。
            FlowLayoutPanel f = new FlowLayoutPanel(); f.AutoSize = true; f.WrapContents = false; f.Margin = new Padding(0, 0, 8, 0);
            f.Controls.Add(l); f.Controls.Add(box); f.Controls.Add(u);
            t.Controls.Add(f, c, r); t.SetColumnSpan(f, 2);
        }

        void SetInputs(Inputs i)
        {
            bool old = loading; loading = true;
            rbRect.Checked = !i.LShape; rbL.Checked = i.LShape;
            tW.Text = Model.Fmt(i.W); tH.Text = Model.Fmt(i.H);
            tOb.Text = Model.Fmt(i.Ob); tOr.Text = Model.Fmt(i.Or); tOsh.Text = Model.Fmt(i.Osh);
            tOsv.Text = Model.Fmt(i.Osv); tOtl.Text = Model.Fmt(i.Otl); tOl.Text = Model.Fmt(i.Ol);
            rbSlot.Checked = !i.RoundScrew; rbRound.Checked = i.RoundScrew;
            tD.Text = Model.Fmt(set.screwRoundD);
            loading = old;
        }

        void LoadSample(bool lshape)
        {
            Inputs i = new Inputs(); i.LShape = lshape; i.RoundScrew = rbRound.Checked;
            SetInputs(i); Recalc();
        }

        static double D(TextBox t, out bool ok)
        {
            double v; ok = double.TryParse((t.Text ?? "").Trim(), NumberStyles.Float, IC, out v);
            t.BackColor = ok ? SystemColors.Window : Color.MistyRose; return v;
        }

        Inputs Read(out string err)
        {
            err = null; Inputs i = new Inputs(); bool ok, all = true;
            i.LShape = rbL.Checked;
            i.W = D(tW, out ok); all &= ok; i.H = D(tH, out ok); all &= ok;
            i.Ob = D(tOb, out ok); all &= ok; i.Or = D(tOr, out ok); all &= ok;
            i.Osh = D(tOsh, out ok); all &= ok; i.Osv = D(tOsv, out ok); all &= ok;
            i.Otl = D(tOtl, out ok); all &= ok; i.Ol = D(tOl, out ok); all &= ok;
            double d = D(tD, out ok); all &= ok;
            if (ok) set.screwRoundD = d;
            i.RoundScrew = rbRound.Checked;
            if (!all) err = "有输入不是数字（红底的格子）";
            return i;
        }

        void Flush() { if (deb != null && deb.Enabled) { deb.Stop(); Recalc(); } }
        bool inputBad;

        void Recalc()
        {
            if (deb != null) deb.Stop();
            lBox.Visible = rbL.Checked;
            tD.Enabled = rbRound.Checked;
            string err; Inputs i = Read(out err);
            inputBad = err != null;
            if (!i.LShape && err == null)
                lbInner.Text = "内圈 " + Model.Fmt(i.W - 2 * set.edgeOffset) + " × " + Model.Fmt(i.H - 2 * set.edgeOffset) + "（外尺 − " + Model.Fmt(2 * set.edgeOffset) + "）";
            else if (err == null)
            {
                double off = set.edgeOffset;
                lbInner.Text = "内圈 底" + Model.Fmt(i.Ob - 2 * off) + " 右" + Model.Fmt(i.Or - 2 * off)
                    + " 台阶横" + Model.Fmt(i.Osh) + " 台阶竖" + Model.Fmt(i.Osv)
                    + " 上左" + Model.Fmt(i.Otl - 2 * off) + " 左" + Model.Fmt(i.Ol - 2 * off);
            }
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
                    set = f.S;
                    bool old = loading; loading = true; tD.Text = Model.Fmt(set.screwRoundD); loading = old;
                    Recalc(); try { SaveIni(); } catch { }
                }
            }
        }

        void About()
        {
            MessageBox.Show(this,
                "超市购物台\n\n（FS钣金展开 模块）\n\n" +
                "输入成品外尺寸。方形 / 矩形内圈 = 外尺 − 50。L 形按外轮廓六边输入，凸边同样内收 25，台阶两边长度不变。\n" +
                "展开折边按样板 143（已扣折弯），不要按剖面 150 重算。横边角部比竖边多让 0.8。\n" +
                "每条边一块花孔板（长 = 边长 − 10），每个角一块中孔板和一块小孔板，重复的都单独画出。\n" +
                "螺丝孔默认腰孔；可改圆孔，直径默认 4。两个孔离花孔板两端各 95。板长 ≤ 400 只开正中 1 个（F2 可改）；边长超过 1500 开 3 个，中心左右各 550。盖板上的 φ3.5 和花孔板螺丝孔对齐。\n" +
                "L 形凹边的折边是两块独立边条。\n\n" +
                "DXF 为 AutoCAD 2000（AC1015）。图层 0 = 轮廓和折弯短线，图层 1 = 孔和花孔板。标志区默认只在预览里显示。\n" +
                "参数在 CoverHole.ini。F2 打开设置。",
                "关于 超市购物台", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Export()
        {
            Flush();
            if (inputBad) { MessageBox.Show(this, "有格子还不是数字，先改好再导出。", "超市购物台"); return; }
            if (cur == null || !cur.Ok) { MessageBox.Show(this, "参数有误，不能导出：" + (cur == null ? "" : cur.Error), "超市购物台"); return; }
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
                string fn = Path.Combine(dir, Model.FileName(i));
                Model.Save(cur, set, fn);
                if (Silent) return;
                lastDir = dir; SaveIni();
                stLabel.ForeColor = Color.DarkGreen; stLabel.Text = "已导出 " + Path.GetFileName(fn);
                MessageBox.Show(this, "已导出：\n" + fn, "超市购物台", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (Silent) { File.WriteAllText(Path.Combine(dir, "export_error.txt"), ex.ToString()); return; }
                MessageBox.Show(this, "导出失败：" + ex.Message, "超市购物台", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void SaveIni()
        {
            string err; Inputs i = Read(out err);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; 超市购物台 设置（可删，删了恢复默认）");
            sb.AppendLine("[输入]");
            sb.AppendLine("lshape=" + (i.LShape ? 1 : 0));
            sb.AppendLine("W=" + tW.Text.Trim()); sb.AppendLine("H=" + tH.Text.Trim());
            sb.AppendLine("Ob=" + tOb.Text.Trim()); sb.AppendLine("Or=" + tOr.Text.Trim());
            sb.AppendLine("Osh=" + tOsh.Text.Trim()); sb.AppendLine("Osv=" + tOsv.Text.Trim());
            sb.AppendLine("Otl=" + tOtl.Text.Trim()); sb.AppendLine("Ol=" + tOl.Text.Trim());
            sb.AppendLine("round=" + (i.RoundScrew ? 1 : 0));
            sb.AppendLine("view=" + Math.Max(0, cbView.SelectedIndex));
            if (!string.IsNullOrEmpty(lastDir)) sb.AppendLine("lastDir=" + lastDir);
            sb.AppendLine("[设置]");
            foreach (string k in Settings.Keys) sb.AppendLine(k + "=" + Model.Fmt(set.Get(k)));
            sb.AppendLine("tickOn=" + (set.tickOn ? 1 : 0));
            sb.AppendLine("textOn=" + (set.textOn ? 1 : 0));
            sb.AppendLine("logoInDxf=" + (set.logoInDxf ? 1 : 0));
            File.WriteAllText(IniPath, sb.ToString(), Encoding.UTF8);
        }

        void LoadIni(Inputs i, out int view)
        {
            view = 0;
            if (!File.Exists(IniPath)) return;
            Dictionary<string, string> m = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(IniPath, Encoding.UTF8))
            { int k = line.IndexOf('='); if (k > 0 && !line.StartsWith(";")) m[line.Substring(0, k).Trim()] = line.Substring(k + 1).Trim(); }
            i.LShape = G(m, "lshape", 0) != 0;
            i.W = G(m, "W", i.W); i.H = G(m, "H", i.H);
            i.Ob = G(m, "Ob", i.Ob); i.Or = G(m, "Or", i.Or); i.Osh = G(m, "Osh", i.Osh);
            i.Osv = G(m, "Osv", i.Osv); i.Otl = G(m, "Otl", i.Otl); i.Ol = G(m, "Ol", i.Ol);
            i.RoundScrew = G(m, "round", 0) != 0;
            view = (int)G(m, "view", 0);
            string ld; if (m.TryGetValue("lastDir", out ld)) lastDir = ld;
            foreach (string k in Settings.Keys) set.Set(k, G(m, k, set.Get(k)));
            set.tickOn = G(m, "tickOn", 1) != 0; set.textOn = G(m, "textOn", 0) != 0; set.logoInDxf = G(m, "logoInDxf", 0) != 0;
        }

        static double G(Dictionary<string, string> m, string k, double def)
        { string v; double x; return m.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, IC, out x) ? x : def; }
    }
}
