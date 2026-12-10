// 六边锥台 / 直筒。对边 = 平边到平边（内切圆直径），垂直高按输入重算斜高。
// 耳朵宽不随边数变：角切 × sin(60°)。角切 100 时是 86.60254。角切改了，耳朵宽跟着变。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Sheet;

namespace HexFrustum
{
    public class Settings
    {
        public double ribMouth = 24;     // 模具压好后的筋口
        public double ribSlope = 10;     // 展开筋：斜边
        public double ribFlat = 20;      // 展开筋：平台
        public double ribRaise = 1;      // 平台比边线高 1。上下都朝 +Y，和样板一样
        public double tickLen = 20;      // 筋刻线长
        public double tickExtra = 8;     // 大小头刻线再往外偏 8；直筒不加
        public double earTipOut = 6;     // 耳朵端部再向外 6（样板量到的，未单独确认）
        public double earTipAlong = 1;   // 同时顺棱 1
        public double earTick = 2;       // 棱端刻线
        public double midW = 648;        // 开门中片宽
        public double doorGap = 3;       // 门三片间隔，也是让口
        public double cutFromTop = 150;  // 中片切断线离顶边
        public double ctrlW = 55;
        public double ctrlH = 85;
        public double midHemA = 10;      // 中片端部：先 10 平台
        public double midHemB = 15;      // 再 15 斜到边线。刻线在 10 和 25
        public double midRaise = 1.6;
        public double sideHemA = 15;     // 侧条内边：15 平台
        public double sideHemB = 20;     // 再 20 斜到边线。刻线在 15 和 35
        public double sideRaise = 2;
        public double hemTick = 2;
        public double layoutGap = 40;    // 整面之间的间距
        public double angleH = 14;       // 角度字高
        public bool textOn = false;
        public bool angleOn = true;

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public static string[] Keys = {
            "ribMouth","ribSlope","ribFlat","ribRaise","tickLen","tickExtra",
            "earTipOut","earTipAlong","earTick","midW","doorGap","cutFromTop",
            "ctrlW","ctrlH","midHemA","midHemB","midRaise","sideHemA","sideHemB","sideRaise",
            "hemTick","layoutGap","angleH" };

        public double Get(string k) { return (double)typeof(Settings).GetField(k).GetValue(this); }
        public void Set(string k, double v) { typeof(Settings).GetField(k).SetValue(this, v); }
    }

    public class Inputs
    {
        public bool Straight = false;
        public double Top = 1450, Bot = 1600, H = 690;
        public int N = 6;
        public int Ribs = 3;
        public double Pitch = 150;
        public double Corner = 100;
        public Inputs Clone() { return (Inputs)MemberwiseClone(); }
    }

    public class Result
    {
        public bool Ok;
        public string Error = "";
        public List<string> Warnings = new List<string>();
        public List<Piece> Pieces = new List<Piece>();
        public List<Note> Notes = new List<Note>();
        public List<Pt> PlanBot = new List<Pt>();
        public List<Pt> PlanTop = new List<Pt>();
        public List<Pt> PlanChamfer = new List<Pt>();
        public string Summary = "";

        public bool Straight;
        public int N, Ribs, FullCount;
        public double Top, Bot, VertH, FaceH, EarW, BendLen, Run, ThetaDeg, AngleDeg;
        public double EndFlatBot, EndFlatTop, SideFlatBot, SideFlatTop, UseMid, TickSpan;
        public double HalfBot, HalfTop, SideLenBot, SideLenTop;
        public bool ClampedMid;
    }

    public static class Model
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        public static string Fmt(double v) { return v.ToString("0.######", IC); }

        class Poly
        {
            public List<Pt> P = new List<Pt>();
            public void Add(double x, double y)
            {
                if (P.Count > 0)
                {
                    Pt z = P[P.Count - 1];
                    if (Math.Abs(z.X - x) < 1e-9 && Math.Abs(z.Y - y) < 1e-9) return;
                }
                P.Add(new Pt(x, y));
            }
            public void Add(Pt p) { Add(p.X, p.Y); }
        }

        struct Ear
        {
            public Pt T0, T1, T2, B0, B1, B2;
        }

        class Pending
        {
            public int Piece;
            public double X, Y, H;
        }

