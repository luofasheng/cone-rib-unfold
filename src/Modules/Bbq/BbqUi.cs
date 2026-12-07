using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace Bbq
{
    /// <summary>烧烤炉模块的显示名与字体辅助（展开算法仍用 Model/Dxf）。</summary>
    static class UiHelpers
    {
        public const string AppName = "烧烤炉";
        public const string AppVersion = "1.3";

        public static Font CjkFont(float size, FontStyle style)
        {
            string[] names = { "Microsoft YaHei", "微软雅黑", "SimHei", "黑体", "SimSun", "宋体" };
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    Font f = new Font(names[i], size, style, GraphicsUnit.Point);
                    if (string.Compare(f.FontFamily.Name, names[i], true) == 0) return f;
                    f.Dispose();
                }
                catch { }
            }
            return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point);
        }

        public static Icon LoadAppIcon()
        {
            // 先用内嵌的 16/32/48 位图图标（和 exe 图标同一张图），所有 .NET 2.0/3.5 和 Mono 都能读；不行再从 exe 取
            try { Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Bbq.app_small.ico"); if (s != null) return new Icon(s); } catch { }
            try { Icon ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath); if (ic != null) return ic; } catch { }
            return null;
        }
    }

    /// <summary>预览：选「平面方向图」时画托碳盘平面 + 大头/小头标注；选零件时画该零件全部块。</summary>
    class PreviewPanel : Panel
    {
        public Result Res; public Inputs In; public int Sel;   // 0 = 平面方向图, 1.. = Parts[Sel-1]
        float k = 1f, topPad = 0f;
        public PreviewPanel() { DoubleBuffered = true; BackColor = Color.White; ResizeRedraw = true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            k = Math.Max(1f, g.DpiX / 96f); topPad = 0;
            Font f = Font;
            if (Res == null || !Res.Ok)
            {
                string msg = Res == null ? "" : "参数有误：" + Res.Error;
                using (Brush b = new SolidBrush(Color.Firebrick)) Legend(g, f, msg, b);
                return;
            }
            if (Sel <= 0) DrawPlan(g, f); else if (Sel - 1 < Res.Parts.Count) DrawPart(g, f, Res.Parts[Sel - 1]);
        }

        // 顶部说明文字：在面板宽度内自动换行，画完后把下方图形的顶边让出来
        void Legend(Graphics g, Font f, string text, Brush b)
        {
            float w = Math.Max(60f, ClientSize.Width - 12f * k);
            SizeF sz = g.MeasureString(text, f, (int)w);
            g.DrawString(text, f, b, new RectangleF(6f * k, 4f * k, w, sz.Height + 2f));
            topPad = sz.Height + 8f * k;
        }

        void Fit(double x0, double y0, double x1, double y1, int margin, out double sc, out double ox, out double oy)
        {
            double m = margin * k;
            double w = Math.Max(1, x1 - x0), h = Math.Max(1, y1 - y0);
            double aw = Math.Max(10, ClientSize.Width - 2 * m), ah = Math.Max(10, ClientSize.Height - 2 * m - topPad);
            sc = Math.Min(aw / w, ah / h);
            ox = m + (aw - w * sc) / 2 - x0 * sc;
            oy = m + topPad + (ah - h * sc) / 2 + y1 * sc;      // y 向上
        }

        static void DrawSeg(Graphics g, Pen p, Seg s, double dx, double dy, double sc, double ox, double oy)
        {
            if (s.Kind == 0)
                g.DrawLine(p, (float)(ox + (s.A.X + dx) * sc), (float)(oy - (s.A.Y + dy) * sc), (float)(ox + (s.B.X + dx) * sc), (float)(oy - (s.B.Y + dy) * sc));
            else
            {
                float cx = (float)(ox + (s.C.X + dx) * sc), cy = (float)(oy - (s.C.Y + dy) * sc), r = (float)(s.R * sc);
                if (r < 0.6f) { g.DrawRectangle(p, cx, cy, 0.5f, 0.5f); return; }
                if (s.Kind == 2) g.DrawEllipse(p, cx - r, cy - r, 2 * r, 2 * r);
                else
                {
                    double sweep = s.A1 - s.A0; while (sweep <= 0) sweep += 360;
                    g.DrawArc(p, cx - r, cy - r, 2 * r, 2 * r, (float)(-s.A0), (float)(-sweep));
                }
            }
        }

        static Pen PenFor(Seg s, Dictionary<string, Pen> pens)
        {
            if (s.Layer == "BEND") return pens["bend"];
            if (s.Layer == "MARK" || s.Color == 1) return pens["mark"];
            if (s.Layer == "1") return pens["hole"];
            return pens["cut"];
        }

        void DrawPart(Graphics g, Font f, Part pt)
        {
            double x0, y0, x1, y1; Dxf.Extents(pt, out x0, out y0, out x1, out y1);
            using (Brush b = new SolidBrush(Color.Navy))
                Legend(g, f, pt.Name + "　" + pt.Material + Model.F(pt.Thick) + "mm　共 " + pt.Pieces.Count + " 块　（黑切割 黄折弯 红刻线）", b);
            double sc, ox, oy; Fit(x0, y0 - 40, x1, y1 + 10, 16, out sc, out ox, out oy);
            // 块标签在块的下方：下边留出至少一行字高
            float fh = f.Height;
            if (40 * sc < fh + 2 * k) { Fit(x0, y0 - (fh + 4 * k) / Math.Max(sc, 1e-6), x1, y1 + 10, 16, out sc, out ox, out oy); }
            Dictionary<string, Pen> pens = new Dictionary<string, Pen>();
            pens["cut"] = new Pen(Color.Black, k); pens["hole"] = new Pen(Color.DimGray, k);
            pens["bend"] = new Pen(Color.DarkGoldenrod, k); pens["bend"].DashStyle = DashStyle.Dash;
            pens["mark"] = new Pen(Color.Red, k);
            using (Brush tb = new SolidBrush(Color.DarkGreen))
            {
                foreach (Piece p in pt.Pieces)
                {
                    foreach (Seg s in p.Segs) DrawSeg(g, PenFor(s, pens), s, p.OffX, p.OffY, sc, ox, oy);
                    string lab = Dxf.Label(p);
                    float lw = g.MeasureString(lab, f).Width;
                    float lx = (float)(ox + p.OffX * sc), ly = (float)(oy - p.OffY * sc + 2 * k);
                    if (lx + lw > ClientSize.Width - 4 * k) lx = Math.Max(4 * k, ClientSize.Width - 4 * k - lw);
                    if (ly + fh > ClientSize.Height - 2 * k) ly = Math.Max(topPad, ClientSize.Height - 2 * k - fh);
                    g.DrawString(lab, f, tb, lx, ly);
                }
            }
            foreach (Pen p in pens.Values) p.Dispose();
        }

        // 在 (cx,cy) 居中写文字；宽度超过 maxW 时先把字号缩小（不小于基准字号的 80%）
        void FitText(Graphics g, string text, Font basef, FontStyle st, float scale, Brush b, float cx, float cy, float maxW, StringFormat c)
        {
            float s = scale;
            while (true)
            {
                using (Font ft = new Font(basef.FontFamily, basef.Size * s, st, GraphicsUnit.Point))
                {
                    float w = g.MeasureString(text, ft).Width;
                    if (w <= maxW || s <= 0.8f)
                    {
                        float hh = g.MeasureString(text, ft).Height;
                        cx = Math.Max(4 * k + w / 2, Math.Min(ClientSize.Width - 4 * k - w / 2, cx));
                        cy = Math.Max(topPad + hh / 2, Math.Min(ClientSize.Height - 2 * k - hh / 2, cy));
                        g.DrawString(text, ft, b, cx, cy, c); return;
                    }
                }
                s -= 0.1f;
            }
        }

        void DrawPlan(Graphics g, Font f)
        {
            Part coal = null; foreach (Part p in Res.Parts) if (p.Name == "托碳盘") coal = p;
            if (coal == null) return;
            Piece cp = coal.Pieces[0];
            using (Brush b = new SolidBrush(Color.Navy))
                Legend(g, f, "平面方向图（托碳盘俯视，镜像会整块翻转）　总长 " + Model.F(In.L) + "　孔 " + Res.Holes + " 个", b);
            double sc, ox, oy; Fit(-80, -90, cp.W + 80, cp.H + 90, 20, out sc, out ox, out oy);
            using (Pen cut = new Pen(Color.Black, 2f * k))
            using (Pen hole = new Pen(Color.Gray, k))
            {
                foreach (Seg s in cp.Segs) DrawSeg(g, s.Layer == "1" ? hole : cut, s, 0, 0, sc, ox, oy);
            }
            using (Brush b = new SolidBrush(Color.Navy))
            using (StringFormat c = new StringFormat())
            {
                c.Alignment = StringAlignment.Center; c.LineAlignment = StringAlignment.Center;
                if (In.Step)
                {
                    double lb = In.Lb - 2 * 2.5;
                    bool bigRight = In.FlipX, stepTop = In.FlipY;
                    double bx = bigRight ? cp.W - lb / 2 : lb / 2;
                    double sx = bigRight ? (cp.W - lb) / 2 : lb + (cp.W - lb) / 2;
                    double sy = stepTop ? (cp.H - (In.Wb - In.Ws)) / 2 : (In.Wb - In.Ws) + (cp.H - (In.Wb - In.Ws)) / 2;
                    float bigW = (float)(lb * sc) - 10 * k, smallW = (float)((cp.W - lb) * sc) - 10 * k;
                    FitText(g, "大头\n宽 " + Model.F(In.Wb), f, FontStyle.Bold, 1.3f, b, (float)(ox + bx * sc), (float)(oy - cp.H / 2 * sc), bigW, c);
                    FitText(g, "小头\n宽 " + Model.F(In.Ws), f, FontStyle.Bold, 1.3f, b, (float)(ox + sx * sc), (float)(oy - sy * sc), smallW, c);
                    FitText(g, "台阶在" + (stepTop ? "上" : "下"), f, FontStyle.Regular, 1f, Brushes.Firebrick, (float)(ox + sx * sc), (float)(stepTop ? oy - cp.H * sc - f.Height / 2f - 8 * k : oy + f.Height / 2f + 8 * k), smallW + 40 * k, c);
                }
                else FitText(g, "长方形  宽 " + Model.F(In.W), f, FontStyle.Bold, 1.3f, b, (float)(ox + cp.W / 2 * sc), (float)(oy - cp.H / 2 * sc), (float)(cp.W * sc) - 10 * k, c);
            }
        }
    }

    /// <summary>设置窗口（F2）：固定值，默认值来自 烧烤12-5.dxf 实测。</summary>
    class SettingsForm : Form
    {
        public Settings S;
        Dictionary<string, TextBox> tb = new Dictionary<string, TextBox>();
        CheckBox cbSlot, cbText, cbBend, cbTick, cbMerge;
        static readonly string[][] Groups = {
            new string[] { "常用", "holeSide|端板孔离两边|mm", "wrapMidTrim|包主体中段微调|mm", "post|立柱/凸凹榫宽|mm", "holeEdge|托碳盘孔心离边 ≥|mm", "tickLen|折弯刻线长度|mm", "gap|块间距|mm", "groupGap|合并文件组间距|mm" },
            new string[] { "截面 / 上折边", "t|主体铁板厚 t|mm", "capTop|上折边顶直段|mm", "slopeV|上折边斜边竖向|mm", "slopeH|上折边斜边横向|mm", "slopeLen|斜边展开长|mm",
                "stripTop|长墙展开条顶平段|mm", "flange|包主体顶翻边|mm", "chamfer|顶翻边倒角|mm", "bottomCut|底部切角/包底回折|mm" },
            new string[] { "端板孔 / 窗 / 托盘口", "holeH|端板孔高|mm", "holeBottom|端板孔离底|mm", "openH|托盘口高|mm", "winH|包主体窗高|mm", "winBottom|窗离底|mm" },
            new string[] { "托盘 / 进风门", "trayLenAdd|托盘长 = 口长 +|mm", "trayWAdd|托盘宽 = 宽 +|mm", "doorWAdd|门板长 = 孔宽 +|mm", "doorH|门板高|mm",
                "stripWAdd|门条长 = 孔宽 +|mm", "stripH|门条宽|mm", "doorR|门板圆角 R|mm" },
            new string[] { "托碳盘孔", "circD|圆孔直径|mm", "circPitch|圆孔横向网格距|mm", "circRow|圆孔行距|mm", "circCellX|圆孔居中单元长|mm", "circCellY|圆孔居中单元宽|mm",
                "sqSize|腰形/方孔宽|mm", "slotStraight|腰形孔直段|mm", "sqPitch|腰形孔横向网格距|mm", "sqRow|腰形孔行距|mm", "sqCellX|腰形孔居中单元长|mm", "sqCellY|腰形孔居中单元宽|mm" },
        };

        public SettingsForm(Settings s, Font font)
        {
            S = s.Clone();
            Text = "设置（固定值）"; Font = font; FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            Icon = UiHelpers.LoadAppIcon();
            int fh = font.Height;
            Panel scroll = new Panel(); scroll.Dock = DockStyle.Fill; scroll.AutoScroll = true;
            FlowLayoutPanel cols = new FlowLayoutPanel(); cols.AutoSize = true; cols.FlowDirection = FlowDirection.LeftToRight; cols.WrapContents = true;
            cols.MaximumSize = new Size(fh * 60, 0); cols.Padding = new Padding(6);
            scroll.Controls.Add(cols);
            foreach (string[] grp in Groups)
            {
                GroupBox gb = new GroupBox(); gb.Text = grp[0]; gb.AutoSize = true; gb.Margin = new Padding(6);
                TableLayoutPanel t = new TableLayoutPanel(); t.AutoSize = true; t.ColumnCount = 3; t.Dock = DockStyle.Fill; t.Padding = new Padding(6, fh, 6, 6);
                int row = 0;
                for (int k = 1; k < grp.Length; k++)
                {
                    string[] p = grp[k].Split('|');
                    Label l = new Label(); l.Text = p[1]; l.AutoSize = true; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 5, 6, 3);
                    TextBox x = new TextBox(); x.Width = fh * 5; x.Text = Model.F(S.Get(p[0])); x.TextAlign = HorizontalAlignment.Right;
                    Label u = new Label(); u.Text = p[2]; u.AutoSize = true; u.Anchor = AnchorStyles.Left; u.Margin = new Padding(2, 5, 0, 3);
                    t.Controls.Add(l, 0, row); t.Controls.Add(x, 1, row); t.Controls.Add(u, 2, row); row++;
                    tb[p[0]] = x;
                }
                if (grp[0] == "托碳盘孔")
                {
                    cbSlot = new CheckBox(); cbSlot.Text = "第二种孔用腰形孔（原图）；不勾 = 正方形孔"; cbSlot.AutoSize = true; cbSlot.Checked = S.slotRound;
                    t.Controls.Add(cbSlot, 0, row); t.SetColumnSpan(cbSlot, 3); row++;
                }
                if (grp[0] == "常用")
                {
                    cbText = new CheckBox(); cbText.Text = "DXF 里写零件名称尺寸（TEXT 层，不切割）"; cbText.AutoSize = true; cbText.Checked = S.textOn;
                    t.Controls.Add(cbText, 0, row); t.SetColumnSpan(cbText, 3); row++;
                    cbBend = new CheckBox(); cbBend.Text = "导出通长折弯线（BEND 层）"; cbBend.AutoSize = true; cbBend.Checked = S.bendFull;
                    t.Controls.Add(cbBend, 0, row); t.SetColumnSpan(cbBend, 3); row++;
                    cbTick = new CheckBox(); cbTick.Text = "导出折弯刻线（折弯线两端短刻线，MARK 层）"; cbTick.AutoSize = true; cbTick.Checked = S.tickOn;
                    t.Controls.Add(cbTick, 0, row); t.SetColumnSpan(cbTick, 3); row++;
                    cbMerge = new CheckBox(); cbMerge.Text = "5 类零件合并成一个 DXF（不勾 = 每类零件一个文件）"; cbMerge.AutoSize = true; cbMerge.Checked = S.mergeOne;
                    t.Controls.Add(cbMerge, 0, row); t.SetColumnSpan(cbMerge, 3); row++;
                    Label note = new Label(); note.AutoSize = true; note.ForeColor = Color.DimGray; note.MaximumSize = new Size(fh * 22, 0);
                    note.Text = "默认值按 烧烤12-5.dxf 实测。原图下套端板孔离边是 40、上套包主体中段比公式短 0.2，要和原图完全一样可在这里改。";
                    t.Controls.Add(note, 0, row); t.SetColumnSpan(note, 3); row++;
                }
                gb.Controls.Add(t); cols.Controls.Add(gb);
            }
            FlowLayoutPanel bar = new FlowLayoutPanel(); bar.Dock = DockStyle.Bottom; bar.FlowDirection = FlowDirection.RightToLeft; bar.AutoSize = true; bar.Padding = new Padding(6);
            Button ok = new Button(); ok.Text = "确定"; ok.AutoSize = true; ok.Click += delegate { if (Collect()) { DialogResult = DialogResult.OK; Close(); } };
            Button cancel = new Button(); cancel.Text = "取消"; cancel.AutoSize = true; cancel.DialogResult = DialogResult.Cancel;
            Button def = new Button(); def.Text = "恢复默认"; def.AutoSize = true;
            def.Click += delegate { Settings d = new Settings(); foreach (KeyValuePair<string, TextBox> kv in tb) kv.Value.Text = Model.F(d.Get(kv.Key)); cbSlot.Checked = d.slotRound; cbText.Checked = d.textOn; cbBend.Checked = d.bendFull; cbTick.Checked = d.tickOn; cbMerge.Checked = d.mergeOne; };
            bar.Controls.Add(ok); bar.Controls.Add(cancel); bar.Controls.Add(def);
            Controls.Add(scroll); Controls.Add(bar);
            AcceptButton = ok; CancelButton = cancel;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(wa.Width - 40, fh * 62), Math.Min(wa.Height - 60, fh * 40));
        }

        bool Collect()
        {
            foreach (KeyValuePair<string, TextBox> kv in tb)
            {
                double v;
                if (!double.TryParse(kv.Value.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                { MessageBox.Show(this, "这一项不是数字：" + kv.Key + " = " + kv.Value.Text, UiHelpers.AppName); kv.Value.Focus(); return false; }
                S.Set(kv.Key, v);
            }
            S.slotRound = cbSlot.Checked; S.textOn = cbText.Checked; S.bendFull = cbBend.Checked; S.tickOn = cbTick.Checked; S.mergeOne = cbMerge.Checked;
            return true;
        }
    }

    /// <summary>
    /// 截面示意图（端面看，按实际 W/H 等比例画）+ 长度方向块（在截面图下面）。输入框直接放在对应标注上；
    /// 推算标注（中段、内宽、孔宽、托盘口/托盘长）全部取自 Model.Build 的结果。
    /// 长方形：一个截面；大小头：左「大头」右「小头」两个截面（同一比例）。
    /// </summary>
    class SectionPanel : Panel
    {
        public TextBox tH, tW, tWb, tWs, tL, tLb, tN, tNb, tNs;
        public Result Res; public Inputs In; public bool Step;
        float k = 1f;          // 系统 DPI 比例（150% → 1.5）
        float u = 1f;          // 设计单位 → 设备像素：随面板大小变化，窗口越大图越大（上限 1.25k）
        Font fn, fs;           // 像素字体（设备像素），随 u 重建；正文 / 小字
        Graphics mg;           // 量字宽用
        Label lbH, lbW, lbWb, lbWs, lbL, lbLb, lbN, lbNb, lbNs;
        // 设计坐标（96 dpi 像素）；PW×PH 是最小设计画布，面板更大时 PWd/PHd 随之变大
        public const float PW = 580, PH = 482;
        float PWd = PW, PHd = PH;
        float LeftM = 66, RightM = 78, AW = PW - 66 - 78;
        const float GapSec = 46, MinH = 110, MaxRatio = 2.4f, MinRatio = 0.8f;
        const float Inset = 6, Th = 3;
        float Bot, LenY, MaxH, th;
        float[] sx = new float[4]; float hpx, yTop, f1, f2;
        float colEnd, rowY1, rowY2, tbH;      // 长度块输入框右端 / 两排的 y / 输入框设计高度
        public float WidthRatio;  // 大头（或长方形）截面实际画出的 宽/高，验收用

        public SectionPanel(Font font)
        {
            DoubleBuffered = true; BackColor = Color.White; Font = font;
            using (Graphics g = CreateGraphics()) k = Math.Max(1f, g.DpiX / 96f);
            tH = Tb(); tW = Tb(); tWb = Tb(); tWs = Tb(); tL = Tb(); tLb = Tb(); tN = Tb(); tNb = Tb(); tNs = Tb();
            lbH = Lb("高 H"); lbW = Lb("宽 W"); lbWb = Lb("大头宽"); lbWs = Lb("小头宽");
            lbL = Lb("总长度"); lbLb = Lb("大头长度"); lbN = Lb("托盘数"); lbNb = Lb("大头托盘数"); lbNs = Lb("小头托盘数");
            u = k; MakeFonts();
            Size = new Size(S(PW), S(PH));
        }
        int S(float v) { return (int)Math.Round(v * k); }
        int U(float v) { return (int)Math.Round(v * u); }
        TextBox Tb() { TextBox t = new TextBox(); t.TextAlign = HorizontalAlignment.Right; Controls.Add(t); return t; }
        Label Lb(string s) { Label l = new Label(); l.Text = s; l.AutoSize = true; l.BackColor = Color.White; l.ForeColor = Color.Navy; Controls.Add(l); return l; }

        protected override void Dispose(bool disposing)
        {
            if (disposing && mg != null) { mg.Dispose(); mg = null; }
            base.Dispose(disposing);
        }

        void MakeFonts()
        {
            Font a = new Font(Font.FontFamily, 12f * u, FontStyle.Regular, GraphicsUnit.Pixel);
            Font b = new Font(Font.FontFamily, 11.5f * u, FontStyle.Regular, GraphicsUnit.Pixel);
            Font oa = fn, ob = fs; fn = a; fs = b;
            foreach (Control c in Controls) c.Font = fn;
            if (oa != null) oa.Dispose();
            if (ob != null) ob.Dispose();
        }

        float M(string s, Font f)   // 文字宽（设计单位），略放宽
        {
            if (mg == null) mg = CreateGraphics();
            return mg.MeasureString(s, f, 100000, StringFormat.GenericTypographic).Width / u + 3;
        }

        // 只在值真的变了才改控件，避免打断正在输入的文本框（隐藏/重设位置会让它丢焦点）
        // 注意：父窗口还没显示时 Control.Visible 读出来恒为 false，不能拿它比较，所以自己记目标状态（放在 Tag 里）
        static void Vis(Control c, bool v) { if (!(c.Tag is bool) || (bool)c.Tag != v) { c.Tag = v; c.Visible = v; } }
        void Put(Control c, float x, float y, float w)
        {
            Point p = new Point(U(x), U(y)); if (c.Location != p) c.Location = p;
            if (w > 0) { int ww = U(w); if (c.Width != ww) c.Width = ww; }
        }
        float LabW(Label l) { return l.PreferredWidth / u; }
        float LabH(Label l) { return l.PreferredHeight / u; }
        // 标签 + 输入框（标签在左，垂直居中对齐）；返回占宽
        float Pair(Label l, TextBox t, float x, float y, float bw)
        {
            float lh = LabH(l);
            Put(l, x, y + (tbH - lh) / 2, 0);
            Put(t, x + LabW(l) + 4, y, bw);
            return LabW(l) + 4 + bw;
        }
        float PairW(Label l, float bw) { return LabW(l) + 4 + bw; }

        static double Pos(double v, double def) { return v > 0 && !double.IsNaN(v) && !double.IsInfinity(v) ? v : def; }
        static string V(double v) { return Model.F(v); }

        /// <summary>先定设计画布（PWd×PHd）和比例 u，再按输入的 W/H 等比例算截面的像素尺寸；宽高比限制在 [0.8, 2.4]，标注数字是真值。</summary>
        void LayoutAll()
        {
            float w = Math.Max(150, ClientSize.Width), h = Math.Max(150, ClientSize.Height);
            float raw = Math.Min(w / PW, h / PH);
            float nu = Math.Max(0.5f, Math.Min(raw, 1.25f * k));
            if (Math.Abs(nu - u) > 0.001f) { u = nu; MakeFonts(); }
            PWd = w / u; PHd = h / u;
            th = fs.Height / u;
            tbH = tH.Height / u;
            // 左侧尺寸标注的宽度
            EndDims d0 = (Res != null && Res.Ok) ? Res.EndBig : null;
            float lw = Math.Max(M("000.0", fs), M("中段", fs));
            if (d0 != null) lw = Math.Max(lw, Math.Max(M(V(d0.Top), fs), Math.Max(M(V(d0.SlopeLen), fs), M(V(d0.Mid), fs))));
            LeftM = Math.Max(66f, lw + 12 + 16 + 6);
            RightM = 78;
            AW = PWd - LeftM - RightM;
            LenY = PHd - 164;
            MaxH = Math.Max(MinH, LenY - 82 - 36);

            double H = Pos(In == null ? 218 : In.H, 218);
            bool st = Step && In != null;
            double wb = st ? Pos(In.Wb, 320) : Pos(In == null ? 240 : In.W, 240);
            double ws = st ? Pos(In.Ws, 240) : 0;
            if (ws > wb) ws = wb;
            double sumW = wb + ws;
            double avail = AW - (st ? GapSec : 0);
            double s = Math.Min(MaxH / H, avail / sumW);
            double hh = H * s, bw = wb * s, sw = ws * s;
            if (hh < MinH) hh = MinH;                       // 太扁：高度不再缩小
            double r = bw / hh;
            if (r > MaxRatio) { double q = MaxRatio / r; bw *= q; sw *= q; }
            else if (r < MinRatio) { double q = MinRatio / r; bw *= q; sw *= q; }
            if (st && sw < 90) { sw = 90; if (bw < sw) bw = sw; }
            if (bw + sw > avail) { double q = avail / (bw + sw); bw *= q; sw *= q; }
            hpx = (float)hh;
            yTop = 36 + (MaxH - hpx) / 2; Bot = yTop + hpx;
            // 左侧三段：间隔至少是字高的 1.25 / 1.6 倍，19.8 / 31.4 不会挤在一起
            float m1 = th * 1.25f, m2 = th * 1.6f;
            f1 = Math.Max(m1, (float)(19.8 * s)); f2 = Math.Max(m2, (float)(31 * s));
            if (f1 + f2 > hpx - 70) { f1 = m1; f2 = m2; }
            WidthRatio = (float)(bw / hh);
            if (st) { sx[0] = LeftM; sx[1] = LeftM + (float)bw; sx[2] = sx[1] + GapSec; sx[3] = sx[2] + (float)sw; }
            else { float x0 = LeftM + (AW - (float)bw) / 2; sx[0] = x0; sx[1] = x0 + (float)bw; }
        }

        public void PlaceControls()
        {
            SuspendLayout();
            bool s = Step;
            // 先显示需要的、再隐藏不需要的；已经是目标状态的一律不动（正在输入的框绝不隐藏）
            Control[] rect = { tW, lbW, tN, lbN };
            Control[] step = { tWb, lbWb, tWs, lbWs, tLb, lbLb, tNb, lbNb, tNs, lbNs };
            foreach (Control c in rect) Vis(c, !s);
            foreach (Control c in step) Vis(c, s);
            Vis(tH, true); Vis(lbH, true); Vis(tL, true); Vis(lbL, true);
            LayoutAll();
            float tbw = 48;
            float last = s ? sx[3] : sx[1];
            float hx = last + 18;                                     // H 尺寸线在最右截面右侧
            float hbx = Math.Min(hx + 6, PWd - 6 - 46);
            float mid = (yTop + Bot) / 2;
            Put(lbH, hbx, mid - tbH / 2 - LabH(lbH) - 2, 0);
            Put(tH, hbx, mid - tbH / 2, 46);
            float wy = Bot + 46;
            if (!s) { float cx = (sx[0] + sx[1]) / 2; float pw = PairW(lbW, tbw); Pair(lbW, tW, Math.Max(4, cx - pw / 2), wy, tbw); }
            else
            {
                float c1 = (sx[0] + sx[1]) / 2, c2 = (sx[2] + sx[3]) / 2;
                float p1 = PairW(lbWb, tbw), p2 = PairW(lbWs, tbw);
                Pair(lbWb, tWb, Math.Max(4, c1 - p1 / 2), wy, tbw);
                Pair(lbWs, tWs, Math.Min(PWd - 4 - p2, c2 - p2 / 2), wy, tbw);
            }
            // 长度方向块：输入两排，第二列的位置按第一列实际宽度推
            rowY1 = LenY + 100; rowY2 = rowY1 + tbH + 6;
            float gap = 28, bw2 = 56;
            if (!s)
            {
                float a = Pair(lbL, tL, LeftM, rowY1, bw2);
                float b = Pair(lbN, tN, LeftM + a + gap, rowY1, bw2);
                colEnd = LeftM + a + gap + b;
            }
            else
            {
                float c1w = Math.Max(PairW(lbLb, bw2), PairW(lbNb, bw2));
                float x2 = LeftM + c1w + gap;
                Pair(lbLb, tLb, LeftM, rowY1, bw2);
                float b = Pair(lbL, tL, x2, rowY1, bw2);
                Pair(lbNb, tNb, LeftM, rowY2, bw2);
                float c = Pair(lbNs, tNs, x2, rowY2, bw2);
                colEnd = x2 + Math.Max(b, c);
            }
            ResumeLayout();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Controls.Count > 0 && IsHandleCreated) PlaceControls();
        }

        // 文字用设备像素字体直接画（不走缩放变换），边缘清晰；x、y 是设计坐标
        void Txt(Graphics g, string s, Font f, Brush b, float x, float y, StringFormat sf)
        {
            GraphicsState st = g.Save(); g.ResetTransform();
            g.DrawString(s, f, b, x * u, y * u, sf);
            g.Restore(st);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            bool ok = Res != null && Res.Ok;
            LayoutAll();
            g.ScaleTransform(u, u);
            float lf = Math.Max(1f, Math.Min(1.6f, u / k));          // 线宽随图放大一点
            float pwall = 1.3f * k * lf / u, pdim = 1f * k * lf / u;
            using (Pen wall = new Pen(Color.Black, pwall))
            using (Pen dim = new Pen(Color.SeaGreen, pdim))
            using (Pen hole = new Pen(Color.DimGray, pdim))
            using (Brush tb = new SolidBrush(Color.SeaGreen))
            using (Brush title = new SolidBrush(Color.Navy))
            using (StringFormat cc = new StringFormat())
            using (StringFormat rc = new StringFormat())
            using (StringFormat lc = new StringFormat())
            {
                cc.Alignment = StringAlignment.Center; cc.LineAlignment = StringAlignment.Center;
                rc.Alignment = StringAlignment.Far; rc.LineAlignment = StringAlignment.Center;
                lc.Alignment = StringAlignment.Near; lc.LineAlignment = StringAlignment.Center;
                bool st = Step && In != null;
                int nsec = st ? 2 : 1;
                double H = Pos(In == null ? 218 : In.H, 218);
                double sc = hpx / H;
                for (int s = 0; s < nsec; s++)
                {
                    float x0 = sx[2 * s], x1 = sx[2 * s + 1];
                    EndDims d = !ok ? null : (s == 0 ? Res.EndBig : Res.EndSmall);
                    DrawSection(g, wall, x0, x1);
                    string ttl = st ? (s == 0 ? "大头截面" : "小头截面") : "截面（从端面看）";
                    Txt(g, ttl, fn, title, (x0 + x1) / 2, Math.Max(th / 2 + 4, yTop - 20), cc);
                    // 端板孔（高 50、离底 50 按比例）
                    float m = Math.Max(14f, (float)((d == null ? 30 : d.HoleSide) * sc));
                    float hy1 = Bot - (float)((d == null ? 50 : d.HoleBottom) * sc), hy0 = hy1 - Math.Max(18f, (float)((d == null ? 50 : d.HoleH) * sc));
                    g.DrawRectangle(hole, x0 + m, hy0, x1 - x0 - 2 * m, hy1 - hy0);
                    Txt(g, d == null ? "孔 —" : "孔 " + V(d.HoleW) + "×" + V(d.HoleH), fs, tb, (x0 + x1) / 2, (hy0 + hy1) / 2, cc);
                    float ym = hy0 - 8;
                    DimH(g, dim, x0, x0 + m, ym); DimH(g, dim, x1 - m, x1, ym);
                    string side = d == null ? "—" : V(d.HoleSide);
                    Txt(g, side, fs, tb, x0 + m + 2, ym - th / 2 - 1, lc); Txt(g, side, fs, tb, x1 - m - 2, ym - th / 2 - 1, rc);
                    // 内宽 / 外宽
                    DimH(g, dim, x0 + Th, x1 - Th, Bot + 12);
                    Txt(g, d == null ? "内宽 —" : "内宽 " + V(d.InnerW), fs, tb, (x0 + x1) / 2, Bot + 25, cc);
                    g.DrawLine(dim, x0, Bot + 2, x0, Bot + 44); g.DrawLine(dim, x1, Bot + 2, x1, Bot + 44);
                    DimH(g, dim, x0, x1, Bot + 38);
                }
                // 左侧上折边 / 中段
                EndDims d0 = ok ? Res.EndBig : null;
                float lx = sx[0], dl = lx - 12, kn1 = yTop + f1, kn2 = kn1 + f2;
                foreach (float y in new float[] { yTop, kn1, kn2, Bot }) g.DrawLine(dim, lx + (y == yTop || y == kn1 ? Inset : 0) - 2, y, dl - 4, y);
                DimV(g, dim, dl, yTop, kn1); DimV(g, dim, dl, kn1, kn2); DimV(g, dim, dl, kn2, Bot);
                Txt(g, d0 == null ? "—" : V(d0.Top), fs, tb, dl - 3, (yTop + kn1) / 2, rc);
                Txt(g, d0 == null ? "—" : V(d0.SlopeLen), fs, tb, dl - 3, (kn1 + kn2) / 2, rc);
                float lh = th * 1.15f;
                Txt(g, "中段", fs, tb, dl - 3, (kn2 + Bot) / 2 - lh / 2, rc);
                Txt(g, d0 == null ? "—" : V(d0.Mid), fs, tb, dl - 3, (kn2 + Bot) / 2 + lh / 2, rc);
                Txt(g, d0 == null ? "" : Math.Round(d0.Angle).ToString(CultureInfo.InvariantCulture) + "°", fs, tb, lx + 10, kn2 - th * 0.6f, lc);
                float py = kn2 + th * 1.1f;
                g.DrawLine(dim, lx + Th + 1, py, lx + 22, py);
                Txt(g, d0 == null ? "板厚 —" : "板厚 " + V(d0.T), fs, tb, lx + 24, py, lc);
                // 高 H 尺寸线
                float rx = sx[st ? 3 : 1], hx = rx + 18;
                g.DrawLine(dim, rx - Inset + 2, yTop, hx + 4, yTop); g.DrawLine(dim, rx + 2, Bot, hx + 4, Bot);
                DimV(g, dim, hx, yTop, Bot);

                // ---- 长度方向块 ----
                g.DrawLine(dim, 8, LenY - 8, PWd - 8, LenY - 8);
                Txt(g, "长度方向", fn, title, 8, LenY + 4 + th / 2, lc);
                DrawSide(g, wall, hole, dim, tb, st);
                if (ok)
                {
                    string[] a, b;
                    if (st)
                    {
                        a = new string[] { "大头：托盘口 " + V(Res.OpenBig[0][1] - Res.OpenBig[0][0]), "托盘长 " + V(Res.TrayBig) };
                        b = new string[] { "小头：托盘口 " + V(Res.OpenSmall[0][1] - Res.OpenSmall[0][0]), "托盘长 " + V(Res.TraySmall) };
                    }
                    else { a = new string[] { "托盘口长 " + V(Res.OpenSmall[0][1] - Res.OpenSmall[0][0]), "托盘长 " + V(Res.TraySmall) }; b = null; }
                    float right = PWd - 10;
                    float w1 = M(a[0] + "　" + a[1], fs); if (b != null) w1 = Math.Max(w1, M(b[0] + "　" + b[1], fs));
                    bool oneLine = right - w1 >= colEnd + 14;
                    float rowsH = (st ? rowY2 + tbH : rowY1 + tbH) - rowY1;
                    if (oneLine)
                    {
                        Txt(g, a[0] + "　" + a[1], fs, tb, right, rowY1 + tbH / 2, rc);
                        if (b != null) Txt(g, b[0] + "　" + b[1], fs, tb, right, rowY2 + tbH / 2, rc);
                    }
                    else
                    {   // 放不下一行：每项拆成两行，右对齐
                        int n = b == null ? 2 : 4; float lhh = th * 1.1f;
                        float y0 = rowY1 + (rowsH - n * lhh) / 2 + lhh / 2;
                        Txt(g, a[0], fs, tb, right, y0, rc); Txt(g, a[1], fs, tb, right, y0 + lhh, rc);
                        if (b != null) { Txt(g, b[0], fs, tb, right, y0 + 2 * lhh, rc); Txt(g, b[1], fs, tb, right, y0 + 3 * lhh, rc); }
                    }
                }
            }
        }

        void DrawSection(Graphics g, Pen p, float x0, float x1)
        {
            float kn1 = yTop + f1, kn2 = kn1 + f2;
            for (int side = 0; side < 2; side++)
            {
                float o = side == 0 ? 0 : Th;
                PointF[] pts = {
                    new PointF(x0 + Inset + o, yTop), new PointF(x0 + Inset + o, kn1), new PointF(x0 + o, kn2), new PointF(x0 + o, Bot - o),
                    new PointF(x1 - o, Bot - o), new PointF(x1 - o, kn2), new PointF(x1 - Inset - o, kn1), new PointF(x1 - Inset - o, yTop) };
                g.DrawLines(p, pts);
            }
            g.DrawLine(p, x0 + Inset, yTop, x0 + Inset + Th, yTop); g.DrawLine(p, x1 - Inset, yTop, x1 - Inset - Th, yTop);
        }

        void DrawSide(Graphics g, Pen wall, Pen hole, Pen dim, Brush tb, bool st)
        {
            float a = LeftM, b = LeftM + AW, y0 = LenY + 8, y1 = LenY + 36;
            g.DrawRectangle(wall, a, y0, b - a, y1 - y0);
            double L = In != null && In.L > 0 ? In.L : 1500;
            float sc = (b - a) / (float)L;
            if (Res != null && Res.Ok)
            {
                List<double[]> ops = new List<double[]>(Res.OpenSmall);
                if (st) ops.AddRange(Res.OpenBig);
                using (Brush w = new SolidBrush(Color.FromArgb(225, 235, 245)))
                    foreach (double[] o in ops)
                    {
                        float ox0 = a + (float)o[0] * sc, ox1 = a + (float)o[1] * sc;
                        g.FillRectangle(w, ox0, y1 - 10, ox1 - ox0, 10); g.DrawRectangle(hole, ox0, y1 - 10, ox1 - ox0, 10);
                    }
            }
            using (StringFormat cc = new StringFormat())
            {
                cc.Alignment = StringAlignment.Center; cc.LineAlignment = StringAlignment.Center;
                if (st && In != null)
                {
                    float bx = a + (float)In.Lb * sc;
                    using (Pen dp = new Pen(Color.Firebrick, hole.Width)) { dp.DashStyle = DashStyle.Dash; g.DrawLine(dp, bx, y0 - 4, bx, y1 + 22); }
                    DimH(g, dim, a, bx, y1 + 10);
                    Txt(g, "大头 " + V(In.Lb), fs, tb, (a + bx) / 2, y1 + 10 + 9, cc);
                    Txt(g, "小头 " + V(L - In.Lb), fs, tb, (bx + b) / 2, y1 + 10 + 9, cc);
                    DimH(g, dim, bx, b, y1 + 10);
                }
                DimH(g, dim, a, b, y1 + 36);
                Txt(g, "总长 " + V(L), fs, tb, (a + b) / 2, y1 + 36 + 9, cc);
            }
        }

        static void DimH(Graphics g, Pen p, float x0, float x1, float y)
        {
            g.DrawLine(p, x0, y, x1, y);
            if (x1 - x0 > 10) { Arr(g, p, x0, y, 1, 0); Arr(g, p, x1, y, -1, 0); }
        }
        static void DimV(Graphics g, Pen p, float x, float y0, float y1)
        {
            g.DrawLine(p, x, y0, x, y1);
            if (y1 - y0 > 10) { Arr(g, p, x, y0, 0, 1); Arr(g, p, x, y1, 0, -1); }
        }
        static void Arr(Graphics g, Pen p, float x, float y, float dx, float dy)
        {
            float L = 5, W = 2.2f;
            g.DrawLine(p, x, y, x + dx * L - dy * W, y + dy * L + dx * W);
            g.DrawLine(p, x, y, x + dx * L + dy * W, y + dy * L - dx * W);
        }
    }

    /// <summary>烧烤炉整套展开模块面板（嵌入 FS钣金展开 壳；算法见 Model/Dxf，与独立版 v1.3 一致）。</summary>
    class BbqPanel : UserControl
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        Settings set = new Settings();
        RadioButton rbRect, rbStep, rbCirc, rbSlot;
        TextBox tL, tH, tW, tWb, tWs, tLb, tN, tNb, tNs;
        ComboBox cbOrient, cbView;
        SectionPanel sec; Control[] orientRows;
        StatusStrip status; ToolStripStatusLabel stLabel;
        PreviewPanel preview;
        Result cur; Inputs curIn;
        bool loading = true;
        string lastDir;
        Timer deb; int dpi = 96;
        public bool Silent;

        string IniPath { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "BbqUnfold.ini"); } }

        public BbqPanel()
        {
            Font = UiHelpers.CjkFont(9f, FontStyle.Regular);
            // 作为模块面板嵌入壳：不设窗口标题/图标/位置；窗口大小由 FS钣金展开 壳负责
            Dock = DockStyle.Fill;
            int fh = Font.Height;
            using (Graphics gk = CreateGraphics()) { dpi = (int)Math.Round(gk.DpiX); }

            // ---- 左侧输入：炉型 / 截面示意图（含全部尺寸和托盘数）/ 孔型 / 方向 ----
            sec = new SectionPanel(Font);
            TableLayoutPanel t = new TableLayoutPanel(); t.ColumnCount = 1; t.RowCount = 3; t.Dock = DockStyle.Fill; t.Margin = new Padding(0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize)); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rbRect = new RadioButton(); rbRect.Text = "长方形"; rbRect.AutoSize = true;
            rbStep = new RadioButton(); rbStep.Text = "大小头"; rbStep.AutoSize = true;
            Label lt = new Label(); lt.Text = "炉型："; lt.AutoSize = true; lt.Font = new Font(Font, FontStyle.Bold); lt.ForeColor = Color.Navy; lt.Margin = new Padding(0, 5, 4, 0);
            FlowLayoutPanel fr = new FlowLayoutPanel(); fr.AutoSize = true; fr.Controls.Add(lt); fr.Controls.Add(rbRect); fr.Controls.Add(rbStep); fr.Margin = new Padding(0, 0, 0, 2);
            t.Controls.Add(fr, 0, 0);
            sec.BorderStyle = BorderStyle.FixedSingle; sec.Margin = new Padding(0, 0, 0, 4); sec.Dock = DockStyle.Fill;
            t.Controls.Add(sec, 0, 1);
            tH = sec.tH; tW = sec.tW; tWb = sec.tWb; tWs = sec.tWs; tL = sec.tL; tLb = sec.tLb; tN = sec.tN; tNb = sec.tNb; tNs = sec.tNs;
            TableLayoutPanel t2 = new TableLayoutPanel(); t2.ColumnCount = 2; t2.RowCount = 2; t2.AutoSize = true; t2.Margin = new Padding(0); t2.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            Label lh = new Label(); lh.Text = "托碳盘孔（错位排列）"; lh.AutoSize = true; lh.Font = new Font(Font, FontStyle.Bold); lh.ForeColor = Color.Navy; lh.Margin = new Padding(0, 2, 24, 2);
            rbCirc = new RadioButton(); rbCirc.AutoSize = true; rbCirc.Margin = new Padding(0, 0, 0, 1);
            rbSlot = new RadioButton(); rbSlot.AutoSize = true; rbSlot.Margin = new Padding(0, 0, 0, 1);
            FlowLayoutPanel fh2 = new FlowLayoutPanel(); fh2.AutoSize = true; fh2.FlowDirection = FlowDirection.TopDown; fh2.WrapContents = false; fh2.Margin = new Padding(0, 0, 24, 0);
            fh2.Controls.Add(rbCirc); fh2.Controls.Add(rbSlot);
            Label lo = new Label(); lo.Text = "大小头方向（整块镜像）"; lo.AutoSize = true; lo.Font = new Font(Font, FontStyle.Bold); lo.ForeColor = Color.Navy; lo.Margin = new Padding(0, 2, 0, 2);
            cbOrient = new ComboBox(); cbOrient.DropDownStyle = ComboBoxStyle.DropDownList; cbOrient.Width = fh * 19; cbOrient.Margin = new Padding(0);
            cbOrient.Items.AddRange(new object[] { "① 大头在左，台阶在下（原图）", "② 大头在右，台阶在下（左右镜像）", "③ 大头在左，台阶在上（上下镜像）", "④ 大头在右，台阶在上（转 180°）" });
            t2.Controls.Add(lh, 0, 0); t2.Controls.Add(fh2, 0, 1); t2.Controls.Add(lo, 1, 0); t2.Controls.Add(cbOrient, 1, 1);
            t.Controls.Add(t2, 0, 2);
            orientRows = new Control[] { lo, cbOrient };

            // ---- 底部按钮 ----
            FlowLayoutPanel bar = new FlowLayoutPanel(); bar.Dock = DockStyle.Bottom; bar.AutoSize = true; bar.Padding = new Padding(6);
            Button bExp = new Button(); bExp.Text = "导出 DXF…"; bExp.AutoSize = true; bExp.Font = new Font(Font, FontStyle.Bold); bExp.Click += delegate { Export(); };
            Button bSet = new Button(); bSet.Text = "设置 (F2)"; bSet.AutoSize = true; bSet.Click += delegate { OpenSettings(); };
            Button bDef = new Button(); bDef.Text = "恢复原图尺寸"; bDef.AutoSize = true; bDef.Click += delegate { SetInputs(new Inputs()); Recalc(); };
            Button bAbout = new Button(); bAbout.Text = "说明"; bAbout.AutoSize = true; bAbout.Click += delegate { About(); };
            bar.Controls.Add(bExp); bar.Controls.Add(bSet); bar.Controls.Add(bDef); bar.Controls.Add(bAbout);

            // ---- 右侧预览 ----
            TableLayoutPanel right = new TableLayoutPanel(); right.ColumnCount = 1; right.RowCount = 2; right.Dock = DockStyle.Fill; right.Margin = new Padding(8, 0, 0, 0);
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            FlowLayoutPanel vbar = new FlowLayoutPanel(); vbar.AutoSize = true; vbar.WrapContents = false; vbar.Margin = new Padding(0);
            Label vl = new Label(); vl.Text = "预览："; vl.AutoSize = true; vl.Margin = new Padding(3, 7, 0, 0);
            cbView = new ComboBox(); cbView.DropDownStyle = ComboBoxStyle.DropDownList; cbView.Width = fh * 16;
            cbView.Items.AddRange(new object[] { "平面方向图", "主体", "包主体", "进风门", "托盘", "托碳盘" });
            vbar.Controls.Add(vl); vbar.Controls.Add(cbView);
            preview = new PreviewPanel(); preview.Dock = DockStyle.Fill; preview.Font = Font; preview.BorderStyle = BorderStyle.FixedSingle; preview.Margin = new Padding(0, 2, 0, 0);
            right.Controls.Add(vbar, 0, 0); right.Controls.Add(preview, 0, 1);

            TableLayoutPanel main = new TableLayoutPanel(); main.Dock = DockStyle.Fill; main.ColumnCount = 2; main.RowCount = 1; main.Padding = new Padding(6, 4, 6, 4);
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f)); main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            main.Controls.Add(t, 0, 0); main.Controls.Add(right, 1, 0);

            status = new StatusStrip(); stLabel = new ToolStripStatusLabel(); stLabel.Spring = true; stLabel.TextAlign = ContentAlignment.MiddleLeft; status.Items.Add(stLabel);

            Controls.Add(main); Controls.Add(bar); Controls.Add(status);

            // ---- 输入：边输边算用 300 ms 防抖；离开输入框 / 回车立即算。输入过程中绝不重设输入框文字、不动焦点 ----
            deb = new Timer(); deb.Interval = 300;
            deb.Tick += delegate { deb.Stop(); Recalc(); };
            EventHandler tch = delegate { if (!loading) { deb.Stop(); deb.Start(); } };
            EventHandler flush = delegate { FlushPending(); };
            foreach (TextBox x in new TextBox[] { tL, tH, tW, tWb, tWs, tLb, tN, tNb, tNs })
            {
                x.TextChanged += tch; x.Leave += flush;
                x.KeyDown += (ss, ee) => { if (ee.KeyCode == Keys.Enter) { ee.SuppressKeyPress = true; ee.Handled = true; FlushPending(); } };
            }
            EventHandler ch = delegate { if (!loading) { deb.Stop(); Recalc(); } };
            rbRect.CheckedChanged += ch; rbStep.CheckedChanged += ch; rbCirc.CheckedChanged += ch; rbSlot.CheckedChanged += ch;
            cbOrient.SelectedIndexChanged += ch;
            cbView.SelectedIndexChanged += delegate { preview.Sel = cbView.SelectedIndex; preview.Invalidate(); };
            KeyDown += (s, e) => { if (e.KeyCode == Keys.F2) { OpenSettings(); e.Handled = true; } };

            Inputs init = new Inputs(); int view = 0;
            try { LoadIni(init, out view); } catch { }
            SetInputs(init);
            cbView.SelectedIndex = Math.Max(0, Math.Min(5, view));
            loading = false; Recalc();
            // 面板被卸下时保存设置（壳切换模块 / 关窗口都会 Dispose）
            Disposed += delegate { try { if (!Silent) SaveIni(); } catch { } };
        }

        /// <summary>供壳在切换模块前显式保存。</summary>
        public void Persist() { try { if (!Silent) SaveIni(); } catch { } }

        Label Head(TableLayoutPanel t, ref int row, string text)
        {
            Label l = new Label(); l.Text = text; l.AutoSize = true; l.Font = new Font(Font, FontStyle.Bold); l.ForeColor = Color.Navy; l.Margin = new Padding(0, 6, 0, 2);
            t.Controls.Add(l, 0, row++);
            return l;
        }

        void HoleLabels()
        {
            rbCirc.Text = "圆孔 φ" + Model.F(set.circD);
            rbSlot.Text = set.slotRound ? "腰形孔 " + Model.F(set.slotStraight + set.sqSize) + "×" + Model.F(set.sqSize) + "（原图「方孔」）" : "方孔 " + Model.F(set.sqSize) + "×" + Model.F(set.sqSize);
        }

        void SetInputs(Inputs i)
        {
            bool old = loading; loading = true;
            rbRect.Checked = !i.Step; rbStep.Checked = i.Step;
            tL.Text = Model.F(i.L); tH.Text = Model.F(i.H); tW.Text = Model.F(i.W);
            tWb.Text = Model.F(i.Wb); tWs.Text = Model.F(i.Ws); tLb.Text = Model.F(i.Lb);
            tN.Text = i.N.ToString(IC); tNb.Text = i.Nb.ToString(IC); tNs.Text = i.Ns.ToString(IC);
            rbCirc.Checked = !i.Square; rbSlot.Checked = i.Square;
            cbOrient.SelectedIndex = (i.FlipX ? 1 : 0) + (i.FlipY ? 2 : 0);
            HoleLabels();
            loading = old;
        }

        static double D(TextBox t, out bool ok)
        {
            double v; ok = double.TryParse(t.Text.Trim(), NumberStyles.Float, IC, out v);
            t.BackColor = ok ? SystemColors.Window : Color.MistyRose; return v;
        }

        Inputs Read(out string err)
        {
            err = null; Inputs i = new Inputs(); bool ok, all = true;
            i.Step = rbStep.Checked;
            i.L = D(tL, out ok); all &= ok; i.H = D(tH, out ok); all &= ok;
            if (i.Step) { i.Wb = D(tWb, out ok); all &= ok; i.Ws = D(tWs, out ok); all &= ok; i.Lb = D(tLb, out ok); all &= ok; i.Nb = (int)Math.Round(D(tNb, out ok)); all &= ok; i.Ns = (int)Math.Round(D(tNs, out ok)); all &= ok; }
            else { i.W = D(tW, out ok); all &= ok; i.N = (int)Math.Round(D(tN, out ok)); all &= ok; }
            i.Square = rbSlot.Checked;
            int o = Math.Max(0, cbOrient.SelectedIndex); i.FlipX = (o & 1) != 0; i.FlipY = (o & 2) != 0;
            if (!all) err = "有输入不是数字（红底的格子）";
            return i;
        }

        void FlushPending() { if (deb != null && deb.Enabled) { deb.Stop(); Recalc(); } }
        bool inputBad;

        void Recalc()
        {
            if (deb != null) deb.Stop();
            bool step = rbStep.Checked;
            sec.Step = step;
            foreach (Control c in orientRows) if (!(c.Tag is bool) || (bool)c.Tag != step) { c.Tag = step; c.Visible = step; }     // 长方形时整块隐藏
            string err; Inputs i = Read(out err);
            inputBad = err != null;
            if (err != null && cur != null)
            {   // 输入中途（空、"2."、"-"）：不弹窗、不动图，只在状态栏提示；等输完再算
                stLabel.ForeColor = Color.DarkOrange; stLabel.Text = "… 输入中：有格子还不是数字（红底），图形保持上一次的结果";
                sec.Step = step; sec.PlaceControls();
                return;
            }
            Result r;
            if (err != null) { r = new Result(); r.Error = err; }
            else r = Model.Build(i, set);
            cur = r; curIn = i;
            preview.Res = r; preview.In = i; preview.Invalidate();
            sec.Res = r; sec.In = i; sec.PlaceControls();
            if (!r.Ok) { stLabel.Text = "✗ " + r.Error; stLabel.ForeColor = Color.Firebrick; return; }
            stLabel.ForeColor = r.Warnings.Count > 0 ? Color.DarkOrange : Color.DarkGreen;
            stLabel.Text = (r.Warnings.Count > 0 ? "⚠ " + r.Warnings[0] : "✓ 参数正常") + "　设置文件：" + IniPath;
        }

        void OpenSettings()
        {
            using (SettingsForm f = new SettingsForm(set, Font))
            {
                if (f.ShowDialog(this) == DialogResult.OK) { set = f.S; HoleLabels(); Recalc(); try { SaveIni(); } catch { } }
            }
        }

        void About()
        {
            MessageBox.Show(this,
                "烧烤炉 " + UiHelpers.AppVersion + "\n\n" +
                "（FS钣金展开 模块）\n\n" +
                "输入炉型和尺寸，导出 5 类零件的 DXF（R12 格式，激光切割软件可直接打开）。默认合并成一个文件，设置里可改成每类一个文件：\n" +
                "主体（铁板 2.5）、包主体（不锈钢 0.6）、进风门（不锈钢 1）、托盘（镀锌板 1）、托碳盘（铁板 6）。\n\n" +
                "按原长展开，不扣折弯量；5 个零件联动（托盘口 / 托盘 / 门 / 孔按配合关系一起变）。\n" +
                "图层：0 = 切割，1/2 = 托碳盘孔和外形，BEND = 通长折弯线（黄，不切），MARK = 刻线（红，含折弯线两端短刻线），TEXT = 文字。\n\n" +
                "免安装绿色版，不写注册表。本模块参数保存在程序旁边的 BbqUnfold.ini。F2 打开设置。",
                "关于 烧烤炉", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Export()
        {
            FlushPending();
            if (inputBad) { MessageBox.Show(this, "有格子还不是数字（红底），先改好再导出。", UiHelpers.AppName); return; }
            if (cur == null || !cur.Ok) { MessageBox.Show(this, "参数有误，不能导出：" + (cur == null ? "" : cur.Error), UiHelpers.AppName); return; }
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = set.mergeOne ? "选择保存 DXF 的文件夹（5 类零件合并成 1 个文件）" : "选择保存 5 个 DXF 的文件夹（每类零件一个文件）";
                string dir = lastDir;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Path.GetDirectoryName(Application.ExecutablePath);
                d.SelectedPath = dir;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                ExportTo(d.SelectedPath);
            }
        }

        public void ExportTo(string dir)
        {
            List<string> done = new List<string>();
            try
            {
                if (set.mergeOne)
                {
                    string fn = Path.Combine(dir, Model.MergedFileName(curIn));
                    Dxf.SaveMerged(cur.Parts, set, fn); done.Add(Path.GetFileName(fn));
                }
                else
                    foreach (Part p in cur.Parts)
                    {
                        string fn = Path.Combine(dir, Model.FileName(p, curIn));
                        Dxf.Save(p, set, fn); done.Add(Path.GetFileName(fn));
                    }
                if (Silent) return;
                lastDir = dir; SaveIni();
                stLabel.ForeColor = Color.DarkGreen; stLabel.Text = "✓ 已导出 " + done.Count + " 个 DXF 到 " + dir;
                MessageBox.Show(this, "已导出到 " + dir + "：\n\n" + string.Join("\n", done.ToArray()), UiHelpers.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { if (Silent) { File.WriteAllText(Path.Combine(dir, "export_error.txt"), ex.ToString()); return; } MessageBox.Show(this, "导出失败：" + ex.Message, UiHelpers.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void SaveIni()
        {
            string err; Inputs i = Read(out err);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; " + UiHelpers.AppName + " 设置（可删，删了恢复默认）");
            sb.AppendLine("[输入]");
            sb.AppendLine("step=" + (i.Step ? 1 : 0)); sb.AppendLine("L=" + tL.Text.Trim()); sb.AppendLine("H=" + tH.Text.Trim()); sb.AppendLine("W=" + tW.Text.Trim());
            sb.AppendLine("Wb=" + tWb.Text.Trim()); sb.AppendLine("Ws=" + tWs.Text.Trim()); sb.AppendLine("Lb=" + tLb.Text.Trim());
            sb.AppendLine("N=" + tN.Text.Trim()); sb.AppendLine("Nb=" + tNb.Text.Trim()); sb.AppendLine("Ns=" + tNs.Text.Trim());
            sb.AppendLine("square=" + (i.Square ? 1 : 0)); sb.AppendLine("orient=" + Math.Max(0, cbOrient.SelectedIndex));
            sb.AppendLine("view=" + Math.Max(0, cbView.SelectedIndex));
            if (!string.IsNullOrEmpty(lastDir)) sb.AppendLine("lastDir=" + lastDir);
            // 窗口大小/位置由壳 FsUnfold.ini 记忆，本模块 ini 不再写 win=
            sb.AppendLine("[设置]");
            foreach (string k in Settings.Keys) sb.AppendLine(k + "=" + Model.F(set.Get(k)));
            sb.AppendLine("slotRound=" + (set.slotRound ? 1 : 0)); sb.AppendLine("textOn=" + (set.textOn ? 1 : 0));
            sb.AppendLine("bendFull=" + (set.bendFull ? 1 : 0)); sb.AppendLine("tickOn=" + (set.tickOn ? 1 : 0)); sb.AppendLine("mergeOne=" + (set.mergeOne ? 1 : 0));
            File.WriteAllText(IniPath, sb.ToString(), Encoding.UTF8);
        }

        void LoadIni(Inputs i, out int view)
        {
            view = 0;
            if (!File.Exists(IniPath)) return;
            Dictionary<string, string> m = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(IniPath, Encoding.UTF8))
            { int k = line.IndexOf('='); if (k > 0 && !line.StartsWith(";")) m[line.Substring(0, k).Trim()] = line.Substring(k + 1).Trim(); }
            i.Step = G(m, "step", 0) != 0; i.L = G(m, "L", i.L); i.H = G(m, "H", i.H); i.W = G(m, "W", i.W);
            i.Wb = G(m, "Wb", i.Wb); i.Ws = G(m, "Ws", i.Ws); i.Lb = G(m, "Lb", i.Lb);
            i.N = (int)G(m, "N", i.N); i.Nb = (int)G(m, "Nb", i.Nb); i.Ns = (int)G(m, "Ns", i.Ns);
            i.Square = G(m, "square", 0) != 0; int o = (int)G(m, "orient", 0); i.FlipX = (o & 1) != 0; i.FlipY = (o & 2) != 0;
            view = (int)G(m, "view", 0);
            string ld; if (m.TryGetValue("lastDir", out ld)) lastDir = ld;
            foreach (string k in Settings.Keys) set.Set(k, G(m, k, set.Get(k)));
            set.slotRound = G(m, "slotRound", 1) != 0; set.textOn = G(m, "textOn", 1) != 0;
            set.bendFull = G(m, "bendFull", 1) != 0; set.tickOn = G(m, "tickOn", 1) != 0; set.mergeOne = G(m, "mergeOne", 1) != 0;
        }
        static double G(Dictionary<string, string> m, string k, double def)
        { string v; double x; return m.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, IC, out x) ? x : def; }
    }
}
