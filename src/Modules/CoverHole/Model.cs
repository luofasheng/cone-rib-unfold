using System;
using System.Collections.Generic;
using System.Globalization;
using Sheet;

namespace Cover
{
    /// <summary>固定值，默认按样板 26-11-22 实测。F2 里改，写在 CoverHole.ini。</summary>
    public class Settings
    {
        public double edgeOffset = 25;       // 成品外偏，凸边内圈 = 外尺 − 2×此值
        public double flange = 143;          // 展开折边（缺口链合计，不等于就按比例缩放到这个值）
        public double notch9 = 9, notch13 = 13, notch58 = 58, notch24 = 24, notch39 = 39;
        public double notchExtra = 0.8;      // 只加在横边（上下边）一侧
        public double tickShort = 1, tickDiag = 1.414213562, tickLong = 1.8, tickL = 5;
        public double panelTrim = 10;        // 花孔板长 = 边长 − 10
        public double panelH = 150;
        public double slotPitch = 19.9829;   // 样板长孔列距（不是整数 20）
        public double slotW = 8, slotLen = 40;
        public double slotY1 = 60, slotY2 = 114.45;
        public double endSlotLen = 26, endSlotWid = 7.9, endSlotFromEnd = 23.7679;
        public double endSlotY1 = 93.151, endSlotY2 = 135.5695;
        public double logoW = 416.84, logoH = 116.4;
        public double smallHoleLen = 17.8, smallHoleMargin = 32;
        public double screwInset = 95;       // 两孔时离花孔板两端
        public double screwPitch = 550;      // 边长超过 screwThreeEdge 时，中心左右各隔这么远
        public double screwTwoMin = 550;     // 花孔板短于这个值：只开正中 1 孔
        public double screwThreeEdge = 1500; // 内边长超过这个值：3 孔
        public double screwY = 20;
        public double screwSlotW = 4, screwSlotLen = 6.5;
        public double screwRoundD = 4;
        public double coverHoleD = 3.5;
        public double coverHoleFromInner = 19.5;
        public double midW = 120, midH = 81.333;
        public double midSlotLen = 55.29, midSlotPitch = 20;
        public double midSlotN = 4, midSideX = 12.5, midSideLen = 24, midSideDy = 21.1135;
        public double smallW = 100, smallH = 80;
        public double smallX = 19.737, smallY1 = 21.948, smallY2 = 60.175, smallSlotLen = 24;
        public double gap = 60, groupGap = 120;
        public bool tickOn = true, textOn = false, logoInDxf = false;

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public static string[] Keys = {
            "edgeOffset","flange","notch9","notch13","notch58","notch24","notch39","notchExtra",
            "tickShort","tickDiag","tickLong","tickL","panelTrim","panelH","slotPitch","slotW","slotLen",
            "slotY1","slotY2","endSlotLen","endSlotWid","endSlotFromEnd","endSlotY1","endSlotY2",
            "logoW","logoH","smallHoleLen","smallHoleMargin","screwInset","screwPitch","screwTwoMin",
            "screwThreeEdge","screwY","screwSlotW","screwSlotLen","screwRoundD","coverHoleD","coverHoleFromInner",
            "midW","midH","midSlotLen","midSlotPitch","midSlotN","midSideX","midSideLen","midSideDy",
            "smallW","smallH","smallX","smallY1","smallY2","smallSlotLen","gap","groupGap" };

        public double Get(string k) { return (double)typeof(Settings).GetField(k).GetValue(this); }
        public void Set(string k, double v) { typeof(Settings).GetField(k).SetValue(this, v); }
    }

    public class Inputs
    {
        public bool LShape;
        public double W = 800, H = 800;
        // L 的成品外轮廓六边：底、右、台阶横、台阶竖、上左、左
        public double Ob = 1280, Or = 560, Osh = 630, Osv = 290, Otl = 650, Ol = 850;
        public bool RoundScrew;
        public Inputs Clone() { return (Inputs)MemberwiseClone(); }
    }

    public class Result
    {
        public bool Ok;
        public string Error = "";
        public List<string> Warnings = new List<string>();
        public List<Piece> Pieces = new List<Piece>();
        public List<Pt> PlanOut = new List<Pt>();
        public List<Pt> PlanIn = new List<Pt>();
        public int Holes, Panels, Corners;
        public double CoverW, CoverH;
        public string Summary = "";
    }

