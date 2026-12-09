// 压筋圆锥台展开 - 几何核心 (no LINQ, .NET 2.0 compatible)
using System;
using System.Collections.Generic;

namespace ConeRib
{
    public struct Pt
    {
        public double X, Y;
        public Pt(double x, double y) { X = x; Y = y; }
        public static Pt operator +(Pt a, Pt b) { return new Pt(a.X + b.X, a.Y + b.Y); }
        public static Pt operator -(Pt a, Pt b) { return new Pt(a.X - b.X, a.Y - b.Y); }
        public static Pt operator *(Pt a, double k) { return new Pt(a.X * k, a.Y * k); }
        public double Len() { return Math.Sqrt(X * X + Y * Y); }
        public static Pt operator -(Pt a) { return new Pt(-a.X, -a.Y); }
    }

    /// <summary>A drawing element: line, CCW arc, or full circle (DXF convention).</summary>
    public class Seg
    {
        public bool IsArc, IsCircle;
        public Pt A, B;              // line endpoints (for arcs: traversal start/end)
        public Pt C; public double R; public double A0Deg, A1Deg; // arc/circle: center, radius, CCW start/end
        public string Layer = "CUT";
        public double Length()
        {
            if (IsCircle) return 2 * Math.PI * R;
            if (!IsArc) return (B - A).Len();
            double sweep = A1Deg - A0Deg; while (sweep < 0) sweep += 360;
            return R * sweep * Math.PI / 180.0;
        }
    }

    public class Inputs
    {
        public double D = 600, d = 500, t = 0.4, K = 0.5, Density = 7.85;
        public bool UseH = true;
        public double H = 400, L = 0;
        public int n = 24, p = 1;
        // v5.0.1 默认：每条筋补料 e 6 → 5.833，最小筋间平面宽 25 → 23
        public const double DefaultE = 5.833, OldDefaultE = 6.0;
        public const double DefaultMinGap = 23, OldDefaultMinGap = 25;
        public double e = DefaultE, RibBase = 12.95, MinGap = DefaultMinGap;
        public bool FlangeOn = true;
        public double Flange = 6, NotchLen = 20;
        public double BendDeduction = 0.76;   // default: 0.4 mm, Ri=t, K=0.33, 90°
        public bool BendLayer = true, RibLines = true, RibMarks = true;
        public double MarkLen = 10;
        public bool VNotchOn = true;
        public double VWidth = 15.4, VDepth = 2;
        public bool CenterOn = true;
        public double CenterR = 0;            // 0 = auto (9% of Rb)
        public bool TextOn = true;            // TEXT layer under the piece (DXF only)
    }

    public class Result
    {
        public bool Ok; public string Error = "";
        public List<string> Warnings = new List<string>();
        public double Dm, dm, H, L, Rb, Rs, ThetaDeg, PieceAngleDeg, ConeAngleDeg;
        public int RibsPerPiece, MaxN, MaxNForP, MaxNPerPiece;
        public double GapSmall, GapBig, PitchSmall, PitchBig;
        public double GapSmallStraight;       // chord between adjacent rib lines at small end
        public bool HasGapDim;
        public Pt GapA, GapB;
        public double BigEdgeFull, SmallEdgeFull, BigEdgePiece, SmallEdgePiece;
        public double Chord, EdgeHeight, BottomInset, TopSagitta, BottomSagitta;
        public double MinX, MinY, MaxX, MaxY;
        public double BBoxW { get { return MaxX - MinX; } }
        public double BBoxH { get { return MaxY - MinY; } }
        public double Perimeter, Area, WeightPiece, WeightRect, WeightTotal;
        public Pt TopLeft, TopRight, BotLeft, BotRight; // body corners: top=small, bottom=big
        public List<Seg> Cut = new List<Seg>();
        public List<Seg> Extra = new List<Seg>();    // BEND / RIB / MARK (preview + DXF)
        public List<Seg> Center = new List<Seg>();   // CENTER layer, DXF only
        public List<Pt> Polygon = new List<Pt>();
        public List<Pt> RibTop = new List<Pt>();     // small-end (top) rib points
        public List<Pt> RibBot = new List<Pt>();     // big-end (bottom) rib points
        public double TopMidY, BotMidY;
        public Pt Apex;
        public bool HasCenter;
        public double CenterR, FlangeFlat, SuggestedBD;
        public int VNotches, VSkipped;
        public double DxfMinX, DxfMinY, DxfMaxX, DxfMaxY;
    }

