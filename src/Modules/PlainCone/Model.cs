// 普通圆锥展开。直径用外径，母线是外表面母线，不扣板厚。
// 等分数默认 2，整圈圆心角平分，每片相同。两侧折边按名义宽度画，不套用压筋圆锥的折弯扣除。
// 门和控制器口默认都开。门关掉时，门洞、门板、弯条、竖条和控制器口都不出。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Sheet;

namespace PlainCone
{
    /// <summary>
    /// 工艺常数，默认按样板和用户红字。F2 里改，写在 PlainCone.ini。
    /// 折边宽和缺口宽默认都是 6：相等时就是压筋圆锥那种矩形缺口（样板外侧边切向距 6、沿母线让 20）。
    /// 不相等时，端部在折边宽和缺口宽之间多一个台阶，见 Seam。
    /// </summary>
    public class Settings
    {
        public double flange = 6;          // 折边宽，切向，不扣折弯
        public double notchW = 6;          // 缺口宽（切向）
        public double notchL = 20;         // 缺口长（沿母线）
        public double doorShrink = 7;      // 门比门口小的总量：径向、宽度各减这么多，两侧各收一半
        public double doorLip = 25;        // 门板上下弧两端的切向直边
        public double tickLen = 15;        // 门板四角刻线长
        public double tickPitch = 15;      // 第二条刻线沿直边离弧接点的距离
        public double openStripW = 35;     // 门洞弯条宽（弧到直边）
        public double openLip = 20;        // 门洞弯条靠弧一侧的平头
        public double doorStripW = 25;     // 门板弯条宽
        public double doorStripLip = 15;   // 门板弯条靠弧一侧的平头
        public double stripShoulder = 15;  // 弯条直边比弧弦短，两端各内收这么多
        public double vertW = 70;          // 竖条宽，中线一分为二
        public double vertCount = 1;       // 样板只画 1 条
        public double gap = 80;            // 零件间距
        public bool textOn = false;

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public static string[] Keys = {
            "flange","notchW","notchL","doorShrink","doorLip","tickLen","tickPitch",
            "openStripW","openLip","doorStripW","doorStripLip","stripShoulder",
            "vertW","vertCount","gap" };

        public double Get(string k) { return (double)typeof(Settings).GetField(k).GetValue(this); }
        public void Set(string k, double v) { typeof(Settings).GetField(k).SetValue(this, v); }
    }

    public class Inputs
    {
        public double d = 1000, D = 1200;   // 小口、大口外径
        public double L = 645, H = 637.200910;
        public bool UseL = true;            // true 母线驱动，false 垂直高驱动
        public double doorRad = 500, doorW = 400;
        public double doorLeft = 120;       // 沿门洞外弧，从左侧接缝射线量
        public double doorBottom = 72;      // 门洞外弧离大口弧的径向距离
        public double ctrlRad = 55, ctrlW = 86, ctrlGap = 100;
        public int Pieces = 2;             // 等分数，整圈平分
        public bool DoorOn = true;         // 门（含门洞、门板、弯条、竖条）
        public bool CtrlOn = true;         // 控制器口；门关掉时这个开关不起作用
        public Inputs Clone() { return (Inputs)MemberwiseClone(); }
    }

    public class Result
    {
        public bool Ok;
        public string Error = "";
        public List<string> Warnings = new List<string>();
        public List<Piece> Pieces = new List<Piece>();
        public List<Pt> Plan = new List<Pt>();
        public string Summary = "";

        public int PieceCount;
        public double SmallD, BigD, L, H, Ri, Ro, FullDeg, PieceDeg;
        public double DoorRdo, DoorRdi, DoorAngDeg, DoorOuterArc, DoorInnerArc, TopMargin;
        public double CtrlAngDeg, CtrlInnerArc, CtrlOuterArc, CtrlOuterChord;
        public double PlateRu, PlateRl, PlateInnerArc, PlateOuterArc, PlateSide;
        public double RhoIn, RhoOut, FlangeOuterLen;
        public double OpenInnerArc, OpenOuterArc;
    }

