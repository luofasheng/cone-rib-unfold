using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PlainCone;
using Sheet;

class Program
{
    static int fails;
    static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string dir = args.Length > 0 ? args[0] : "plain_out";
        Directory.CreateDirectory(dir);
        CheckDefault(dir);
        CheckLinkage();
        CheckHeightMode();
        CheckNotchStep();
        CheckSplits(dir);
        CheckSwitches(dir);
        Console.WriteLine(fails == 0 ? "PASS" : "FAIL " + fails);
        Environment.Exit(fails == 0 ? 0 : 1);
    }

    static void CheckDefault(string dir)
    {
        Inputs i = new Inputs();
        Settings s = new Settings();
        Result r = Model.Build(i, s);
        Expect(r.Ok, "build " + r.Error);
        if (!r.Ok) return;
        Console.WriteLine(Model.ReportText(r, i, s));

        Expect(Near(r.Ri, 3225, 1e-6) && Near(r.Ro, 3870, 1e-6), "Ri/Ro " + r.Ri + " " + r.Ro);
        Expect(Near(r.Ro - r.Ri, 645, 1e-6), "generatrix span");
        double H = Math.Sqrt(645 * 645 - 100 * 100);
        Expect(Near(r.H, H, 1e-6), "H " + r.H);
        double full = 180.0 * 1200 / 3870;
        Expect(Near(r.FullDeg, full, 1e-6), "full deg " + r.FullDeg);
        Expect(Near(r.PieceDeg, full / 2, 1e-6), "piece deg " + r.PieceDeg);
        Expect(Near(r.FlangeOuterLen, 605, 1e-9), "outer edge formula");
        Expect(Near(r.DoorRdo, 3870 - 72, 1e-6) && Near(r.DoorRdi, 3870 - 72 - 500, 1e-6), "door radii");
        Expect(Near(r.TopMargin, 73, 1e-6), "top margin 73 not 72");
        Expect(Near(r.DoorOuterArc, r.DoorRdo * r.DoorAngDeg * Math.PI / 180, 1e-4), "outer arc");
        Expect(Near(2 * r.DoorRdo * Math.Sin(r.DoorAngDeg * Math.PI / 360), 400, 1e-4), "outer chord 400");
        Expect(Near(r.PlateRl - r.PlateRu, 493, 1e-6), "plate radial 493");
        Expect(Near(r.PlateSide, 493, 0.02), "plate side " + r.PlateSide);
        Expect(Near(2 * r.DoorRdi * Math.Sin(r.CtrlAngDeg * Math.PI / 360), 86, 1e-4), "ctrl inner chord 86");

        int sectors = 0, holes = 0, strips = 0, bars = 0, ticks = 0;
        Piece holed = null, door = null;
        foreach (Piece p in r.Pieces)
        {
            if (p.Group == "扇形") sectors++;
            if (p.Name.IndexOf("门洞") >= 0 && p.Group == "扇形") holed = p;
            if (p.Group == "门板") door = p;
            if (p.Group == "弯条") strips++;
            if (p.Group == "竖条") bars++;
            foreach (Seg g in p.Segs) if (g.Layer == "2" && g.Kind == 0) ticks++;
        }
        Expect(sectors == 2 && holed != null, "two sectors");
        Expect(strips == 4 && bars == 1 && door != null, "counts strips " + strips + " bars " + bars);
        Expect(ticks == 8, "ticks " + ticks);
        foreach (Seg g in holed.Segs) if (g.Kind == 3 && g.P.Count == 4) holes++;
        Expect(holes == 2, "two holes " + holes);

        Seg outline = null;
        foreach (Seg g in holed.Segs) if (g.Kind == 3 && g.P.Count > 8) outline = g;
        Expect(outline != null, "outline");
        bool len6 = false, len20 = false, len605 = false, badDeduct = false;
        int n = outline.P.Count;
        for (int k = 0; k < n; k++)
        {
            Pt a = outline.P[k], b = outline.P[(k + 1) % n];
            double bul = k < outline.Bulge.Count ? outline.Bulge[k] : 0;
            if (Math.Abs(bul) > 1e-9) continue;
            double L = Dist(a, b);
            if (Near(L, 6, 1e-4)) len6 = true;
            if (Near(L, 20, 1e-4)) len20 = true;
            if (Near(L, 605, 1e-3)) len605 = true;
            if (Near(L, 5.62, 0.02)) badDeduct = true;
        }
        Expect(len6 && len20 && len605, "flange 6 / notch 20 / edge 605");
        Expect(!badDeduct, "no bend deduction 5.62");
        Expect(FlangeOutside(outline, 6), "flange is outside the seam ray");

        Seg doorHole = null, ctrlHole = null;
        foreach (Seg g in holed.Segs)
        {
            if (g.Kind != 3 || g.P.Count != 4) continue;
            double side = Dist(g.P[1], g.P[2]);
            if (side > 100) doorHole = g; else ctrlHole = g;
        }
        Expect(doorHole != null && Near(Dist(doorHole.P[0], doorHole.P[1]), 400, 0.02), "door outer chord");
        Expect(doorHole != null && Near(Dist(doorHole.P[1], doorHole.P[2]), 500, 0.02), "door radial side");
        Expect(ctrlHole != null && Near(Dist(ctrlHole.P[2], ctrlHole.P[3]), 86, 0.02), "ctrl inner chord geom " + (ctrlHole == null ? 0 : Dist(ctrlHole.P[2], ctrlHole.P[3])));
        Expect(ctrlHole != null && Near(Dist(ctrlHole.P[1], ctrlHole.P[2]), 55, 0.02), "ctrl radial");

        double aLeft = Math.Atan2(outline.P[0].Y, outline.P[0].X);
        double aDoor = Math.Atan2(doorHole.P[0].Y, doorHole.P[0].X);
        double leftArc = r.DoorRdo * Norm(aDoor - aLeft);
        Expect(Near(leftArc, 120, 0.02), "left margin arc " + leftArc);
        double aDoorR = Math.Atan2(doorHole.P[1].Y, doorHole.P[1].X);
        double aCtrlL = Math.Atan2(ctrlHole.P[0].Y, ctrlHole.P[0].X);
        // controller hole: p0 is outer-left. Inner radius is shared, gap is along inner arc.
        // outer-left and inner-left share the angle. Use p0 angle.
        double gapArc = r.DoorRdi * Norm(aCtrlL - aDoorR);
        Expect(Near(gapArc, 100, 0.05), "ctrl gap arc " + gapArc);

        int ticksOk = 0;
        foreach (Seg g in door.Segs)
        {
            if (g.Layer == "2" && g.Kind == 0 && Near(Dist(g.A, g.B), 15, 0.02)) ticksOk++;
        }
        Expect(ticksOk == 8, "door ticks 15 " + ticksOk);
        Expect(HasLip(door, 25), "door 25 lips");
        int inside = 0;
        foreach (Seg g in door.Segs)
        {
            if (g.Layer != "2" || g.Kind != 0) continue;
            double r1 = Hyp(g.A), r2 = Hyp(g.B);
            if (r1 > r.PlateRu - 0.2 && r1 < r.PlateRl + 0.2 && r2 > r.PlateRu + 1 && r2 < r.PlateRl - 1) inside++;
        }
        Expect(inside == 8, "ticks run into the plate " + inside);

        Dictionary<string, double> arcs = new Dictionary<string, double>();
        foreach (Piece p in r.Pieces)
        {
            if (p.Group != "弯条") continue;
            double arc = 0, rad = 0, chord = 0;
            foreach (Seg g in p.Segs)
            {
                if (g.Kind != 3) continue;
                int m = g.P.Count;
                for (int k = 0; k < m; k++)
                {
                    double bul = k < g.Bulge.Count ? g.Bulge[k] : 0;
                    if (Math.Abs(bul) < 1e-9) continue;
                    Pt a = g.P[k], b = g.P[(k + 1) % m];
                    double chordLen = Dist(a, b);
                    double theta = 4 * Math.Atan(bul);
                    double R = chordLen * (1 + bul * bul) / (4 * Math.Abs(bul));
                    arc = Math.Abs(R * theta);
                    rad = R;
                    chord = chordLen;
                    double x0, y0, x1, y1;
                    Bounds(g, out x0, out y0, out x1, out y1);
                    Expect(x1 > p.W - 0.01, p.Name + " arc bulges away from the straight edge");
                }
            }
            arcs[p.Name] = arc;
            Console.WriteLine("strip " + p.Name + " arc " + arc.ToString("0.####") + " R " + rad.ToString("0.####") + " chord " + chord.ToString("0.####") + " straight " + (chord - 30).ToString("0.####"));
        }
        Expect(Near(arcs["弯条-门洞上"], r.OpenInnerArc, 0.01), "strip door-inner arc");
        Expect(Near(arcs["弯条-门洞下"], r.OpenOuterArc, 0.01), "strip door-outer arc uses arc length");
        Expect(Near(arcs["弯条-门板上"], r.PlateInnerArc, 0.01), "strip plate-inner");
        Expect(Near(arcs["弯条-门板下"], r.PlateOuterArc, 0.01), "strip plate-outer");
        Expect(Near(r.RhoIn, 500 + 100.0 * (r.DoorRdi - r.Ri) / r.L, 1e-4), "rho in");
        Expect(Near(r.RhoOut, 500 + 100.0 * (r.DoorRdo - r.Ri) / r.L, 1e-4), "rho out");

        Piece bar = null;
        foreach (Piece p in r.Pieces) if (p.Group == "竖条") bar = p;
        double bx0, by0, bx1, by1;
        Bounds(OutlineOf(bar), out bx0, out by0, out bx1, out by1);
        Expect(Near(bx1 - bx0, 70, 0.02) && Near(by1 - by0, 500, 0.02), "bar 70x500 " + (bx1 - bx0) + "x" + (by1 - by0));
        bool mid = false;
        foreach (Seg g in bar.Segs) if (g.Kind == 0 && Near(g.A.X, 35, 0.05) && Near(Dist(g.A, g.B), 499.98, 0.05)) mid = true;
        Expect(mid, "bar centerline");

        string path = Path.Combine(dir, Model.FileName(r));
        Model.Save(r, s, path);
        string dxf = File.ReadAllText(path, Encoding.GetEncoding(936));
        Expect(dxf.Contains("AC1015"), "AC1015");
        Expect(dxf.Contains("ANSI_936"), "GBK codepage");
        Expect(dxf.Contains("LWPOLYLINE"), "lwpoly");
        Expect(dxf.Contains("LAYER") && dxf.Contains("\r\n2\r\n2\r\n"), "layer 2 defined");
        Expect(dxf.IndexOf("ENTITIES") > 0, "entities");
        File.WriteAllText(Path.Combine(dir, "验收.txt"), Model.ReportText(r, i, s), new UTF8Encoding(false));

        Settings withText = s.Clone(); withText.textOn = true;
        string named = Path.Combine(dir, "with_text.dxf");
        Model.Save(r, withText, named);
        string gbk = File.ReadAllText(named, Encoding.GetEncoding(936));
        Expect(gbk.Contains("扇形-1"), "GBK piece name");
        Expect(gbk.Contains("弯条-门洞下"), "GBK strip name");
    }

    static void CheckSplits(string dir)
    {
        Console.WriteLine("--- pieces 1/2/3/4 ---");
        Result baseline = Model.Build(new Inputs(), new Settings());
        Expect(baseline.Ok && baseline.PieceCount == 2, "baseline pieces");
        for (int n = 1; n <= 4; n++)
        {
            Inputs i = new Inputs(); i.Pieces = n;
            Result r = Model.Build(i, new Settings());
            Expect(r.Ok, "n=" + n + " " + r.Error);
            if (!r.Ok) continue;
            Expect(r.PieceCount == n, "count " + n);
            Expect(Near(r.PieceDeg * n, r.FullDeg, 1e-6), "angle split " + r.PieceDeg);
            Expect(Near(r.DoorOuterArc, baseline.DoorOuterArc, 1e-6), "door arc unchanged");
            Expect(Near(r.PlateOuterArc, baseline.PlateOuterArc, 1e-6), "plate arc unchanged");
            Expect(Near(r.OpenOuterArc, baseline.OpenOuterArc, 1e-6), "strip arc unchanged");
            int sectors = 0, holed = 0, holes = 0, strips = 0, bars = 0, doors = 0;
            foreach (Piece p in r.Pieces)
            {
                if (p.Group == "扇形")
                {
                    sectors++;
                    int h = 0;
                    foreach (Seg g in p.Segs) if (g.Kind == 3 && g.P.Count == 4) h++;
                    if (h > 0) { holed++; holes += h; }
                    Seg outline = null;
                    foreach (Seg g in p.Segs) if (g.Kind == 3 && g.P.Count > 8) outline = g;
                    Expect(HasLen(outline, 6) && HasLen(outline, 20) && HasLen(outline, 605), "n" + n + " flange 6/20/605");
                }
                if (p.Group == "门板") doors++;
                if (p.Group == "弯条") strips++;
                if (p.Group == "竖条") bars++;
            }
            Expect(sectors == n && holed == 1 && holes == 2, "n" + n + " sectors " + sectors + " holed " + holed + " holes " + holes);
            Expect(doors == 1 && strips == 4 && bars == 1, "n" + n + " door parts stay");
            if (n == 2)
            {
                Expect(r.Pieces[0].Name == "扇形-1" && r.Pieces[1].Name == "扇形-2（门洞）", "n2 names");
            }
            Model.Save(r, new Settings(), Path.Combine(dir, "n" + n + ".dxf"));
            Console.WriteLine("n=" + n + " pieceDeg " + r.PieceDeg.ToString("0.######")
                + " sectors " + sectors + " doorArc " + r.DoorOuterArc.ToString("0.####")
                + " plateArc " + r.PlateOuterArc.ToString("0.####") + " parts " + r.Pieces.Count);
        }
        int badN = 0;
        string bad = "";
        for (int n = 5; n <= 24; n++)
        {
            Inputs i = new Inputs(); i.Pieces = n;
            Result r = Model.Build(i, new Settings());
            if (!r.Ok)
            {
                badN = n; bad = r.Error;
                Expect(r.Pieces.Count == 0, "no geometry when door does not fit");
                Expect(bad.IndexOf("等分数") >= 0 && bad.IndexOf("门洞") >= 0, "message names pieces and door");
                break;
            }
        }
        Expect(badN > 0, "found a piece count that rejects the door");
        Console.WriteLine("with controller, does not fit at n=" + badN + " : " + bad);
        int doorN = 0;
        string doorMsg = "";
        for (int n = 5; n <= 24; n++)
        {
            Inputs i = new Inputs(); i.Pieces = n; i.CtrlOn = false;
            Result r = Model.Build(i, new Settings());
            if (!r.Ok)
            {
                doorN = n; doorMsg = r.Error;
                Expect(r.Pieces.Count == 0, "no geometry when the door opening does not fit");
                Expect(doorMsg.IndexOf("左边距") >= 0 && doorMsg.IndexOf("门洞") >= 0, "door message");
                break;
            }
        }
        Expect(doorN > 0, "found a piece count that rejects the door opening");
        Console.WriteLine("door+left margin does not fit at n=" + doorN + " : " + doorMsg);
    }

    static void CheckSwitches(string dir)
    {
        Inputs off = new Inputs(); off.DoorOn = false; off.CtrlOn = true;
        Result none = Model.Build(off, new Settings());
        Expect(none.Ok, "door off " + none.Error);
        Expect(CountGroup(none, "扇形") == 2 && CountHoles(none) == 0, "door off: plain sectors, no controller");
        Expect(CountGroup(none, "门板") == 0 && CountGroup(none, "弯条") == 0 && CountGroup(none, "竖条") == 0, "door off: no plate strips bars");
        Model.Save(none, new Settings(), Path.Combine(dir, "door_off.dxf"));

        Inputs doorOnly = new Inputs(); doorOnly.CtrlOn = false;
        Result only = Model.Build(doorOnly, new Settings());
        Expect(only.Ok, "ctrl off " + only.Error);
        Expect(CountGroup(only, "门板") == 1 && CountGroup(only, "弯条") == 4 && CountGroup(only, "竖条") == 1, "ctrl off keeps door parts");
        Expect(CountHoles(only) == 1 && !HasSide(only, 55) && HasSide(only, 500), "ctrl off: door hole only");
        Expect(Near(only.DoorOuterArc, 400.185098, 1e-4), "ctrl off door arc");
        Model.Save(only, new Settings(), Path.Combine(dir, "ctrl_off.dxf"));
        Console.WriteLine("switches door-off parts " + none.Pieces.Count + " ctrl-off parts " + only.Pieces.Count);
    }

    static int CountGroup(Result r, string g)
    {
        int n = 0; foreach (Piece p in r.Pieces) if (p.Group == g) n++; return n;
    }
    static int CountHoles(Result r)
    {
        int n = 0;
        foreach (Piece p in r.Pieces) foreach (Seg s in p.Segs) if (s.Kind == 3 && s.P.Count == 4) n++;
        return n;
    }
    static bool HasSide(Result r, double len)
    {
        foreach (Piece p in r.Pieces) foreach (Seg s in p.Segs)
            if (s.Kind == 3 && s.P.Count == 4 && Near(Dist(s.P[1], s.P[2]), len, 0.05)) return true;
        return false;
    }
    static bool HasLen(Seg outline, double len)
    {
        if (outline == null) return false;
        int n = outline.P.Count;
        for (int k = 0; k < n; k++)
        {
            double bul = k < outline.Bulge.Count ? outline.Bulge[k] : 0;
            if (Math.Abs(bul) > 1e-9) continue;
            if (Near(Dist(outline.P[k], outline.P[(k + 1) % n]), len, 1e-3)) return true;
        }
        return false;
    }

    static void CheckLinkage()
    {
        Inputs i = new Inputs(); i.doorRad = 480; i.doorW = 380;
        Result r = Model.Build(i, new Settings());
        Expect(r.Ok, "resized ok " + r.Error);
        Expect(Near(r.PlateRl - r.PlateRu, 473, 1e-6), "plate follows radial -7");
        Expect(Near(2 * r.DoorRdo * Math.Sin(r.DoorAngDeg * Math.PI / 360), 380, 1e-3), "width follows");
        Piece bar = null;
        foreach (Piece p in r.Pieces) if (p.Group == "竖条") bar = p;
        double x0, y0, x1, y1; Bounds(OutlineOf(bar), out x0, out y0, out x1, out y1);
        Expect(Near(y1 - y0, 480, 0.05), "bar length follows door radial");
    }

    static void CheckHeightMode()
    {
        Inputs i = new Inputs();
        i.UseL = false;
        i.H = Math.Sqrt(645 * 645 - 100 * 100);
        Result r = Model.Build(i, new Settings());
        Expect(r.Ok, "H mode " + r.Error);
        Expect(Near(r.L, 645, 1e-6), "L from H " + r.L);
        Expect(Near(r.Ri, 3225, 1e-4), "same Ri");
    }

    static void CheckNotchStep()
    {
        Settings s = new Settings(); s.flange = 8; s.notchW = 6;
        Result r = Model.Build(new Inputs(), s);
        Expect(r.Ok, "unequal notch " + r.Error);
        Expect(r.Warnings.Count > 0, "warns when widths differ");
        Piece sec = r.Pieces[0];
        Seg outline = null;
        foreach (Seg g in sec.Segs) if (g.Kind == 3) outline = g;
        bool len2 = false, len6 = false, len605 = false;
        int n = outline.P.Count;
        for (int k = 0; k < n; k++)
        {
            double bul = k < outline.Bulge.Count ? outline.Bulge[k] : 0;
            if (Math.Abs(bul) > 1e-9) continue;
            double L = Dist(outline.P[k], outline.P[(k + 1) % n]);
            if (Near(L, 2, 1e-3)) len2 = true;
            if (Near(L, 6, 1e-3)) len6 = true;
            if (Near(L, 605, 1e-3)) len605 = true;
        }
        // 垂直台阶是缺口宽 6；折边宽 8 和缺口宽的差是弧端那截 2 mm。外侧边仍是 605。
        Expect(len2 && len6 && len605, "step notch 6, stub 2, edge 605");
        Expect(FlangeOutside(outline, 8), "outer edge still 8 mm outside");
    }

    static bool FlangeOutside(Seg outline, double flange)
    {
        int n = outline.P.Count;
        // seam rays: endpoints of the longest arc (the big arc)
        int big = -1; double bigR = 0;
        for (int k = 0; k < n; k++)
        {
            double bul = k < outline.Bulge.Count ? outline.Bulge[k] : 0;
            if (Math.Abs(bul) < 1e-6) continue;
            double R = Hyp(outline.P[k]);
            if (R > bigR) { bigR = R; big = k; }
        }
        if (big < 0) return false;
        // 大弧从左射线走到右射线。左侧外侧是 -Nccw，右侧外侧是 +Nccw。
        double leftRay = Math.Atan2(outline.P[big].Y, outline.P[big].X);
        double rightRay = Math.Atan2(outline.P[(big + 1) % n].Y, outline.P[(big + 1) % n].X);
        int hits = 0;
        for (int k = 0; k < n; k++)
        {
            double bul = k < outline.Bulge.Count ? outline.Bulge[k] : 0;
            if (Math.Abs(bul) > 1e-9) continue;
            Pt a = outline.P[k], b = outline.P[(k + 1) % n];
            if (!Near(Dist(a, b), 605, 0.05)) continue;
            double mx = (a.X + b.X) / 2, my = (a.Y + b.Y) / 2;
            double onLeft = -DotN(mx, my, leftRay);
            double onRight = DotN(mx, my, rightRay);
            if (Near(onLeft, flange, 0.05) || Near(onRight, flange, 0.05)) hits++;
        }
        return hits == 2;
    }

    static double DotN(double x, double y, double ray)
    {
        return x * (-Math.Sin(ray)) + y * Math.Cos(ray);
    }

    static bool HasLip(Piece p, double len)
    {
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 3) continue;
            int n = s.P.Count;
            for (int i = 0; i < n; i++)
            {
                double bul = i < s.Bulge.Count ? s.Bulge[i] : 0;
                if (Math.Abs(bul) > 1e-9) continue;
                if (Near(Dist(s.P[i], s.P[(i + 1) % n]), len, 0.02)) return true;
            }
        }
        return false;
    }

    static Seg OutlineOf(Piece p)
    {
        Seg best = null; int n = 0;
        if (p == null) return null;
        foreach (Seg s in p.Segs) if (s.Kind == 3 && s.P.Count > n) { best = s; n = s.P.Count; }
        return best;
    }

    static void Bounds(Seg s, out double x0, out double y0, out double x1, out double y1)
    {
        x0 = double.MaxValue; y0 = double.MaxValue; x1 = double.MinValue; y1 = double.MinValue;
        if (s == null) return;
        s.Expand(ref x0, ref y0, ref x1, ref y1);
    }

    static double Dist(Pt a, Pt b) { return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }
    static double Hyp(Pt p) { return Math.Sqrt(p.X * p.X + p.Y * p.Y); }
    static double Norm(double a) { while (a < 0) a += 2 * Math.PI; while (a >= 2 * Math.PI) a -= 2 * Math.PI; return a; }
    static bool Near(double a, double b, double t) { return Math.Abs(a - b) <= t; }

    static void Expect(bool ok, string msg)
    {
        if (!ok) { fails++; Console.WriteLine("FAIL " + msg); }
        else Console.WriteLine("ok " + msg);
    }
}