    /// <summary>一条内边：花孔板按边长做，螺丝孔落在盖板翻边或独立边条上。</summary>
    class Edge
    {
        public string Name;
        public double Length;
        public bool OnStrip;
        public Pt O, Dir, Out; // 内边起点、沿边单位向量、朝翻边外侧
    }

    public static class Model
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        public static string Fmt(double v) { return v.ToString("0.##", IC); }
        public const string Mark = "MARK";

        public static Result Build(Inputs inp, Settings s)
        {
            Result r = new Result();
            if (s == null) s = new Settings();
            double span = s.notch9 + s.notch13 + s.notch58 + s.notch24 + s.notch39;
            double k = Math.Abs(span) < 1e-9 ? 1 : s.flange / span;
            double n9 = s.notch9 * k, n13 = s.notch13 * k, n58 = s.notch58 * k, n24 = s.notch24 * k, n39 = s.notch39 * k;
            double F = n9 + n13 + n58 + n24 + n39;
            double ex = s.notchExtra;
            if (Math.Abs(k - 1) > 1e-6)
                r.Warnings.Add("折边 " + Fmt(s.flange) + " 和缺口链合计 " + Fmt(span) + " 不一致，缺口已按比例缩放到折边宽。");
            if (s.edgeOffset < 0 || F < 20 || s.panelH < 20)
            { r.Error = "外偏、折边或花孔板高度不合法"; return r; }

            double hInset = F - n24 + n13 + ex;
            double vInset = F - n24 + n13;
            Notch N = new Notch(n9, n13, n58, n24, n39, ex, F, hInset, vInset, s);

            List<Edge> edges = new List<Edge>();
            Piece cover = new Piece();
            cover.Group = "盖板";
            cover.Name = "盖板";
            List<Piece> strips = new List<Piece>();

            if (!inp.LShape)
            {
                double iW = inp.W - 2 * s.edgeOffset, iH = inp.H - 2 * s.edgeOffset;
                if (iW < 30 || iH < 30) { r.Error = "外尺寸太小，内圈不足（外尺要大于两侧外偏）"; return r; }
                double Uw = iW + 2 * F, Uh = iH + 2 * F;
                RectOutline(cover, N, Uw, Uh);
                cover.W = Uw; cover.H = Uh;
                cover.Name = "盖板 " + Fmt(Uw) + "×" + Fmt(Uh);
                r.CoverW = Uw; r.CoverH = Uh;
                r.Corners = 4;
                Pt o = new Pt(1, 0), up = new Pt(0, 1);
                edges.Add(EdgeAt("下", iW, false, new Pt(F, F), o, new Pt(0, -1)));
                edges.Add(EdgeAt("右", iH, false, new Pt(F + iW, F), up, new Pt(1, 0)));
                edges.Add(EdgeAt("上", iW, false, new Pt(F, F + iH), o, new Pt(0, 1)));
                edges.Add(EdgeAt("左", iH, false, new Pt(F, F), up, new Pt(-1, 0)));
                PlanRect(r, inp.W, inp.H, s.edgeOffset);
            }
            else
            {
                double off = s.edgeOffset;
                double B = inp.Ob - 2 * off, Rg = inp.Or - 2 * off, SH = inp.Osh, SV = inp.Osv, TL = inp.Otl - 2 * off, Lf = inp.Ol - 2 * off;
                if (B < 30 || Rg < 30 || SH < 30 || SV < 30 || TL < 30 || Lf < 30)
                { r.Error = "L 形有一边太短"; return r; }
                if (Math.Abs((TL + SH) - B) > 0.5)
                { r.Error = "L 形对不上：上左内圈 " + Fmt(TL) + " + 台阶横 " + Fmt(SH) + " 应等于底内圈 " + Fmt(B) + "（凸边内圈 = 外尺 − " + Fmt(2 * off) + "，台阶两边外尺=内尺）"; return r; }
                if (Math.Abs((Lf - SV) - Rg) > 0.5)
                { r.Error = "L 形对不上：左内圈 " + Fmt(Lf) + " − 台阶竖 " + Fmt(SV) + " 应等于右内圈 " + Fmt(Rg); return r; }
                double Uw = B + 2 * F, Uh = Lf + 2 * F;
                double xStep = F + TL, yStep = F + Rg, xR = F + B, yT = F + Lf;
                LOutline(cover, N, Uw, Uh, xStep, yStep, xR, yT);
                cover.W = Uw; cover.H = Uh;
                cover.Name = "盖板 " + Fmt(Uw) + "×" + Fmt(Uh);
                r.CoverW = Uw; r.CoverH = Uh;
                r.Corners = 6;
                Pt o = new Pt(1, 0), up = new Pt(0, 1);
                edges.Add(EdgeAt("底", B, false, new Pt(F, F), o, new Pt(0, -1)));
                edges.Add(EdgeAt("右", Rg, false, new Pt(xR, F), up, new Pt(1, 0)));
                edges.Add(EdgeAt("台阶横", SH, true, new Pt(xStep, yStep), o, new Pt(0, 1)));
                edges.Add(EdgeAt("台阶竖", SV, true, new Pt(xStep, yStep), up, new Pt(1, 0)));
                edges.Add(EdgeAt("上左", TL, false, new Pt(F, yT), o, new Pt(0, 1)));
                edges.Add(EdgeAt("左", Lf, false, new Pt(F, F), up, new Pt(-1, 0)));
                // 和下面边的顺序一致：先台阶横，再台阶竖
                strips.Add(MakeStrip(SH, false, "边条-台阶横", N, s));
                strips.Add(MakeStrip(SV, true, "边条-台阶竖", N, s));
                PlanL(r, B, Rg, TL, Lf, off);
            }

            r.Pieces.Add(cover);
            foreach (Piece st in strips) r.Pieces.Add(st);
            int si = 0;
            foreach (Edge e in edges)
            {
                double P = e.Length - s.panelTrim;
                if (P < s.slotW * 2) { r.Error = "「" + e.Name + "」边太短，做不出花孔板"; return r; }
                List<double> stations = Stations(e.Length, P, s);
                if (stations.Count == 1)
                    r.Warnings.Add("「" + e.Name + "」边长 " + Fmt(e.Length) + "，花孔板 " + Fmt(P) + " 短于 " + Fmt(s.screwTwoMin) + "，螺丝孔只开在正中 1 个。");
                else if (e.Length > s.screwThreeEdge)
                    r.Warnings.Add("「" + e.Name + "」边长 " + Fmt(e.Length) + " 超过 " + Fmt(s.screwThreeEdge) + "，螺丝孔 3 个（中心 ±" + Fmt(s.screwPitch) + "）。");
                double rad = s.coverHoleD / 2.0;
                double halfTrim = s.panelTrim / 2.0;
                Piece host = e.OnStrip ? strips[si++] : cover;
                foreach (double stn in stations)
                {
                    double along = stn + halfTrim;
                    if (e.OnStrip) StripHole(host, e.Length, along, s.coverHoleFromInner, rad, e.Name != "台阶横");
                    else
                    {
                        double x = e.O.X + e.Dir.X * along + e.Out.X * s.coverHoleFromInner;
                        double y = e.O.Y + e.Dir.Y * along + e.Out.Y * s.coverHoleFromInner;
                        cover.Circle(x, y, rad, "1");
                    }
                    r.Holes++;
                }
                Piece panel = MakePanel(e.Name, P, stations, inp.RoundScrew, s, r.Warnings);
                r.Pieces.Add(panel);
                r.Panels++;
            }
            for (int c = 0; c < r.Corners; c++)
            {
                r.Pieces.Add(MakeMid(s, c + 1));
                r.Pieces.Add(MakeSmall(s, c + 1));
            }
            Place(r.Pieces, s);
            r.Ok = true;
            r.Summary = "展开 " + Fmt(r.CoverW) + "×" + Fmt(r.CoverH)
                + "　花孔板 " + r.Panels + "　中孔板 " + r.Corners + "　小孔板 " + r.Corners
                + "　φ" + Fmt(s.coverHoleD) + " 共 " + r.Holes;
            return r;
        }