    public static class Model
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        public static string Fmt(double v) { return v.ToString("0.######", IC); }

        static Pt U(double a) { return new Pt(Math.Cos(a), Math.Sin(a)); }
        static Pt Nccw(double a) { return new Pt(-Math.Sin(a), Math.Cos(a)); }

        /// <summary>接缝射线的外侧。right=true 是圆心角较大的那条（图的右侧）。</summary>
        static Pt Outward(double a, bool right)
        {
            Pt n = Nccw(a);
            return right ? n : new Pt(-n.X, -n.Y);
        }

        class BPoly
        {
            public List<Pt> P = new List<Pt>();
            public List<double> B = new List<double>();

            public void Add(Pt q)
            {
                if (P.Count > 0)
                {
                    Pt z = P[P.Count - 1];
                    if (Math.Abs(z.X - q.X) < 1e-9 && Math.Abs(z.Y - q.Y) < 1e-9) return;
                }
                P.Add(q);
                B.Add(0);
            }

            public void Arc(Pt q, double sweep)
            {
                if (B.Count > 0) B[B.Count - 1] = Math.Tan(sweep / 4.0);
                Add(q);
            }

            public void Close()
            {
                if (P.Count < 3) return;
                Pt a = P[0], c = P[P.Count - 1];
                if (Math.Abs(a.X - c.X) < 1e-7 && Math.Abs(a.Y - c.Y) < 1e-7)
                {
                    P.RemoveAt(P.Count - 1);
                    B.RemoveAt(B.Count - 1);
                }
            }

            public Seg ToSeg(string layer)
            {
                return Seg.Poly(P, B, true, layer);
            }
        }

        static Pt On(double r, double a)
        {
            return new Pt(r * Math.Cos(a), r * Math.Sin(a));
        }

        static Pt AtOff(double a, double r, double off, Pt outward)
        {
            return new Pt(Math.Cos(a) * r + outward.X * off, Math.Sin(a) * r + outward.Y * off);
        }

        /// <summary>
        /// 从半径 rA 走到 rB。折边在射线外侧，平行边距射线 flange。
        /// 两端各让出 notchL。缺口宽 notchW 等于 flange 时，就是矩形缺口：
        /// 沿射线 notchL → 垂直出去 notchW → 平行边 → 垂直回来 → 沿射线 notchL。
        /// 不相等时，弧端先停在 (flange-notchW) 的位置，再走出缺口宽。
        /// </summary>
        static void Seam(BPoly poly, double ang, double rA, double rB, Pt outward, double flange, double notchW, double notchL)
        {
            double s = rB >= rA ? 1 : -1;
            double stub = flange - notchW;
            bool step = Math.Abs(stub) > 1e-9;
            if (step) poly.Add(AtOff(ang, rA, stub, outward));
            poly.Add(AtOff(ang, rA + s * notchL, step ? stub : 0, outward));
            poly.Add(AtOff(ang, rA + s * notchL, flange, outward));
            poly.Add(AtOff(ang, rB - s * notchL, flange, outward));
            poly.Add(AtOff(ang, rB - s * notchL, step ? stub : 0, outward));
            if (step) poly.Add(AtOff(ang, rB, stub, outward));
            poly.Add(AtOff(ang, rB, 0, outward));
        }

        static Seg Outline(double Ri, double Ro, double aLeft, double aRight, double phi, Settings s)
        {
            BPoly poly = new BPoly();
            poly.Add(On(Ro, aLeft));
            poly.Arc(On(Ro, aRight), phi);
            Seam(poly, aRight, Ro, Ri, Outward(aRight, true), s.flange, s.notchW, s.notchL);
            poly.Arc(On(Ri, aLeft), -phi);
            Seam(poly, aLeft, Ri, Ro, Outward(aLeft, false), s.flange, s.notchW, s.notchL);
            poly.Close();
            return poly.ToSeg("1");
        }