        static Seg Close(Poly poly)
        {
            if (poly.P.Count > 2)
            {
                Pt a = poly.P[0], b = poly.P[poly.P.Count - 1];
                if (Math.Abs(a.X - b.X) < 1e-8 && Math.Abs(a.Y - b.Y) < 1e-8)
                    poly.P.RemoveAt(poly.P.Count - 1);
            }
            return Seg.Poly(poly.P, null, true, "1");
        }

        static bool Fits(double c, double outer, double x0, double x1)
        {
            double lo = Math.Min(x0, x1), hi = Math.Max(x0, x1);
            return c - outer >= lo - 1e-6 && c + outer <= hi + 1e-6;
        }

        /// <summary>沿边走。平台比名义边线高 raise（+Y）。只画完全落在 x 范围内的筋。</summary>
        static void EdgeRibs(Poly poly, double xFrom, double xTo, double y, double raise, double outer, double inner, double[] centers)
        {
            List<double> cs = new List<double>();
            if (centers != null)
                foreach (double c in centers)
                    if (Fits(c, outer, xFrom, xTo)) cs.Add(c);
            cs.Sort();
            if (xTo < xFrom) cs.Reverse();
            foreach (double c in cs)
            {
                if (xTo >= xFrom)
                {
                    poly.Add(c - outer, y);
                    poly.Add(c - inner, y + raise);
                    poly.Add(c + inner, y + raise);
                    poly.Add(c + outer, y);
                }
                else
                {
                    poly.Add(c + outer, y);
                    poly.Add(c + inner, y + raise);
                    poly.Add(c - inner, y + raise);
                    poly.Add(c - outer, y);
                }
            }
            poly.Add(xTo, y);
        }

        static Ear MakeEar(double halfBot, double halfTop, double L, double earW, double tipOut, double tipAlong, bool left)
        {
            Ear e = new Ear();
            double sx = left ? -1 : 1;
            e.B0 = new Pt(sx * halfBot, 0);
            e.T0 = new Pt(sx * halfTop, L);
            // 棱线从下口走到上口。右边这条是朝中心收的，方向和左边相反。
            double dx = e.T0.X - e.B0.X, dy = e.T0.Y - e.B0.Y;
            double le = Math.Sqrt(dx * dx + dy * dy);
            double ux = le < 1e-9 ? 0 : dx / le;
            double uy = le < 1e-9 ? 1 : dy / le;
            // 耳边垂直于这条棱，朝板外。两个法向里取 x 朝外的那个，这样渐缩时下口耳朵是抬起来的，不是掉下去。
            double ox = -uy, oy = ux;
            if (ox * sx < 0) { ox = uy; oy = -ux; }
            e.B1 = new Pt(e.B0.X + ox * earW, e.B0.Y + oy * earW);
            e.T1 = new Pt(e.T0.X + ox * earW, e.T0.Y + oy * earW);
            double tx = ux * tipAlong + ox * tipOut;
            double ty = uy * tipAlong + oy * tipOut;
            e.B2 = new Pt(e.B1.X + tx, e.B1.Y + ty);
            e.T2 = new Pt(e.T1.X + tx, e.T1.Y + ty);
            return e;
        }

        static void Tick(Piece p, Pt a, Pt b, double len)
        {
            if (len <= 0.05) return;
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double L = Math.Sqrt(dx * dx + dy * dy);
            if (L < 1e-8) return;
            double s = len / L;
            p.Line(a.X, a.Y, a.X + dx * s, a.Y + dy * s, "1");
        }

        static void EarTicks(Piece p, Ear e, double len, bool withEar)
        {
            Tick(p, e.T0, e.B0, len);
            Tick(p, e.B0, e.T0, len);
            if (!withEar) return;
            Tick(p, e.T1, e.B1, len);
            Tick(p, e.B1, e.T1, len);
        }

        static void RibTicks(Piece p, double[] centers, double tickOff, double tickLen, double L, double xLo, double xHi, double outer)
        {
            if (tickLen <= 0.05 || centers == null) return;
            foreach (double c in centers)
            {
                if (!Fits(c, outer, xLo, xHi)) continue;
                p.Line(c - tickOff, L, c - tickOff, L - tickLen, "1");
                p.Line(c + tickOff, L, c + tickOff, L - tickLen, "1");
                p.Line(c - tickOff, 0, c - tickOff, tickLen, "1");
                p.Line(c + tickOff, 0, c + tickOff, tickLen, "1");
            }
        }

        static void VTick(Piece p, double x, double y, double dir, double len)
        {
            if (len <= 0.05) return;
            p.Line(x, y, x, y + dir * len, "1");
        }