        static Edge EdgeAt(string name, double len, bool strip, Pt o, Pt dir, Pt outward)
        {
            Edge e = new Edge();
            e.Name = name; e.Length = len; e.OnStrip = strip; e.O = o; e.Dir = dir; e.Out = outward;
            return e;
        }

        /// <summary>花孔板上的螺丝孔，距离是从板的左端量。盖板孔再加板端缩进的一半，就和它对上。</summary>
        static List<double> Stations(double edge, double panel, Settings s)
        {
            List<double> st = new List<double>();
            if (edge > s.screwThreeEdge + 1e-9)
            {
                double mid = panel / 2.0;
                st.Add(mid - s.screwPitch); st.Add(mid); st.Add(mid + s.screwPitch);
            }
            else if (panel < s.screwTwoMin - 1e-9)
                st.Add(panel / 2.0);
            else
            { st.Add(s.screwInset); st.Add(panel - s.screwInset); }
            for (int i = st.Count - 1; i >= 0; i--)
                if (st[i] < s.screwSlotW || st[i] > panel - s.screwSlotW) st.RemoveAt(i);
            return st;
        }

        static void StripHole(Piece strip, double edgeLen, double along, double fromInner, double rad, bool vertical)
        {
            // 竖条：内边在 x=0、y 从 0 到边长。横条是它转置，内边在 y=0。
            if (vertical) strip.Circle(fromInner, along, rad, "1");
            else strip.Circle(along, fromInner, rad, "1");
        }