        static Seg RadialHole(double rIn, double rOut, double a0, double a1)
        {
            double sweep = a1 - a0;
            Pt p0 = On(rOut, a0), p1 = On(rOut, a1), p2 = On(rIn, a1), p3 = On(rIn, a0);
            Pt[] pts = new Pt[] { p0, p1, p2, p3 };
            double[] bul = new double[] { Math.Tan(sweep / 4.0), 0, Math.Tan(-sweep / 4.0), 0 };
            return Seg.Poly(pts, bul, true, "1");
        }

        static Pt Add(Pt p, Pt v, double s) { return new Pt(p.X + v.X * s, p.Y + v.Y * s); }
        static Pt Tangent(double a) { return new Pt(-Math.Sin(a), Math.Cos(a)); }
        static double Hyp(Pt p) { return Math.Sqrt(p.X * p.X + p.Y * p.Y); }
        static double Dist(Pt a, Pt b) { double dx = a.X - b.X, dy = a.Y - b.Y; return Math.Sqrt(dx * dx + dy * dy); }

        /// <summary>
        /// 刻线沿径向、从轮廓进入门板。外弧往圆心，内弧离开圆心，都落在内外弧之间。
        /// </summary>
        static void RadialTick(Piece piece, Pt from, double len, double midR)
        {
            double h = Hyp(from);
            if (h < 1e-6 || len <= 0.05) return;
            double sgn = h < midR ? 1.0 : -1.0;
            piece.Line(from.X, from.Y, from.X + sgn * from.X / h * len, from.Y + sgn * from.Y / h * len, "2");
        }

        static Piece DoorPlate(double Ru, double Rl, double sweepIn, double sweepOut, Settings s, out double sideLen)
        {
            double ai0 = -Math.PI / 2 - sweepIn / 2, ai1 = -Math.PI / 2 + sweepIn / 2;
            double ao0 = -Math.PI / 2 - sweepOut / 2, ao1 = -Math.PI / 2 + sweepOut / 2;
            double lip = Math.Max(0, s.doorLip);
            Pt pIL = On(Ru, ai0), pIR = On(Ru, ai1), pOL = On(Rl, ao0), pOR = On(Rl, ao1);
            Pt tIL = Add(pIL, Tangent(ai0), -lip);
            Pt tIR = Add(pIR, Tangent(ai1), lip);
            Pt tOL = Add(pOL, Tangent(ao0), -lip);
            Pt tOR = Add(pOR, Tangent(ao1), lip);
            sideLen = Dist(tOL, tIL);

            BPoly poly = new BPoly();
            poly.Add(tOL);
            poly.Add(pOL);
            poly.Arc(pOR, sweepOut);
            poly.Add(tOR);
            poly.Add(tIR);
            poly.Add(pIR);
            poly.Arc(pIL, -sweepIn);
            poly.Add(tIL);
            poly.Close();

            Piece piece = new Piece();
            piece.Group = "门板";
            piece.Name = "门板";
            piece.Add(poly.ToSeg("1"));

            double midR = (Ru + Rl) / 2.0;
            Pt[] joints = new Pt[] { pOL, pOR, pIR, pIL };
            Pt[] corners = new Pt[] { tOL, tOR, tIR, tIL };
            for (int i = 0; i < 4; i++)
            {
                RadialTick(piece, joints[i], s.tickLen, midR);
                if (s.tickPitch > 0.05 && lip > s.tickPitch + 0.05)
                {
                    Pt dir = new Pt(corners[i].X - joints[i].X, corners[i].Y - joints[i].Y);
                    double ld = Hyp(dir);
                    if (ld > 1e-6)
                    {
                        Pt q = new Pt(joints[i].X + dir.X / ld * s.tickPitch, joints[i].Y + dir.Y / ld * s.tickPitch);
                        RadialTick(piece, q, s.tickLen, midR);
                    }
                }
            }
            return piece;
        }

