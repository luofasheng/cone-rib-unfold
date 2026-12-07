using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Bbq;

// 无界面测试：用两套原图尺寸生成全部零件 DXF + manifest.json（每块的名称和在图里的包围盒），供 ezdxf 对比。
class Program
{
    static string J(double v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }
    static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string outDir = args.Length > 0 ? args[0] : "test_out";
        Directory.CreateDirectory(outDir);
        StringBuilder man = new StringBuilder(); man.Append("[\n"); bool first = true;
        List<KeyValuePair<string, Inputs>> cases = new List<KeyValuePair<string, Inputs>>();
        Inputs a = new Inputs(); a.Step = true; a.L = 1500; a.H = 238; a.Wb = 320; a.Ws = 240; a.Lb = 300; a.Nb = 1; a.Ns = 1;
        Inputs b = new Inputs(); b.Step = false; b.L = 2000; b.H = 218; b.W = 240; b.N = 2;
        foreach (bool sq in new bool[] { false, true })
        {
            Inputs x = a.Clone(); x.Square = sq; cases.Add(new KeyValuePair<string, Inputs>("A_" + (sq ? "sq" : "ci"), x));
            Inputs y = b.Clone(); y.Square = sq; cases.Add(new KeyValuePair<string, Inputs>("B_" + (sq ? "sq" : "ci"), y));
        }
        for (int o = 1; o < 4; o++) { Inputs x = a.Clone(); x.FlipX = (o & 1) != 0; x.FlipY = (o & 2) != 0; cases.Add(new KeyValuePair<string, Inputs>("A_ci_o" + o, x)); }
        Inputs n3 = b.Clone(); n3.N = 3; cases.Add(new KeyValuePair<string, Inputs>("B_ci_N3", n3));
        // 还原用：下套原图孔边距 40；上套原图包主体中段 H−51（微调 −0.2）
        foreach (bool sq in new bool[] { false, true })
        {
            Inputs y = b.Clone(); y.Square = sq; cases.Add(new KeyValuePair<string, Inputs>("B_" + (sq ? "sq" : "ci") + "_m40", y));
        }
        cases.Add(new KeyValuePair<string, Inputs>("A_ci_trim", a.Clone()));
        // v1.1：关掉通长折弯线
        cases.Add(new KeyValuePair<string, Inputs>("A_ci_nobend", a.Clone()));
        cases.Add(new KeyValuePair<string, Inputs>("B_ci_nobend", b.Clone()));
        foreach (string k in new string[] { "A_ci_notick", "B_ci_notick", "A_sq_notick", "B_sq_notick" })
        { Inputs x = (k[0] == 'A' ? a : b).Clone(); x.Square = k.Contains("_sq"); cases.Add(new KeyValuePair<string, Inputs>(k, x)); }
        foreach (KeyValuePair<string, Inputs> kv in cases)
        {
            Settings s = new Settings();
            if (kv.Key.EndsWith("_m40")) s.holeSide = 40;
            if (kv.Key.EndsWith("_trim")) s.wrapMidTrim = -0.2;
            if (kv.Key.EndsWith("_nobend")) s.bendFull = false;
            if (kv.Key.EndsWith("_notick")) s.tickOn = false;
            Result r = Model.Build(kv.Value, s);
            if (!r.Ok) { Console.WriteLine(kv.Key + " ERROR " + r.Error); continue; }
            string dir = Path.Combine(outDir, kv.Key); Directory.CreateDirectory(dir);
            string mfn = Model.MergedFileName(kv.Value);
            Dxf.SaveMerged(r.Parts, s, Path.Combine(dir, mfn));
            double[] gx = Dxf.GroupOffsets(r.Parts, s); int gi = 0;
            foreach (Part pt in r.Parts)
            {
                string fn = Model.FileName(pt, kv.Value);
                Dxf.Save(pt, s, Path.Combine(dir, fn));
                foreach (Piece p in pt.Pieces)
                {
                    if (!first) man.Append(",\n"); first = false;
                    man.Append("{\"case\":\"" + kv.Key + "\",\"part\":\"" + pt.Name + "\",\"file\":\"" + Path.Combine(kv.Key, fn).Replace("\\", "/") + "\",\"piece\":\"" + p.Name +
                        "\",\"mfile\":\"" + Path.Combine(kv.Key, mfn).Replace("\\", "/") + "\",\"gx\":" + J(gx[gi]) + ",\"x0\":" + J(p.OffX) + ",\"y0\":" + J(p.OffY) + ",\"w\":" + J(p.W) + ",\"h\":" + J(p.H) + "}");
                }
                gi++;
            }
            Console.WriteLine(kv.Key + " ok holes=" + r.Holes + " warn=" + string.Join(";", r.Warnings.ToArray()));
        }
        man.Append("\n]\n");
        File.WriteAllText(Path.Combine(outDir, "manifest.json"), man.ToString(), new UTF8Encoding(false));
    }
}
