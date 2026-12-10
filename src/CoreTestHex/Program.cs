using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using HexFrustum;
using Sheet;

class Program
{
    static int fails;
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string dir = args.Length > 0 ? args[0] : "hex_out";
        Directory.CreateDirectory(dir);
        CheckDefault(dir);
        CheckStraight(dir);
        CheckOctagon(dir);
        CheckRibs4(dir);
        CheckHeight700();
        CheckOdd();
        CheckEarSides(dir);
        Console.WriteLine(fails == 0 ? "PASS" : "FAIL " + fails);
        Environment.Exit(fails == 0 ? 0 : 1);
    }

    static void CheckDefault(string dir)
    {
        Inputs i = new Inputs();
        Settings s = new Settings();
        Result r = Model.Build(i, s);
        Expect(r.Ok, "default " + r.Error);
        if (!r.Ok) return;
        Console.WriteLine(Model.Report(r, i));
        Expect(r.Warnings.Count == 0, "no warning on default");
        Expect(Near(r.FaceH, Math.Sqrt(690 * 690 + 75 * 75), 1e-9), "slant " + r.FaceH);
        Expect(Near(r.FaceH, 694.064118, 1e-4), "slant 694.064");
        Expect(Near(r.EarW, 100 * Math.Sin(Math.PI / 3), 1e-9), "ear " + r.EarW);
        Expect(Near(r.EarW, 86.602540, 1e-4), "ear 86.6");
        Expect(Near(r.AngleDeg, 150, 1e-9), "angle");
        Expect(Near(r.EndFlatBot, 199.880215, 1e-3), "end bot " + r.EndFlatBot);
        Expect(Near(r.EndFlatTop, 156.578945, 1e-3), "end top " + r.EndFlatTop);
        Expect(Near(r.SideFlatBot, 83.880215, 1e-3), "side bot " + r.SideFlatBot);
        Expect(Near(r.SideFlatTop, 40.578945, 1e-3), "side top " + r.SideFlatTop);
        Expect(Near(r.UseMid, 648, 1e-9), "mid");
        Expect(Near(r.TickSpan, 56, 1e-9), "tick 56");
        Expect(r.Pieces.Count == 8 && r.FullCount == 5, "8 pieces");
        Expect(r.Notes.Count == 14, "5 faces x2 + mid x2 + 2 strips x1, got " + r.Notes.Count);

        Piece face = Find(r, "整面");
        Seg outline = Outline(face);
        Expect(outline != null, "outline");
        Expect(HasLen(outline, r.EarW, 1e-4), "ear edge");
        Expect(HasLen(outline, Math.Sqrt(37), 1e-4), "ear tip");
        Expect(HasLen(outline, r.BendLen, 1e-4), "bend");
        Expect(HasLen(outline, r.EndFlatBot, 1e-3), "end flat drawn");
        Expect(HasLen(outline, r.EndFlatTop, 1e-3), "end flat top drawn");
        Expect(HasLen(outline, 126, 1e-4), "rib gap 126");
        Expect(HasLen(outline, 20, 1e-6), "rib flat 20");
        Expect(HasLen(outline, Math.Sqrt(10 * 10 + 1), 1e-4), "rib slope");
        Expect(CountGroup(r, "整面") == 5, "five full");
        Expect(SameShape(FindAll(r, "整面")), "full faces identical");
        Expect(Mirrored(outline), "full face mirror");
        Expect(EarsPerp(outline, r.BendLen, r.EarW), "both ears perpendicular");
        Expect(EarLifts(outline, r.HalfBot), "right ear lifts, not drops");

        Piece mid = Find(r, "门中");
        Seg midOut = Outline(mid);
        Expect(Near(BoxW(midOut), 648, 1e-4), "mid width " + BoxW(midOut));
        Expect(HasLen(midOut, r.FaceH, 1e-4), "mid vertical");
        Expect(CountLen(mid, 20, 1e-3) == 12, "mid rib ticks " + CountLen(mid, 20, 1e-3));
        Expect(HasLine(mid, 648, 1e-3), "cut line 648");
        Seg hole = Hole(mid);
        Expect(hole != null, "hole");
        Expect(Near(BoxW(hole), 55, 1e-6) && Near(BoxH(hole), 85, 1e-6), "hole 55x85");
        Expect(Near(CenterX(hole), 0, 1e-6), "hole centered");
        double cutY = 0, holeTop = 0, holeBot = 0;
        foreach (Seg seg in mid.Segs)
        {
            if (seg.Kind == 0 && Math.Abs(Math.Abs(seg.B.X - seg.A.X) - 648) < 1e-3) cutY = seg.A.Y;
            if (seg.Kind == 3 && seg.P.Count == 4)
            {
                holeTop = seg.P[0].Y; holeBot = seg.P[0].Y;
                foreach (Pt q in seg.P) { if (q.Y > holeTop) holeTop = q.Y; if (q.Y < holeBot) holeBot = q.Y; }
            }
        }
        Expect(Near(r.FaceH - cutY, 150, 1e-6), "cut 150 from top");
        Expect(Near(r.FaceH - holeTop, 32.5, 1e-6), "hole top margin " + (r.FaceH - holeTop));
        Expect(Near(holeBot - cutY, 32.5, 1e-6), "hole above cut");
        Expect(HasTickAt(face, 28, 1e-4) && HasTickAt(face, 166 - 28, 1e-3) && HasTickAt(face, 166 + 28, 1e-3), "taper ticks ±28");

        Piece side = Find(r, "门左");
        Seg sideOut = Outline(side);
        Expect(HasLen(sideOut, r.SideFlatBot, 1e-3), "side flat bot");
        Expect(HasLen(sideOut, r.SideFlatTop, 1e-3), "side flat top");
        Expect(HasLen(sideOut, r.FaceH, 1e-4), "side inner height");
        Expect(CountLen(side, 2, 0.02) >= 8, "side ticks ear+hem");
        Expect(HasLen(sideOut, 15, 1e-4), "side hem flat 15");
        Expect(HasLen(sideOut, Math.Sqrt(20 * 20 + 2 * 2), 1e-3), "side hem slope");
        Expect(HasLen(midOut, 10, 1e-4), "mid hem flat 10");
        Expect(HasLen(midOut, Math.Sqrt(15 * 15 + 1.6 * 1.6), 1e-3), "mid hem slope");
        Piece doorR = Find(r, "门右");
        double l0, l1, m0, m1, r0, r1;
        WorldX(side, out l0, out l1); WorldX(mid, out m0, out m1); WorldX(doorR, out r0, out r1);
        Expect(Near(m0 - l1, 3, 0.02) && Near(r0 - m1, 3, 0.02), "door gap " + (m0 - l1) + " " + (r0 - m1));
        Expect(VerticalTicksAt(side, 15, 35), "side ticks 15/35");
        Expect(VerticalTicksAt(mid, 10, 25), "mid ticks 10/25");
        Expect(Near(BottomY(side), BottomY(mid), 0.01) && Near(BottomY(doorR), BottomY(mid), 0.01),
            "door bottoms " + BottomY(side) + " " + BottomY(mid) + " " + BottomY(doorR));
        Expect(SideLabelInside(r, side, r.SideFlatTop, r.FaceH), "left strip outer label inside");
        Expect(SideLabelInside(r, doorR, r.SideFlatTop, r.FaceH), "right strip outer label inside");
        Expect(CountNotes(r, face) == 2 && CountNotes(r, mid) == 2, "full face and middle keep both corners");

        string fn = Path.Combine(dir, Model.FileName(i, r));
        Model.Save(r, s, fn);
        string dxf = File.ReadAllText(fn, Encoding.GetEncoding(936));
        Expect(dxf.Contains("AC1015"), "AC1015");
        Expect(dxf.Contains("ANSI_936"), "GBK");
        Expect(dxf.Contains("150%%d"), "angle text");
        Expect(!dxf.Contains("DBX") && !dxf.Contains("×"), "no qty / dbx");
        Expect(DxfSideTextOuter(fn), "dxf side text on outer half");
        File.WriteAllText(Path.Combine(dir, "验收.txt"), Model.Report(r, i) + Model.DiffText(r), Encoding.UTF8);
    }

    static void CheckStraight(string dir)
    {
        Inputs i = new Inputs(); i.Straight = true;
        Result r = Model.Build(i, new Settings());
        Expect(r.Ok, "straight " + r.Error);
        if (!r.Ok) return;
        Expect(Near(r.FaceH, 690, 1e-9), "tube height");
        Expect(Near(r.Run, 0, 1e-9), "no run");
        Piece tubeFace = Find(r, "整面");
        Expect(Mirrored(Outline(tubeFace)), "tube mirror");
        Expect(EarsPerp(Outline(tubeFace), r.BendLen, r.EarW), "tube ears perpendicular");
        Expect(Near(r.TickSpan, 40, 1e-9), "ticks at rib edge, span 40 not 56");
        Expect(Near(r.SideFlatBot, r.SideFlatTop, 1e-6), "rectangle sides");
        Expect(Near(r.EndFlatBot, r.EndFlatTop, 1e-6), "rectangle ends");
        Expect(r.Pieces.Count == 8, "tube pieces");
        Piece face = Find(r, "整面");
        // 直筒刻线 x 距中心 20，不是 28
        Expect(HasTickAt(face, 20, 1e-4) && !HasTickAt(face, 28, 1e-3), "tube tick ±20");
        Model.Save(r, new Settings(), Path.Combine(dir, Model.FileName(i, r)));
        Console.WriteLine(Model.Report(r, i));
    }

    static void CheckOctagon(string dir)
    {
        Inputs i = new Inputs(); i.N = 8;
        Result r = Model.Build(i, new Settings());
        Expect(r.Ok, "n8 " + r.Error);
        if (!r.Ok) return;
        Expect(r.ClampedMid, "648 does not fit an octagon face");
        Expect(r.UseMid < 648 && r.UseMid > 400, "clamped mid " + r.UseMid);
        Expect(Near(r.AngleDeg, 157.5, 1e-9), "angle 157.5");
        Expect(Near(r.EarW, 100 * Math.Sin(Math.PI / 3), 1e-9), "octagon ear still 86.6");
        Expect(HasLen(Outline(Find(r, "整面")), r.EarW, 1e-4), "octagon ear drawn");
        Expect(r.Pieces.Count == 10 && r.FullCount == 7, "7 full + 3 door");
        Expect(r.SideFlatTop >= 7.9, "top flat kept " + r.SideFlatTop);
        Model.Save(r, new Settings(), Path.Combine(dir, Model.FileName(i, r)));
        Console.WriteLine(Model.Report(r, i));
    }

    static void CheckRibs4(string dir)
    {
        Inputs i = new Inputs(); i.Ribs = 4;
        Result r = Model.Build(i, new Settings());
        Expect(r.Ok, "ribs4 " + r.Error);
        if (!r.Ok) return;
        Expect(!r.ClampedMid && Near(r.UseMid, 648, 1e-6), "4 ribs still in 648");
        Expect(Near(r.TickSpan, 56, 1e-9), "still 56");
        Piece face = Find(r, "整面");
        Expect(CountLen(face, 20, 1e-3) == 16, "4 ribs x 4 ticks, got " + CountLen(face, 20, 1e-3));
        // 中心距 166，对称：±83、±249
        Expect(HasTickAt(face, 83 + 28, 1e-3) && HasTickAt(face, 249 + 28, 1e-3), "symmetric 4");
        Model.Save(r, new Settings(), Path.Combine(dir, Model.FileName(i, r)));
        Console.WriteLine(Model.Report(r, i));
    }

    static void CheckEarSides(string dir)
    {
        double want = 100 * Math.Sin(Math.PI / 3.0);
        foreach (int n in new int[] { 4, 5, 6, 8 })
        {
            Inputs i = new Inputs(); i.N = n;
            Result r = Model.Build(i, new Settings());
            Expect(r.Ok, "n" + n + " " + r.Error);
            if (!r.Ok) continue;
            Expect(Near(r.EarW, want, 1e-9), "n" + n + " ear " + r.EarW);
            Piece face = Find(r, "整面");
            Seg outline = Outline(face);
            Expect(HasLen(outline, want, 1e-4), "n" + n + " ear drawn");
            Expect(Mirrored(outline), "n" + n + " mirror");
            Expect(EarsPerp(outline, r.BendLen, r.EarW), "n" + n + " ears perp");
            Expect(SideLabelInside(r, Find(r, "门左"), r.SideFlatTop, r.FaceH), "n" + n + " left strip label");
            Expect(SideLabelInside(r, Find(r, "门右"), r.SideFlatTop, r.FaceH), "n" + n + " right strip label");
            double ang = 180.0 - 180.0 / n;
            Expect(Near(r.AngleDeg, ang, 1e-9), "n" + n + " angle " + r.AngleDeg);
            string path = Path.Combine(dir, Model.FileName(i, r));
            Model.Save(r, new Settings(), path);
            Expect(DxfSideTextOuter(path), "dxf n" + n + " side text outer");
            Console.WriteLine("n" + n + " 耳朵宽 " + Model.Fmt(r.EarW) + "  角度 " + Model.Fmt(r.AngleDeg));
        }
        Inputs cut = new Inputs(); cut.N = 8; cut.Corner = 80;
        Result scaled = Model.Build(cut, new Settings());
        Expect(scaled.Ok, "corner 80 " + scaled.Error);
        if (scaled.Ok)
            Expect(Near(scaled.EarW, 80 * Math.Sin(Math.PI / 3.0), 1e-9), "ear follows corner cut " + scaled.EarW);
    }

    static void CheckHeight700()
    {
        Inputs i = new Inputs(); i.H = 700;
        Result r = Model.Build(i, new Settings());
        Expect(r.Ok, "h700");
        if (!r.Ok) return;
        Expect(Near(r.FaceH, 704.006392, 1e-4), "700 slant " + r.FaceH);
        Expect(Near(r.BendLen, 705.336799, 1e-4), "700 bend " + r.BendLen);
        Expect(Near(r.EndFlatBot, 199.880215, 1e-3), "x independent of H");
    }

    static void CheckOdd()
    {
        Inputs i = new Inputs(); i.N = 5;
        Result r = Model.Build(i, new Settings());
        Expect(r.Ok, "n5 " + r.Error);
        if (!r.Ok) return;
        Expect(Near(r.AngleDeg, 144, 1e-9), "pentagon angle");
        Expect(Near(r.EarW, 100 * Math.Sin(Math.PI / 3), 1e-9), "pentagon ear still 86.6");
        Expect(HasLen(Outline(Find(r, "整面")), r.EarW, 1e-4), "pentagon ear drawn");
        Expect(r.Pieces.Count == 7, "4 full + 3");
    }

    static bool HasTickAt(Piece p, double xAbs, double tol)
    {
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 0) continue;
            if (Math.Abs(s.A.X - s.B.X) > 1e-6) continue;
            double L = Math.Abs(s.A.Y - s.B.Y);
            if (Math.Abs(L - 20) > 0.05) continue;
            if (Math.Abs(Math.Abs(s.A.X) - xAbs) < tol) return true;
        }
        return false;
    }

    static bool SameShape(List<Piece> list)
    {
        if (list.Count < 2) return false;
        Piece a = list[0];
        for (int i = 1; i < list.Count; i++)
        {
            if (a.Segs.Count != list[i].Segs.Count) return false;
            for (int k = 0; k < a.Segs.Count; k++)
            {
                Seg u = a.Segs[k], v = list[i].Segs[k];
                if (u.Kind != v.Kind || u.P.Count != v.P.Count) return false;
                if (u.Kind == 3)
                    for (int t = 0; t < u.P.Count; t++)
                        if (Math.Abs(u.P[t].X - v.P[t].X) > 1e-6 || Math.Abs(u.P[t].Y - v.P[t].Y) > 1e-6) return false;
            }
        }
        return true;
    }

    static Piece Find(Result r, string g)
    {
        foreach (Piece p in r.Pieces) if (p.Group == g) return p;
        return null;
    }

    static List<Piece> FindAll(Result r, string g)
    {
        List<Piece> list = new List<Piece>();
        foreach (Piece p in r.Pieces) if (p.Group == g) list.Add(p);
        return list;
    }

    static int CountGroup(Result r, string g)
    {
        int n = 0; foreach (Piece p in r.Pieces) if (p.Group == g) n++; return n;
    }

    static Seg Outline(Piece p)
    {
        Seg best = null;
        if (p == null) return null;
        foreach (Seg s in p.Segs)
            if (s.Kind == 3 && s.P.Count > 4 && (best == null || s.P.Count > best.P.Count)) best = s;
        return best;
    }

    static Seg Hole(Piece p)
    {
        foreach (Seg s in p.Segs) if (s.Kind == 3 && s.P.Count == 4) return s;
        return null;
    }

    static double BoxW(Seg s)
    {
        double a = 1e9, b = -1e9;
        foreach (Pt p in s.P) { if (p.X < a) a = p.X; if (p.X > b) b = p.X; }
        return b - a;
    }

    static double CenterX(Seg s)
    {
        double a = 0; foreach (Pt p in s.P) a += p.X; return a / s.P.Count;
    }

    static void WorldX(Piece p, out double x0, out double x1)
    {
        x0 = double.MaxValue; x1 = double.MinValue;
        foreach (Seg s in p.Segs)
        {
            double a = double.MaxValue, b = double.MaxValue, c = double.MinValue, d = double.MinValue;
            s.Expand(ref a, ref b, ref c, ref d);
            if (a > c) continue;
            x0 = Math.Min(x0, a + p.OffX); x1 = Math.Max(x1, c + p.OffX);
        }
    }

    static void EachSeg(Piece p, Action<double, double, double, double> f)
    {
        foreach (Seg s in p.Segs)
        {
            if (s.Kind == 0) { f(s.A.X, s.A.Y, s.B.X, s.B.Y); continue; }
            if (s.Kind != 3) continue;
            int n = s.P.Count;
            for (int i = 0; i < (s.Closed ? n : n - 1); i++)
            {
                Pt a = s.P[i], b = s.P[(i + 1) % n];
                f(a.X, a.Y, b.X, b.Y);
            }
        }
    }

    static bool VerticalTicksAt(Piece p, double d1, double d2)
    {
        double edge = 0;
        bool found = false;
        EachSeg(p, delegate(double x1, double y1, double x2, double y2)
        {
            if (Math.Abs(x1 - x2) > 1e-6) return;
            if (Math.Abs(y1 - y2) < 100) return;
            if (p.Group == "门中") edge = Math.Max(edge, Math.Abs(x1));
            else edge = x1;
            found = true;
        });
        if (!found) return false;
        bool h1 = false, h2 = false;
        EachSeg(p, delegate(double x1, double y1, double x2, double y2)
        {
            if (Math.Abs(x1 - x2) > 1e-6) return;
            if (Math.Abs(Math.Abs(y1 - y2) - 2) > 0.05) return;
            double d = p.Group == "门中" ? Math.Abs(edge - Math.Abs(x1)) : Math.Abs(x1 - edge);
            if (Math.Abs(d - d1) < 0.02) h1 = true;
            if (Math.Abs(d - d2) < 0.02) h2 = true;
        });
        return h1 && h2;
    }

    static double BoxH(Seg s)
    {
        double a = 1e9, b = -1e9;
        foreach (Pt p in s.P) { if (p.Y < a) a = p.Y; if (p.Y > b) b = p.Y; }
        return b - a;
    }

    static bool HasLen(Seg s, double want, double tol)
    {
        if (s == null) return false;
        int n = s.P.Count;
        for (int i = 0; i < n; i++)
        {
            Pt a = s.P[i], b = s.P[(i + 1) % n];
            double dx = a.X - b.X, dy = a.Y - b.Y;
            if (Math.Abs(Math.Sqrt(dx * dx + dy * dy) - want) <= tol) return true;
        }
        return false;
    }

    static bool HasLine(Piece p, double want, double tol)
    {
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 0) continue;
            double dx = s.A.X - s.B.X, dy = s.A.Y - s.B.Y;
            if (Math.Abs(Math.Sqrt(dx * dx + dy * dy) - want) <= tol) return true;
        }
        return false;
    }

    static int CountLen(Piece p, double want, double tol)
    {
        int n = 0;
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 0) continue;
            double dx = s.A.X - s.B.X, dy = s.A.Y - s.B.Y;
            if (Math.Abs(Math.Sqrt(dx * dx + dy * dy) - want) <= tol) n++;
        }
        return n;
    }

    static bool Mirrored(Seg outline)
    {
        if (outline == null) return false;
        int n = outline.P.Count;
        for (int i = 0; i < n; i++)
        {
            Pt p = outline.P[i];
            bool found = false;
            for (int j = 0; j < n; j++)
            {
                Pt q = outline.P[j];
                if (Math.Abs(p.X + q.X) < 1e-4 && Math.Abs(p.Y - q.Y) < 1e-4) { found = true; break; }
            }
            if (!found) return false;
        }
        return n > 4;
    }

    static bool EarsPerp(Seg outline, double bendLen, double earW)
    {
        if (outline == null) return false;
        int n = outline.P.Count, ears = 0, ok = 0;
        for (int i = 0; i < n; i++)
        {
            Pt a = outline.P[i], b = outline.P[(i + 1) % n];
            double len = SegLen(a, b);
            if (Math.Abs(len - earW) > 1e-3) continue;
            ears++;
            double side = (a.X + b.X) / 2.0;
            bool perp = false;
            for (int j = 0; j < n; j++)
            {
                Pt c = outline.P[j], d = outline.P[(j + 1) % n];
                double bl = SegLen(c, d);
                if (Math.Abs(bl - bendLen) > 1e-3) continue;
                double bside = (c.X + d.X) / 2.0;
                if (side * bside <= 0) continue;
                double dot = (b.X - a.X) * (d.X - c.X) + (b.Y - a.Y) * (d.Y - c.Y);
                if (Math.Abs(dot) / (len * bl) < 1e-6) { perp = true; break; }
            }
            if (perp) ok++;
        }
        return ears == 4 && ok == 4;
    }

    static bool EarLifts(Seg outline, double halfBot)
    {
        bool lifted = false, dropped = false;
        int n = outline.P.Count;
        for (int i = 0; i < n; i++)
        {
            Pt p = outline.P[i];
            if (p.X > halfBot + 1 && p.Y > 4) lifted = true;
            if (p.X > 0 && p.Y < -0.05) dropped = true;
        }
        return lifted && !dropped;
    }

    static double BottomY(Piece p)
    {
        double best = double.MaxValue;
        EachSeg(p, delegate(double x1, double y1, double x2, double y2)
        {
            if (Math.Abs(y1 - y2) > 0.05) return;
            if (Math.Abs(x1 - x2) < 30) return;
            double y = (y1 + y2) / 2.0 + p.OffY;
            if (y < best) best = y;
        });
        return best;
    }

    static int CountNotes(Result r, Piece p)
    {
        double wx0, wx1;
        WorldX(p, out wx0, out wx1);
        int n = 0;
        foreach (Note note in r.Notes)
            if (note.X >= wx0 - 2 && note.X <= wx1 + 2) n++;
        return n;
    }

    static bool SideLabelInside(Result r, Piece p, double flatLen, double faceH)
    {
        if (p == null) return false;
        double wx0, wx1;
        WorldX(p, out wx0, out wx1);
        Note hit = null;
        int count = 0;
        foreach (Note note in r.Notes)
        {
            if (note.X < wx0 - 2 || note.X > wx1 + 2) continue;
            count++;
            hit = note;
        }
        if (count != 1 || hit == null) return false;
        double innerX = double.NaN;
        EachSeg(p, delegate(double ax, double ay, double bx, double by)
        {
            if (Math.Abs(ax - bx) > 1e-3) return;
            if (Math.Abs(ay - by) < 100) return;
            innerX = ax;
        });
        double tickX = double.NaN, best = 1e9;
        double target = flatLen + 35;
        EachSeg(p, delegate(double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay, len = Math.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(len - 2) > 0.05) return;
            if (Math.Max(ay, by) < faceH - 8) return;
            double hx = ay >= by ? ax : bx;
            double d = Math.Abs(Math.Abs(hx - innerX) - target);
            if (d < best) { best = d; tickX = hx; }
        });
        if (double.IsNaN(tickX)) return false;
        double local = hit.X - p.OffX;
        return Math.Abs(local - tickX) > 1 && Math.Abs(local - tickX) < 6;
    }

    /// <summary>从 DXF 读侧条角度字插入点，以及它到耳根上口短刻线的距离。</summary>
    static bool DxfSideTextOuter(string path)
    {
        string[] lines = File.ReadAllLines(path, Encoding.GetEncoding(936));
        List<double[]> boxes = new List<double[]>();
        List<double> texts = new List<double>();
        List<double[]> ticks = new List<double[]>();
        for (int i = 0; i + 1 < lines.Length; i++)
        {
            if (lines[i].Trim() != "0") continue;
            string kind = lines[i + 1].Trim();
            if (kind != "LWPOLYLINE" && kind != "TEXT" && kind != "LINE") continue;
            double minX = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            double x1 = double.NaN, y1 = double.NaN, x2 = double.NaN, y2 = double.NaN, tx = double.NaN;
            string val = "";
            for (int j = i + 2; j + 1 < lines.Length; j += 2)
            {
                if (lines[j].Trim() == "0") break;
                string code = lines[j].Trim(), v = lines[j + 1].Trim();
                double num;
                bool got = double.TryParse(v, NumberStyles.Float, IC, out num);
                if (kind == "LWPOLYLINE" && code == "10" && got) { if (num < minX) minX = num; if (num > maxX) maxX = num; }
                if (kind == "LWPOLYLINE" && code == "20" && got) { if (num > maxY) maxY = num; }
                if (kind == "LINE" && got)
                {
                    if (code == "10") x1 = num; else if (code == "20") y1 = num;
                    else if (code == "11") x2 = num; else if (code == "21") y2 = num;
                }
                if (kind == "TEXT" && code == "10" && got) tx = num;
                if (kind == "TEXT" && code == "1") val = v;
            }
            if (kind == "LWPOLYLINE" && maxX > minX && maxX - minX > 80 && maxX - minX < 630)
                boxes.Add(new double[] { minX, maxX, maxY });
            if (kind == "TEXT" && val.IndexOf("%%d") >= 0 && !double.IsNaN(tx)) texts.Add(tx);
            if (kind == "LINE" && !double.IsNaN(x1) && !double.IsNaN(x2))
            {
                double len = Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
                if (Math.Abs(len - 2) < 0.08)
                    ticks.Add(new double[] { y1 >= y2 ? x1 : x2, Math.Max(y1, y2) });
            }
        }
        if (boxes.Count < 2) { Console.WriteLine("dxf side boxes " + boxes.Count); return false; }
        boxes.Sort(delegate(double[] a, double[] b) { return a[0].CompareTo(b[0]); });
        bool ok = true;
        string[] name = { "左条", "右条" };
        double[][] pair = { boxes[0], boxes[boxes.Count - 1] };
        for (int s = 0; s < 2; s++)
        {
            double[] box = pair[s];
            bool left = s == 0;
            double inner = left ? box[1] : box[0];
            double textX = double.NaN;
            foreach (double t in texts)
                if (t > box[0] - 1 && t < box[1] + 1) textX = t;
            double tickX = double.NaN, best = 1e9;
            foreach (double[] tk in ticks)
            {
                if (tk[0] < box[0] - 1 || tk[0] > box[1] + 1) continue;
                if (tk[1] < box[2] - 40) continue;
                double distEdge = Math.Abs(tk[0] - inner);
                if (distEdge < 40) continue;
                if (distEdge < best) { best = distEdge; tickX = tk[0]; }
            }
            double d = Math.Abs(textX - tickX);
            Console.WriteLine(name[s] + " 轮廓 " + box[0].ToString("0.0") + ".." + box[1].ToString("0.0")
                + "  刻线 x=" + tickX.ToString("0.00") + "  字 x=" + textX.ToString("0.00")
                + "  距离 " + d.ToString("0.00"));
            if (double.IsNaN(textX) || double.IsNaN(tickX) || d < 1 || d > 6) ok = false;
        }
        return ok;
    }

    static double SegLen(Pt a, Pt b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    static bool SamePt(Pt a, Pt b)
    {
        return Math.Abs(a.X - b.X) < 1e-4 && Math.Abs(a.Y - b.Y) < 1e-4;
    }

    static bool Near(double a, double b, double tol) { return Math.Abs(a - b) <= tol; }

    static void Expect(bool ok, string msg)
    {
        if (ok) return;
        fails++;
        Console.WriteLine("FAIL " + msg);
    }
}