        /// <summary>
        /// 弯条：一边圆弧（半径是圆锥在该高度的真实圆半径，弧长跟对应弧一致），对面是直边。
        /// 直边比弧的弦短，两端各内收 stripShoulder。靠弧一侧先走 lip 的平头，再走肩，剩下的宽度收到直边。
        /// 样板门洞条是平头 20、肩后 15（宽 35）；门板条是平头 15、肩后 10（宽 25）。轴向肩都是 15。
        /// </summary>
        static Piece BendStrip(string name, double arcLen, double radius, double width, double lip, double shoulder)
        {
            double theta = arcLen / radius;
            double chord = 2 * radius * Math.Sin(theta / 2.0);
            double A = lip;
            Pt[] pts = new Pt[] {
                new Pt(width, 0),
                new Pt(width - A, 0),
                new Pt(width - A, shoulder),
                new Pt(0, shoulder),
                new Pt(0, chord - shoulder),
                new Pt(width - A, chord - shoulder),
                new Pt(width - A, chord),
                new Pt(width, chord)
            };
            // 从上端走到下端，负凸度让弧鼓向 +X（离开直边）。
            double[] bul = new double[] { 0, 0, 0, 0, 0, 0, 0, -Math.Tan(theta / 4.0) };
            Piece piece = new Piece();
            piece.Group = "弯条";
            piece.Name = name;
            piece.Add(Seg.Poly(pts, bul, true, "1"));
            piece.W = width;
            piece.H = chord;
            return piece;
        }

        static Piece VerticalBar(double w, double h, int index, int count)
        {
            Piece piece = new Piece();
            piece.Group = "竖条";
            piece.Name = count > 1 ? "竖条-" + (index + 1) : "竖条";
            Pt[] pts = new Pt[] {
                new Pt(0, 0), new Pt(w / 2.0, 0), new Pt(w, 0),
                new Pt(w, h), new Pt(w / 2.0, h), new Pt(0, h)
            };
            piece.Add(Seg.Poly(pts, null, true, "1"));
            double inset = Math.Min(0.01, h / 4.0);
            piece.Line(w / 2.0, inset, w / 2.0, h - inset, "1");
            piece.W = w;
            piece.H = h;
            return piece;
        }

        static void Place(List<Piece> pieces, double gap)
        {
            double x = 0;
            foreach (Piece p in pieces)
            {
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                foreach (Seg s in p.Segs)
                {
                    double a = double.MaxValue, b = double.MaxValue, c = double.MinValue, d = double.MinValue;
                    s.Expand(ref a, ref b, ref c, ref d);
                    if (a > c) continue;
                    if (a < x0) x0 = a;
                    if (b < y0) y0 = b;
                    if (c > x1) x1 = c;
                    if (d > y1) y1 = d;
                }
                p.OffX = x - x0;
                p.OffY = -y0;
                p.W = x1 - x0;
                p.H = y1 - y0;
                x += (x1 - x0) + gap;
            }
        }

