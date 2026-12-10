using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace FsUnfold
{
    /// <summary>
    /// FS钣金展开 主壳：左侧「展开模块」列表 + 右侧内容区（布局按平面设计师效果图）。
    /// 窗口大小/位置由用户拖定并记住，切换模块时不改窗宽。
    /// </summary>
    class ShellForm : Form
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        // 效果图像素近似
        static readonly Color SideBack = Color.FromArgb(236, 234, 228);      // 浅米灰
        static readonly Color ItemHotBack = Color.FromArgb(220, 210, 190);   // 选中项米色
        static readonly Color ItemHotBar = Color.FromArgb(40, 70, 120);      // 选中左边竖条
        static readonly Color SlotBorder = Color.FromArgb(190, 185, 175);
        static readonly Color TipColor = Color.FromArgb(140, 135, 125);

        readonly IList<IUnfoldModule> modules;
        Panel side;
        Panel[] itemPanels;
        Label[] itemLabels;
        Panel host;
        IUnfoldModule current;
        Control currentPanel;
        int dpi = 96;
        bool winHas, winMax; int winX, winY, winW, winH, winDpi;
        string lastModuleId = "cone-rib";
        bool loading = true;
        int selected = 0;

        string IniPath
        {
            get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "FsUnfold.ini"); }
        }

        public ShellForm()
        {
            modules = ModuleRegistry.All();
            Font = Program.CjkFont(9f, FontStyle.Regular);
            Text = Program.AppName;   // 窗口标题：FS钣金展开（效果图无版本号）
            try { Icon ico = Program.LoadAppIcon(); if (ico != null) Icon = ico; } catch { }
            KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = SystemColors.Control;

            int fh = Font.Height;
            using (Graphics gk = CreateGraphics()) { dpi = (int)Math.Round(gk.DpiX); }

            // ---- 左侧「展开模块」----
            side = new Panel();
            side.Dock = DockStyle.Left;
            side.Width = Math.Max(128, Sc(120));
            side.BackColor = SideBack;
            side.Padding = new Padding(0);

            Label head = new Label();
            head.Text = "展开模块";
            head.Font = Program.CjkFont(9.5f, FontStyle.Bold);
            head.ForeColor = Color.FromArgb(50, 50, 50);
            head.AutoSize = false;
            head.Dock = DockStyle.Top;
            head.Height = Math.Max(28, fh + 12);
            head.TextAlign = ContentAlignment.MiddleLeft;
            head.Padding = new Padding(Sc(10), 0, 0, 0);
            head.BackColor = SideBack;

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.BackColor = SideBack;
            body.AutoScroll = true;
            body.Padding = new Padding(Sc(8), Sc(4), Sc(8), Sc(8));

            // 模块项
            itemPanels = new Panel[modules.Count];
            itemLabels = new Label[modules.Count];
            int y = Sc(4);
            int itemH = Math.Max(28, fh + 14);
            int itemW = side.Width - Sc(16);
            for (int i = 0; i < modules.Count; i++)
            {
                IUnfoldModule mod = modules[i];
                Panel row = new Panel();
                row.Location = new Point(Sc(8), y);
                row.Size = new Size(Math.Max(80, itemW), itemH);
                row.BackColor = SideBack;
                row.Cursor = Cursors.Hand;
                row.Tag = i;

                // 左边高亮竖条（选中时显示）
                Panel bar = new Panel();
                bar.Name = "bar";
                bar.Width = Math.Max(3, Sc(3));
                bar.Dock = DockStyle.Left;
                bar.BackColor = SideBack;

                Label lab = new Label();
                lab.Text = mod.DisplayName;
                lab.Dock = DockStyle.Fill;
                lab.TextAlign = ContentAlignment.MiddleLeft;
                lab.Padding = new Padding(Sc(8), 0, 0, 0);
                lab.Font = Program.CjkFont(9.5f, FontStyle.Regular);
                lab.Cursor = Cursors.Hand;
                lab.BackColor = Color.Transparent;
                lab.Tag = i;

                EventHandler click = delegate(object s, EventArgs e)
                {
                    if (loading) return;
                    object tag = (s as Control).Tag;
                    if (tag is int) SelectModule((int)tag);
                };
                row.Click += click; lab.Click += click; bar.Click += click;

                row.Controls.Add(lab);
                row.Controls.Add(bar);
                body.Controls.Add(row);
                itemPanels[i] = row;
                itemLabels[i] = lab;
                y += itemH + Sc(2);
            }

            // 「(后续可加模块)」+ 三个空槽
            y += Sc(6);
            Label tip = new Label();
            tip.Text = "(后续可加模块)";
            tip.ForeColor = TipColor;
            tip.Font = Program.CjkFont(8.5f, FontStyle.Regular);
            tip.AutoSize = true;
            tip.Location = new Point(Sc(10), y);
            body.Controls.Add(tip);
            y += tip.PreferredHeight + Sc(6);

            int slotH = Math.Max(22, fh + 8);
            for (int s = 0; s < 3; s++)
            {
                Panel slot = new Panel();
                slot.Location = new Point(Sc(8), y);
                slot.Size = new Size(Math.Max(80, itemW), slotH);
                slot.BackColor = Color.FromArgb(245, 243, 238);
                slot.BorderStyle = BorderStyle.FixedSingle;
                // FixedSingle uses system dark; paint custom border
                slot.BorderStyle = BorderStyle.None;
                slot.Paint += delegate(object sender, PaintEventArgs pe)
                {
                    Panel p = (Panel)sender;
                    using (Pen pen = new Pen(SlotBorder))
                        pe.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                };
                body.Controls.Add(slot);
                y += slotH + Sc(6);
            }

            side.Controls.Add(body);
            side.Controls.Add(head);

            host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = SystemColors.Control;
            host.Padding = new Padding(0);

            Controls.Add(host);
            Controls.Add(side);

            try { LoadShellIni(); } catch { }
            ApplyBounds();

            int sel = 0;
            for (int i = 0; i < modules.Count; i++)
                if (modules[i].Id == lastModuleId) { sel = i; break; }
            loading = false;
            SelectModule(sel);

            FormClosing += delegate
            {
                try
                {
                    if (current != null && currentPanel != null) current.Persist(currentPanel);
                    SaveShellIni();
                }
                catch { }
            };

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.D1) { SelectModule(0); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.D2) { SelectModule(1); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.D3) { SelectModule(2); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.D4) { SelectModule(3); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.D5) { SelectModule(4); e.Handled = true; }
            };
        }

        int Sc(int v) { return (int)Math.Round(v * dpi / 96.0); }

        void SelectModule(int idx)
        {
            if (idx < 0 || idx >= modules.Count) return;
            selected = idx;
            // 刷新侧栏高亮（米色底 + 左边蓝条 + 加粗），不改窗口大小
            for (int i = 0; i < itemPanels.Length; i++)
            {
                bool on = (i == idx);
                itemPanels[i].BackColor = on ? ItemHotBack : SideBack;
                itemLabels[i].Font = Program.CjkFont(9.5f, on ? FontStyle.Bold : FontStyle.Regular);
                itemLabels[i].ForeColor = Color.Black;
                foreach (Control c in itemPanels[i].Controls)
                    if (c.Name == "bar") c.BackColor = on ? ItemHotBar : SideBack;
            }
            SwitchTo(modules[idx]);
        }

        void SwitchTo(IUnfoldModule mod)
        {
            if (mod == null) return;
            if (current != null && currentPanel != null)
            {
                try { current.Persist(currentPanel); } catch { }
                host.Controls.Remove(currentPanel);
                currentPanel.Dispose();
                currentPanel = null;
            }
            current = mod;
            lastModuleId = mod.Id;
            currentPanel = mod.CreatePanel();
            currentPanel.Dock = DockStyle.Fill;
            host.Controls.Add(currentPanel);
            try { SaveShellIni(); } catch { }
        }

        void ApplyBounds()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            // 最小尺寸按 DPI；默认约 85% 工作区。切换模块不改 Bounds。
            Size min = new Size(Math.Min(wa.Width, Sc(900)), Math.Min(wa.Height, Sc(600)));
            MinimumSize = min;
            Rectangle b = Rectangle.Empty; bool ok = false;
            if (winHas && winDpi == dpi)
            {
                b = new Rectangle(winX, winY, winW, winH);
                if (b.Width >= min.Width && b.Height >= min.Height)
                {
                    Point tp = new Point(b.X + b.Width / 2, b.Y + 12);
                    foreach (Screen sc in Screen.AllScreens)
                    {
                        Rectangle w = sc.WorkingArea;
                        if (w.Contains(tp)) { ok = true; break; }
                    }
                }
            }
            if (!ok)
            {
                int w = Math.Max(min.Width, (int)Math.Round(wa.Width * 0.85));
                int h = Math.Max(min.Height, (int)Math.Round(wa.Height * 0.85));
                if (w > wa.Width) w = wa.Width;
                if (h > wa.Height) h = wa.Height;
                b = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
                winMax = false;
            }
            Bounds = b;
            if (ok && winMax) WindowState = FormWindowState.Maximized;
        }

        void SaveShellIni()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; " + Program.AppName + " 壳设置（可删，删了恢复默认）");
            sb.AppendLine("; 各模块参数仍分别写在 ConeRibUnfold.ini / BbqUnfold.ini / CoverHole.ini / PlainCone.ini / HexFrustum.ini");
            sb.AppendLine("[Shell]");
            sb.AppendLine("module=" + lastModuleId);
            if (IsHandleCreated)
            {
                Rectangle wb = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                sb.AppendLine("win=" + wb.X + "," + wb.Y + "," + wb.Width + "," + wb.Height + "," + (WindowState == FormWindowState.Maximized ? 1 : 0) + "," + dpi);
            }
            else if (winHas)
                sb.AppendLine("win=" + winX + "," + winY + "," + winW + "," + winH + "," + (winMax ? 1 : 0) + "," + winDpi);
            File.WriteAllText(IniPath, sb.ToString(), Encoding.UTF8);
        }

        void LoadShellIni()
        {
            if (!File.Exists(IniPath)) return;
            Dictionary<string, string> m = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(IniPath, Encoding.UTF8))
            {
                string t = line.Trim();
                if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("[")) continue;
                int k = t.IndexOf('=');
                if (k > 0) m[t.Substring(0, k).Trim()] = t.Substring(k + 1).Trim();
            }
            string mod;
            if (m.TryGetValue("module", out mod) && !string.IsNullOrEmpty(mod)) lastModuleId = mod;
            string wv;
            if (m.TryGetValue("win", out wv))
            {
                string[] q = wv.Split(','); int[] n = new int[6];
                bool good = q.Length >= 6;
                for (int z = 0; good && z < 6; z++) good = int.TryParse(q[z].Trim(), NumberStyles.Integer, IC, out n[z]);
                if (good) { winHas = true; winX = n[0]; winY = n[1]; winW = n[2]; winH = n[3]; winMax = n[4] != 0; winDpi = n[5]; }
            }
        }
    }
}