        static string AngleDxf(double deg)
        {
            string n = Math.Abs(deg - Math.Round(deg)) < 1e-6
                ? ((int)Math.Round(deg)).ToString(IC)
                : deg.ToString("0.##", IC);
            return n + "%%d";
        }

        static double TextW(string dxf, double h)
        {
            string shown = (dxf ?? "").Replace("%%d", "°").Replace("%%D", "°");
            return Math.Max(8, shown.Length * h * 0.8);
        }

        static void PutAngles(List<Pending> notes, int index, double xL, double xR, double yTop, double h, string text)
        {
            // 整面、中片：上口左角、右角各一个，字在角的内侧。
            double w = TextW(text, h);
            double y = yTop - h - 4;
            notes.Add(new Pending { Piece = index, X = xL + 4, Y = y, H = h });
            notes.Add(new Pending { Piece = index, X = xR - w - 4, Y = y, H = h });
        }

        /// <summary>
        /// 侧条只在靠耳朵的外上角写一个字。外上角是耳朵外尖，不是靠近中片的耳根。
        /// 字从外尖往板内放，整段落在耳朵轮廓里面，插入点在这片的靠外一半。
        /// </summary>
        static void PutSideAngle(List<Pending> notes, int index, Piece piece, Ear ear, bool leftSide, double h, string text)
        {
            double minX = double.MaxValue, maxX = double.MinValue;
            foreach (Seg s in piece.Segs)
            {
                double a = double.MaxValue, b = double.MaxValue, c = double.MinValue, d = double.MinValue;
                s.Expand(ref a, ref b, ref c, ref d);
                if (a > c) continue;
                if (a < minX) minX = a;
                if (c > maxX) maxX = c;
            }
            double mid = (minX + maxX) / 2.0;
            string shown = (text ?? "").Replace("%%d", "°").Replace("%%D", "°");
            int chars = Math.Max(1, shown.Length);
            double lo = Math.Min(ear.T2.X, ear.T0.X), hi = Math.Max(ear.T2.X, ear.T0.X);
            double hUse = h, x = 0, y = 0;
            bool placed = false;
            for (int k = 0; k < 14; k++)
            {
                double w = chars * hUse * 0.8;
                double x0 = leftSide ? ear.T2.X + 3 : ear.T2.X - 3 - w;
                double x1 = x0 + w;
                bool outerHalf = leftSide ? x0 < mid : x0 > mid;
                bool onEar = x0 > lo + 1 && x1 < hi - 1;
                double y0e, y1e;
                bool e0 = EarTopY(ear, x0, out y0e), e1 = EarTopY(ear, x1, out y1e);
                if (outerHalf && onEar && e0 && e1)
                {
                    x = x0;
                    y = Math.Min(y0e, y1e) - 3 - hUse;
                    placed = true;
                    break;
                }
                hUse *= 0.82;
                if (hUse < 5) break;
            }
            if (!placed)
            {
                hUse = Math.Max(5, hUse);
                double w = chars * hUse * 0.8;
                x = leftSide ? Math.Min(ear.T2.X + 3, mid - 1) : Math.Max(mid + 1, ear.T2.X - 3 - w);
                y = Math.Min(ear.T2.Y, ear.T1.Y) - 3 - hUse;
            }
            notes.Add(new Pending { Piece = index, X = x, Y = y, H = hUse });
        }

        static bool EarTopY(Ear ear, double x, out double y)
        {
            if (SegY(ear.T2, ear.T1, x, out y)) return true;
            if (SegY(ear.T1, ear.T0, x, out y)) return true;
            return false;
        }

        static bool SegY(Pt a, Pt b, double x, out double y)
        {
            y = 0;
            double dx = b.X - a.X;
            if (Math.Abs(dx) < 1e-9) return false;
            double t = (x - a.X) / dx;
            if (t < -0.05 || t > 1.05) return false;
            y = a.Y + t * (b.Y - a.Y);
            return true;
        }

        static void Polygon(List<Pt> dst, double across, int n)
        {
            double ap = across / 2.0;
            double R = ap / Math.Cos(Math.PI / n);
            for (int i = 0; i < n; i++)
            {
                double ang = -Math.PI / 2.0 + Math.PI / n + i * 2.0 * Math.PI / n;
                dst.Add(new Pt(R * Math.Cos(ang), R * Math.Sin(ang)));
            }
        }