        public static Result Build(Inputs inp, Settings s)
        {
            Result r = new Result();
            if (s == null) s = new Settings();
            if (inp == null) inp = new Inputs();
            double d = inp.d, D = inp.D;
            if (!(d > 1) || !(D > d + 0.5)) { r.Error = "大口外径必须大于小口外径"; return r; }
            double dr = (D - d) / 2.0;
            double L, H;
            if (inp.UseL)
            {
                L = inp.L;
                if (!(L > dr + 0.5)) { r.Error = "母线长必须大于 (大口 − 小口) / 2 = " + Fmt(dr); return r; }
                H = Math.Sqrt(L * L - dr * dr);
            }
            else
            {
                H = inp.H;
                if (!(H > 0.5)) { r.Error = "垂直高必须大于 0"; return r; }
                L = Math.Sqrt(H * H + dr * dr);
            }
            if (s.flange < 0 || s.notchW < 0 || s.notchL < 0) { r.Error = "折边宽、缺口宽、缺口长不能是负数"; return r; }
            if (L - 2 * s.notchL < 1) { r.Error = "上下缺口太长，母线放不下两侧折边"; return r; }
            if (inp.Pieces < 1) { r.Error = "等分数必须是大于等于 1 的整数"; return r; }
            bool doorOn = inp.DoorOn;
            bool ctrlOn = doorOn && inp.CtrlOn;
            if (s.doorShrink < 0) { r.Error = "门比门口小的量不能是负数"; return r; }
            if (doorOn)
            {
                if (!(inp.doorRad > s.doorShrink + 1) || !(inp.doorW > s.doorShrink + 1))
                { r.Error = "门洞太小，减去 " + Fmt(s.doorShrink) + " 之后做不出门"; return r; }
                if (inp.doorBottom < 0 || inp.doorLeft < 0) { r.Error = "边距不能是负数"; return r; }
                if (ctrlOn)
                {
                    if (inp.ctrlGap < 0) { r.Error = "边距不能是负数"; return r; }
                    if (!(inp.ctrlRad > 1) || !(inp.ctrlW > 1)) { r.Error = "控制器口尺寸不对"; return r; }
                    if (inp.ctrlRad >= inp.doorRad - 0.5) { r.Error = "控制器口径向必须小于门洞径向"; return r; }
                }
            }

            double Ri = L * d / (D - d);
            double Ro = Ri + L;
            double full = Math.PI * D / Ro;
            int n = inp.Pieces;
            // 2 片时用和 5.2.0 相同的除法，保证默认 DXF 逐字节不变。
            double phi = n == 2 ? full / 2.0 : full / n;
            double aLeft = -Math.PI / 2 - phi / 2.0;
            double aRight = aLeft + phi;

            double Rdo = 0, Rdi = 0, alpha = 0, aDoorL = 0, aDoorR = 0, beta = 0, aCtrlL = 0, aCtrlR = 0;
            if (doorOn)
            {
                Rdo = Ro - inp.doorBottom;
                Rdi = Rdo - inp.doorRad;
                if (Rdi <= Ri + 0.5) { r.Error = "门洞往上超出了小口弧（下边距 + 径向超过母线）"; return r; }
                if (inp.doorW >= 2 * Rdo - 0.5) { r.Error = "门洞宽大于外弧直径，弦长做不出来"; return r; }
                alpha = 2 * Math.Asin(inp.doorW / (2 * Rdo));
                aDoorL = aLeft + inp.doorLeft / Rdo;
                aDoorR = aDoorL + alpha;
                if (aDoorL < aLeft - 1e-9 || aDoorR > aRight + 1e-9)
                {
                    r.Error = "等分数 " + n.ToString(IC) + " 时，一片外弧只有 " + Fmt(Rdo * phi)
                        + " mm，左边距 " + Fmt(inp.doorLeft) + " mm 加上门洞放不进这一片。请减小等分数，或减小左边距、门洞宽。";
                    return r;
                }
                if (ctrlOn)
                {
                    if (inp.ctrlW >= 2 * Rdi - 0.5) { r.Error = "控制器口宽大于内弧直径"; return r; }
                    beta = 2 * Math.Asin(inp.ctrlW / (2 * Rdi));
                    aCtrlL = aDoorR + inp.ctrlGap / Rdi;
                    aCtrlR = aCtrlL + beta;
                    if (aCtrlR > aRight + 1e-9)
                    {
                        r.Error = "等分数 " + n.ToString(IC) + " 时，控制器口超出了这一片（沿内弧从门洞右边再量 "
                            + Fmt(inp.ctrlGap) + " mm）。请减小等分数，或减小左边距、门洞宽、控制器间距。";
                        return r;
                    }
                }
            }

            double Ru = 0, Rl = 0, sweepIn = 0, sweepOut = 0;
            double rhoIn = 0, rhoOut = 0, openInnerArc = 0, openOuterArc = 0, plateInnerArc = 0, plateOuterArc = 0;
            if (doorOn)
            {
                double half = s.doorShrink / 2.0;
                Ru = Rdi + half; Rl = Rdo - half;
                double dIn = half / Rdi, dOut = half / Rdo;
                sweepIn = alpha - 2 * dIn; sweepOut = alpha - 2 * dOut;
                if (sweepIn <= 0.002 || sweepOut <= 0.002) { r.Error = "门两侧各收一半之后没有宽度了"; return r; }

                rhoIn = d / 2.0 + dr * ((Rdi - Ri) / L);
                rhoOut = d / 2.0 + dr * ((Rdo - Ri) / L);
                openInnerArc = Rdi * alpha;
                openOuterArc = Rdo * alpha;
                plateInnerArc = Ru * sweepIn;
                plateOuterArc = Rl * sweepOut;

                if (s.openStripW < 1 || s.doorStripW < 1) { r.Error = "弯条宽太小"; return r; }
                if (s.openLip < 0 || s.openLip > s.openStripW + 1e-9) { r.Error = "门洞弯条弧侧平头不能大于弯条宽"; return r; }
                if (s.doorStripLip < 0 || s.doorStripLip > s.doorStripW + 1e-9) { r.Error = "门板弯条弧侧平头不能大于弯条宽"; return r; }
                if (s.stripShoulder < 0) { r.Error = "弯条端部内收不能是负数"; return r; }
                string stripErr = StripFit(openInnerArc, rhoIn, s.stripShoulder, "门洞上口弯条");
                if (stripErr == null) stripErr = StripFit(openOuterArc, rhoOut, s.stripShoulder, "门洞下口弯条");
                if (stripErr == null) stripErr = StripFit(plateInnerArc, rhoIn, s.stripShoulder, "门板上弯条");
                if (stripErr == null) stripErr = StripFit(plateOuterArc, rhoOut, s.stripShoulder, "门板下弯条");
                if (stripErr != null) { r.Error = stripErr; return r; }
                if (s.vertW <= 1) { r.Error = "竖条宽太小"; return r; }
                if (s.doorLip < 0 || s.tickLen < 0 || s.tickPitch < 0) { r.Error = "门板折边或刻线不能是负数"; return r; }
            }

            r.PieceCount = n;
            r.SmallD = d; r.BigD = D; r.L = L; r.H = H; r.Ri = Ri; r.Ro = Ro;
            r.FullDeg = full * 180.0 / Math.PI;
            r.PieceDeg = phi * 180.0 / Math.PI;
            r.FlangeOuterLen = L - 2 * s.notchL;
            if (doorOn)
            {
                r.DoorRdo = Rdo; r.DoorRdi = Rdi;
                r.DoorAngDeg = alpha * 180.0 / Math.PI;
                r.DoorOuterArc = openOuterArc; r.DoorInnerArc = openInnerArc;
                r.TopMargin = L - inp.doorBottom - inp.doorRad;
                r.PlateRu = Ru; r.PlateRl = Rl;
                r.PlateInnerArc = plateInnerArc; r.PlateOuterArc = plateOuterArc;
                r.RhoIn = rhoIn; r.RhoOut = rhoOut;
                r.OpenInnerArc = openInnerArc; r.OpenOuterArc = openOuterArc;
                if (ctrlOn)
                {
                    r.CtrlAngDeg = beta * 180.0 / Math.PI;
                    r.CtrlInnerArc = Rdi * beta;
                    r.CtrlOuterArc = (Rdi + inp.ctrlRad) * beta;
                    r.CtrlOuterChord = 2 * (Rdi + inp.ctrlRad) * Math.Sin(beta / 2.0);
                }
            }

            // 门洞和控制器口只开在其中一片上。2 片时仍是第 2 片，名字和 5.2.0 一样。
            int holeAt = n == 1 ? 0 : 1;
            for (int i = 0; i < n; i++)
            {
                bool holes = doorOn && i == holeAt;
                Piece sec = new Piece();
                sec.Group = "扇形";
                sec.Name = "扇形-" + (i + 1).ToString(IC) + (holes ? "（门洞）" : "");
                sec.Add(Outline(Ri, Ro, aLeft, aRight, phi, s));
                if (holes)
                {
                    sec.Add(RadialHole(Rdi, Rdo, aDoorL, aDoorR));
                    if (ctrlOn) sec.Add(RadialHole(Rdi, Rdi + inp.ctrlRad, aCtrlL, aCtrlR));
                }
                r.Pieces.Add(sec);
            }

            if (doorOn)
            {
                double sideLen;
                Piece door = DoorPlate(Ru, Rl, sweepIn, sweepOut, s, out sideLen);
                r.PlateSide = sideLen;
                r.Pieces.Add(door);
                r.Pieces.Add(BendStrip("弯条-门洞上", openInnerArc, rhoIn, s.openStripW, s.openLip, s.stripShoulder));
                r.Pieces.Add(BendStrip("弯条-门洞下", openOuterArc, rhoOut, s.openStripW, s.openLip, s.stripShoulder));
                r.Pieces.Add(BendStrip("弯条-门板上", plateInnerArc, rhoIn, s.doorStripW, s.doorStripLip, s.stripShoulder));
                r.Pieces.Add(BendStrip("弯条-门板下", plateOuterArc, rhoOut, s.doorStripW, s.doorStripLip, s.stripShoulder));
                int bars = (int)Math.Round(s.vertCount);
                if (bars < 0) bars = 0;
                if (bars > 20) { r.Error = "竖条数量太多"; r.Pieces.Clear(); return r; }
                for (int i = 0; i < bars; i++) r.Pieces.Add(VerticalBar(s.vertW, inp.doorRad, i, bars));
            }

            Place(r.Pieces, Math.Max(0, s.gap));

            r.Plan.Add(new Pt(-D / 2.0, 0));
            r.Plan.Add(new Pt(D / 2.0, 0));
            r.Plan.Add(new Pt(d / 2.0, H));
            r.Plan.Add(new Pt(-d / 2.0, H));

            if (Math.Abs(s.flange - s.notchW) > 1e-6)
                r.Warnings.Add("折边宽 " + Fmt(s.flange) + " 和缺口宽 " + Fmt(s.notchW) + " 不一样，接缝端部按两个宽度做了台阶。");
            string doorNote = doorOn ? (ctrlOn ? "门+控制器口" : "只有门") : "无门";
            r.Summary = "等分 " + n.ToString(IC) + " 片  " + doorNote
                + "  Ri " + Fmt(Ri) + "  Ro " + Fmt(Ro)
                + "  每片 " + r.PieceDeg.ToString("0.####", IC) + "°"
                + (doorOn ? "  上边距 " + Fmt(r.TopMargin) + "  门板径向 " + Fmt(Rl - Ru) : "")
                + "  垂直高 " + Fmt(H);
            r.Ok = true;
            return r;
        }