        class Notch
        {
            public double n9, n13, n58, n24, n39, ex, F, hInset, vInset;
            public Settings S;
            public List<Pt> Pts;
            public Notch(double a, double b, double c, double d, double e, double extra, double flange, double hi, double vi, Settings s)
            {
                n9 = a; n13 = b; n58 = c; n24 = d; n39 = e; ex = extra; F = flange; hInset = hi; vInset = vi; S = s;
                double v0 = vi;
                Pts = new List<Pt>();
                Pts.Add(new Pt(0, v0));
                Pts.Add(new Pt(n9, v0));
                Pts.Add(new Pt(n9 + n13, v0 - n13));
                Pts.Add(new Pt(n9 + n13 + n58, v0 - n13));
                Pts.Add(new Pt(n9 + n13 + n58 + n24, v0 - n13 + n24));
                Pts.Add(new Pt(F, F));
                Pts.Add(new Pt(F, F - n39));
                Pts.Add(new Pt(F - n24, F - n39 - n24));
                Pts.Add(new Pt(F - n24, F - n39 - n24 - n58));
                Pts.Add(new Pt(F - n24 + n13, n9));
                Pts.Add(new Pt(F - n24 + n13 + ex, n9));
                Pts.Add(new Pt(hi, 0));
            }
        }

        static void AddPt(List<Pt> pts, double x, double y)
        {
            if (pts.Count > 0)
            {
                Pt q = pts[pts.Count - 1];
                if (Math.Abs(q.X - x) < 1e-6 && Math.Abs(q.Y - y) < 1e-6) return;
            }
            pts.Add(new Pt(x, y));
        }

        static Pt Map(double u, double v, int c, double Uw, double Uh)
        {
            if (c == 0) return new Pt(u, v);
            if (c == 1) return new Pt(Uw - u, v);
            if (c == 2) return new Pt(Uw - u, Uh - v);
            return new Pt(u, Uh - v);
        }

        static void MapDir(double du, double dv, int c, out double x, out double y)
        {
            if (c == 0) { x = du; y = dv; }
            else if (c == 1) { x = -du; y = dv; }
            else if (c == 2) { x = -du; y = -dv; }
            else { x = du; y = -dv; }
        }

        static void AddNotch(List<Pt> dst, Piece piece, Notch N, int corner, bool reverse, double Uw, double Uh)
        {
            int n = N.Pts.Count;
            if (!reverse) { for (int i = 0; i < n; i++) { Pt m = Map(N.Pts[i].X, N.Pts[i].Y, corner, Uw, Uh); AddPt(dst, m.X, m.Y); } }
            else { for (int i = n - 1; i >= 0; i--) { Pt m = Map(N.Pts[i].X, N.Pts[i].Y, corner, Uw, Uh); AddPt(dst, m.X, m.Y); } }
            if (!N.S.tickOn) return;
            int[] vi = { 1, 2, 3, 4 }, hi = { 6, 7, 8, 9 };
            double[] vl = { N.S.tickShort, N.S.tickDiag, N.S.tickDiag, N.S.tickShort };
            double[] hl = { N.S.tickShort, N.S.tickDiag, N.S.tickDiag, N.S.tickLong };
            for (int k = 0; k < 4; k++) Tick(piece, N, corner, Uw, Uh, vi[k], 0, 1, vl[k]);
            for (int k = 0; k < 4; k++) Tick(piece, N, corner, Uw, Uh, hi[k], 1, 0, hl[k]);
            Pt inn = Map(N.Pts[5].X, N.Pts[5].Y, corner, Uw, Uh);
            double dx, dy;
            MapDir(N.S.tickL, 0, corner, out dx, out dy);
            piece.Line(inn.X, inn.Y, inn.X + dx, inn.Y + dy, Mark);
            MapDir(0, N.S.tickL, corner, out dx, out dy);
            piece.Line(inn.X, inn.Y, inn.X + dx, inn.Y + dy, Mark);
        }