        static void Chamfer(List<Pt> dst, List<Pt> poly, double cut)
        {
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                Pt a = poly[i], b = poly[(i + 1) % n];
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double L = Math.Sqrt(dx * dx + dy * dy);
                if (L <= 2 * cut + 0.5) continue;
                double s = cut / L;
                dst.Add(new Pt(a.X + dx * s, a.Y + dy * s));
                dst.Add(new Pt(b.X - dx * s, b.Y - dy * s));
            }
        }

        static bool IsDoor(string g) { return g == "门左" || g == "门中" || g == "门右"; }

        static void Place(List<Piece> pieces, double doorGap, double layoutGap)
        {
            double x = 0;
            Piece prev = null;
            foreach (Piece p in pieces)
            {
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                foreach (Seg s in p.Segs)
                {
                    double a = double.MaxValue, b = double.MaxValue, c = double.MinValue, d = double.MinValue;
                    s.Expand(ref a, ref b, ref c, ref d);
                    if (a > c) continue;
                    if (a < x0) x0 = a; if (b < y0) y0 = b; if (c > x1) x1 = c; if (d > y1) y1 = d;
                }
                if (x0 > x1) { x0 = y0 = 0; x1 = y1 = 1; }
                if (prev != null)
                    x += (IsDoor(prev.Group) && IsDoor(p.Group) ? doorGap : layoutGap);
                p.OffX = x - x0;
                p.OffY = -y0;
                p.W = x1 - x0;
                p.H = y1 - y0;
                x += p.W;
                prev = p;
            }
        }

        public static Result Build(Inputs inp, Settings s)
        {
            Result r = new Result();
            if (s == null) s = new Settings();
            if (inp == null) inp = new Inputs();
            bool straight = inp.Straight;
            double top = straight ? inp.Bot : inp.Top;
            double bot = inp.Bot;
            double H = inp.H;
            int n = inp.N;
            int ribs = inp.Ribs;
            double pitch = inp.Pitch;
            double C = inp.Corner;

            if (n < 3 || n > 24) { r.Error = "边数要在 3 到 24 之间"; return r; }
            if (ribs < 0 || ribs > 40) { r.Error = "筋数要在 0 到 40 之间"; return r; }
            if (!(H > 0.5)) { r.Error = "垂直高必须大于 0"; return r; }
            if (!(top > 1) || !(bot > 1)) { r.Error = "对边必须大于 0"; return r; }
            if (C < 0) { r.Error = "角切不能是负数"; return r; }
            if (s.ribMouth <= 0 || s.ribSlope < 0 || s.ribFlat <= 0) { r.Error = "筋口、斜边、平台的尺寸不对"; return r; }
            if (s.midHemA < 0 || s.midHemB < 0 || s.sideHemA < 0 || s.sideHemB < 0) { r.Error = "折边刻线尺寸不能是负数"; return r; }
            if (s.doorGap < 0 || s.layoutGap < 0) { r.Error = "间距不能是负数"; return r; }
            if (!(s.midW > 20)) { r.Error = "中片宽太小"; return r; }
            if (!(s.cutFromTop > 1)) { r.Error = "切断线离顶边要大于 0"; return r; }
            if (!(s.ctrlW > 1) || !(s.ctrlH > 1)) { r.Error = "控制器口尺寸不对"; return r; }
            if (s.cutFromTop <= s.ctrlH + 1) { r.Error = "切断线以上的高度不够开控制器口"; return r; }

            double ribW = s.ribSlope * 2.0 + s.ribFlat;
            double extra = ribW - s.ribMouth;
            double outer = ribW / 2.0;
            double inner = s.ribFlat / 2.0;
            if (ribs > 1 && !(pitch > s.ribMouth + 0.5))
            { r.Error = "筋间距要大于筋口 " + Fmt(s.ribMouth) + "，否则筋会叠在一起"; return r; }

            double sideBot = bot * Math.Tan(Math.PI / n);
            double sideTop = top * Math.Tan(Math.PI / n);
            if (2 * C >= sideBot - 1 || 2 * C >= sideTop - 1)
            { r.Error = "角切太大，边长去掉两个角之后没有了"; return r; }

            double delta = (bot - top) / 2.0;
            double L = Math.Sqrt(H * H + delta * delta);
            if (s.cutFromTop >= L - 5) { r.Error = "切断线离顶边超过了面高 " + Fmt(L); return r; }
            double run = (sideBot - sideTop) / 2.0;
            double earW = C * Math.Sin(Math.PI / 3.0);
            bool withEar = earW > 0.2;
            double tipOut = withEar ? s.earTipOut : 0;
            double tipAlong = withEar ? s.earTipAlong : 0;
            double pitchU = pitch + extra;
            double[] centers = new double[ribs];
            for (int i = 0; i < ribs; i++) centers[i] = (i - (ribs - 1) / 2.0) * pitchU;
            double rOut = ribs > 0 ? Math.Abs(centers[0]) + outer : 0;

            double visible = sideBot - 2 * C;
            double need = ribs <= 0 ? 0 : (ribs - 1) * pitch + s.ribMouth;
            if (visible < need + 0.5)
            { r.Error = "下口这条边排不下 " + ribs + " 条筋（间距 " + Fmt(pitch) + "）。请减少筋、缩小间距或加大对边。"; return r; }

            double halfBot = visible / 2.0 + ribs * extra / 2.0;
            double halfTop = halfBot - run;
            if (halfBot < rOut + 0.5 || halfTop < rOut + 0.5)
            { r.Error = "展开后的边比筋窄，排不下。"; return r; }

            double hemM = s.midHemA + s.midHemB;
            double minSide = run > 0 ? run + 8 : 8;
            double maxHalf = halfBot - s.doorGap + hemM - minSide;
            double minHalf = hemM + rOut + 0.5;
            if (maxHalf < minHalf)
            { r.Error = "这面太窄，中片的筋和两端折边放不下。请减少筋、加大对边或减小角切。"; return r; }
            double useHalf = s.midW / 2.0;
            bool clamped = false;
            if (useHalf > maxHalf) { useHalf = maxHalf; clamped = true; }
            if (useHalf < minHalf) { useHalf = minHalf; clamped = true; }
            double useMid = useHalf * 2.0;
            if (clamped)
                r.Warnings.Add("中片宽 " + Fmt(s.midW) + " 在这面上放不下，已改成 " + Fmt(useMid) + "（侧条上口至少留 8 mm）。这是按面宽收的，不是样板规定的。");

            double sideFlatBot = halfBot - useHalf - s.doorGap + hemM;
            double sideFlatTop = sideFlatBot - run;
            double cutX = useHalf + s.doorGap - hemM;
            double tickOff = outer + (straight ? 0 : s.tickExtra);
            double angle = 180.0 - 180.0 / n;
            string ang = AngleDxf(angle);
            double le = Math.Sqrt(L * L + run * run);

            Ear left = MakeEar(halfBot, halfTop, L, withEar ? earW : 0, tipOut, tipAlong, true);
            Ear right = MakeEar(halfBot, halfTop, L, withEar ? earW : 0, tipOut, tipAlong, false);

            r.Straight = straight; r.N = n; r.Ribs = ribs; r.FullCount = n - 1;
            r.Top = top; r.Bot = bot; r.VertH = H; r.FaceH = L; r.EarW = earW; r.BendLen = le;
            r.Run = run; r.ThetaDeg = Math.Atan2(Math.Abs(run), L) * 180.0 / Math.PI; r.AngleDeg = angle;
            r.EndFlatBot = halfBot - rOut; r.EndFlatTop = halfTop - rOut;
            r.SideFlatBot = sideFlatBot; r.SideFlatTop = sideFlatTop; r.UseMid = useMid; r.TickSpan = tickOff * 2.0;
            r.HalfBot = halfBot; r.HalfTop = halfTop; r.SideLenBot = sideBot; r.SideLenTop = sideTop;
            r.ClampedMid = clamped;

            List<Pending> pend = new List<Pending>();
            double raise = s.ribRaise;
            for (int i = 1; i <= n - 1; i++)
            {
                Piece p = Full(left, right, centers, L, raise, outer, inner, halfBot, withEar, s, tickOff);
                p.Group = "整面"; p.Name = "整面" + i.ToString(IC);
                int idx = r.Pieces.Count;
                if (s.angleOn) PutAngles(pend, idx, left.T0.X, right.T0.X, L, s.angleH, ang);
                r.Pieces.Add(p);
            }
            Piece doorL = Side(left, true, centers, L, raise, outer, inner, cutX, withEar, s, tickOff);
            doorL.Group = "门左"; doorL.Name = "门左";
            int iL = r.Pieces.Count;
            if (s.angleOn) PutSideAngle(pend, iL, doorL, left, true, s.angleH, ang);
            r.Pieces.Add(doorL);

            Piece mid = Middle(centers, L, raise, outer, inner, useHalf, s, tickOff);
            mid.Group = "门中"; mid.Name = "门中";
            int iM = r.Pieces.Count;
            if (s.angleOn) PutAngles(pend, iM, -useHalf + hemM, useHalf - hemM, L, s.angleH, ang);
            r.Pieces.Add(mid);

            Piece doorR = Side(right, false, centers, L, raise, outer, inner, cutX, withEar, s, tickOff);
            doorR.Group = "门右"; doorR.Name = "门右";
            int iR = r.Pieces.Count;
            if (s.angleOn) PutSideAngle(pend, iR, doorR, right, false, s.angleH, ang);
            r.Pieces.Add(doorR);

            Place(r.Pieces, Math.Max(0, s.doorGap), Math.Max(0, s.layoutGap));
            if (s.angleOn)
            {
                foreach (Pending g in pend)
                {
                    Piece p = r.Pieces[g.Piece];
                    Note note = new Note();
                    note.X = g.X + p.OffX; note.Y = g.Y + p.OffY; note.H = g.H > 0 ? g.H : s.angleH; note.Text = ang; note.Layer = "TEXT";
                    r.Notes.Add(note);
                }
            }

            Polygon(r.PlanBot, bot, n);
            Polygon(r.PlanTop, top, n);
            Chamfer(r.PlanChamfer, r.PlanBot, C);
            Chamfer(r.PlanChamfer, r.PlanTop, C);

            r.Summary = (straight ? "直筒" : "渐缩")
                + "  " + n + " 边  斜高 " + Fmt(L)
                + "  耳朵 " + Fmt(earW)
                + "  " + Fmt(angle) + "°"
                + "  整面 " + (n - 1) + " + 门 3"
                + "  中片 " + Fmt(useMid)
                + (straight ? "  刻线不偏 8" : "  刻线 ±" + Fmt(tickOff));
            r.Ok = true;
            return r;
        }

        static Piece Full(Ear left, Ear right, double[] centers, double L, double raise, double outer, double inner, double halfBot, bool withEar, Settings s, double tickOff)
        {
            Piece p = new Piece();
            Poly poly = new Poly();
            poly.Add(left.T0); poly.Add(left.T1); poly.Add(left.T2);
            poly.Add(left.B2); poly.Add(left.B1); poly.Add(left.B0);
            EdgeRibs(poly, left.B0.X, right.B0.X, 0, raise, outer, inner, centers);
            poly.Add(right.B1); poly.Add(right.B2); poly.Add(right.T2); poly.Add(right.T1); poly.Add(right.T0);
            EdgeRibs(poly, right.T0.X, left.T0.X, L, raise, outer, inner, centers);
            p.Add(Close(poly));
            EarTicks(p, left, s.earTick, withEar);
            EarTicks(p, right, s.earTick, withEar);
            RibTicks(p, centers, tickOff, s.tickLen, L, -halfBot, halfBot, outer);
            return p;
        }

        static Piece Side(Ear ear, bool leftSide, double[] centers, double L, double raise, double outer, double inner, double cutX, bool withEar, Settings s, double tickOff)
        {
            Piece p = new Piece();
            double j = leftSide ? -cutX : cutX;
            double hem = s.sideHemA + s.sideHemB;
            double innerX = leftSide ? j + hem : j - hem;
            double sign = leftSide ? 1 : -1; // 从折点走向内边
            Poly poly = new Poly();
            if (leftSide)
            {
                poly.Add(ear.B0); poly.Add(ear.B1); poly.Add(ear.B2); poly.Add(ear.T2); poly.Add(ear.T1); poly.Add(ear.T0);
                EdgeRibs(poly, ear.T0.X, j, L, raise, outer, inner, centers);
                poly.Add(j + s.sideHemB, L + s.sideRaise);
                poly.Add(innerX, L + s.sideRaise);
                poly.Add(innerX, s.sideRaise);
                poly.Add(innerX - s.sideHemA, s.sideRaise);
                poly.Add(j, 0);
                EdgeRibs(poly, j, ear.B0.X, 0, raise, outer, inner, centers);
            }
            else
            {
                poly.Add(ear.T1); poly.Add(ear.T0);
                EdgeRibs(poly, ear.T0.X, j, L, raise, outer, inner, centers);
                poly.Add(j - s.sideHemB, L + s.sideRaise);
                poly.Add(innerX, L + s.sideRaise);
                poly.Add(innerX, s.sideRaise);
                poly.Add(innerX + s.sideHemA, s.sideRaise);
                poly.Add(j, 0);
                EdgeRibs(poly, j, ear.B0.X, 0, raise, outer, inner, centers);
                poly.Add(ear.B1); poly.Add(ear.B2); poly.Add(ear.T2);
            }
            p.Add(Close(poly));
            EarTicks(p, ear, s.earTick, withEar);
            // 刻线从内边量 15 和 35，朝板内
            double x15 = innerX - sign * s.sideHemA;
            double x35 = innerX - sign * hem;
            VTick(p, x15, L + s.sideRaise, -1, s.hemTick);
            VTick(p, x35, L, -1, s.hemTick);
            VTick(p, x15, s.sideRaise, 1, s.hemTick);
            VTick(p, x35, 0, 1, s.hemTick);
            double lo = Math.Min(ear.B0.X, j), hi = Math.Max(ear.B0.X, j);
            RibTicks(p, centers, tickOff, s.tickLen, L, lo, hi, outer);
            return p;
        }

        static Piece Middle(double[] centers, double L, double raise, double outer, double inner, double hw, Settings s, double tickOff)
        {
            Piece p = new Piece();
            double a = s.midHemA, b = s.midHemB, k = s.midRaise;
            double jn = a + b;
            Poly poly = new Poly();
            poly.Add(-hw, k);
            poly.Add(-hw, L + k);
            poly.Add(-hw + a, L + k);
            poly.Add(-hw + jn, L);
            EdgeRibs(poly, -hw + jn, hw - jn, L, raise, outer, inner, centers);
            poly.Add(hw - a, L + k);
            poly.Add(hw, L + k);
            poly.Add(hw, k);
            poly.Add(hw - a, k);
            poly.Add(hw - jn, 0);
            EdgeRibs(poly, hw - jn, -hw + jn, 0, raise, outer, inner, centers);
            poly.Add(-hw + a, k);
            p.Add(Close(poly));
            // 中片刻线离两端 10 和 25
            foreach (int side in new int[] { -1, 1 })
            {
                double x10 = side < 0 ? -hw + a : hw - a;
                double x25 = side < 0 ? -hw + jn : hw - jn;
                VTick(p, x10, L + k, -1, s.hemTick);
                VTick(p, x25, L, -1, s.hemTick);
                VTick(p, x10, k, 1, s.hemTick);
                VTick(p, x25, 0, 1, s.hemTick);
            }
            RibTicks(p, centers, tickOff, s.tickLen, L, -hw + jn, hw - jn, outer);
            double yCut = L - s.cutFromTop;
            p.Line(-hw, yCut, hw, yCut, "1");
            double margin = (s.cutFromTop - s.ctrlH) / 2.0;
            double y0 = yCut + margin;
            Poly hole = new Poly();
            hole.Add(-s.ctrlW / 2.0, y0 + s.ctrlH);
            hole.Add(s.ctrlW / 2.0, y0 + s.ctrlH);
            hole.Add(s.ctrlW / 2.0, y0);
            hole.Add(-s.ctrlW / 2.0, y0);
            p.Add(Close(hole));
            return p;
        }

        public static string FileName(Inputs inp, Result r)
        {
            string head = inp.Straight ? (inp.N + "边直筒") : (inp.N + "边锥台");
            if (inp.Straight)
                return head + "_" + Fmt(inp.Bot) + "_H" + Fmt(inp.H) + "_n" + inp.N + "_筋" + inp.Ribs + ".dxf";
            return head + "_" + Fmt(inp.Top) + "x" + Fmt(inp.Bot) + "_H" + Fmt(inp.H) + "_n" + inp.N + "_筋" + inp.Ribs + ".dxf";
        }

        public static void Save(Result r, Settings s, string path)
        {
            bool text = s != null && s.textOn;
            IList<Note> notes = (s != null && s.angleOn) ? r.Notes : null;
            DxfWriter.SaveWithNotes(r.Pieces, path, text, "0", false, null, notes);
        }

        public static string Report(Result r, Inputs inp)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine((inp.Straight ? "直筒" : "渐缩")
                + "  上" + Fmt(r.Top) + "  下" + Fmt(r.Bot) + "  垂直高" + Fmt(r.VertH)
                + "  边" + r.N + "  筋" + r.Ribs + "  间距" + Fmt(inp.Pitch) + "  角切" + Fmt(inp.Corner));
            sb.AppendLine("斜高 " + Fmt(r.FaceH) + "  棱边 " + Fmt(r.BendLen) + "  倾角 " + r.ThetaDeg.ToString("0.####", IC) + "°"
                + "  水平收进 " + Fmt(r.Run));
            sb.AppendLine("耳朵宽 " + Fmt(r.EarW) + "  角度 " + Fmt(r.AngleDeg) + "°"
                + "  下口端平段 " + Fmt(r.EndFlatBot) + "  上口端平段 " + Fmt(r.EndFlatTop));
            sb.AppendLine("侧条下平段 " + Fmt(r.SideFlatBot) + "  上平段 " + Fmt(r.SideFlatTop)
                + "  中片 " + Fmt(r.UseMid) + (r.ClampedMid ? "（已收）" : "")
                + "  刻线间距 " + Fmt(r.TickSpan));
            sb.AppendLine("零件 " + r.Pieces.Count + "  整面 " + r.FullCount + "  角度字 " + r.Notes.Count);
            foreach (string w in r.Warnings) sb.AppendLine("注意 " + w);
            return sb.ToString();
        }

        /// <summary>默认六边和样板切割文件的对照。数字来自这一次算出来的结果。</summary>
        public static string DiffText(Result r)
        {
            double l700 = Math.Sqrt(700.0 * 700.0 + 75.0 * 75.0);
            double xShift = r.Run * (1.0 - r.FaceH / l700);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("默认六边 1450/1600/690 和样板切割文件对照");
            sb.AppendLine("斜高 " + Fmt(r.FaceH) + "（样板 694.064）");
            sb.AppendLine("角切 100，耳朵宽 " + Fmt(r.EarW) + "（样板耳边 86.6025）");
            sb.AppendLine("下口端平段 " + Fmt(r.EndFlatBot) + "（样板 199.880），上口 " + Fmt(r.EndFlatTop) + "（样板 156.579）");
            sb.AppendLine("侧条下 " + Fmt(r.SideFlatBot) + "（样板 83.880），上 " + Fmt(r.SideFlatTop) + "（样板 40.579），中片 " + Fmt(r.UseMid));
            sb.AppendLine("筋 10-20-10 共 40，台阶 1；刻线间距 " + Fmt(r.TickSpan) + "（样板 56）");
            sb.AppendLine("棱边 " + Fmt(r.BendLen) + "，倾角 " + r.ThetaDeg.ToString("0.####", IC) + "°");
            sb.AppendLine("不一致的地方：");
            sb.AppendLine("1. 侧边按垂直高 690 重算。样板切割文件的棱边仍是高 700 的斜率，长 695.515，倾角约 3.520°。同一条棱用旧斜率走到新高度，底角 x 大约差 " + Fmt(xShift) + " mm。未改高的那张（高 700）斜高 704.006、棱边 705.337，和这套公式一致。");
            sb.AppendLine("2. 控制器口在 150 条带里水平居中、上下各 32.5。样板孔心比中片中心偏 +83.608，离顶 36.404、离切断线 28.596，不是整数。用户只说开在条带里。");
            sb.AppendLine("3. 门三片间隔 3 mm（用户确认）。样板图上左条内边到中片外缘拉开了 45.290，那是摆放。让口是 83.880+113+3=199.880。");
            sb.AppendLine("4. 耳朵端部再向外 6、顺棱 1（长 6.0828）。这是高 700 未改图上的整数，用户只确认了耳朵宽。");
            sb.AppendLine("5. 筋台阶 1 mm、中片端部 1.6、侧条 2，上下都朝展开图 +Y（上口朝外，下口朝板内），和样板一致。用户说的是 10-20-10，没有单独说台阶高度和朝向。");
            sb.AppendLine("6. 角度字样板里没有。按用户要求标在每片上口两角，下口不标。字高 " + Fmt(new Settings().angleH) + "，具体离角点多远没有规定。");
            sb.AppendLine("7. 耳朵宽不随边数变，都是角切×sin(60°)。角切改了，耳朵宽跟着变。奇数边没有平行对边，对边按内切圆直径（中心到平边的两倍），这仍是假设。");
            sb.AppendLine("8. 筋按面中心对称，展开中心距 = 间距 + (40−24)。中片宽默认 648 并且居中。面上更窄、648 放不下时，把中片收到侧条上口还留 8 mm，状态栏会写。这是假设，不是用户确认的。");
            return sb.ToString();
        }
    }
}