        static string StripFit(double arcLen, double radius, double shoulder, string name)
        {
            if (!(radius > 1) || !(arcLen > 1)) return name + " 的弧长或半径不对";
            double chord = 2 * radius * Math.Sin(arcLen / (2 * radius));
            if (chord <= 2 * shoulder + 1) return name + " 太短，直边被端部内收占满了";
            return null;
        }

        public static string FileName(Result r)
        {
            return "普通圆锥_" + Fmt(r.SmallD) + "x" + Fmt(r.BigD) + "_L" + Fmt(r.L) + ".dxf";
        }

        public static void Save(Result r, Settings s, string path)
        {
            bool text = s != null && s.textOn;
            DxfWriter.Save(r.Pieces, path, text, "0", false, new string[] { "2" });
        }

        public static string ReportText(Result r, Inputs inp, Settings s)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("普通圆锥 默认验收");
            sb.AppendLine("输入 小口外径 " + Fmt(inp.d) + "  大口外径 " + Fmt(inp.D) + "  母线 " + Fmt(r.L) + "  垂直高 " + Fmt(r.H));
            sb.AppendLine("公式 小口展开半径 Ri = L × 小口半径 / (大口半径 − 小口半径) = " + Fmt(r.Ri));
            sb.AppendLine("公式 大口展开半径 Ro = Ri + L = " + Fmt(r.Ro));
            sb.AppendLine("等分数 " + r.PieceCount.ToString(IC) + "  整圈圆心角 " + r.FullDeg.ToString("0.######", IC) + "°  每片 " + r.PieceDeg.ToString("0.######", IC) + "°");
            sb.AppendLine("门 " + (inp.DoorOn ? "开" : "关") + "  控制器口 " + (inp.DoorOn && inp.CtrlOn ? "开" : "关"));
            sb.AppendLine("折边宽 " + Fmt(s.flange) + "（不扣折弯）  缺口宽 " + Fmt(s.notchW) + "  缺口长 " + Fmt(s.notchL) + "  外侧边长 " + Fmt(r.FlangeOuterLen));
            sb.AppendLine("门洞 外弧半径 " + Fmt(r.DoorRdo) + "  内弧半径 " + Fmt(r.DoorRdi)
                + "  径向 " + Fmt(inp.doorRad) + "  外弧弦长 " + Fmt(inp.doorW)
                + "  圆心角 " + r.DoorAngDeg.ToString("0.######", IC) + "°");
            sb.AppendLine("门洞 外弧弧长 " + Fmt(r.DoorOuterArc) + "  内弧弧长 " + Fmt(r.DoorInnerArc));
            sb.AppendLine("门洞位置 左边距（沿外弧，从左侧接缝射线） " + Fmt(inp.doorLeft)
                + "  下边距（离大口弧） " + Fmt(inp.doorBottom) + "  上边距 " + Fmt(r.TopMargin));
            sb.AppendLine("控制器 径向 " + Fmt(inp.ctrlRad) + "  内弧弦长 " + Fmt(inp.ctrlW)
                + "  离门洞（沿内弧） " + Fmt(inp.ctrlGap)
                + "  圆心角 " + r.CtrlAngDeg.ToString("0.######", IC) + "°");
            sb.AppendLine("控制器 内弧弧长 " + Fmt(r.CtrlInnerArc) + "  外弧弧长 " + Fmt(r.CtrlOuterArc)
                + "  外弧弦长 " + Fmt(r.CtrlOuterChord));
            sb.AppendLine("门板 内弧半径 " + Fmt(r.PlateRu) + "  外弧半径 " + Fmt(r.PlateRl)
                + "  径向差 " + Fmt(r.PlateRl - r.PlateRu) + "  侧边直线 " + Fmt(r.PlateSide));
            sb.AppendLine("门板 上弧弧长 " + Fmt(r.PlateInnerArc) + "  下弧弧长 " + Fmt(r.PlateOuterArc)
                + "  名义宽 " + Fmt(inp.doorW - s.doorShrink) + "（门口宽 − " + Fmt(s.doorShrink) + "，两侧各收一半）");
            sb.AppendLine("弯条半径（圆锥该高度的真实圆半径）上 " + Fmt(r.RhoIn) + "  下 " + Fmt(r.RhoOut));
            sb.AppendLine("弯条弧长 门洞上 " + Fmt(r.OpenInnerArc) + "  门洞下 " + Fmt(r.OpenOuterArc)
                + "  门板上 " + Fmt(r.PlateInnerArc) + "  门板下 " + Fmt(r.PlateOuterArc));
            sb.AppendLine("竖条 " + Fmt(s.vertW) + "×" + Fmt(inp.doorRad) + "  中线分两半各 " + Fmt(s.vertW / 2.0)
                + "  数量 " + ((int)Math.Round(s.vertCount)).ToString(IC));
            sb.AppendLine("零件 " + r.Pieces.Count + " 块");
            return sb.ToString();
        }
    }
}