        static void Tick(Piece piece, Notch N, int corner, double Uw, double Uh, int idx, double du, double dv, double len)
        {
            Pt p = Map(N.Pts[idx].X, N.Pts[idx].Y, corner, Uw, Uh);
            double x, y; MapDir(du * len, dv * len, corner, out x, out y);
            piece.Line(p.X, p.Y, p.X + x, p.Y + y, Mark);
        }

        static void RectOutline(Piece piece, Notch N, double Uw, double Uh)
        {
            List<Pt> pts = new List<Pt>();
            AddPt(pts, N.hInset, 0); AddPt(pts, Uw - N.hInset, 0);
            AddNotch(pts, piece, N, 1, true, Uw, Uh);
            AddPt(pts, Uw, N.vInset); AddPt(pts, Uw, Uh - N.vInset);
            AddNotch(pts, piece, N, 2, false, Uw, Uh);
            AddPt(pts, Uw - N.hInset, Uh); AddPt(pts, N.hInset, Uh);
            AddNotch(pts, piece, N, 3, true, Uw, Uh);
            AddPt(pts, 0, Uh - N.vInset); AddPt(pts, 0, N.vInset);
            AddNotch(pts, piece, N, 0, false, Uw, Uh);
            ClosePoly(piece, pts, "0");
        }

        static void ClosePoly(Piece piece, List<Pt> pts, string layer)
        {
            if (pts.Count > 2)
            {
                Pt a = pts[0], b = pts[pts.Count - 1];
                if (Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6) pts.RemoveAt(pts.Count - 1);
            }
            piece.Poly(pts, true, layer);
        }

        static void LOutline(Piece piece, Notch N, double Uw, double Uh, double xStep, double yStep, double xR, double yT)
        {
            List<Pt> pts = new List<Pt>();
            double rise = N.n24 - N.n13;
            double dx0 = N.n24 - N.n13 - N.ex;
            AddPt(pts, N.hInset, 0); AddPt(pts, Uw - N.hInset, 0);
            AddNotch(pts, piece, N, 1, true, Uw, Uh);
            AddPt(pts, Uw, N.vInset); AddPt(pts, Uw, yStep + rise);
            // 右边半缺口（没有 0.8），39 并进台阶横边
            AddPt(pts, Uw - N.n9, yStep + rise);
            AddPt(pts, Uw - N.n9 - N.n13, yStep + N.n24);
            AddPt(pts, Uw - N.n9 - N.n13 - N.n58, yStep + N.n24);
            AddPt(pts, xR + N.n39, yStep);
            AddPt(pts, xStep, yStep);
            AddPt(pts, xStep, yT);
            // 上左横边的半缺口（有 0.8）
            AddPt(pts, xStep, Uh - (N.n9 + N.n13 + N.n58 + N.n24));
            AddPt(pts, xStep + N.n24, Uh - (N.n9 + N.n13 + N.n58));
            AddPt(pts, xStep + N.n24, Uh - (N.n9 + N.n13));
            AddPt(pts, xStep + dx0 + N.ex, Uh - N.n9);
            AddPt(pts, xStep + dx0, Uh - N.n9);
            AddPt(pts, xStep + dx0, Uh);
            AddPt(pts, N.hInset, Uh);
            AddNotch(pts, piece, N, 3, true, Uw, Uh);
            AddPt(pts, 0, Uh - N.vInset); AddPt(pts, 0, N.vInset);
            AddNotch(pts, piece, N, 0, false, Uw, Uh);
            ClosePoly(piece, pts, "0");
            if (!N.S.tickOn) return;
            // 右端半缺口：短线朝边的中段（向下）；拐点另有 5+5
            double[] lens = { N.S.tickShort, N.S.tickDiag, N.S.tickDiag, N.S.tickShort };
            Pt[] rv = {
                new Pt(Uw - N.n9, yStep + rise),
                new Pt(Uw - N.n9 - N.n13, yStep + N.n24),
                new Pt(Uw - N.n9 - N.n13 - N.n58, yStep + N.n24),
                new Pt(xR + N.n39, yStep) };
            for (int i = 0; i < 4; i++) piece.Line(rv[i].X, rv[i].Y, rv[i].X, rv[i].Y - lens[i], Mark);
            double kx = xR + N.n39;
            piece.Line(kx, yStep, kx - N.S.tickL, yStep, Mark);
            piece.Line(kx, yStep, kx, yStep - N.S.tickL, Mark);
            // 上左半缺口：短线朝边的中段（向左）；内角线上一根 5
            Pt[] tv = {
                new Pt(xStep, Uh - (N.n9 + N.n13 + N.n58 + N.n24)),
                new Pt(xStep + N.n24, Uh - (N.n9 + N.n13 + N.n58)),
                new Pt(xStep + N.n24, Uh - (N.n9 + N.n13)),
                new Pt(xStep + dx0 + N.ex, Uh - N.n9) };
            double[] tl = { N.S.tickShort, N.S.tickDiag, N.S.tickDiag, N.S.tickLong };
            for (int i = 0; i < 4; i++) piece.Line(tv[i].X, tv[i].Y, tv[i].X - tl[i], tv[i].Y, Mark);
            piece.Line(xStep, yT, xStep - N.S.tickL, yT, Mark);
        }

