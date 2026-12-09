using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Cover;
using Sheet;

class Program
{
    static int fails;
    static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string dir = args.Length > 0 ? args[0] : "cover_out";
        Directory.CreateDirectory(dir);
        Settings s = new Settings();
        CheckSquare(s, dir);
        CheckL(s, dir);
        CheckRules(s, dir);
        CheckScrewTable(s);
        Console.WriteLine(fails == 0 ? "PASS" : "FAIL " + fails);
        Environment.Exit(fails == 0 ? 0 : 1);
    }

    static void CheckSquare(Settings s, string dir)
    {
        Inputs i = new Inputs();
        Result r = Model.Build(i, s);
        Expect(r.Ok, "square ok " + r.Error);
        Expect(Near(r.CoverW, 1036) && Near(r.CoverH, 1036), "cover " + r.CoverW + "x" + r.CoverH);
        Piece cover = Find(r, "盖板");
        Seg outline = Outline(cover);
        Expect(outline != null && outline.P.Count > 8, "square outline");
        double bw, bh; Box(outline, out bw, out bh);
        Expect(Near(bw, 1036) && Near(bh, 1036), "outline box " + bw + "x" + bh);
        Expect(HasSegLen(outline, 770.4), "bottom straight 770.4");
        Expect(HasSegLen(outline, 772), "side straight 772");
        Expect(CountCircles(cover) == 8, "square holes " + CountCircles(cover));
        Expect(HasCircle(cover, 243, 123.5), "hole BL bottom");
        Expect(HasCircle(cover, 123.5, 243), "hole BL left");
        Expect(HasCircle(cover, 243, 912.5), "hole TL top");
        Expect(HasCircle(cover, 912.5, 243), "hole BR right");
        int panels = 0, mids = 0, smalls = 0;
        foreach (Piece p in r.Pieces)
        {
            if (p.Group == "花孔板")
            {
                panels++;
                Expect(Near(p.W, 740) && Near(p.H, 150), p.Name);
                if (p.Name.Contains("下")) Check740(p);
            }
            if (p.Group == "中孔板") { mids++; Expect(Near(p.W, 120) && Near(p.H, 81.333), p.Name); }
            if (p.Group == "小孔板") { smalls++; Expect(Near(p.W, 100) && Near(p.H, 80), p.Name); }
        }
        Expect(panels == 4 && mids == 4 && smalls == 4, "counts p" + panels + " m" + mids + " s" + smalls);
        Model.Save(r, s, Path.Combine(dir, "square_800.dxf"));
        string dxf = File.ReadAllText(Path.Combine(dir, "square_800.dxf"), Encoding.GetEncoding(936));
        Expect(dxf.Contains("AC1015"), "acad ver");
        Expect(dxf.Contains("LWPOLYLINE"), "lwpoly");
        int ent = dxf.IndexOf("ENTITIES");
        Expect(ent > 0 && dxf.IndexOf("LOGO", ent) < 0, "logo not in entities");
    }

    static void Check740(Piece p)
    {
        int slots = 0, ends = 0, screws = 0, small = 0;
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 3 || s.Layer == "LOGO" || s.P.Count < 4) continue;
            double x0, y0, x1, y1; Bounds(s, out x0, out y0, out x1, out y1);
            double w = x1 - x0, h = y1 - y0;
            if (w > 100) continue;
            if (Near(w, 26, 0.05) && Near(h, 7.9, 0.05)) ends++;
            else if (Near(w, 8, 0.05) && Near(h, 40, 0.05)) slots++;
            else if (Near(w, 4, 0.05) && Near(h, 6.5, 0.05)) screws++;
            else if (Near(w, 8, 0.05) && Near(h, 17.8, 0.15)) small++;
        }
        Expect(ends == 4, "end slots " + ends);
        Expect(slots == 24, "vent slots " + slots);
        Expect(screws == 2, "screw slots " + screws);
        Expect(small == 18, "small vents " + small);
        Expect(HasObroundCenter(p, 95, 20, 4, 6.5), "screw at 95,20");
        Expect(HasObroundCenter(p, 645, 20, 4, 6.5), "screw at 645,20");
        Expect(HasObroundCenter(p, 23.7679, 93.151, 26, 7.9), "end slot");
        Expect(HasObroundCenter(p, 57.6655, 60, 8, 40), "first vent col ~57.67");
    }

    static void CheckL(Settings s, string dir)
    {
        Inputs i = new Inputs(); i.LShape = true;
        Result r = Model.Build(i, s);
        Expect(r.Ok, "L ok " + r.Error);
        Expect(Near(r.CoverW, 1516) && Near(r.CoverH, 1086), "L cover " + r.CoverW + "x" + r.CoverH);
        Piece cover = Find(r, "盖板");
        Seg outline = Outline(cover);
        Expect(HasSegLen(outline, 1250.4), "L bottom 1250.4");
        Expect(HasSegLen(outline, 822), "L left 822");
        Expect(HasSegLen(outline, 620.4), "L top-left 620.4");
        Expect(HasSegLen(outline, 532), "L right 532");
        Expect(HasSegLen(outline, 290), "L step v 290");
        Expect(HasSegLen(outline, 669), "L step h 669");
        Expect(CountCircles(cover) == 8, "L cover holes " + CountCircles(cover));
        Expect(HasCircle(cover, 243, 123.5), "L bottom L hole");
        Expect(HasCircle(cover, 1273, 123.5), "L bottom R hole");
        Expect(HasCircle(cover, 123.5, 843), "L left top hole");
        Expect(HasCircle(cover, 643, 962.5), "L topleft step hole");
        // 右边内 510，花孔板 500 > 400：两头各 95，离内角 100
        Expect(HasCircle(cover, 1392.5, 243), "L right near bottom");
        Expect(HasCircle(cover, 1392.5, 553), "L right near step");
        Piece sv = null, sh = null;
        foreach (Piece p in r.Pieces)
        {
            if (p.Name.StartsWith("边条-台阶竖")) sv = p;
            if (p.Name.StartsWith("边条-台阶横")) sh = p;
        }
        Expect(sv != null && Near(sv.W, 143) && Near(sv.H, 314), "strip D " + (sv == null ? "missing" : sv.W + "x" + sv.H));
        Expect(sh != null && Near(sh.W, 654) && Near(sh.H, 143), "strip E " + (sh == null ? "missing" : sh.W + "x" + sh.H));
        Expect(CountCircles(sv) == 1, "strip D holes " + CountCircles(sv));
        Expect(CountCircles(sh) == 2, "strip E holes " + CountCircles(sh));
        int panels = 0;
        foreach (Piece p in r.Pieces) if (p.Group == "花孔板")
        {
            panels++;
            if (p.Name.Contains("台阶竖"))
            {
                Expect(Near(p.W, 280), "panel 280 " + p.W);
                Expect(CountKind(p, 4, 6.5) == 1, "280 one screw");
                Expect(CountLayer(p, "LOGO") == 0, "280 no logo");
                Expect(MaxColGap(p) < 30, "280 filled, gap " + MaxColGap(p));
            }
            if (p.Name.Contains("底"))
            {
                Expect(Near(p.W, 1220), "bottom panel " + p.W);
                Expect(CountKind(p, 4, 6.5) == 2, "1220 two screws");
            }
        }
        Expect(panels == 6, "L panels " + panels);
        Expect(r.Corners == 6, "L corners");
        Model.Save(r, s, Path.Combine(dir, "l_sample.dxf"));
    }

    static void CheckRules(Settings s, string dir)
    {
        Inputs a = new Inputs(); a.W = 450; a.H = 800;
        Result r = Model.Build(a, s);
        Expect(r.Ok, "short ok");
        foreach (Piece p in r.Pieces) if (p.Group == "花孔板" && (p.Name.Contains("下") || p.Name.Contains("上")))
        {
            Expect(Near(p.W, 390), "short panel " + p.W);
            Expect(CountLayer(p, "LOGO") == 0, "no logo under 416.84");
            Expect(MaxColGap(p) < 30, "filled gap " + MaxColGap(p));
        }
        Inputs b = new Inputs(); b.W = 1600; b.H = 800;
        Result q = Model.Build(b, s);
        Expect(q.Ok, "long ok");
        Piece cover = Find(q, "盖板");
        // inner width 1550, panel 1540, stations 770±550 = 220,770,1320 → along 225,775,1325
        // bottom holes y = 143-19.5 = 123.5, x = 143+along
        Expect(HasCircle(cover, 143 + 225, 123.5), "3hole left");
        Expect(HasCircle(cover, 143 + 775, 123.5), "3hole mid");
        Expect(HasCircle(cover, 143 + 1325, 123.5), "3hole right");
        Inputs c = new Inputs(); c.RoundScrew = true;
        Result t = Model.Build(c, s);
        Piece bot = null;
        foreach (Piece p in t.Pieces) if (p.Group == "花孔板" && p.Name.Contains("下")) bot = p;
        Expect(HasCircle(bot, 95, 20, 2), "round screw r2");
        Model.Save(r, s, Path.Combine(dir, "short_panel.dxf"));
        Model.Save(q, s, Path.Combine(dir, "long_edge.dxf"));
        Model.Save(t, s, Path.Combine(dir, "round_screw.dxf"));
    }

    /// <summary>板长 740 / 500 两头各 95；400 与 280（≤400）正中 1 个。盖板 φ3.5 用同一组沿边位置。</summary>
    static void CheckScrewTable(Settings s)
    {
        Console.WriteLine("panelLen | panel screw X from left end | cover along from inner corner");
        double[] lens = { 740, 500, 400, 280 };
        foreach (double P in lens)
        {
            double edge = P + s.panelTrim;
            Inputs i = new Inputs();
            i.W = edge + 2 * s.edgeOffset;
            i.H = 800;
            Result r = Model.Build(i, s);
            Expect(r.Ok, "screw case P=" + P + " " + r.Error);
            Piece panel = null;
            foreach (Piece p in r.Pieces) if (p.Group == "花孔板" && p.Name.Contains("下")) panel = p;
            Expect(panel != null && Near(panel.W, P), "bottom panel width " + (panel == null ? "?" : panel.W.ToString()));
            List<double> xs = ScrewXs(panel);
            Piece cover = Find(r, "盖板");
            List<double> along = new List<double>();
            foreach (Seg c in cover.Segs)
            {
                if (c.Kind != 2 || !Near(c.C.Y, 123.5)) continue;
                along.Add(c.C.X - s.flange);
            }
            along.Sort();
            string sx = "", sa = "";
            foreach (double x in xs) sx += (sx.Length == 0 ? "" : ", ") + x.ToString("0.##");
            foreach (double a in along) sa += (sa.Length == 0 ? "" : ", ") + a.ToString("0.##");
            Console.WriteLine("  " + P.ToString("0") + " | " + sx + " | " + sa);
            if (P <= 400)
            {
                Expect(xs.Count == 1 && Near(xs[0], P / 2.0), "P" + P + " one center screw");
                Expect(along.Count == 1 && Near(along[0], edge / 2.0), "P" + P + " cover at mid " + sa);
            }
            else
            {
                Expect(xs.Count == 2 && Near(xs[0], 95) && Near(xs[1], P - 95), "P" + P + " end screws " + sx);
                Expect(along.Count == 2 && Near(along[0], 100) && Near(along[1], edge - 100), "P" + P + " cover inset 100 " + sa);
            }
        }
    }

    static List<double> ScrewXs(Piece p)
    {
        List<double> xs = new List<double>();
        if (p == null) return xs;
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 3 || s.Layer == "LOGO") continue;
            double x0, y0, x1, y1; Bounds(s, out x0, out y0, out x1, out y1);
            if (Near(x1 - x0, 4, 0.08) && Near(y1 - y0, 6.5, 0.08) && Near((y0 + y1) / 2, 20, 0.05))
                xs.Add((x0 + x1) / 2);
        }
        xs.Sort();
        return xs;
    }

    static void Expect(bool ok, string msg)
    {
        if (!ok) { fails++; Console.WriteLine("FAIL " + msg); }
        else Console.WriteLine("ok " + msg);
    }
    static bool Near(double a, double b) { return Near(a, b, 0.05); }
    static bool Near(double a, double b, double t) { return Math.Abs(a - b) <= t; }

    static Piece Find(Result r, string groupOrPrefix)
    {
        foreach (Piece p in r.Pieces) if (p.Group == groupOrPrefix || p.Name.StartsWith(groupOrPrefix)) return p;
        return null;
    }
    static Seg Outline(Piece p)
    {
        Seg best = null; int n = 0;
        if (p == null) return null;
        foreach (Seg s in p.Segs) if (s.Kind == 3 && s.P.Count > n) { best = s; n = s.P.Count; }
        return best;
    }
    static void Box(Seg s, out double w, out double h)
    {
        double x0, y0, x1, y1; Bounds(s, out x0, out y0, out x1, out y1);
        w = x1 - x0; h = y1 - y0;
    }
    static void Bounds(Seg s, out double x0, out double y0, out double x1, out double y1)
    {
        x0 = double.MaxValue; y0 = double.MaxValue; x1 = double.MinValue; y1 = double.MinValue;
        s.Expand(ref x0, ref y0, ref x1, ref y1);
    }
    static bool HasSegLen(Seg s, double len)
    {
        if (s == null) return false;
        int n = s.P.Count;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            if (!s.Closed && i == n - 1) break;
            double dx = s.P[j].X - s.P[i].X, dy = s.P[j].Y - s.P[i].Y;
            if (Math.Abs(Math.Sqrt(dx * dx + dy * dy) - len) < 0.05) return true;
        }
        return false;
    }
    static int CountCircles(Piece p)
    {
        int n = 0; if (p == null) return 0;
        foreach (Seg s in p.Segs) if (s.Kind == 2 && s.Layer == "1") n++;
        return n;
    }
    static bool HasCircle(Piece p, double x, double y) { return HasCircle(p, x, y, 1.75); }
    static bool HasCircle(Piece p, double x, double y, double r)
    {
        if (p == null) return false;
        foreach (Seg s in p.Segs) if (s.Kind == 2 && Near(s.C.X, x) && Near(s.C.Y, y) && Near(s.R, r)) return true;
        return false;
    }
    static int CountKind(Piece p, double w, double h)
    {
        int n = 0;
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 3 || s.Layer == "LOGO") continue;
            double x0, y0, x1, y1; Bounds(s, out x0, out y0, out x1, out y1);
            if (Near(x1 - x0, w, 0.08) && Near(y1 - y0, h, 0.08)) n++;
        }
        return n;
    }
    static int CountLayer(Piece p, string layer)
    {
        int n = 0; foreach (Seg s in p.Segs) if (s.Layer == layer) n++; return n;
    }
    static bool HasObroundCenter(Piece p, double cx, double cy, double w, double h)
    {
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 3 || s.Layer == "LOGO") continue;
            double x0, y0, x1, y1; Bounds(s, out x0, out y0, out x1, out y1);
            if (Near(x1 - x0, w, 0.08) && Near(y1 - y0, h, 0.08)
                && Near((x0 + x1) / 2, cx, 0.05) && Near((y0 + y1) / 2, cy, 0.05)) return true;
        }
        return false;
    }
    static double MaxColGap(Piece p)
    {
        List<double> xs = new List<double>();
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 3 || s.Layer == "LOGO") continue;
            double x0, y0, x1, y1; Bounds(s, out x0, out y0, out x1, out y1);
            if (Near(x1 - x0, 8, 0.1) && Near(y1 - y0, 40, 0.1) && Near((y0 + y1) / 2, 60, 0.2))
                xs.Add((x0 + x1) / 2);
        }
        xs.Sort();
        double m = 0;
        for (int i = 1; i < xs.Count; i++) m = Math.Max(m, xs[i] - xs[i - 1]);
        return m;
    }
}
