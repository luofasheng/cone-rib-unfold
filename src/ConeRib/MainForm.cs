using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace ConeRib
{
    static class Program
    {
        public const string AppName = "大肥鱼压筋圆锥展开";
        public const string AppVersion = "4.0";

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                using (SplashForm splash = new SplashForm())
                {
                    if (splash.Ready) splash.ShowDialog();
                }
            }
            catch { }
            Application.Run(new MainForm());
        }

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
            try
            {
                string path = Application.ExecutablePath;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    Icon ic = Icon.ExtractAssociatedIcon(path);
                    if (ic != null) return ic;
                }
            }
            catch { }
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ConeRib.app.ico");
                if (s != null) return new Icon(s);
            }
            catch { }
            return null;
        }
    }

    /// <summary>
    /// Startup splash. Default image is embedded JPEG (ConeRib.splash.jpg).
    /// To swap without rebuilding, put splash.jpg next to ConeRibUnfold.exe.
    /// To swap in source, replace assets/splash.jpg and rebuild.
    /// </summary>
    class SplashForm : Form
    {
        public bool Ready;
        Image img;
        Timer tmr;

        public SplashForm()
        {
            img = LoadImage();
            if (img == null) return;
            Ready = true;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            try { Icon = Program.LoadAppIcon(); } catch { }

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            // Close to the main window size, but fit a 1024x768 screen (leave a margin).
            int capW = Math.Min(1280, wa.Width - 24);
            int capH = Math.Min(800, wa.Height - 24);
            double ar = (double)img.Width / img.Height; // 4:3
            int w = capW, h = (int)Math.Round(w / ar);
            if (h > capH) { h = capH; w = (int)Math.Round(h * ar); }
            if (w < 480) { w = Math.Min(480, capW); h = (int)Math.Round(w / ar); }
            ClientSize = new Size(w, h);

            tmr = new Timer();
            tmr.Interval = 2000;
            tmr.Tick += delegate { CloseSplash(); };
            Load += delegate { tmr.Start(); };
            Click += delegate { CloseSplash(); };
            KeyDown += delegate(object s, KeyEventArgs e) { CloseSplash(); };
            MouseDown += delegate { CloseSplash(); };
        }

        static Image LoadImage()
        {
            try
            {
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    string ext = Path.Combine(dir, "splash.jpg");
                    if (File.Exists(ext))
                    {
                        // copy into memory so the file is not locked
                        using (FileStream fs = new FileStream(ext, FileMode.Open, FileAccess.Read, FileShare.Read))
                        {
                            MemoryStream ms = new MemoryStream();
                            byte[] buf = new byte[4096]; int n;
                            while ((n = fs.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                            ms.Position = 0;
                            return Image.FromStream(ms);
                        }
                    }
                }
            }
            catch { }
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ConeRib.splash.jpg");
                if (s != null) return Image.FromStream(s);
            }
            catch { }
            return null;
        }

        void CloseSplash()
        {
            if (tmr != null) { tmr.Stop(); tmr.Dispose(); tmr = null; }
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Color.White);
            if (img != null) g.DrawImage(img, ClientRectangle);

            // Title in the empty ink-splash area on the left, forced onto one line.
            string name = Program.AppName;
            string vtxt = "v" + Program.AppVersion;
            StringFormat fmt = new StringFormat();
            fmt.Alignment = StringAlignment.Center;
            fmt.LineAlignment = StringAlignment.Center;
            fmt.FormatFlags = StringFormatFlags.NoWrap;
            RectangleF box = new RectangleF(ClientSize.Width * 0.03f, ClientSize.Height * 0.26f,
                ClientSize.Width * 0.46f, ClientSize.Height * 0.12f);
            float ts = Math.Max(16f, ClientSize.Width * 0.032f);
            Font title = null;
            for (;;)
            {
                if (title != null) title.Dispose();
                title = Program.CjkFont(ts, FontStyle.Bold);
                SizeF need = g.MeasureString(name, title);
                if (need.Width <= box.Width - 6 || ts <= 14f) break;
                ts -= 0.5f;
            }
            float vs = Math.Max(10f, ts * 0.52f);
            Font ver = Program.CjkFont(vs, FontStyle.Bold);
            // soft halo so the type stays readable over ink splatters
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                    if (dx != 0 || dy != 0)
                        g.DrawString(name, title, Brushes.White, new RectangleF(box.X + dx, box.Y + dy, box.Width, box.Height), fmt);
            using (Brush ink = new SolidBrush(Color.FromArgb(28, 32, 48)))
                g.DrawString(name, title, ink, box, fmt);

            RectangleF vbox = new RectangleF(box.X, box.Bottom, box.Width, ClientSize.Height * 0.08f);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0)
                        g.DrawString(vtxt, ver, Brushes.White, new RectangleF(vbox.X + dx, vbox.Y + dy, vbox.Width, vbox.Height), fmt);
            using (Brush ink = new SolidBrush(Color.FromArgb(70, 80, 100)))
                g.DrawString(vtxt, ver, ink, vbox, fmt);

            title.Dispose(); ver.Dispose(); fmt.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (tmr != null) { tmr.Dispose(); tmr = null; }
                if (img != null) { img.Dispose(); img = null; }
            }
            base.Dispose(disposing);
        }
    }

    class PreviewPanel : Panel
    {
        public Result R; public Inputs I;
        public PreviewPanel() { DoubleBuffered = true; BackColor = Color.White; ResizeRedraw = true; }

        float s, ox, oy;
        PointF W(Pt p) { return new PointF(ox + (float)(p.X * s), oy - (float)(p.Y * s)); }
        PointF W(double x, double y) { return W(new Pt(x, y)); }
        static string F1(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        static string F2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.White);
            Font font = Program.CjkFont(9f, FontStyle.Regular);
            Font big = Program.CjkFont(11f, FontStyle.Bold);
            if (R == null || !R.Ok)
            {
                g.DrawString(R == null ? "" : ("无法计算：" + R.Error), big, Brushes.Red, 20, 20);
                font.Dispose(); big.Dispose();
                return;
            }
            float ml = 36, mr = 100, mt = 70, mb = 96;
            float aw = Math.Max(50, Width - ml - mr), ah = Math.Max(50, Height - mt - mb);
            s = (float)Math.Min(aw / Math.Max(1, R.BBoxW), ah / Math.Max(1, R.BBoxH));
            ox = ml + (aw - (float)(R.BBoxW * s)) / 2 - (float)(R.MinX * s);
            oy = mt + (ah + (float)(R.BBoxH * s)) / 2;
            PointF[] pts = new PointF[R.Polygon.Count];
            for (int i = 0; i < pts.Length; i++) pts[i] = W(R.Polygon[i]);
            if (pts.Length >= 3)
            {
                using (Brush fill = new SolidBrush(Color.FromArgb(255, 205, 220))) g.FillPolygon(fill, pts);
                using (Pen pen = new Pen(Color.FromArgb(160, 0, 40), 1.2f)) g.DrawPolygon(pen, pts);
            }
            using (Pen bend = new Pen(Color.Green, 1f)) using (Pen rib = new Pen(Color.Gray, 1f)) using (Pen mark = new Pen(Color.Red, 1.5f))
            {
                bend.DashStyle = DashStyle.Dash; rib.DashStyle = DashStyle.DashDot;
                foreach (Seg sg in R.Extra)
                {
                    if (sg.IsArc || sg.IsCircle) continue;
                    Pen p = sg.Layer == "BEND" ? bend : sg.Layer == "RIB" ? rib : mark;
                    g.DrawLine(p, W(sg.A), W(sg.B));
                }
            }
            Color dc = Color.FromArgb(0, 70, 220);
            using (Pen dp = new Pen(dc, 1f)) using (Brush db = new SolidBrush(dc))
            {
                // Keep only: overall width, overall bbox height, bottom insets, small-end rib gap.
                PointF topMid = W(0, R.MaxY);
                float yb = oy + 48;
                DimH(g, dp, db, font, W(R.MinX, 0).X, W(R.MaxX, 0).X, yb, oy, oy, F1(R.BBoxW), false);
                float yc = W(0, R.BotLeft.Y).Y + 18;
                double binL = R.BotLeft.X - R.MinX, binR = R.MaxX - R.BotRight.X;
                if (binL > 0.05) DimH(g, dp, db, font, W(R.MinX, 0).X, W(R.BotLeft).X, yc, W(R.BotLeft).Y, W(R.BotLeft).Y, F1(binL), true);
                if (binR > 0.05) DimH(g, dp, db, font, W(R.BotRight).X, W(R.MaxX, 0).X, yc, W(R.BotRight).Y, W(R.BotRight).Y, F1(binR), true);
                float xr = W(R.MaxX, 0).X + 50;
                DimV(g, dp, db, font, xr, oy, topMid.Y, W(R.MaxX, 0).X, topMid.X, F1(R.BBoxH));
                if (R.HasGapDim)
                    DimAligned(g, dp, db, font, R.GapA, R.GapB, F2(R.GapSmallStraight));
            }
            int pc = I != null ? Math.Max(1, I.p) : 1;
            g.DrawString("第 1/" + pc + " 片    共 " + pc + " 片（各片相同）" + (R.RibsPerPiece > 0 ? "    每片 " + R.RibsPerPiece + " 条筋" : ""), big, Brushes.Black, 10, 8);
            string hint = "当前尺寸最多 " + R.MaxN + " 条筋，分 " + pc + " 片时每片最多 " + R.MaxNPerPiece + " 条";
            bool over = I != null && I.n > R.MaxN;
            g.DrawString(hint, font, over ? Brushes.Red : Brushes.DimGray, 10, 30);
            if (R.Warnings.Count > 0) g.DrawString(string.Join("\n", R.Warnings.ToArray()), font, Brushes.Red, 10, 48);
            font.Dispose(); big.Dispose();
        }

        void DimAligned(Graphics g, Pen p, Brush b, Font f, Pt a, Pt bpt, string t)
        {
            Pt d = bpt - a; double len = d.Len(); if (len < 1e-6) return;
            Pt u = new Pt(d.X / len, d.Y / len);
            Pt n1 = new Pt(-u.Y, u.X), n2 = new Pt(u.Y, -u.X);
            // offset toward the interior (down from the top / smaller Y)
            Pt nrm = ((a + bpt) * 0.5 + n1 * 20).Y < ((a + bpt) * 0.5 + n2 * 20).Y ? n1 : n2;
            double off = Math.Max(12, Math.Min(28, len * 0.25));
            Pt a2 = a + nrm * off, b2 = bpt + nrm * off;
            PointF A = W(a), B = W(bpt), A2 = W(a2), B2 = W(b2);
            g.DrawLine(p, A, A2); g.DrawLine(p, B, B2);
            g.DrawLine(p, A2, B2);
            Arrow(g, b, A2.X, A2.Y, A2.X - B2.X, A2.Y - B2.Y);
            Arrow(g, b, B2.X, B2.Y, B2.X - A2.X, B2.Y - A2.Y);
            // text sits a bit further toward the interior
            Pt mid = (a2 + b2) * 0.5 + nrm * 4;
            PointF M = W(mid);
            SizeF sz = g.MeasureString(t, f);
            g.DrawString(t, f, b, M.X - sz.Width / 2, M.Y - sz.Height / 2);
        }

        static void DrawCentered(Graphics g, string t, Font f, Brush b, float x, float y)
        { SizeF sz = g.MeasureString(t, f); g.DrawString(t, f, b, x - sz.Width / 2, y); }

        static void Arrow(Graphics g, Brush b, float x, float y, float dx, float dy)
        {
            float L = 7, w = 2.5f; float len = (float)Math.Sqrt(dx * dx + dy * dy); if (len < 1e-3) return; dx /= len; dy /= len;
            PointF[] tri = { new PointF(x, y), new PointF(x - dx * L - dy * w, y - dy * L + dx * w), new PointF(x - dx * L + dy * w, y - dy * L - dx * w) };
            g.FillPolygon(b, tri);
        }
        static void DimH(Graphics g, Pen p, Brush b, Font f, float x1, float x2, float y, float ey1, float ey2, string t, bool small)
        {
            g.DrawLine(p, x1, ey1, x1, y + (y > ey1 ? 4 : -4)); g.DrawLine(p, x2, ey2, x2, y + (y > ey2 ? 4 : -4));
            g.DrawLine(p, x1, y, x2, y);
            if (Math.Abs(x2 - x1) > 16) { Arrow(g, b, x1, y, -1, 0); Arrow(g, b, x2, y, 1, 0); }
            SizeF sz = g.MeasureString(t, f);
            float tx = (x1 + x2) / 2 - sz.Width / 2;
            if (small && Math.Abs(x2 - x1) < sz.Width + 4) tx = (x1 + x2) / 2 < 300 ? Math.Min(x1, x2) - sz.Width - 2 : Math.Max(x1, x2) + 2;
            g.DrawString(t, f, b, tx, y - sz.Height);
        }
        static void DimV(Graphics g, Pen p, Brush b, Font f, float x, float y1, float y2, float ex1, float ex2, string t)
        {
            g.DrawLine(p, ex1, y1, x + (x > ex1 ? 4 : -4), y1); g.DrawLine(p, ex2, y2, x + (x > ex2 ? 4 : -4), y2);
            g.DrawLine(p, x, y1, x, y2);
            if (Math.Abs(y2 - y1) > 16) { Arrow(g, b, x, Math.Max(y1, y2), 0, 1); Arrow(g, b, x, Math.Min(y1, y2), 0, -1); }
            SizeF sz = g.MeasureString(t, f);
            GraphicsState st = g.Save();
            g.TranslateTransform(x - 2, (y1 + y2) / 2); g.RotateTransform(-90);
            float ty = Math.Abs(y2 - y1) < sz.Width + 4 ? -Math.Abs(y2 - y1) / 2 - sz.Width - 2 : -sz.Width / 2;
            g.DrawString(t, f, b, ty, -sz.Height);
            g.Restore(st);
        }
    }

    /// <summary>
    /// DPI-robust row layout: label, text box and unit share one TableLayoutPanel row
    /// and are vertically centered together, so they cannot drift at 125–150% DPI.
    /// </summary>
    class Layout
    {
        public TableLayoutPanel Table;
        public int RowIndex;
        public Font Font;
        public int LabelW, EditW;

        public Layout(Control parent, Font font, int width) : this(parent, font, width, false) { }

        public Layout(Control parent, Font font, int width, bool inGroup)
        {
            Font = font;
            LabelW = Math.Max(130, font.Height * 11);
            EditW = Math.Max(80, font.Height * 6);
            Table = new TableLayoutPanel();
            Table.AutoSize = true;
            Table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Table.ColumnCount = 3;
            Table.GrowStyle = TableLayoutPanelGrowStyle.AddRows;
            int padL = inGroup ? 10 : 8;
            int padT = inGroup ? font.Height : 4;
            Table.Padding = new Padding(padL, padT, 8, inGroup ? 8 : 4);
            Table.Margin = new Padding(0);
            Table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LabelW));
            Table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, EditW));
            Table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            Table.Dock = DockStyle.Top;
            if (width > 0) Table.Width = Math.Max(100, width);
            parent.Controls.Add(Table);
            RowIndex = 0;
        }

        void NewRow()
        {
            Table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        public Label Head(string text)
        {
            return Head(text, null);
        }

        public Label Head(string text, Button extra)
        {
            NewRow();
            Label l = new Label();
            l.Text = text;
            l.Font = new Font(Font, FontStyle.Bold);
            l.ForeColor = Color.Navy;
            l.AutoSize = false;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Margin = new Padding(0, 6, 4, 2);
            Table.Controls.Add(l, 0, RowIndex);
            if (extra != null)
            {
                Table.SetColumnSpan(l, 2);
                extra.AutoSize = true;
                extra.Anchor = AnchorStyles.Right;
                extra.Margin = new Padding(4, 2, 0, 2);
                Table.Controls.Add(extra, 2, RowIndex);
            }
            else Table.SetColumnSpan(l, 3);
            RowIndex++;
            return l;
        }

        public TextBox RowBox(string label, string unit, Dictionary<string, TextBox> tb, string key, EventHandler onChange)
        {
            NewRow();
            Label l = new Label();
            l.Text = label;
            l.AutoSize = false;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.AutoEllipsis = true;
            l.Margin = new Padding(0, 2, 4, 2);
            Table.Controls.Add(l, 0, RowIndex);

            TextBox t = new TextBox();
            t.Font = Font;
            t.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            t.Margin = new Padding(0, 2, 4, 2);
            Table.Controls.Add(t, 1, RowIndex);

            if (!string.IsNullOrEmpty(unit))
            {
                Label u = new Label();
                u.Text = unit;
                u.AutoSize = false;
                u.Dock = DockStyle.Fill;
                u.TextAlign = ContentAlignment.MiddleLeft;
                u.Margin = new Padding(0, 2, 0, 2);
                Table.Controls.Add(u, 2, RowIndex);
            }
            if (onChange != null) t.TextChanged += onChange;
            if (tb != null) tb[key] = t;
            RowIndex++;
            return t;
        }

        public CheckBox Check(string text, EventHandler onChange)
        {
            NewRow();
            CheckBox c = new CheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.Anchor = AnchorStyles.Left;
            c.Margin = new Padding(0, 2, 0, 2);
            Table.Controls.Add(c, 0, RowIndex);
            Table.SetColumnSpan(c, 3);
            if (onChange != null) c.CheckedChanged += onChange;
            RowIndex++;
            return c;
        }

        public void RadioRow(RadioButton a, RadioButton b)
        {
            NewRow();
            FlowLayoutPanel p = new FlowLayoutPanel();
            p.FlowDirection = FlowDirection.LeftToRight;
            p.WrapContents = false;
            p.AutoSize = true;
            p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            p.Dock = DockStyle.Fill;
            p.Margin = new Padding(0, 2, 0, 2);
            a.AutoSize = true; a.Margin = new Padding(0, 0, 16, 0);
            b.AutoSize = true; b.Margin = new Padding(0);
            p.Controls.Add(a); p.Controls.Add(b);
            Table.Controls.Add(p, 0, RowIndex);
            Table.SetColumnSpan(p, 3);
            RowIndex++;
        }

        public void FullRow(Control c)
        {
            NewRow();
            c.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            c.Margin = new Padding(0, 4, 0, 2);
            Table.Controls.Add(c, 0, RowIndex);
            Table.SetColumnSpan(c, 3);
            RowIndex++;
        }
    }

    class SettingsForm : Form
    {
        public Inputs Value;
        Dictionary<string, TextBox> tb = new Dictionary<string, TextBox>();
        CheckBox cbMark, cbVNotch;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public SettingsForm(Inputs src)
        {
            Value = Clone(src);
            Text = "设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            Font = Program.CjkFont(9f, FontStyle.Regular);
            try { Icon ico = Program.LoadAppIcon(); if (ico != null) Icon = ico; } catch { }

            int fh = Font.Height;
            int clientW = Math.Max(460, fh * 30);
            int pad = 10;
            int colW = clientW - 24;

            TableLayoutPanel body = new TableLayoutPanel();
            body.ColumnCount = 1;
            body.AutoSize = true;
            body.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            body.Dock = DockStyle.Top;
            body.Padding = new Padding(8, 8, 8, 4);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            Controls.Add(body);
            EventHandler noop = null;

            GroupBox g1 = GBox(body, "材料", colW);
            Layout a = new Layout(g1, Font, colW, true);
            a.RowBox("板厚 t", "mm", tb, "t", noop);
            a.RowBox("中性层系数 K", "0.5=中间", tb, "K", noop);
            a.RowBox("密度", "g/cm³", tb, "rho", noop);
            FinishGroup(g1, a);

            GroupBox g2 = GBox(body, "筋条设置", colW);
            Layout b = new Layout(g2, Font, colW, true);
            b.RowBox("每条筋补料 e", "mm", tb, "e", noop);
            b.RowBox("筋底宽", "mm", tb, "base", noop);
            b.RowBox("最小筋间平面宽", "mm", tb, "gap", noop);
            FinishGroup(g2, b);

            GroupBox g3 = GBox(body, "刻痕 / 下口V形切口", colW);
            Layout c = new Layout(g3, Font, colW, true);
            cbMark = c.Check("上口（小口）刻痕 MARK 层", null);
            c.RowBox("刻痕长", "mm", tb, "mark", noop);
            cbVNotch = c.Check("下口（大口）V形切口（切割）", null);
            c.RowBox("V切口宽", "mm", tb, "vw", noop);
            c.RowBox("V切口深", "mm", tb, "vd", noop);
            FinishGroup(g3, c);

            int btnH = fh + 14;
            Button ok = new Button(); ok.Text = "确定"; ok.Size = new Size(fh * 6, btnH);
            Button cancel = new Button(); cancel.Text = "取消"; cancel.Size = new Size(fh * 6, btnH);
            ok.Click += delegate { if (Apply()) { DialogResult = DialogResult.OK; Close(); } };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = ok; CancelButton = cancel;
            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.WrapContents = false;
            buttons.AutoSize = true;
            buttons.Dock = DockStyle.Bottom;
            buttons.Padding = new Padding(8, 4, 8, 8);
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            Controls.Add(buttons);

            body.PerformLayout();
            int bodyH = body.PreferredSize.Height;
            ClientSize = new Size(clientW, bodyH + btnH + pad * 2 + 8);
            LoadValues();
        }

        GroupBox GBox(TableLayoutPanel body, string title, int width)
        {
            GroupBox g = new GroupBox();
            g.Text = title;
            g.Font = Font;
            g.AutoSize = false;
            g.Dock = DockStyle.Top;
            g.Width = width;
            g.Margin = new Padding(0, 0, 0, 6);
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.Controls.Add(g);
            return g;
        }
        void FinishGroup(GroupBox g, Layout a)
        {
            a.Table.PerformLayout();
            int h = a.Table.PreferredSize.Height + Font.Height + 10;
            if (h < Font.Height * 6) h = Font.Height * 6;
            g.Height = h;
        }

        void LoadValues()
        {
            Inputs i = Value;
            tb["t"].Text = S(i.t); tb["K"].Text = S(i.K); tb["rho"].Text = S(i.Density);
            tb["e"].Text = S(i.e); tb["base"].Text = S(i.RibBase); tb["gap"].Text = S(i.MinGap);
            tb["mark"].Text = S(i.MarkLen); tb["vw"].Text = S(i.VWidth); tb["vd"].Text = S(i.VDepth);
            cbMark.Checked = i.RibMarks; cbVNotch.Checked = i.VNotchOn;
        }
        static string S(double v) { return v.ToString("0.###", IC); }
        bool Num(string k, string name, out double v, List<string> errs)
        {
            string s = tb[k].Text.Trim().Replace(',', '.').Replace('，', '.').Replace('。', '.');
            if (!double.TryParse(s, NumberStyles.Float, IC, out v))
            { errs.Add(name + " 不是有效数字"); tb[k].BackColor = Color.MistyRose; return false; }
            tb[k].BackColor = SystemColors.Window; return true;
        }
        bool Apply()
        {
            List<string> errs = new List<string>();
            double t, K, rho, e, bas, gap, mark, vw, vd;
            Num("t", "板厚", out t, errs); Num("K", "K系数", out K, errs); Num("rho", "密度", out rho, errs);
            Num("e", "补料", out e, errs); Num("base", "筋底宽", out bas, errs); Num("gap", "最小间距", out gap, errs);
            Num("mark", "刻痕长", out mark, errs); Num("vw", "V切口宽", out vw, errs); Num("vd", "V切口深", out vd, errs);
            if (errs.Count > 0) { MessageBox.Show(this, string.Join("\n", errs.ToArray()), "设置", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            if (!(t > 0)) { MessageBox.Show(this, "板厚必须大于0", "设置"); return false; }
            Value.t = t; Value.K = K; Value.Density = rho;
            Value.e = e; Value.RibBase = bas; Value.MinGap = gap;
            Value.MarkLen = mark; Value.VWidth = vw; Value.VDepth = vd;
            Value.RibMarks = cbMark.Checked; Value.VNotchOn = cbVNotch.Checked;
            return true;
        }
        static Inputs Clone(Inputs s)
        {
            Inputs i = new Inputs();
            i.D = s.D; i.d = s.d; i.t = s.t; i.K = s.K; i.Density = s.Density;
            i.UseH = s.UseH; i.H = s.H; i.L = s.L; i.n = s.n; i.p = s.p;
            i.e = s.e; i.RibBase = s.RibBase; i.MinGap = s.MinGap;
            i.FlangeOn = s.FlangeOn; i.Flange = s.Flange; i.NotchLen = s.NotchLen; i.BendDeduction = s.BendDeduction;
            i.BendLayer = s.BendLayer; i.RibLines = s.RibLines; i.RibMarks = s.RibMarks; i.MarkLen = s.MarkLen;
            i.VNotchOn = s.VNotchOn; i.VWidth = s.VWidth; i.VDepth = s.VDepth;
            i.CenterOn = s.CenterOn; i.CenterR = s.CenterR;
            i.TextOn = s.TextOn;
            return i;
        }
    }

    class MainForm : Form
    {
        Dictionary<string, TextBox> tb = new Dictionary<string, TextBox>();
        RadioButton rbH, rbL;
        CheckBox cbFlange, cbBend, cbRib, cbCenter, cbText;
        PreviewPanel preview = new PreviewPanel();
        Label warn = new Label();
        Panel left;
        Layout ly;
        ToolStripStatusLabel stThick = new ToolStripStatusLabel(), st1 = new ToolStripStatusLabel(), st2 = new ToolStripStatusLabel(), st3 = new ToolStripStatusLabel(), st4 = new ToolStripStatusLabel(), st5 = new ToolStripStatusLabel();
        bool loading = true; Inputs cur; Result res;
        Inputs cfg = new Inputs(); // settings-dialog values (and last full state after Recalc)
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        string IniPath { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "ConeRibUnfold.ini"); } }

        public MainForm()
        {
            Text = Program.AppName + " v" + Program.AppVersion + "  (DXF R12 / mm)";
            AutoScaleMode = AutoScaleMode.None;
            Font = Program.CjkFont(9f, FontStyle.Regular);
            try { Icon ico = Program.LoadAppIcon(); if (ico != null) Icon = ico; } catch { }
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.F2) { OpenSettings(); e.Handled = true; } };

            int fh = Font.Height;
            int leftW = Math.Max(340, fh * 24);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            // Grow the starting window with the font so the status bar still fits at 125–150% DPI.
            int formW = Math.Min(wa.Width, Math.Max(1100, fh * 92));
            int formH = Math.Min(wa.Height, Math.Max(700, fh * 56));
            Size = new Size(formW, formH);
            MinimumSize = new Size(Math.Min(wa.Width, Math.Max(800, fh * 56)), Math.Min(wa.Height, Math.Max(560, fh * 40)));
            StartPosition = FormStartPosition.CenterScreen;

            left = new Panel(); left.Dock = DockStyle.Left; left.Width = leftW;
            left.AutoScroll = true; left.BackColor = SystemColors.Control;
            EventHandler chg = delegate { Recalc(); };
            ly = new Layout(left, Font, leftW);

            Button bSet = new Button(); bSet.Text = "设置";
            bSet.Click += delegate { OpenSettings(); };
            ly.Head("尺寸（成品外径）", bSet);

            ly.RowBox("小口外径 d", "mm", tb, "d", chg);
            ly.RowBox("大口外径 D", "mm", tb, "D", chg);
            rbH = new RadioButton(); rbH.Text = "输入垂直高 H";
            rbL = new RadioButton(); rbL.Text = "输入母线长 L";
            ly.RadioRow(rbH, rbL);
            rbH.CheckedChanged += delegate { ModeChanged(); };
            ly.RowBox("垂直高 H", "mm", tb, "H", chg);
            ly.RowBox("母线长 L", "mm", tb, "L", chg);
            ly.RowBox("筋条数 n（一圈等分）", "条", tb, "n", chg);

            ly.Head("分片 / 立边接缝");
            ly.RowBox("分片数 p（一圈等分）", "片", tb, "p", chg);
            cbFlange = ly.Check("两侧加立边折边", chg);
            ly.RowBox("折边宽（成品）", "mm", tb, "f", chg);
            ly.RowBox("折弯扣除", "mm", tb, "bd", chg);
            ly.RowBox("上下缺口长（沿母线）", "mm", tb, "notch", chg);

            ly.Head("附加图层");
            cbBend = ly.Check("折弯线 BEND 层", chg);
            cbRib = ly.Check("筋中心线 RIB 层（不切割）", chg);
            cbCenter = ly.Check("中心线与圆心 CENTER 层（不切割）", chg);
            cbText = ly.Check("图纸标注 TEXT 层（不切割）", chg);
            ly.RowBox("中心圆半径（0=自动）", "mm", tb, "cr", chg);

            int btnH = fh + 14;
            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.FlowDirection = FlowDirection.LeftToRight;
            btns.WrapContents = false;
            btns.AutoSize = true;
            btns.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Button bx = new Button(); bx.Text = "导出 DXF"; bx.Size = new Size(Math.Max(100, fh * 7), btnH);
            bx.Font = new Font(Font, FontStyle.Bold);
            bx.Click += delegate { Export(); };
            Button bd = new Button(); bd.Text = "恢复默认"; bd.Size = new Size(Math.Max(70, fh * 5), btnH);
            bd.Click += delegate { RestoreDefaults(); };
            Button ba = new Button(); ba.Text = "关于"; ba.Size = new Size(Math.Max(50, fh * 4), btnH);
            ba.Click += delegate { About(); };
            btns.Controls.Add(bx); btns.Controls.Add(bd); btns.Controls.Add(ba);
            ly.FullRow(btns);

            warn.ForeColor = Color.Red; warn.AutoSize = false;
            warn.Height = 4;
            ly.FullRow(warn);

            StatusStrip ss = new StatusStrip();
            foreach (ToolStripStatusLabel l in new ToolStripStatusLabel[] { stThick, st1, st2, st3, st4, st5 })
            { l.BorderSides = ToolStripStatusLabelBorderSides.Right; ss.Items.Add(l); }
            preview.Dock = DockStyle.Fill;
            Controls.Add(preview); Controls.Add(left); Controls.Add(ss);

            Inputs init = new Inputs(); try { LoadIni(init); } catch { }
            SetInputs(init); loading = false; Recalc();
            FormClosing += delegate { try { SaveIni(); } catch { } };
        }

        void OpenSettings()
        {
            Inputs src = cur != null ? cur : cfg;
            using (SettingsForm dlg = new SettingsForm(src))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                // keep main-panel values; take settings fields from the dialog
                Inputs n = dlg.Value;
                cfg.t = n.t; cfg.K = n.K; cfg.Density = n.Density;
                cfg.e = n.e; cfg.RibBase = n.RibBase; cfg.MinGap = n.MinGap;
                cfg.MarkLen = n.MarkLen; cfg.VWidth = n.VWidth; cfg.VDepth = n.VDepth;
                cfg.RibMarks = n.RibMarks; cfg.VNotchOn = n.VNotchOn;
                Recalc();
                try { SaveIni(); } catch { }
            }
        }

        void RestoreDefaults()
        {
            if (MessageBox.Show(this, "把主界面和设置中的参数都恢复为默认值？", "恢复默认",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            loading = true; SetInputs(new Inputs()); loading = false; Recalc();
            try { SaveIni(); } catch { }
        }

        void About()
        {
            MessageBox.Show(this,
                Program.AppName + "  v" + Program.AppVersion + "\n\n" +
                "钣金压筋圆锥台展开，导出 DXF R12（单位 mm）。\n\n" +
                "程序文件：ConeRibUnfold.exe\n" +
                "（文件名用英文，方便在 Windows 7 上使用。）\n\n" +
                "免安装绿色版，不写注册表。参数保存在程序旁边的 ConeRibUnfold.ini。\n" +
                "点击“设置”或按 F2 可改板厚、筋条和刻痕/V口参数。\n" +
                "如需更换启动图，把 splash.jpg 放到程序同一文件夹即可。",
                "关于 " + Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        static string S(double v) { return v.ToString("0.###", IC); }

        void SetInputs(Inputs i)
        {
            cfg.t = i.t; cfg.K = i.K; cfg.Density = i.Density;
            cfg.e = i.e; cfg.RibBase = i.RibBase; cfg.MinGap = i.MinGap;
            cfg.MarkLen = i.MarkLen; cfg.VWidth = i.VWidth; cfg.VDepth = i.VDepth;
            cfg.RibMarks = i.RibMarks; cfg.VNotchOn = i.VNotchOn;
            tb["D"].Text = S(i.D); tb["d"].Text = S(i.d);
            tb["H"].Text = S(i.H); tb["L"].Text = S(i.L);
            tb["n"].Text = i.n.ToString();
            tb["p"].Text = i.p.ToString(); tb["f"].Text = S(i.Flange); tb["bd"].Text = S(i.BendDeduction);
            tb["notch"].Text = S(i.NotchLen); tb["cr"].Text = S(i.CenterR);
            cbFlange.Checked = i.FlangeOn; cbBend.Checked = i.BendLayer; cbRib.Checked = i.RibLines;
            cbCenter.Checked = i.CenterOn; cbText.Checked = i.TextOn;
            rbH.Checked = i.UseH; rbL.Checked = !i.UseH; ModeChanged();
        }
        void ModeChanged()
        {
            tb["H"].ReadOnly = !rbH.Checked; tb["L"].ReadOnly = rbH.Checked;
            tb["H"].BackColor = rbH.Checked ? SystemColors.Window : Color.Gainsboro;
            tb["L"].BackColor = rbH.Checked ? Color.Gainsboro : SystemColors.Window;
            Recalc();
        }
        double Num(string k, List<string> errs, string name)
        {
            double v; string s = tb[k].Text.Trim().Replace(',', '.').Replace('，', '.').Replace('。', '.');
            if (!double.TryParse(s, NumberStyles.Float, IC, out v)) { errs.Add(name + " 不是有效数字"); tb[k].BackColor = Color.MistyRose; return 0; }
            if (!tb[k].ReadOnly) tb[k].BackColor = SystemColors.Window; return v;
        }
        Inputs Read(List<string> errs)
        {
            Inputs i = new Inputs();
            i.t = cfg.t; i.K = cfg.K; i.Density = cfg.Density;
            i.e = cfg.e; i.RibBase = cfg.RibBase; i.MinGap = cfg.MinGap;
            i.MarkLen = cfg.MarkLen; i.VWidth = cfg.VWidth; i.VDepth = cfg.VDepth;
            i.RibMarks = cfg.RibMarks; i.VNotchOn = cfg.VNotchOn;
            i.D = Num("D", errs, "大口外径"); i.d = Num("d", errs, "小口外径");
            i.UseH = rbH.Checked;
            if (i.UseH) i.H = Num("H", errs, "垂直高"); else i.L = Num("L", errs, "母线长");
            i.n = (int)Math.Round(Num("n", errs, "筋条数"));
            i.p = Math.Max(1, (int)Math.Round(Num("p", errs, "分片数")));
            i.Flange = Num("f", errs, "折边宽"); i.BendDeduction = Num("bd", errs, "折弯扣除"); i.NotchLen = Num("notch", errs, "缺口长");
            i.CenterR = Num("cr", errs, "中心圆半径");
            i.FlangeOn = cbFlange.Checked; i.BendLayer = cbBend.Checked; i.RibLines = cbRib.Checked;
            i.CenterOn = cbCenter.Checked; i.TextOn = cbText.Checked;
            return i;
        }
        static string F1(double v) { return v.ToString("0.0", IC); }
        static string F2(double v) { return v.ToString("0.00", IC); }

        void Recalc()
        {
            if (loading) return;
            List<string> errs = new List<string>();
            Inputs i = Read(errs);
            Result r;
            if (errs.Count > 0) { r = new Result(); r.Error = string.Join("；", errs.ToArray()); }
            else r = Unfold.Compute(i);
            cur = i; res = r; cfg = i;
            if (r.Ok)
            {
                loading = true;
                if (i.UseH) tb["L"].Text = r.L.ToString("0.##", IC); else tb["H"].Text = r.H.ToString("0.##", IC);
                loading = false;
            }
            List<string> w = new List<string>(r.Warnings); if (!r.Ok && r.Error != null && r.Error.Length > 0) w.Insert(0, r.Error);
            string wt = string.Join("\n", w.ToArray());
            warn.Text = wt;
            // Measure warning height so lines never overlap (DPI-safe).
            int ww = Math.Max(40, left.ClientSize.Width - 20);
            warn.Width = ww;
            if (wt.Length == 0) warn.Height = 4;
            else
            {
                using (Graphics g = warn.CreateGraphics())
                {
                    SizeF sz = g.MeasureString(wt, warn.Font, ww);
                    warn.Height = Math.Max(Font.Height, (int)Math.Ceiling(sz.Height) + 4);
                }
            }
            if (ly != null && ly.Table != null) ly.Table.PerformLayout();
            stThick.Text = "板厚 " + S(i.t) + " mm";
            if (r.Ok)
            {
                st1.Text = "周长 " + r.Perimeter.ToString("0", IC) + " mm";
                st2.Text = "表面 " + (r.Area / 1e6).ToString("0.00", IC) + " m²";
                st3.Text = "零件重量 " + F1(r.WeightPiece) + " kg";
                st4.Text = "矩形重量 " + F1(r.WeightRect) + " kg";
                st5.Text = "大口 输入 " + S(i.D) + " / 中性 " + F1(r.Dm) + " mm    小口 输入 " + S(i.d) + " / 中性 " + F1(r.dm) + " mm";
            }
            else { st1.Text = st2.Text = st3.Text = st4.Text = st5.Text = ""; }
            preview.R = r; preview.I = i; preview.Invalidate();
        }

        void Export()
        {
            if (res == null || !res.Ok) { MessageBox.Show("当前参数无法展开：" + (res == null ? "" : res.Error), "提示"); return; }
            if (res.Warnings.Count > 0 && MessageBox.Show("有警告：\n" + string.Join("\n", res.Warnings.ToArray()) + "\n\n仍然导出吗？", "警告", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            SaveFileDialog d = new SaveFileDialog();
            d.Filter = "DXF R12 (*.dxf)|*.dxf"; d.FileName = Dxf.DefaultName(cur, res);
            try { d.InitialDirectory = Path.GetDirectoryName(Application.ExecutablePath); } catch { }
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Dxf.Save(res, cur, d.FileName); SaveIni();
                MessageBox.Show("已导出：\n" + d.FileName + "\n\n共 " + cur.p + " 片，各片相同，此文件切 " + cur.p + " 张。", "完成");
            }
            catch (Exception ex) { MessageBox.Show("保存失败：" + ex.Message, "错误"); }
        }

        void SaveIni()
        {
            Inputs i = cur != null ? cur : cfg;
            if (i == null) return;
            StringBuilder sb = new StringBuilder();
            // main panel
            if (tb.ContainsKey("D")) sb.AppendLine("D=" + tb["D"].Text);
            if (tb.ContainsKey("d")) sb.AppendLine("d=" + tb["d"].Text);
            if (tb.ContainsKey("H")) sb.AppendLine("H=" + tb["H"].Text);
            if (tb.ContainsKey("L")) sb.AppendLine("L=" + tb["L"].Text);
            if (tb.ContainsKey("n")) sb.AppendLine("n=" + tb["n"].Text);
            if (tb.ContainsKey("p")) sb.AppendLine("p=" + tb["p"].Text);
            if (tb.ContainsKey("f")) sb.AppendLine("f=" + tb["f"].Text);
            if (tb.ContainsKey("bd")) sb.AppendLine("bd=" + tb["bd"].Text);
            if (tb.ContainsKey("notch")) sb.AppendLine("notch=" + tb["notch"].Text);
            if (tb.ContainsKey("cr")) sb.AppendLine("cr=" + tb["cr"].Text);
            // settings
            sb.AppendLine("t=" + S(i.t)); sb.AppendLine("K=" + S(i.K)); sb.AppendLine("rho=" + S(i.Density));
            sb.AppendLine("e=" + S(i.e)); sb.AppendLine("base=" + S(i.RibBase)); sb.AppendLine("gap=" + S(i.MinGap));
            sb.AppendLine("mark=" + S(i.MarkLen)); sb.AppendLine("vw=" + S(i.VWidth)); sb.AppendLine("vd=" + S(i.VDepth));
            sb.AppendLine("useH=" + (rbH.Checked ? "1" : "0"));
            sb.AppendLine("flange=" + (cbFlange.Checked ? "1" : "0"));
            sb.AppendLine("bend=" + (cbBend.Checked ? "1" : "0"));
            sb.AppendLine("rib=" + (cbRib.Checked ? "1" : "0"));
            sb.AppendLine("markOn=" + (i.RibMarks ? "1" : "0"));
            sb.AppendLine("vnotch=" + (i.VNotchOn ? "1" : "0"));
            sb.AppendLine("centerOn=" + (cbCenter.Checked ? "1" : "0"));
            sb.AppendLine("textOn=" + (cbText.Checked ? "1" : "0"));
            File.WriteAllText(IniPath, sb.ToString(), Encoding.UTF8);
        }
        void LoadIni(Inputs i)
        {
            if (!File.Exists(IniPath)) return;
            Dictionary<string, string> m = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(IniPath, Encoding.UTF8))
            { int k = line.IndexOf('='); if (k > 0) m[line.Substring(0, k).Trim()] = line.Substring(k + 1).Trim(); }
            i.D = G(m, "D", i.D); i.d = G(m, "d", i.d); i.t = G(m, "t", i.t); i.K = G(m, "K", i.K); i.Density = G(m, "rho", i.Density);
            i.H = G(m, "H", i.H); i.L = G(m, "L", i.L); i.n = (int)G(m, "n", i.n); i.e = G(m, "e", i.e); i.RibBase = G(m, "base", i.RibBase); i.MinGap = G(m, "gap", i.MinGap);
            i.p = (int)G(m, "p", i.p); i.Flange = G(m, "f", i.Flange); i.BendDeduction = G(m, "bd", i.BendDeduction);
            i.NotchLen = G(m, "notch", i.NotchLen); i.MarkLen = G(m, "mark", i.MarkLen);
            i.VWidth = G(m, "vw", i.VWidth); i.VDepth = G(m, "vd", i.VDepth); i.CenterR = G(m, "cr", i.CenterR);
            i.UseH = G(m, "useH", 1) != 0; i.FlangeOn = G(m, "flange", 1) != 0; i.BendLayer = G(m, "bend", 1) != 0;
            i.RibLines = G(m, "rib", 1) != 0; i.RibMarks = G(m, "markOn", 1) != 0;
            i.VNotchOn = G(m, "vnotch", 1) != 0; i.CenterOn = G(m, "centerOn", 1) != 0; i.TextOn = G(m, "textOn", 1) != 0;
        }
        static double G(Dictionary<string, string> m, string k, double def)
        { string v; double x; return m.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, IC, out x) ? x : def; }
    }
}