        static List<Pt> Cap(Notch N)
        {
            double rise = N.n24 - N.n13;
            List<Pt> c = new List<Pt>();
            c.Add(new Pt(0, 0));
            c.Add(new Pt(N.n39, 0));
            c.Add(new Pt(N.n39 + N.n24, N.n24));
            c.Add(new Pt(N.n39 + N.n24 + N.n58, N.n24));
            c.Add(new Pt(N.n39 + N.n24 + N.n58 + N.n13, rise));
            c.Add(new Pt(N.F, rise));
            return c;
        }

        static Piece MakeStrip(double edgeLen, bool vertical, string name, Notch N, Settings s)
        {
            List<Pt> cap = Cap(N);
            double L = edgeLen, rise = N.n24 - N.n13;
            List<Pt> pts = new List<Pt>();
            AddPt(pts, 0, 0); AddPt(pts, 0, L);
            for (int i = 1; i < cap.Count; i++) AddPt(pts, cap[i].X, L + cap[i].Y);
            AddPt(pts, N.F, rise);
            for (int i = cap.Count - 2; i >= 0; i--) AddPt(pts, cap[i].X, cap[i].Y);
            Piece p = new Piece();
            p.Group = "边条";
            ClosePoly(p, pts, "0");
            p.W = N.F; p.H = L + N.n24;
            if (s.tickOn)
            {
                double[] lens = { s.tickShort, s.tickDiag, s.tickDiag, s.tickShort };
                for (int i = 1; i <= 4; i++)
                {
                    p.Line(cap[i].X, cap[i].Y, cap[i].X, cap[i].Y + lens[i - 1], Mark);
                    p.Line(cap[i].X, L + cap[i].Y, cap[i].X, L + cap[i].Y - lens[i - 1], Mark);
                }
            }
            if (!vertical) RotTranspose(p);
            p.Name = name + " " + Fmt(p.W) + "×" + Fmt(p.H);
            return p;
        }

        static void RotTranspose(Piece p)
        {
            foreach (Seg s in p.Segs)
            {
                if (s.Kind == 0)
                {
                    double ax = s.A.X, ay = s.A.Y; s.A = new Pt(ay, ax); s.B = new Pt(s.B.Y, s.B.X);
                }
                else if (s.Kind == 2) s.C = new Pt(s.C.Y, s.C.X);
                else for (int i = 0; i < s.P.Count; i++) s.P[i] = new Pt(s.P[i].Y, s.P[i].X);
            }
            double w = p.W; p.W = p.H; p.H = w;
        }