    public static class Unfold
    {
        static Pt U(double a) { return new Pt(Math.Cos(a), Math.Sin(a)); }
        static Pt N(double a) { return new Pt(-Math.Sin(a), Math.Cos(a)); }
        static double Deg(double r) { return r * 180.0 / Math.PI; }
        static double Rad(double d) { return d * Math.PI / 180.0; }

        public static double SlantFromH(double Dm, double dm, double H) { double r = (Dm - dm) / 2; return Math.Sqrt(H * H + r * r); }
        public static double HFromSlant(double Dm, double dm, double L) { double r = (Dm - dm) / 2; double q = L * L - r * r; return q > 0 ? Math.Sqrt(q) : double.NaN; }

        /// <summary>Suggested bend deduction for a 90° bend, Ri = t, K = 0.33.</summary>
        public static double SuggestedBendDeduction(double t)
        {
            if (!(t > 0)) return 0;
            double Ri = t, K = 0.33, ang = Math.PI / 2;
            double BA = ang * (Ri + K * t);
            double OSSB = Math.Tan(ang / 2) * (Ri + t);
            return 2 * OSSB - BA;
        }

        public static Result Compute(Inputs inp)
        {
            Result r = new Result();
            r.SuggestedBD = SuggestedBendDeduction(inp.t);
            if (!(inp.t > 0)) { r.Error = "板厚必须大于0"; return r; }
            double off = 2 * (1 - inp.K) * inp.t;
            r.Dm = inp.D - off; r.dm = inp.d - off;
            if (!(r.dm > 0) || !(r.Dm > r.dm + 1e-6)) { r.Error = "大口外径必须大于小口外径 (圆柱暂不支持)"; return r; }
            double dr = (r.Dm - r.dm) / 2;
            if (inp.UseH) { if (!(inp.H > 0)) { r.Error = "垂直高必须大于0"; return r; } r.H = inp.H; r.L = SlantFromH(r.Dm, r.dm, inp.H); }
            else { r.L = inp.L; r.H = HFromSlant(r.Dm, r.dm, inp.L); if (double.IsNaN(r.H) || r.H <= 0) { r.Error = "母线长必须大于 (大口-小口)/2 = " + dr.ToString("0.0"); return r; } }
            r.Rb = r.L * (r.Dm / 2) / dr; r.Rs = r.L * (r.dm / 2) / dr;
            double theta = Math.PI * r.Dm / r.Rb;
            r.ThetaDeg = Deg(theta); r.ConeAngleDeg = Deg(2 * Math.Atan(dr / r.H));
            int n = Math.Max(0, inp.n), p = Math.Max(1, inp.p);
            double e = n > 0 ? inp.e : 0;

            double pitchMin = inp.MinGap + inp.RibBase;
            r.MaxN = (int)Math.Floor(Math.PI * inp.d / pitchMin);
            if (r.MaxN < 0) r.MaxN = 0;
            r.MaxNPerPiece = r.MaxN / p;
            r.MaxNForP = r.MaxNPerPiece * p;
            if (n > 0)
            {
                r.PitchSmall = Math.PI * inp.d / n; r.PitchBig = Math.PI * inp.D / n;
                r.GapSmall = r.PitchSmall - inp.RibBase; r.GapBig = r.PitchBig - inp.RibBase;
                if (r.GapSmall < inp.MinGap) r.Warnings.Add("小口筋间平面宽 " + r.GapSmall.ToString("0.0") + " < " + inp.MinGap + " mm，模具压不到！当前尺寸最多 " + r.MaxN + " 条筋，分 " + p + " 片时每片最多 " + r.MaxNPerPiece + " 条");
                if (n % p != 0) r.Warnings.Add("筋条数 " + n + " 不能被分片数 " + p + " 整除，接缝无法落在筋间正中，请调整");
            }
            r.RibsPerPiece = n > 0 ? n / p : 0;
            r.BigEdgeFull = Math.PI * r.Dm + n * e; r.SmallEdgeFull = Math.PI * r.dm + n * e;

            List<double> wedges = new List<double>();
            int k = r.RibsPerPiece;
            if (n > 0 && n % p == 0)
            {
                double a = theta / n;
                wedges.Add(a / 2); for (int i = 1; i < k; i++) wedges.Add(a); wedges.Add(a / 2);
            }
            else if (n > 0) { r.Error = "筋条数必须能被分片数整除"; return r; }
            else wedges.Add(theta / p);
            double Phi = 0; foreach (double w in wedges) Phi += w;
            r.PieceAngleDeg = Deg(Phi);
            if (Phi + (wedges.Count - 1) * e / r.Rs > 2 * Math.PI * 0.98) r.Warnings.Add("展开角接近或超过360°，请增加分片数");

            int m = wedges.Count;
            Pt[] O = new Pt[m]; double[] sa = new double[m], en = new double[m];
            Pt o = new Pt(0, 0); double psi = Math.PI / 2 - Phi / 2;
            for (int i = 0; i < m; i++)
            {
                O[i] = o; sa[i] = psi; en[i] = psi + wedges[i];
                psi = en[i];
                if (i < m - 1) o = o + N(psi) * e;
            }
            double Rb = r.Rb, Rs = r.Rs, L = r.L;

            double bd = Math.Max(0, inp.BendDeduction);
            double fNom = Math.Max(0, inp.Flange);
            r.FlangeFlat = fNom - bd / 2;
            if (inp.FlangeOn && fNom > 0 && r.FlangeFlat <= 0.05)
            {
                r.Warnings.Add("折弯扣除过大，平直折边宽 ≤ 0，已取消折边");
            }
            bool fl = inp.FlangeOn && r.FlangeFlat > 0.05 && L - 2 * inp.NotchLen > 0.5;
            if (inp.FlangeOn && fNom > 0 && !fl && r.FlangeFlat > 0.05) r.Warnings.Add("母线太短，无法加折边");
            double f = fl ? r.FlangeFlat : 0, nl = Math.Max(0, inp.NotchLen);
            if (!fl) r.FlangeFlat = 0;

            List<Seg> cut = new List<Seg>();
            Pt uR = U(sa[0]), nR = N(sa[0]) * -1;
            Pt pBR = O[0] + uR * Rs, pTR = O[0] + uR * Rb; // current: BR=small-right, TR=big-right
            if (fl)
            {
                Pt a1 = O[0] + uR * (Rs + nl), a2 = a1 + nR * f, a4 = O[0] + uR * (Rb - nl), a3 = a4 + nR * f;
                AddLine(cut, pBR, a1); AddLine(cut, a1, a2); AddLine(cut, a2, a3); AddLine(cut, a3, a4); AddLine(cut, a4, pTR);
                if (inp.BendLayer) r.Extra.Add(MkLine(a1, a4, "BEND"));
            }
            else AddLine(cut, pBR, pTR);

            // Big-end edge (currently the "top"); V notches here, then 180° rotation puts them at the bottom (下口=大口)
            double vW = inp.VWidth, vD = inp.VDepth;
            bool wantV = inp.VNotchOn && n > 0 && vW > 0.2 && vD > 0.05;
            bool[] doV = new bool[Math.Max(0, m - 1)];
            Pt[] vApex = new Pt[Math.Max(0, m - 1)];
            double[] trimS = new double[m], trimE = new double[m]; // arc length trim at start/end of each wedge
            if (wantV)
            {
                for (int i = 0; i < m - 1; i++)
                {
                    double half = vW / 2, rem = half - e / 2;
                    bool ok = true;
                    string why = "";
                    if (rem > 0)
                    {
                        if (rem > Rb * wedges[i] - 0.5 || rem > Rb * wedges[i + 1] - 0.5)
                        { ok = false; why = "距片边或邻筋太近"; }
                    }
                    else
                    {
                        if (half > e / 2 + 1e-9) { ok = false; why = "切口宽大于筋带"; }
                    }
                    if (ok)
                    {
                        doV[i] = true;
                        trimE[i] += Math.Max(0, rem);
                        trimS[i + 1] += Math.Max(0, rem);
                        Pt uu = U(en[i]);
                        Pt P = O[i] + uu * Rb + N(en[i]) * (e / 2);
                        vApex[i] = P + uu * (-vD);
                        r.VNotches++;
                    }
                    else
                    {
                        r.VSkipped++;
                        r.Warnings.Add("第 " + (i + 1) + " 条筋下口V形切口已跳过（" + why + "）");
                    }
                }
            }

            for (int i = 0; i < m; i++)
            {
                double a0 = sa[i] + (trimS[i] > 0 ? trimS[i] / Rb : 0);
                double a1 = en[i] - (trimE[i] > 0 ? trimE[i] / Rb : 0);
                if (a1 - a0 > 1e-9) cut.Add(MkArc(O[i], Rb, a0, a1, true));
                if (i < m - 1)
                {
                    if (doV[i])
                    {
                        double rem = vW / 2 - e / 2;
                        Pt vL, RR;
                        if (rem > 0)
                        {
                            vL = O[i] + U(en[i] - rem / Rb) * Rb;
                            RR = O[i + 1] + U(sa[i + 1] + rem / Rb) * Rb;
                        }
                        else
                        {
                            Pt uu = U(en[i]), nn = N(en[i]);
                            Pt P = O[i] + uu * Rb + nn * (e / 2);
                            vL = P + nn * (-vW / 2); RR = P + nn * (vW / 2);
                            Pt Q0 = O[i] + uu * Rb, Q1 = O[i + 1] + uu * Rb;
                            AddLine(cut, Q0, vL);
                            AddLine(cut, vL, vApex[i]); AddLine(cut, vApex[i], RR);
                            AddLine(cut, RR, Q1);
                            continue;
                        }
                        AddLine(cut, vL, vApex[i]); AddLine(cut, vApex[i], RR);
                    }
                    else AddLine(cut, O[i] + U(en[i]) * Rb, O[i + 1] + U(en[i]) * Rb);
                }
            }

            Pt uL = U(en[m - 1]), nLft = N(en[m - 1]);
            Pt pTL = O[m - 1] + uL * Rb, pBL = O[m - 1] + uL * Rs;
            if (fl)
            {
                Pt b1 = O[m - 1] + uL * (Rb - nl), b2 = b1 + nLft * f, b4 = O[m - 1] + uL * (Rs + nl), b3 = b4 + nLft * f;
                AddLine(cut, pTL, b1); AddLine(cut, b1, b2); AddLine(cut, b2, b3); AddLine(cut, b3, b4); AddLine(cut, b4, pBL);
                if (inp.BendLayer) r.Extra.Add(MkLine(b1, b4, "BEND"));
            }
            else AddLine(cut, pTL, pBL);

            // small-end edge (currently the bottom)
            for (int i = m - 1; i >= 0; i--)
            {
                cut.Add(MkArc(O[i], Rs, sa[i], en[i], false));
                if (i > 0) AddLine(cut, O[i] + U(sa[i]) * Rs, O[i - 1] + U(sa[i]) * Rs);
            }

            // ribs, ticks (small end only), collect points
            List<Pt> ribSmall = new List<Pt>(), ribBig = new List<Pt>();
            for (int i = 0; i < m - 1; i++)
            {
                Pt uu = U(en[i]), c = N(en[i]) * (e / 2);
                Pt bigP = O[i] + uu * Rb + c, smP = O[i] + uu * Rs + c;
                ribBig.Add(bigP); ribSmall.Add(smP);
                Pt bigEnd = doV[i] ? vApex[i] : bigP;
                if (inp.RibLines) r.Extra.Add(MkLine(smP, bigEnd, "RIB"));
                if (inp.RibMarks && inp.MarkLen > 0.05)
                    r.Extra.Add(MkLine(smP, smP + uu * inp.MarkLen, "MARK"));
            }

            // CENTER (pre-rotation): intersection of the two body side rays
            Pt apex;
            bool hasApex = LineIntersect(O[0], uR, O[m - 1], uL, out apex);
            if (!hasApex) { apex = O[0]; hasApex = (m == 1); }
            double cR = inp.CenterR > 0.05 ? inp.CenterR : 0.09 * Rb;
            if (inp.CenterOn && hasApex && cR > 0.05)
            {
                r.Center.Add(MkLine(pBR, apex, "CENTER")); // small-end body corners toward apex
                r.Center.Add(MkLine(pBL, apex, "CENTER"));
                Seg cir = new Seg(); cir.IsCircle = true; cir.C = apex; cir.R = cR; cir.Layer = "CENTER";
                r.Center.Add(cir);
                r.HasCenter = true; r.CenterR = cR; r.Apex = apex;
            }

            List<Pt> poly = BuildPoly(cut);

            // 180° rotation: small end on top, big end (下口) at the bottom, apex above
            Rot180(cut); Rot180(r.Extra); Rot180(r.Center);
            for (int i = 0; i < poly.Count; i++) poly[i] = -poly[i];
            pBR = -pBR; pTR = -pTR; pBL = -pBL; pTL = -pTL; apex = -apex;
            for (int i = 0; i < ribSmall.Count; i++) { ribSmall[i] = -ribSmall[i]; ribBig[i] = -ribBig[i]; }
            for (int i = 0; i < vApex.Length; i++) vApex[i] = -vApex[i];

            // After rotation: pBR/pBL are small-end (top), pTR/pTL are big-end (bottom).
            // X is also flipped, so former right is now left.
            double minx = 1e300, miny = 1e300, maxx = -1e300, maxy = -1e300;
            foreach (Pt q in poly) { minx = Math.Min(minx, q.X); maxx = Math.Max(maxx, q.X); miny = Math.Min(miny, q.Y); maxy = Math.Max(maxy, q.Y); }
            Pt sh = new Pt(-(minx + maxx) / 2, -miny);
            for (int i = 0; i < poly.Count; i++) poly[i] = poly[i] + sh;
            Shift(cut, sh); Shift(r.Extra, sh); Shift(r.Center, sh);
            pBR = pBR + sh; pTR = pTR + sh; pBL = pBL + sh; pTL = pTL + sh; apex = apex + sh;
            for (int i = 0; i < ribSmall.Count; i++) { ribSmall[i] = ribSmall[i] + sh; ribBig[i] = ribBig[i] + sh; }

            r.MinX = minx + sh.X; r.MaxX = maxx + sh.X; r.MinY = 0; r.MaxY = maxy - miny;
            // body corners: after 180° + X flip, pBL is small-top-right? Let's assign by position
            Pt[] sc = new Pt[] { pBR, pBL };
            Pt[] bc = new Pt[] { pTR, pTL };
            r.TopLeft = sc[0].X <= sc[1].X ? sc[0] : sc[1];
            r.TopRight = sc[0].X <= sc[1].X ? sc[1] : sc[0];
            r.BotLeft = bc[0].X <= bc[1].X ? bc[0] : bc[1];
            r.BotRight = bc[0].X <= bc[1].X ? bc[1] : bc[0];
            r.Cut = cut; r.Polygon = poly;
            r.RibTop = ribSmall; r.RibBot = ribBig;
            r.Apex = apex;

            double ymax = -1e300, ymin = 1e300;
            for (int i = 0; i < poly.Count; i++)
            {
                Pt a = poly[i], b = poly[(i + 1) % poly.Count];
                if ((a.X <= 0 && b.X > 0) || (a.X > 0 && b.X <= 0))
                { double y = a.Y + (b.Y - a.Y) * (0 - a.X) / (b.X - a.X); ymax = Math.Max(ymax, y); ymin = Math.Min(ymin, y); }
            }
            r.TopMidY = ymax; r.BotMidY = ymin;
            r.Chord = (r.TopRight - r.TopLeft).Len(); // small-end chord (top)
            r.EdgeHeight = r.TopLeft.Y - r.BotLeft.Y;
            r.BottomInset = r.BotLeft.X - r.MinX;
            r.TopSagitta = r.MaxY - r.TopLeft.Y;
            r.BottomSagitta = r.BotLeft.Y - r.MinY;

            if (ribSmall.Count >= 2)
            {
                // pick the pair closest to the centre (or the first pair to the right of centre)
                int best = 0; double bestD = 1e300;
                for (int i = 0; i < ribSmall.Count - 1; i++)
                {
                    double mid = (ribSmall[i].X + ribSmall[i + 1].X) / 2;
                    double d0 = Math.Abs(mid);
                    if (d0 < bestD) { bestD = d0; best = i; }
                }
                r.GapA = ribSmall[best]; r.GapB = ribSmall[best + 1];
                r.GapSmallStraight = (r.GapB - r.GapA).Len();
                r.HasGapDim = true;
            }

            double big = 0, small = 0;
            foreach (double w in wedges) { big += Rb * w; small += Rs * w; }
            r.BigEdgePiece = big + (m - 1) * e; r.SmallEdgePiece = small + (m - 1) * e;
            double per = 0; foreach (Seg sg in cut) per += sg.Length(); r.Perimeter = per;
            double area = Phi / 2 * (Rb * Rb - Rs * Rs) + (m - 1) * e * L;
            if (fl) area += 2 * f * (L - 2 * nl);
            area -= r.VNotches * (vW * vD / 2); // approximate triangles
            r.Area = area;
            r.WeightPiece = area * inp.t * inp.Density / 1e6;
            r.WeightRect = r.BBoxW * r.BBoxH * inp.t * inp.Density / 1e6;
            r.WeightTotal = r.WeightPiece * p;

            // DXF extents include CENTER geometry (apex + circle) so zoom-extents shows it
            r.DxfMinX = r.MinX; r.DxfMinY = r.MinY; r.DxfMaxX = r.MaxX; r.DxfMaxY = r.MaxY;
            if (r.HasCenter)
            {
                r.DxfMinX = Math.Min(r.DxfMinX, apex.X - cR);
                r.DxfMaxX = Math.Max(r.DxfMaxX, apex.X + cR);
                r.DxfMinY = Math.Min(r.DxfMinY, apex.Y - cR);
                r.DxfMaxY = Math.Max(r.DxfMaxY, apex.Y + cR);
            }
            r.Ok = true;
            return r;
        }

