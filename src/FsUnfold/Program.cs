using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FsUnfold
{
    static class Program
    {
        public const string AppName = "FS钣金展开";
        public const string AppVersion = "5.5.0";

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            // 高 DPI：清单已声明 dpiAware；再调一次兜底。必须在创建窗口之前。兼容 Win7，不上 PerMonitorV2。
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 无界面导出（验收 / 对比用）：
            //   FsUnfold.exe --export-bbq <文件夹>
            //   FsUnfold.exe --export-cone <文件夹>   （按 CoreTest 同款默认用例写若干 DXF）
            if (args.Length >= 2 && args[0] == "--export-bbq")
            {
                Bbq.BbqPanel f = new Bbq.BbqPanel(); f.Silent = true; f.ExportTo(args[1]); f.Dispose();
                return;
            }
            if (args.Length >= 2 && args[0] == "--export-cone")
            {
                ConeExport.Run(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--export-cover")
            {
                CoverExport.Run(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--export-plain-cone")
            {
                PlainExport.Run(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--export-hex")
            {
                HexExport.Run(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--export-corner-hex")
            {
                CornerHexExport.Run(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--export-concave-hex")
            {
                ConcaveHexExport.Run(args[1]);
                return;
            }
            // 烧烤炉输入防抖自检（不弹窗）：模拟连续键入多位数/小数点/退格，结果写到文件
            if (args.Length >= 2 && args[0] == "--type-test-bbq")
            {
                int code = BbqTypeTest.Run(args[1]);
                Environment.Exit(code);
                return;
            }

            Application.Run(new ShellForm());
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
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("FsUnfold.app_small.ico");
                if (s != null) return new Icon(s);
            }
            catch { }
            try
            {
                Icon ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ic != null) return ic;
            }
            catch { }
            return null;
        }
    }

    /// <summary>模拟用户在烧烤炉模块连续输入，验证防抖不会丢焦点/截断。</summary>
    static class BbqTypeTest
    {
        public static int Run(string outFile)
        {
            Form host = new Form();
            host.Text = "type-test";
            host.Size = new Size(1200, 800);
            Bbq.BbqPanel panel = new Bbq.BbqPanel();
            panel.Dock = DockStyle.Fill;
            host.Controls.Add(panel);
            host.Show();
            Application.DoEvents();
            System.Threading.Thread.Sleep(200);

            // 反射找到总长度输入框 tL
            System.Reflection.FieldInfo fi = typeof(Bbq.BbqPanel).GetField("tL", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (fi == null) { File.WriteAllText(outFile, "FAIL no tL field\n"); host.Close(); return 2; }
            TextBox tL = fi.GetValue(panel) as TextBox;
            if (tL == null) { File.WriteAllText(outFile, "FAIL tL null\n"); host.Close(); return 2; }

            System.Text.StringBuilder log = new System.Text.StringBuilder();
            bool ok = true;
            ok &= TypeCase(tL, "1888", log);
            ok &= TypeCase(tL, "2000.5", log);
            ok &= TypeCase(tL, "1999", log);
            // 退格修正：先打 2600 再退两格改成 26，再补 5.5 → 265.5
            tL.Focus(); Application.DoEvents();
            tL.SelectAll();
            foreach (char ch in "2600") { SendChar(tL, ch); Application.DoEvents(); System.Threading.Thread.Sleep(40); }
            SendKey(tL, Keys.Back); Application.DoEvents(); System.Threading.Thread.Sleep(40);
            SendKey(tL, Keys.Back); Application.DoEvents(); System.Threading.Thread.Sleep(40);
            foreach (char ch in "5.5") { SendChar(tL, ch); Application.DoEvents(); System.Threading.Thread.Sleep(40); }
            System.Threading.Thread.Sleep(400); // 等防抖
            log.AppendLine("backspace_case text=[" + tL.Text + "] expect~265.5");
            if (tL.Text.Trim() != "265.5") ok = false;

            // 确认输入过程中焦点仍在 tL（防抖不得抢焦点）
            tL.Focus();
            string focusLog = "";
            foreach (char ch in "3141")
            {
                SendChar(tL, ch); Application.DoEvents();
                Control f = host.ActiveControl;
                // ActiveControl may be nested
                bool focused = tL.Focused || ContainsFocus(tL);
                focusLog += ch + ":" + (focused ? "1" : "0") + " ";
                if (!focused) ok = false;
                System.Threading.Thread.Sleep(30);
            }
            log.AppendLine("focus_while_typing " + focusLog);
            log.AppendLine(ok ? "PASS" : "FAIL");
            File.WriteAllText(outFile, log.ToString(), Encoding.UTF8);
            try { panel.Persist(); } catch { }
            host.Close();
            return ok ? 0 : 1;
        }

        static bool ContainsFocus(Control c)
        {
            if (c.Focused) return true;
            foreach (Control x in c.Controls) if (ContainsFocus(x)) return true;
            return false;
        }

        static bool TypeCase(TextBox t, string text, System.Text.StringBuilder log)
        {
            t.Focus(); Application.DoEvents();
            t.SelectAll();
            foreach (char ch in text)
            {
                SendChar(t, ch);
                Application.DoEvents();
                System.Threading.Thread.Sleep(50);
            }
            System.Threading.Thread.Sleep(400);
            log.AppendLine("type [" + text + "] => [" + t.Text + "]");
            return t.Text.Trim() == text;
        }

        static void SendChar(TextBox t, char ch)
        {
            // 直接改 Text 会绕过 TextChanged 路径；用 Append 模拟按键触发 TextChanged，且不重建控件
            int start = t.SelectionStart, len = t.SelectionLength;
            string s = t.Text ?? "";
            if (len > 0) s = s.Substring(0, start) + s.Substring(start + len);
            s = s.Substring(0, start) + ch + s.Substring(start);
            t.Text = s; // 会触发 TextChanged→防抖；焦点应仍在本框
            t.SelectionStart = start + 1;
            t.SelectionLength = 0;
        }

        static void SendKey(TextBox t, Keys key)
        {
            if (key == Keys.Back)
            {
                int start = t.SelectionStart, len = t.SelectionLength;
                string s = t.Text ?? "";
                if (len > 0) s = s.Substring(0, start) + s.Substring(start + len);
                else if (start > 0) { s = s.Substring(0, start - 1) + s.Substring(start); start--; }
                t.Text = s;
                t.SelectionStart = start;
                t.SelectionLength = 0;
            }
        }
    }

    /// <summary>命令行导出压筋圆锥若干参考用例，供与 v4 CoreTest 逐字节对比。</summary>
    static class ConeExport
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            // 与 cone-rib-tool CoreTest 相同的一组常用尺寸
            RunOne(dir, "logitrace", new ConeRib.Inputs { D = 1100, d = 1000, t = 1, H = 650, n = 0, p = 2, FlangeOn = false, RibLines = false, RibMarks = false, BendLayer = false, VNotchOn = false, CenterOn = true });
            RunOne(dir, "rib_p1", new ConeRib.Inputs { D = 600, d = 500, t = 0.4, H = 400, n = 24, p = 1 });
            RunOne(dir, "rib_p2", new ConeRib.Inputs { D = 600, d = 500, t = 0.4, H = 400, n = 24, p = 2 });
            RunOne(dir, "rib_p4_L", new ConeRib.Inputs { D = 600, d = 500, t = 0.4, UseH = false, L = 401, n = 24, p = 4 });
            RunOne(dir, "rib_1250", new ConeRib.Inputs { D = 1250, d = 1150, t = 0.4, H = 683.2, n = 96, p = 4 });
            RunOne(dir, "rib_1200x1400", new ConeRib.Inputs { D = 1400, d = 1200, t = 0.4, H = 685, n = 24, p = 4 });
        }

        static void RunOne(string dir, string tag, ConeRib.Inputs i)
        {
            ConeRib.Result r = ConeRib.Unfold.Compute(i);
            if (!r.Ok) { File.WriteAllText(Path.Combine(dir, tag + "_error.txt"), r.Error); return; }
            string fn = Path.Combine(dir, tag + "__" + ConeRib.Dxf.DefaultName(i, r));
            ConeRib.Dxf.Save(r, i, fn);
        }
    }

    /// <summary>命令行导出超市购物台样板尺寸，供和 26-11-22 对照。</summary>
    static class CoverExport
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            Cover.Settings s = new Cover.Settings();
            Save(dir, new Cover.Inputs(), s);
            Cover.Inputs l = new Cover.Inputs(); l.LShape = true; Save(dir, l, s);
            Cover.Inputs round = new Cover.Inputs(); round.RoundScrew = true; Save(dir, round, s);
        }

        static void Save(string dir, Cover.Inputs i, Cover.Settings s)
        {
            Cover.Result r = Cover.Model.Build(i, s);
            if (!r.Ok) { File.WriteAllText(Path.Combine(dir, "error.txt"), r.Error); return; }
            Cover.Model.Save(r, s, Path.Combine(dir, Cover.Model.FileName(i)));
        }
    }

    /// <summary>命令行导出普通圆锥默认尺寸（小口 1000、大口 1200、母线 645）。</summary>
    static class PlainExport
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            PlainCone.Inputs i = new PlainCone.Inputs();
            PlainCone.Settings s = new PlainCone.Settings();
            PlainCone.Result r = PlainCone.Model.Build(i, s);
            if (!r.Ok) { File.WriteAllText(Path.Combine(dir, "error.txt"), r.Error, Encoding.UTF8); return; }
            PlainCone.Model.Save(r, s, Path.Combine(dir, PlainCone.Model.FileName(r)));
            File.WriteAllText(Path.Combine(dir, "验收.txt"), PlainCone.Model.ReportText(r, i, s), Encoding.UTF8);
        }
    }

    /// <summary>
    /// 无界面导出六边锥台 / 直筒：默认渐缩、直筒、改边数、改筋数各一份。
    /// </summary>
    static class HexExport
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            HexFrustum.Settings s = new HexFrustum.Settings();
            HexFrustum.Inputs def = new HexFrustum.Inputs();
            HexFrustum.Inputs tube = def.Clone(); tube.Straight = true;
            HexFrustum.Inputs n4 = def.Clone(); n4.N = 4;
            HexFrustum.Inputs n5 = def.Clone(); n5.N = 5;
            HexFrustum.Inputs n8 = def.Clone(); n8.N = 8;
            HexFrustum.Inputs ribs = def.Clone(); ribs.Ribs = 4;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("六边锥台 / 直筒  " + Program.AppVersion);
            SaveCase(dir, sb, "默认六边渐缩", def, s);
            sb.AppendLine(HexFrustum.Model.DiffText(HexFrustum.Model.Build(def, s)));
            SaveCase(dir, sb, "直筒", tube, s);
            SaveCase(dir, sb, "四边", n4, s);
            SaveCase(dir, sb, "五边", n5, s);
            SaveCase(dir, sb, "八边", n8, s);
            SaveCase(dir, sb, "四条筋", ribs, s);
            File.WriteAllText(Path.Combine(dir, "验收.txt"), sb.ToString(), Encoding.UTF8);
        }

        static void SaveCase(string dir, StringBuilder sb, string title, HexFrustum.Inputs i, HexFrustum.Settings s)
        {
            HexFrustum.Result r = HexFrustum.Model.Build(i, s);
            sb.AppendLine("---- " + title + " ----");
            if (!r.Ok) { sb.AppendLine("失败 " + r.Error); return; }
            string fn = HexFrustum.Model.FileName(i, r);
            HexFrustum.Model.Save(r, s, Path.Combine(dir, fn));
            sb.AppendLine(fn);
            sb.Append(HexFrustum.Model.Report(r, i));
            sb.AppendLine();
        }
    }

    /// <summary>
    /// 无界面导出角柱六边筒：样板直径 2000，以及用来核对板宽的 1800、2200。成品高都是 680。
    /// </summary>
    static class CornerHexExport
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            CornerHex.Settings s = new CornerHex.Settings();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("角柱六边筒  " + Program.AppVersion);
            double[] ds = { 2000, 1800, 2200 };
            double[] expect = { 852.472, 752.325, 952.593 };
            for (int i = 0; i < ds.Length; i++)
            {
                CornerHex.Inputs inp = new CornerHex.Inputs();
                inp.D = ds[i];
                inp.H = 680;
                inp.N = 6;
                CornerHex.Result r = CornerHex.Model.Build(inp, s);
                sb.AppendLine("---- 六边 外圆 " + CornerHex.Model.Fmt(ds[i]) + " ----");
                if (!r.Ok) { sb.AppendLine("失败 " + r.Error); continue; }
                string fn = CornerHex.Model.FileName(inp);
                CornerHex.Model.Save(r, s, Path.Combine(dir, fn));
                sb.AppendLine(fn);
                sb.Append(CornerHex.Model.Report(r, inp));
                double rounded = Math.Round(r.BodyW, 3, MidpointRounding.AwayFromZero);
                sb.AppendLine("板身宽四舍五入到 0.001 mm = " + rounded.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
                    + "  期望 " + expect[i].ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
                    + (Math.Abs(rounded - expect[i]) < 1e-9 ? "  通过" : "  不符"));
                sb.AppendLine();
            }
            sb.AppendLine("---- 八边 ----");
            sb.AppendLine(CornerHex.Model.WidthAlgorithmText());
            WriteSideCase(dir, sb, s, 2000, 8);
            WriteSideCase(dir, sb, s, 2200, 8);
            sb.Append(CornerHex.Model.OtherSideNotes());
            sb.AppendLine();
            sb.Append(CornerHex.Model.UnconfirmedNotes());
            File.WriteAllText(Path.Combine(dir, "验收.txt"), sb.ToString(), Encoding.UTF8);
        }

        static void WriteSideCase(string dir, StringBuilder sb, CornerHex.Settings s, double diameter, int n)
        {
            CornerHex.Inputs inp = new CornerHex.Inputs();
            inp.D = diameter;
            inp.H = 680;
            inp.N = n;
            double width;
            string err;
            sb.AppendLine("外圆 " + CornerHex.Model.Fmt(diameter) + "  边数 " + n);
            if (!CornerHex.Model.TryBodyWidth(diameter, n, out width, out err))
            {
                sb.AppendLine("板身宽算不出：" + err);
                return;
            }
            double rounded = Math.Round(width, 3, MidpointRounding.AwayFromZero);
            sb.AppendLine("板身宽 " + CornerHex.Model.Fmt(width)
                + "  四舍五入到 0.001 mm = " + rounded.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
            CornerHex.Result r = CornerHex.Model.Build(inp, s);
            if (!r.Ok)
            {
                sb.AppendLine("不导出：" + r.Error);
                sb.AppendLine();
                return;
            }
            string fn = CornerHex.Model.FileName(inp);
            CornerHex.Model.Save(r, s, Path.Combine(dir, fn));
            sb.AppendLine(fn);
            sb.Append(CornerHex.Model.Report(r, inp));
            sb.AppendLine();
        }
    }

    /// <summary>
    /// 无界面导出凹弧六边筒：样板对角 1800、高 680、六边，以及同一个对角的八边。
    /// 再把算出来的对边填回去，核对对角能回到 1800。
    /// </summary>
    static class ConcaveHexExport
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            ConcaveHex.Settings s = new ConcaveHex.Settings();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("凹弧六边筒  " + Program.AppVersion);
            sb.AppendLine(ConcaveHex.Model.FormulaText());
            sb.AppendLine();

            ConcaveHex.Inputs sample = new ConcaveHex.Inputs();
            ConcaveHex.Result r = SaveCase(dir, sb, "样板 对角 1800 高 680 六边", sample, s, null);
            if (r != null && r.Ok) sb.Append(ConcaveHex.Model.SampleDiff(r));
            sb.AppendLine();

            ConcaveHex.Inputs n8 = new ConcaveHex.Inputs();
            n8.N = 8;
            SaveCase(dir, sb, "八边 对角 1800 高 680", n8, s, null);
            sb.AppendLine();

            if (r != null && r.Ok)
            {
                ConcaveHex.Inputs back = new ConcaveHex.Inputs();
                back.UseDiag = false;
                back.Flat = r.Flat;
                back.H = 680;
                back.N = 6;
                ConcaveHex.Result backR = SaveCase(dir, sb, "对边填回去", back, s, "凹弧六边筒_对边反算.dxf");
                if (backR != null && backR.Ok)
                {
                    double d = Math.Abs(backR.Diag - 1800);
                    sb.AppendLine(d < 1e-6 ? "对边反算对角回到 1800" : "对边反算对角没有回到 1800，差 " + ConcaveHex.Model.Fmt(d));
                }
            }
            sb.AppendLine();
            sb.Append(ConcaveHex.Model.UnconfirmedNotes());
            sb.AppendLine();
            sb.Append(ConcaveHex.Model.OtherSideNotes());
            File.WriteAllText(Path.Combine(dir, "验收.txt"), sb.ToString(), Encoding.UTF8);
        }

        static ConcaveHex.Result SaveCase(string dir, StringBuilder sb, string title, ConcaveHex.Inputs i, ConcaveHex.Settings s, string fileName)
        {
            sb.AppendLine("---- " + title + " ----");
            ConcaveHex.Result r = ConcaveHex.Model.Build(i, s);
            if (!r.Ok) { sb.AppendLine("失败 " + r.Error); return r; }
            string fn = string.IsNullOrEmpty(fileName) ? ConcaveHex.Model.FileName(r) : fileName;
            ConcaveHex.Model.Save(r, s, Path.Combine(dir, fn));
            sb.AppendLine(fn);
            sb.Append(ConcaveHex.Model.Report(r));
            sb.AppendLine("大板 " + r.PlateCount + "  开门 " + r.DoorPlates + "  弯条 " + r.Strips
                + (r.PlateCount == r.N && r.DoorPlates == 1 ? "  板数通过" : "  板数不符"));
            sb.AppendLine();
            return r;
        }
    }
}