        static Piece MakePanel(string edgeName, double P, List<double> stations, bool round, Settings s, List<string> warnings)
        {
            Piece p = new Piece();
            p.Group = "花孔板";
            p.W = P; p.H = s.panelH;
            p.Name = "花孔板-" + edgeName + " " + Fmt(P) + "×" + Fmt(s.panelH);
            p.Poly(new Pt[] { new Pt(0, 0), new Pt(P, 0), new Pt(P, s.panelH), new Pt(0, s.panelH) }, true, "1");
            bool logo = P + 1e-6 >= s.logoW;
            if (logo)
            {
                double x0 = (P - s.logoW) / 2.0;
                Seg box = Seg.Poly(new Pt[] { new Pt(x0, 0), new Pt(x0 + s.logoW, 0), new Pt(x0 + s.logoW, s.logoH), new Pt(x0, s.logoH) }, null, true, "LOGO");
                p.Add(box);
            }
            double endReach = s.endSlotFromEnd + s.endSlotLen / 2.0;
            if (P > endReach * 2 + 2)
            {
                p.Add(Seg.ObroundH(s.endSlotFromEnd, s.endSlotY1, s.endSlotLen, s.endSlotWid, "1"));
                p.Add(Seg.ObroundH(s.endSlotFromEnd, s.endSlotY2, s.endSlotLen, s.endSlotWid, "1"));
                p.Add(Seg.ObroundH(P - s.endSlotFromEnd, s.endSlotY1, s.endSlotLen, s.endSlotWid, "1"));
                p.Add(Seg.ObroundH(P - s.endSlotFromEnd, s.endSlotY2, s.endSlotLen, s.endSlotWid, "1"));
            }
            else warnings.Add("「" + edgeName + "」花孔板太短，两端安装腰孔放不下，已省略。");
            foreach (double x in Columns(P, s, logo))
            {
                p.Add(Seg.ObroundV(x, s.slotY1, s.slotW, s.slotLen, "1"));
                p.Add(Seg.ObroundV(x, s.slotY2, s.slotW, s.slotLen, "1"));
            }
            if (logo)
            {
                double y = s.logoH + s.smallHoleLen / 2.0;
                foreach (double x in SmallXs(P, s))
                    p.Add(Seg.ObroundV(x, y, s.slotW, s.smallHoleLen, "1"));
            }
            foreach (double st in stations)
            {
                if (round) p.Circle(st, s.screwY, s.screwRoundD / 2.0, "1");
                else p.Add(Seg.ObroundV(st, s.screwY, s.screwSlotW, s.screwSlotLen, "1"));
            }
            return p;
        }

        static List<double> Columns(double P, Settings s, bool logo)
        {
            List<double> cols = new List<double>();
            double half = s.slotW / 2.0;
            double minC = s.endSlotFromEnd + s.endSlotLen / 2.0 + half;
            double maxC = P - minC;
            if (maxC < minC || s.slotPitch < 1) return cols;
            if (logo)
            {
                double left = (P - s.logoW) / 2.0, right = left + s.logoW;
                for (double x = left - half; x >= minC - 1e-4; x -= s.slotPitch) cols.Add(x);
                for (double x = right + half; x <= maxC + 1e-4; x += s.slotPitch) cols.Add(x);
            }
            else
            {
                double avail = maxC - minC;
                int n = (int)Math.Floor(avail / s.slotPitch + 1e-9) + 1;
                double span = (n - 1) * s.slotPitch;
                while (n > 1 && span > avail + 1e-6) { n--; span = (n - 1) * s.slotPitch; }
                double start = (P - span) / 2.0;
                if (start < minC) start = minC;
                if (start + span > maxC) start = maxC - span;
                for (int i = 0; i < n; i++) cols.Add(start + i * s.slotPitch);
            }
            cols.Sort();
            return cols;
        }

        static List<double> SmallXs(double P, Settings s)
        {
            List<double> xs = new List<double>();
            double left = (P - s.logoW) / 2.0, right = left + s.logoW;
            double minC = left + s.smallHoleMargin, maxC = right - s.smallHoleMargin;
            if (maxC < minC || s.slotPitch < 1) return xs;
            double avail = maxC - minC;
            int n = (int)Math.Floor(avail / s.slotPitch + 1e-9) + 1;
            double span = (n - 1) * s.slotPitch;
            while (n > 1 && span > avail + 1e-6) { n--; span = (n - 1) * s.slotPitch; }
            double start = (P - span) / 2.0;
            if (start < minC) start = minC;
            if (start + span > maxC) start = maxC - span;
            for (int i = 0; i < n; i++) xs.Add(start + i * s.slotPitch);
            return xs;
        }