        static List<Pt> BuildPoly(List<Seg> cut)
        {
            List<Pt> poly = new List<Pt>();
            foreach (Seg sg in cut)
            {
                if (sg.IsCircle) continue;
                if (!sg.IsArc) { poly.Add(sg.A); continue; }
                double a0 = sg.A0Deg, a1 = sg.A1Deg; double sw = a1 - a0; while (sw < 0) sw += 360;
                int steps = Math.Max(4, (int)Math.Ceiling(sw / 0.05));
                bool fwd = (sg.A - (sg.C + U(a0 * Math.PI / 180) * sg.R)).Len() < 1e-6;
                for (int j = 0; j < steps; j++)
                {
                    double tt = fwd ? a0 + sw * j / steps : a1 - sw * j / steps;
                    poly.Add(sg.C + U(tt * Math.PI / 180) * sg.R);
                }
            }
            return poly;
        }

        static void Rot180(List<Seg> l)
        {
            foreach (Seg s in l)
            {
                s.A = -s.A; s.B = -s.B; s.C = -s.C;
                s.A0Deg += 180; s.A1Deg += 180;
            }
        }

        static bool LineIntersect(Pt p1, Pt d1, Pt p2, Pt d2, out Pt hit)
        {
            double det = d1.X * d2.Y - d1.Y * d2.X;
            if (Math.Abs(det) < 1e-12) { hit = new Pt(); return false; }
            double t = ((p2.X - p1.X) * d2.Y - (p2.Y - p1.Y) * d2.X) / det;
            hit = p1 + d1 * t;
            return true;
        }

        static void Shift(List<Seg> l, Pt sh)
        {
            foreach (Seg s in l) { s.A = s.A + sh; s.B = s.B + sh; s.C = s.C + sh; }
        }
        static void AddLine(List<Seg> l, Pt a, Pt b) { if ((b - a).Len() > 1e-9) l.Add(MkLine(a, b, "CUT")); }
        static Seg MkLine(Pt a, Pt b, string layer) { Seg s = new Seg(); s.A = a; s.B = b; s.Layer = layer; return s; }
        static Seg MkArc(Pt c, double R, double a0, double a1, bool forward)
        {
            Seg s = new Seg(); s.IsArc = true; s.C = c; s.R = R; s.A0Deg = Deg(a0); s.A1Deg = Deg(a1);
            Pt p0 = c + U(a0) * R, p1 = c + U(a1) * R;
            if (forward) { s.A = p0; s.B = p1; } else { s.A = p1; s.B = p0; }
            return s;
        }
    }
}
