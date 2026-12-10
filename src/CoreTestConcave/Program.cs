using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ConcaveHex;
using Sheet;

class Program
{
    static int fails;

    static void Main()
    {
        Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        string err;
        Expect(Model.GeometryAgrees(out err), "corner steps agree " + err);

        Inputs sample = new Inputs();
        Settings s = new Settings();
        Result r = Model.Build(sample, s);
        Expect(r.Ok, "sample ok " + r.Error);
        Expect(r.N == 6 && r.PlateCount == 6 && r.DoorPlates == 1, "six plates one door");
        Expect(r.Strips == 4 && r.Pieces.Count == 11, "11 pieces " + r.Pieces.Count);
        Expect(Near(r.Diag, 1800, 1e-9), "diag");
        Expect(Near(r.Flat, 1602.1457268119896, 1e-6), "flat " + r.Flat);
        Expect(Near(r.Chord, 825.0022000322675, 1e-6), "chord " + r.Chord);
        Expect(Near(r.ArcR, 1726.571575145204, 1e-6), "arcR " + r.ArcR);
        Expect(Near(r.ArcLen, 833.0593898025149, 1e-6), "arc " + r.ArcLen);
        Expect(Near(r.PanelW, r.ArcLen + 106.6, 1e-9), "width = arc + 106.6");
        Expect(Near(r.PanelW, 939.659389802515, 1e-6), "width " + r.PanelW);
        Expect(Near(r.Height, 680, 1e-9), "height");
        Expect(Near(r.DoorMarginY, 90, 1e-9), "vertical margin 90");
        Expect(Near(r.CutW, 400.1097 - 70, 1e-9), "cut width");

        Piece door = Find(r, "开门大板");
        Piece plain = Find(r, "大板");
        Expect(door != null && plain != null, "both plates");
        Expect(CountLayer(plain, "1") == 1, "plain outline");
        Expect(CountKind(plain, 0) == 12, "12 ticks " + CountKind(plain, 0));
        Expect(TicksAt(plain, 33.3, 43.3, 53.3, r.PanelW), "tick positions");
        Expect(TickLen(plain, 4), "tick length 4");
        Expect(OutlineSize(plain, r.PanelW, 680, 6, 20), "outline seam");
        Expect(CountKind(door, 0) == 13, "door ticks plus rib " + CountKind(door, 0));
        Expect(HasRib(door, r), "rib at 35");
        Expect(HasCut(door, r), "door cut");
        Expect(HasCtrl(door, r), "controller");

        Piece panel = Find(r, "门板");
        Expect(panel != null, "door panel");
        Expect(CountKind(panel, 0) == 8, "panel ticks " + CountKind(panel, 0));
        Expect(PanelTicks(panel), "panel 10/25");

        int strips = 0;
        foreach (Piece p in r.Pieces) if (p.Group == "弯条") strips++;
        Expect(strips == 4, "four strips");
        Expect(StripArc(r, "弯条-门洞上", 400, r.ArcR, 35, 15), "F1");
        Expect(StripArc(r, "弯条-门洞下", 400, r.ArcR, 35, 15), "F1 lower");
        Expect(StripArc(r, "弯条-门板上", 395, r.ArcR, 25, 10), "F2");
        Expect(StripArc(r, "弯条-门板下", 395, r.ArcR, 25, 10), "F2 lower");

        Inputs back = new Inputs();
        back.UseDiag = false;
        back.Flat = r.Flat;
        Result backR = Model.Build(back, s);
        Expect(backR.Ok && Near(backR.Diag, 1800, 1e-6), "flat drives diag " + backR.Diag);
        Expect(Near(backR.PanelW, r.PanelW, 1e-6), "same width");

        Inputs n8 = new Inputs();
        n8.N = 8;
        Result e = Model.Build(n8, s);
        Expect(e.Ok, "n8 " + e.Error);
        Expect(e.PlateCount == 8 && e.DoorPlates == 1 && e.Pieces.Count == 13, "eight plates");
        Expect(Near(e.Chord, 608.8222107416842, 1e-6), "n8 chord " + e.Chord);
        Expect(Near(e.ArcLen, 619.7139044033541, 1e-6), "n8 arc " + e.ArcLen);
        Expect(Near(e.PanelW, e.ArcLen + 106.6, 1e-9), "n8 width");
        Expect(Near(e.Flat, 1696.123543763133, 1e-6), "n8 flat " + e.Flat);
        Expect(e.DoorMarginX > e.CtrlGap + e.CtrlW, "n8 controller fits");

        Inputs n5 = new Inputs();
        n5.N = 5;
        Result odd = Model.Build(n5, s);
        Expect(odd.Ok && odd.Odd && odd.PlateCount == 5 && odd.DoorPlates == 1, "odd still one door");

        Inputs tiny = new Inputs();
        tiny.Diag = 200;
        Result bad = Model.Build(tiny, s);
        Expect(!bad.Ok, "too small rejected");

        string dir = Path.Combine(Path.GetTempPath(), "concave-hex-test");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "sample.dxf");
        Model.Save(r, s, path);
        string dxf = File.ReadAllText(path, Encoding.GetEncoding(936));
        Expect(dxf.Contains("AC1015"), "AC1015");
        Expect(dxf.Contains("ANSI_936"), "gbk");
        Expect(dxf.Contains("\r\n2\r\n2\r\n"), "layer 2");
        Console.WriteLine(fails == 0 ? "PASS" : "FAIL " + fails);
        Environment.Exit(fails == 0 ? 0 : 1);
    }

    static Piece Find(Result r, string group)
    {
        foreach (Piece p in r.Pieces) if (p.Group == group) return p;
        return null;
    }

    static int CountLayer(Piece p, string layer)
    {
        int n = 0;
        foreach (Seg s in p.Segs) if (s.Layer == layer && s.Kind == 3) n++;
        return n;
    }

    static int CountKind(Piece p, int kind)
    {
        int n = 0;
        foreach (Seg s in p.Segs) if (s.Kind == kind) n++;
        return n;
    }

    static bool TicksAt(Piece p, double a, double b, double c, double w)
    {
        double[] need = new double[] { a, b, c, w - a, w - b, w - c };
        foreach (double x in need)
        {
            int hit = 0;
            foreach (Seg s in p.Segs)
            {
                if (s.Kind != 0) continue;
                if (Near(s.A.X, x, 1e-6) && Near(s.B.X, x, 1e-6)) hit++;
            }
            if (hit != 2) return false;
        }
        return true;
    }

    static bool TickLen(Piece p, double len)
    {
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 0 || s.Layer != "1") continue;
            double dy = Math.Abs(s.B.Y - s.A.Y);
            if (!Near(dy, len, 1e-9)) return false;
        }
        return true;
    }

    static bool OutlineSize(Piece p, double w, double h, double hem, double notch)
    {
        Seg poly = null;
        foreach (Seg s in p.Segs) if (s.Kind == 3 && s.Closed) { poly = s; break; }
        if (poly == null || poly.P.Count != 12) return false;
        double minX = 1e9, maxX = -1e9, minY = 1e9, maxY = -1e9;
        foreach (Pt q in poly.P)
        {
            if (q.X < minX) minX = q.X; if (q.X > maxX) maxX = q.X;
            if (q.Y < minY) minY = q.Y; if (q.Y > maxY) maxY = q.Y;
        }
        if (!Near(maxX - minX, w + 2 * hem, 1e-6)) return false;
        if (!Near(maxY - minY, h, 1e-6)) return false;
        bool outer = false;
        foreach (Pt q in poly.P)
            if (Near(q.X, -hem, 1e-6) && Near(q.Y, notch, 1e-6)) outer = true;
        return outer;
    }

    static bool HasRib(Piece p, Result r)
    {
        double x1 = r.DoorMarginX + r.DoorW;
        double x = x1 - r.RibBend;
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 0 || s.Layer != "2") continue;
            if (Near(s.A.X, x, 1e-6) && Near(s.B.X, x, 1e-6) && Near(Math.Abs(s.B.Y - s.A.Y), r.DoorH, 1e-6))
                return true;
        }
        return false;
    }

    static bool HasCut(Piece p, Result r)
    {
        double x0 = r.DoorMarginX;
        double cutR = x0 + r.CutW;
        double y0 = r.DoorMarginY;
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 3 || !s.Closed || s.P.Count != 4) continue;
            bool left = false, right = false, tall = false;
            foreach (Pt q in s.P)
            {
                if (Near(q.X, x0, 1e-6)) left = true;
                if (Near(q.X, cutR, 1e-6)) right = true;
                if (Near(q.Y, y0, 1e-6) || Near(q.Y, y0 + r.DoorH, 1e-6)) tall = true;
            }
            if (left && right && tall) return true;
        }
        return false;
    }

    static bool HasCtrl(Piece p, Result r)
    {
        double x0 = r.DoorMarginX + r.DoorW + r.CtrlGap;
        double y1 = r.DoorMarginY + r.DoorH;
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 3 || !s.Closed || s.P.Count != 4) continue;
            double minX = 1e9, maxX = -1e9, minY = 1e9, maxY = -1e9;
            foreach (Pt q in s.P)
            {
                if (q.X < minX) minX = q.X; if (q.X > maxX) maxX = q.X;
                if (q.Y < minY) minY = q.Y; if (q.Y > maxY) maxY = q.Y;
            }
            if (Near(minX, x0, 1e-6) && Near(maxX - minX, 88, 1e-6) && Near(maxY - minY, 55, 1e-6) && Near(maxY, y1, 1e-6))
                return true;
        }
        return false;
    }

    static bool PanelTicks(Piece p)
    {
        int n = 0;
        foreach (Seg s in p.Segs)
        {
            if (s.Kind != 0) continue;
            double x = s.A.X;
            bool side = Near(x, 10, 1e-6) || Near(x, 25, 1e-6) || Near(x, 445.1097 - 10, 1e-6) || Near(x, 445.1097 - 25, 1e-6);
            if (!side) return false;
            if (!Near(Math.Abs(s.B.Y - s.A.Y), 20, 1e-6)) return false;
            n++;
        }
        return n == 8;
    }

    static bool StripArc(Result r, string name, double arcLen, double radius, double nominal, double step)
    {
        Piece p = null;
        foreach (Piece q in r.Pieces) if (q.Name == name) p = q;
        if (p == null || p.Segs.Count != 1 || p.Segs[0].Kind != 3) return false;
        Seg s = p.Segs[0];
        if (s.P.Count != 8 || !s.Closed) return false;
        double bul = s.Bulge[0];
        double dx = s.P[1].X - s.P[0].X, dy = s.P[1].Y - s.P[0].Y;
        double chord = Math.Sqrt(dx * dx + dy * dy);
        double theta = 4 * Math.Atan(Math.Abs(bul));
        double rr = chord * (1 + bul * bul) / (4 * Math.Abs(bul));
        double len = rr * theta;
        if (!Near(len, arcLen, 1e-4)) return false;
        if (!Near(rr, radius, 1e-4)) return false;
        if (!(bul < 0)) return false;
        double mx, my;
        Model.BulgeMid(s.P[0], s.P[1], bul, out mx, out my);
        if (!(my > 0.5)) return false;
        double sag = rr * (1 - Math.Cos(theta / 2));
        double endGap = nominal + sag;
        if (!Near(s.P[4].Y, -endGap, 1e-4)) return false;
        if (!Near(s.P[5].X, step, 1e-6)) return false;
        if (!Near(s.P[3].X, chord - step, 1e-4)) return false;
        return true;
    }

    static bool Near(double a, double b, double tol) { return Math.Abs(a - b) < tol; }

    static void Expect(bool ok, string name)
    {
        if (ok) return;
        fails++;
        Console.WriteLine("FAIL " + name);
    }
}