        static Piece MakeMid(Settings s, int index)
        {
            Piece p = new Piece();
            p.Group = "中孔板";
            p.W = s.midW; p.H = s.midH;
            p.Name = "中孔板" + index + " " + Fmt(s.midW) + "×" + Fmt(s.midH);
            p.Poly(new Pt[] { new Pt(0, 0), new Pt(s.midW, 0), new Pt(s.midW, s.midH), new Pt(0, s.midH) }, true, "1");
            double cy = s.midH / 2.0, cx = s.midW / 2.0;
            int n = (int)Math.Round(s.midSlotN);
            for (int i = 0; i < n; i++)
            {
                double x = cx + (i - (n - 1) / 2.0) * s.midSlotPitch;
                p.Add(Seg.ObroundV(x, cy, s.slotW, s.midSlotLen, "1"));
            }
            p.Add(Seg.ObroundV(s.midSideX, cy - s.midSideDy, s.slotW, s.midSideLen, "1"));
            p.Add(Seg.ObroundV(s.midSideX, cy + s.midSideDy, s.slotW, s.midSideLen, "1"));
            p.Add(Seg.ObroundV(s.midW - s.midSideX, cy - s.midSideDy, s.slotW, s.midSideLen, "1"));
            p.Add(Seg.ObroundV(s.midW - s.midSideX, cy + s.midSideDy, s.slotW, s.midSideLen, "1"));
            return p;
        }

        static Piece MakeSmall(Settings s, int index)
        {
            Piece p = new Piece();
            p.Group = "小孔板";
            p.W = s.smallW; p.H = s.smallH;
            p.Name = "小孔板" + index + " " + Fmt(s.smallW) + "×" + Fmt(s.smallH);
            p.Poly(new Pt[] { new Pt(0, 0), new Pt(s.smallW, 0), new Pt(s.smallW, s.smallH), new Pt(0, s.smallH) }, true, "1");
            double[] xs = { s.smallX, s.smallW - s.smallX };
            double[] ys = { s.smallY1, s.smallY2 };
            foreach (double x in xs) foreach (double y in ys)
                p.Add(Seg.ObroundV(x, y, s.slotW, s.smallSlotLen, "1"));
            return p;
        }

        static void Place(List<Piece> pieces, Settings s)
        {
            string[] groups = { "盖板", "边条", "花孔板", "中孔板", "小孔板" };
            double y = 0;
            foreach (string g in groups)
            {
                double x = 0, h = 0; bool any = false;
                foreach (Piece p in pieces)
                {
                    if (p.Group != g) continue;
                    p.OffX = x; p.OffY = y;
                    x += p.W + s.gap;
                    if (p.H > h) h = p.H;
                    any = true;
                }
                if (any) y += h + s.groupGap;
            }
        }

        static void PlanRect(Result r, double W, double H, double off)
        {
            r.PlanOut.Add(new Pt(0, 0)); r.PlanOut.Add(new Pt(W, 0)); r.PlanOut.Add(new Pt(W, H)); r.PlanOut.Add(new Pt(0, H));
            r.PlanIn.Add(new Pt(off, off)); r.PlanIn.Add(new Pt(W - off, off)); r.PlanIn.Add(new Pt(W - off, H - off)); r.PlanIn.Add(new Pt(off, H - off));
        }

        static void PlanL(Result r, double B, double Rg, double TL, double Lf, double off)
        {
            r.PlanIn.Add(new Pt(0, 0)); r.PlanIn.Add(new Pt(B, 0)); r.PlanIn.Add(new Pt(B, Rg));
            r.PlanIn.Add(new Pt(TL, Rg)); r.PlanIn.Add(new Pt(TL, Lf)); r.PlanIn.Add(new Pt(0, Lf));
            r.PlanOut.Add(new Pt(-off, -off)); r.PlanOut.Add(new Pt(B + off, -off)); r.PlanOut.Add(new Pt(B + off, Rg + off));
            r.PlanOut.Add(new Pt(TL + off, Rg + off)); r.PlanOut.Add(new Pt(TL + off, Lf + off)); r.PlanOut.Add(new Pt(-off, Lf + off));
        }

        public static string FileName(Inputs inp)
        {
            if (!inp.LShape) return "盖板花孔_" + Fmt(inp.W) + "x" + Fmt(inp.H) + ".dxf";
            return "盖板花孔_L" + Fmt(inp.Ob) + "x" + Fmt(inp.Ol) + ".dxf";
        }

        public static void Save(Result r, Settings s, string path)
        {
            DxfWriter.Save(r.Pieces, path, s.textOn, "0", s.logoInDxf);
        }
    }
}
