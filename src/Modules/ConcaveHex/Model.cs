// 凹弧六边筒。对角是相对两个角部中点的距离，对边是相对两个面弦线的距离。
// 弧高 50、角部平面长 86.6 固定。弦长随边宽变。
// 角部展开是台阶：从弧面起 10、10、66.6 平段、10、10，共 106.6 = 86.6+20。
// 拼缝在 66.6 平段正中。刻线离侧边 33.3、43.3、53.3。
//
// 偶数边 n，角部中点半径 R：
//   对角 A = 2R
//   对边 F = 2R·cos(π/n) + 86.6·sin(π/n)
//   弦长 s = 2R·sin(π/n) − 86.6·cos(π/n)
//   弧半径 ρ = (s/2)²/(2×50) + 25
//   弧长 L = ρ·2·arccos((ρ−50)/ρ)
//   大板宽 = L + 106.6
// 奇数边没有正对的角和平行弦。对角仍按角部中点圆的直径 2R，对边仍用上面的 F。这是假设。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Sheet;

namespace ConcaveHex
{
    public class Settings
    {
        public double hem = 6;             // 接缝立边。用户确认 6，90° 对接，不搭接
        public double notch = 20;          // 上下口缺口沿高度的长度。缺口宽就是 hem
        public double tickLen = 4;         // 大板上下口刻线长。用户确认 4
        public double doorW = 400.1097;    // 样板门洞宽，用户没给数
        public double doorH = 500;         // 样板门洞高
        public double ribKeep = 70;        // 门洞靠右留下的料。用户确认
        public double ribBend = 35;        // 加强筋折弯线，离门洞右边。用户确认 35 和 70
        public double ctrlW = 88;          // 用户确认控制器口 88×55
        public double ctrlH = 55;
        public double ctrlGap = 64.236875; // 离门洞右边。样板量的，用户没确认位置
        public double panelW = 445.1097;   // 门板。用户说约 445.11×495
        public double panelH = 495;
        public double panelTickA = 10;     // 门板两侧刻线。用户确认 10/25
        public double panelTickB = 25;
        public double panelTickLen = 20;   // 刻线长度。样板是 20，用户没说长度
        public double openArc = 400;       // 封门洞上下的弯条弧长。用户说了 400
        public double openStripW = 35;     // 样板名义宽。用户没确认
        public double openStep = 15;       // 样板两端台阶。用户没确认
        public double doorArc = 395;       // 封门板上下的弯条弧长。用户说了 395
        public double doorStripW = 25;
        public double doorStep = 10;
        public double layoutGap = 40;
        public bool textOn = false;

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public static string[] Keys = {
            "hem", "notch", "tickLen",
            "doorW", "doorH", "ribKeep", "ribBend",
            "ctrlW", "ctrlH", "ctrlGap",
            "panelW", "panelH", "panelTickA", "panelTickB", "panelTickLen",
            "openArc", "openStripW", "openStep",
            "doorArc", "doorStripW", "doorStep",
            "layoutGap" };

        public double Get(string k) { return (double)typeof(Settings).GetField(k).GetValue(this); }
        public void Set(string k, double v) { typeof(Settings).GetField(k).SetValue(this, v); }
    }

    public class Inputs
    {
        public bool UseDiag = true;
        public double Diag = 1800;
        public double Flat = 1602.145727;
        public double H = 680;
        public int N = 6;
        public Inputs Clone() { return (Inputs)MemberwiseClone(); }
    }

    public class Geom
    {
        public double R, Diag, Flat, Chord, ArcR, ArcAngDeg, ArcLen, PanelW;
    }

    public class Result
    {
        public bool Ok;
        public string Error = "";
        public List<Piece> Pieces = new List<Piece>();
        public List<Seg> Plan = new List<Seg>();
        public string Summary = "";

        public int N;
        public bool Odd;
        public double Diag, Flat, Height, Radius;
        public double Chord, ArcR, ArcAngDeg, ArcLen, PanelW;
        public double DoorW, DoorH, DoorMarginX, DoorMarginY;
        public double CutW, RibKeep, RibBend;
        public double CtrlW, CtrlH, CtrlGap;
        public int PlateCount, DoorPlates, Strips;
    }

    public static class Model
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public const double Sag = 50;
        public const double Corner = 86.6;
        public const double Bend = 10;
        public const double FlatSeg = 66.6;
        public const double UnfoldAdd = 106.6;

        public static string Fmt(double v) { return v.ToString("0.######", IC); }

        public static bool GeometryAgrees(out string error)
        {
            error = null;
            if (Math.Abs(Bend * 4 + FlatSeg - UnfoldAdd) > 1e-9)
            { error = "角部台阶加起来不是 106.6"; return false; }
            if (Math.Abs(Corner + 20 - UnfoldAdd) > 1e-9)
            { error = "106.6 不等于 86.6+20"; return false; }
            if (Math.Abs(FlatSeg / 2.0 + Bend * 2.0 - UnfoldAdd / 2.0) > 1e-9)
            { error = "半个角部不是 53.3"; return false; }
            return true;
        }

        /// <summary>对角或对边，算出弦、弧、大板宽。偶数边对角是相对角部中点。奇数边见类注释。</summary>
        public static bool TryGeom(Inputs inp, out Geom g, out string error)
        {
            g = new Geom();
            error = null;
            if (inp == null) { error = "没有参数"; return false; }
            int n = inp.N;
            if (n < 3 || n > 24) { error = "边数要在 3 到 24 之间"; return false; }
            double R;
            if (inp.UseDiag)
            {
                if (!(inp.Diag > 1)) { error = "对角要大于 0"; return false; }
                R = inp.Diag / 2.0;
            }
            else
            {
                if (!(inp.Flat > 1)) { error = "对边要大于 0"; return false; }
                double cos = Math.Cos(Math.PI / n);
                R = (inp.Flat - Corner * Math.Sin(Math.PI / n)) / (2.0 * cos);
                if (!(R > 1)) { error = "对边太小，角部放不进去"; return false; }
            }
            double chord = 2.0 * R * Math.Sin(Math.PI / n) - Corner * Math.Cos(Math.PI / n);
            if (!(chord > Sag * 2.0 + 1e-6))
            { error = "这条边太短。弧高固定 50，弦长要大于 100 才是向内的劣弧"; return false; }
            double half = chord / 2.0;
            double arcR = half * half / (2.0 * Sag) + Sag / 2.0;
            double ang = 2.0 * Math.Acos((arcR - Sag) / arcR);
            double arcLen = arcR * ang;
            g.R = R;
            g.Diag = 2.0 * R;
            g.Flat = 2.0 * R * Math.Cos(Math.PI / n) + Corner * Math.Sin(Math.PI / n);
            g.Chord = chord;
            g.ArcR = arcR;
            g.ArcAngDeg = ang * 180.0 / Math.PI;
            g.ArcLen = arcLen;
            g.PanelW = arcLen + UnfoldAdd;
            return true;
        }

        public static Result Build(Inputs inp, Settings s)
        {
            Result r = new Result();
            if (s == null) s = new Settings();
            if (inp == null) inp = new Inputs();
            string geo;
            if (!GeometryAgrees(out geo)) { r.Error = geo; return r; }
            Geom g;
            string err;
            if (!TryGeom(inp, out g, out err)) { r.Error = err; return r; }
            if (!(inp.H > 1)) { r.Error = "大板高要大于 0"; return r; }
            if (s.hem < 0 || s.notch < 0) { r.Error = "接缝和缺口不能是负数"; return r; }
            if (s.notch * 2 >= inp.H - 1) { r.Error = "上下缺口太长，中间没有接缝"; return r; }
            if (s.tickLen < 0 || s.tickLen > 30) { r.Error = "刻线长度不对"; return r; }
            if (!(s.doorW > s.ribKeep + 1) || !(s.doorH > 1)) { r.Error = "门洞要比留下的 70 宽，高要大于 0"; return r; }
            if (!(s.ribKeep > s.ribBend) || !(s.ribBend > 0)) { r.Error = "加强筋折弯线要落在留下的那条料上"; return r; }
            if (s.doorW > g.PanelW + 1e-6 || s.doorH > inp.H + 1e-6)
            { r.Error = "门洞比大板大，放不下。板宽 " + Fmt(g.PanelW) + "，板高 " + Fmt(inp.H); return r; }
            if (!(s.ctrlW > 1) || !(s.ctrlH > 1)) { r.Error = "控制器口尺寸不对"; return r; }
            if (s.ctrlGap < 0) { r.Error = "控制器口不能落到门洞上"; return r; }
            if (s.ctrlH > s.doorH + 1e-6) { r.Error = "控制器口比门洞还高"; return r; }
            double marginX = (g.PanelW - s.doorW) / 2.0;
            double marginY = (inp.H - s.doorH) / 2.0;
            if (marginX + 1e-6 < s.ctrlGap + s.ctrlW)
            {
                r.Error = "控制器口出了大板右边。门洞居中后右边只剩 " + Fmt(marginX)
                    + "，控制器口还要离门洞 " + Fmt(s.ctrlGap) + "、再加宽 " + Fmt(s.ctrlW)
                    + "。位置仍按样板，没有挪。";
                return r;
            }
            if (!(s.panelW > 1) || !(s.panelH > 1)) { r.Error = "门板尺寸不对"; return r; }
            if (s.panelTickA < 0 || s.panelTickB <= s.panelTickA) { r.Error = "门板刻线要是 10 和 25 这种由外到里的两道"; return r; }
            if (s.panelTickB * 2 >= s.panelW - 1) { r.Error = "门板太窄，两侧刻线碰到了"; return r; }
            if (s.panelTickLen < 0 || s.panelTickLen * 2 >= s.panelH) { r.Error = "门板刻线太长"; return r; }
            if (s.layoutGap < 0) { r.Error = "间距不能是负数"; return r; }
            string stripErr = StripFit(s.openArc, g.ArcR, s.openStripW, s.openStep, "门洞弯条");
            if (stripErr == null) stripErr = StripFit(s.doorArc, g.ArcR, s.doorStripW, s.doorStep, "门板弯条");
            if (stripErr != null) { r.Error = stripErr; return r; }

            r.N = inp.N;
            r.Odd = inp.N % 2 != 0;
            r.Diag = g.Diag;
            r.Flat = g.Flat;
            r.Height = inp.H;
            r.Radius = g.R;
            r.Chord = g.Chord;
            r.ArcR = g.ArcR;
            r.ArcAngDeg = g.ArcAngDeg;
            r.ArcLen = g.ArcLen;
            r.PanelW = g.PanelW;
            r.DoorW = s.doorW;
            r.DoorH = s.doorH;
            r.DoorMarginX = marginX;
            r.DoorMarginY = marginY;
            r.CutW = s.doorW - s.ribKeep;
            r.RibKeep = s.ribKeep;
            r.RibBend = s.ribBend;
            r.CtrlW = s.ctrlW;
            r.CtrlH = s.ctrlH;
            r.CtrlGap = s.ctrlGap;
            r.PlateCount = inp.N;
            r.DoorPlates = 1;
            r.Strips = 4;

            List<Piece> plates = new List<Piece>();
            plates.Add(Plate(g.PanelW, inp.H, s, true));
            for (int i = 1; i < inp.N; i++) plates.Add(Plate(g.PanelW, inp.H, s, false));
            List<Piece> small = new List<Piece>();
            small.Add(DoorPanel(s));
            small.Add(BendStrip("弯条-门洞上", s.openArc, g.ArcR, s.openStripW, s.openStep));
            small.Add(BendStrip("弯条-门洞下", s.openArc, g.ArcR, s.openStripW, s.openStep));
            small.Add(BendStrip("弯条-门板上", s.doorArc, g.ArcR, s.doorStripW, s.doorStep));
            small.Add(BendStrip("弯条-门板下", s.doorArc, g.ArcR, s.doorStripW, s.doorStep));

            PlaceRow(plates, 0, s.layoutGap);
            double rowH = 0;
            for (int i = 0; i < plates.Count; i++) if (plates[i].H > rowH) rowH = plates[i].H;
            PlaceRow(small, rowH + s.layoutGap, s.layoutGap);
            r.Pieces.AddRange(plates);
            r.Pieces.AddRange(small);
            BuildPlan(r, g, inp.N);

            string odd = r.Odd ? "　奇数边按假设" : "";
            r.Summary = "对角 " + Fmt(r.Diag) + "　对边 " + Fmt(r.Flat) + "　高 " + Fmt(r.Height)
                + "　" + r.N + " 边　弦 " + Fmt(r.Chord) + "　弧长 " + Fmt(r.ArcLen)
                + "　板宽 " + Fmt(r.PanelW) + "　大板 " + r.PlateCount + "（开门 1）" + odd;
            r.Ok = true;
            return r;
        }

        static string StripFit(double arcLen, double radius, double nominal, double step, string name)
        {
            if (!(arcLen > 1)) return name + "的弧长要大于 0";
            if (!(nominal > 1)) return name + "的宽度要大于 0";
            if (!(step > 0)) return name + "的台阶要大于 0";
            if (!(radius > 1)) return name + "没有圆弧半径";
            double theta = arcLen / radius;
            if (!(theta < Math.PI - 1e-6))
                return name + "的弧长 " + Fmt(arcLen) + " 在半径 " + Fmt(radius) + " 上超过了半圆";
            double sag = radius * (1.0 - Math.Cos(theta / 2.0));
            if (!(nominal + sag > step + 0.5))
                return name + "的台阶比条子还宽";
            return null;
        }

        static Piece Plate(double w, double h, Settings s, bool door)
        {
            Piece p = new Piece();
            p.Group = door ? "开门大板" : "大板";
            p.Name = door ? "大板-开门" : "大板";
            AddOutline(p, w, h, s.hem, s.notch);
            AddCornerTicks(p, w, h, s.tickLen);
            if (door) AddDoor(p, w, h, s);
            return p;
        }

        static void AddOutline(Piece p, double w, double h, double hem, double notch)
        {
            Pt[] pts = new Pt[] {
                new Pt(0, 0),
                new Pt(0, notch),
                new Pt(-hem, notch),
                new Pt(-hem, h - notch),
                new Pt(0, h - notch),
                new Pt(0, h),
                new Pt(w, h),
                new Pt(w, h - notch),
                new Pt(w + hem, h - notch),
                new Pt(w + hem, notch),
                new Pt(w, notch),
                new Pt(w, 0)
            };
            p.Add(Seg.Poly(pts, null, true, "1"));
        }

        static void AddCornerTicks(Piece p, double w, double h, double len)
        {
            if (len <= 1e-9) return;
            double[] x = new double[] { FlatSeg / 2.0, FlatSeg / 2.0 + Bend, FlatSeg / 2.0 + Bend * 2.0 };
            for (int i = 0; i < x.Length; i++)
            {
                p.Line(x[i], h - len, x[i], h, "1");
                p.Line(x[i], 0, x[i], len, "1");
                p.Line(w - x[i], h - len, w - x[i], h, "1");
                p.Line(w - x[i], 0, w - x[i], len, "1");
            }
        }

        static void AddDoor(Piece p, double w, double h, Settings s)
        {
            double x0 = (w - s.doorW) / 2.0;
            double y0 = (h - s.doorH) / 2.0;
            double x1 = x0 + s.doorW;
            double y1 = y0 + s.doorH;
            double cutR = x1 - s.ribKeep;
            Pt[] hole = new Pt[] {
                new Pt(x0, y0), new Pt(cutR, y0), new Pt(cutR, y1), new Pt(x0, y1)
            };
            p.Add(Seg.Poly(hole, null, true, "1"));
            p.Line(x1 - s.ribBend, y0, x1 - s.ribBend, y1, "2");
            double cx0 = x1 + s.ctrlGap;
            double cy1 = y1;
            double cy0 = y1 - s.ctrlH;
            Pt[] ctrl = new Pt[] {
                new Pt(cx0, cy0), new Pt(cx0 + s.ctrlW, cy0), new Pt(cx0 + s.ctrlW, cy1), new Pt(cx0, cy1)
            };
            p.Add(Seg.Poly(ctrl, null, true, "1"));
        }

        static Piece DoorPanel(Settings s)
        {
            Piece p = new Piece();
            p.Group = "门板";
            p.Name = "门板";
            Pt[] rect = new Pt[] {
                new Pt(0, 0), new Pt(s.panelW, 0), new Pt(s.panelW, s.panelH), new Pt(0, s.panelH)
            };
            p.Add(Seg.Poly(rect, null, true, "1"));
            if (s.panelTickLen > 1e-9)
            {
                double[] off = new double[] { s.panelTickA, s.panelTickB };
                for (int i = 0; i < off.Length; i++)
                {
                    double xL = off[i];
                    double xR = s.panelW - off[i];
                    p.Line(xL, 0, xL, s.panelTickLen, "2");
                    p.Line(xR, 0, xR, s.panelTickLen, "2");
                    p.Line(xL, s.panelH - s.panelTickLen, xL, s.panelH, "2");
                    p.Line(xR, s.panelH - s.panelTickLen, xR, s.panelH, "2");
                }
            }
            return p;
        }

        /// <summary>
        /// 弯条：弧朝离开直边的方向鼓，半径是当前面的圆弧半径，弧长用参数。
        /// 直边平行于弦，离弦 = 名义宽 + 这条弯条自己的弧高。两端台阶沿长度和深度都是 step。
        /// 样板门洞条名义宽 35、台阶 15；门板条名义宽 25、台阶 10。这组关系是照样板量的。
        /// </summary>
        static Piece BendStrip(string name, double arcLen, double radius, double nominal, double step)
        {
            double theta = arcLen / radius;
            double chord = 2.0 * radius * Math.Sin(theta / 2.0);
            double sag = radius * (1.0 - Math.Cos(theta / 2.0));
            double endGap = nominal + sag;
            double leg = endGap - step;
            double bul = -Math.Tan(theta / 4.0);
            Pt[] pts = new Pt[] {
                new Pt(0, 0),
                new Pt(chord, 0),
                new Pt(chord, -leg),
                new Pt(chord - step, -leg),
                new Pt(chord - step, -endGap),
                new Pt(step, -endGap),
                new Pt(step, -leg),
                new Pt(0, -leg)
            };
            double[] b = new double[] { bul, 0, 0, 0, 0, 0, 0, 0 };
            Piece p = new Piece();
            p.Group = "弯条";
            p.Name = name;
            p.Add(Seg.Poly(pts, b, true, "1"));
            return p;
        }

        static void BuildPlan(Result r, Geom g, int n)
        {
            double half = Corner / 2.0;
            for (int k = 0; k < n; k++)
            {
                double th = 2.0 * Math.PI * k / n;
                double th2 = 2.0 * Math.PI * (k + 1) / n;
                Pt v = Polar(g.R, th);
                Pt t = new Pt(-Math.Sin(th), Math.Cos(th));
                Pt plus = new Pt(v.X + t.X * half, v.Y + t.Y * half);
                Pt minus = new Pt(v.X - t.X * half, v.Y - t.Y * half);
                r.Plan.Add(Seg.Line(minus.X, minus.Y, plus.X, plus.Y, "0"));

                Pt v2 = Polar(g.R, th2);
                Pt t2 = new Pt(-Math.Sin(th2), Math.Cos(th2));
                Pt end = new Pt(v2.X - t2.X * half, v2.Y - t2.Y * half);
                double dx = end.X - plus.X, dy = end.Y - plus.Y;
                double chord = Math.Sqrt(dx * dx + dy * dy);
                double lx = -dy, ly = dx;
                double mx = (plus.X + end.X) / 2.0, my = (plus.Y + end.Y) / 2.0;
                double inward = lx * (-mx) + ly * (-my);
                double mag = Math.Tan(g.ArcAngDeg * Math.PI / 180.0 / 4.0);
                double bul = inward > 0 ? -mag : mag;
                List<Pt> arc = new List<Pt>();
                arc.Add(plus); arc.Add(end);
                List<double> bb = new List<double>();
                bb.Add(bul); bb.Add(0);
                r.Plan.Add(Seg.Poly(arc, bb, false, "0"));
            }
        }

        static Pt Polar(double r, double th) { return new Pt(r * Math.Cos(th), r * Math.Sin(th)); }

        static void PlaceRow(List<Piece> row, double y, double gap)
        {
            double x = 0;
            for (int i = 0; i < row.Count; i++)
            {
                Piece p = row[i];
                double x0, y0, x1, y1;
                Bounds(p, out x0, out y0, out x1, out y1);
                p.OffX = x - x0;
                p.OffY = y - y0;
                p.W = x1 - x0;
                p.H = y1 - y0;
                x += p.W + gap;
            }
        }

        public static void Bounds(Piece p, out double x0, out double y0, out double x1, out double y1)
        {
            x0 = double.MaxValue; y0 = double.MaxValue; x1 = double.MinValue; y1 = double.MinValue;
            foreach (Seg s in p.Segs)
            {
                double a = double.MaxValue, b = double.MaxValue, c = double.MinValue, d = double.MinValue;
                s.Expand(ref a, ref b, ref c, ref d);
                if (a > c) continue;
                if (a < x0) x0 = a; if (b < y0) y0 = b; if (c > x1) x1 = c; if (d > y1) y1 = d;
            }
            if (x0 > x1) { x0 = y0 = 0; x1 = y1 = 1; }
        }

        /// <summary>凸度弧的中点。负凸度偏到行进方向左侧，和 Sheet 的外接框同一套。</summary>
        public static void BulgeMid(Pt a, Pt b, double bulge, out double x, out double y)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            double mx = (a.X + b.X) / 2.0, my = (a.Y + b.Y) / 2.0;
            if (len < 1e-12 || Math.Abs(bulge) < 1e-15) { x = mx; y = my; return; }
            double theta = 4.0 * Math.Atan(bulge);
            double radius = len * (1.0 + bulge * bulge) / (4.0 * Math.Abs(bulge));
            double nx = -dy / len, ny = dx / len;
            double half = len / 2.0;
            double sag = radius - Math.Sqrt(Math.Max(0, radius * radius - half * half));
            if (Math.Abs(theta) > Math.PI) sag = 2.0 * radius - sag;
            double s = bulge < 0 ? 1.0 : -1.0;
            x = mx + nx * s * sag;
            y = my + ny * s * sag;
        }

        public static string FileName(Result r)
        {
            string tail = r.N == 6 ? "" : "_n" + r.N.ToString(IC);
            return "凹弧六边筒_对角" + Fmt(r.Diag) + "_高" + Fmt(r.Height) + tail + ".dxf";
        }

        public static void Save(Result r, Settings s, string path)
        {
            bool text = s != null && s.textOn;
            DxfWriter.Save(r.Pieces, path, text, "0", false, new string[] { "2" });
        }

        public static string Report(Result r)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("对角 " + Fmt(r.Diag) + "  对边 " + Fmt(r.Flat) + "  高 " + Fmt(r.Height) + "  边数 " + r.N);
            sb.AppendLine("角部中点半径 " + Fmt(r.Radius));
            sb.AppendLine("弦长 " + Fmt(r.Chord) + "  弧半径 " + Fmt(r.ArcR)
                + "  圆心角 " + r.ArcAngDeg.ToString("0.######", IC) + "°  弧长 " + Fmt(r.ArcLen));
            sb.AppendLine("大板宽 " + Fmt(r.PanelW) + " = 弧长 + " + Fmt(UnfoldAdd)
                + "  高 " + Fmt(r.Height));
            sb.AppendLine("门洞 " + Fmt(r.DoorW) + "×" + Fmt(r.DoorH)
                + "  居中，左右边距 " + Fmt(r.DoorMarginX) + "  上下边距 " + Fmt(r.DoorMarginY));
            sb.AppendLine("开口切掉 " + Fmt(r.CutW) + "×" + Fmt(r.DoorH)
                + "  留下 " + Fmt(r.RibKeep) + "  折弯线离门洞右边 " + Fmt(r.RibBend));
            sb.AppendLine("控制器口 " + Fmt(r.CtrlW) + "×" + Fmt(r.CtrlH)
                + "  离门洞右边 " + Fmt(r.CtrlGap) + "  上边和门洞上边对齐");
            sb.AppendLine("件数 大板 " + r.PlateCount + "（开门 " + r.DoorPlates + "） 门板 1  弯条 " + r.Strips);
            if (r.Odd) sb.AppendLine("奇数边没有正对的角。对角按角部中点圆的直径，对边按中心到弦距离的两倍。这是假设。");
            return sb.ToString();
        }

        public static string FormulaText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("设边数 n，角部平面长 C = 86.6，弧高 h = 50。角部中点在半径 R 的圆上。");
            sb.AppendLine("对角 A = 2R。偶数边就是左右两个角部中点的距离。");
            sb.AppendLine("对边 F = 2R·cos(π/n) + C·sin(π/n)。偶数边就是上下两根弦线的距离。");
            sb.AppendLine("弦长 s = 2R·sin(π/n) − C·cos(π/n)。");
            sb.AppendLine("弧半径 ρ = (s/2)² / (2h) + h/2。圆心角 α = 2·arccos((ρ−h)/ρ)。弧长 L = ρ·α。");
            sb.AppendLine("大板宽 = L + 106.6。106.6 = 10+10+66.6+10+10 = 86.6+20。");
            sb.AppendLine("半个角部 53.3。刻线离侧边 33.3、43.3、53.3，分别是平段一半、再加 10、再加 10。");
            sb.AppendLine("n = 6、对角 1800、C = 86.6：");
            sb.AppendLine("R = 900");
            sb.AppendLine("s = 900 − 86.6×√3/2 = 825.002200");
            sb.AppendLine("F = 900×√3 + 43.3 = 1602.145727");
            sb.AppendLine("ρ = 1726.571575，L = 833.059390，板宽 = 939.659390");
            sb.AppendLine("样板俯视图把角部画成 86.6025，弦 825.000035，弧长 833.057246，板宽 939.657200。");
            sb.AppendLine("按用户确认的 86.6，弦、弧长、板宽各大约多 0.002。刻线仍是 33.3 / 43.3 / 53.3，和样板一致。");
            return sb.ToString();
        }

        public static string SampleDiff(Result r)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("样板（对角 1800、高 680、6 边）逐项");
            Line(sb, "大板高", 680, r.Height);
            Line(sb, "对角", 1800, r.Diag);
            Line(sb, "弦长", 825.000035, r.Chord);
            Line(sb, "弧半径", 1726.562644, r.ArcR);
            Line(sb, "弧长", 833.057246, r.ArcLen);
            Line(sb, "大板宽", 939.6572, r.PanelW);
            sb.AppendLine("角部平面 样板俯视图 86.6025，本次按 86.6。展开加长都是 106.6。");
            sb.AppendLine("刻线离侧边 33.3 / 43.3 / 53.3，长 4。和样板一致。");
            sb.AppendLine("接缝外凸 6，上下缺口 20。和样板一致。外侧竖边 " + Fmt(r.Height - 40) + "（样板 640）。");
            sb.AppendLine("门洞 " + Fmt(r.DoorW) + "×" + Fmt(r.DoorH) + " 居中。样板 400.1097×500，左右各 269.77375，上下各 90。");
            sb.AppendLine("本次左右边距 " + Fmt(r.DoorMarginX) + "，上下边距 " + Fmt(r.DoorMarginY) + "。板宽多了约 0.002，边距各多一半。");
            sb.AppendLine("开口宽 " + Fmt(r.CutW) + " = 400.1097 − 70。留下 70，折弯线在 35。样板把 400.1097 的整框和 35、70 两道线都画了出来。");
            sb.AppendLine("控制器口 " + Fmt(r.CtrlW) + "×" + Fmt(r.CtrlH) + "，离门洞右边 " + Fmt(r.CtrlGap) + "，上边对齐。样板 88×55，间隙 64.236875。");
            sb.AppendLine("门板 445.1097×495，刻线 10/25、长 20。弯条弧长 400 和 395，各 2 根。");
            return sb.ToString();
        }

        static void Line(StringBuilder sb, string name, double sample, double now)
        {
            double d = now - sample;
            sb.AppendLine(name + "  样板 " + Fmt(sample) + "  本次 " + Fmt(now) + "  差 " + Fmt(d));
        }

        public static string UnconfirmedNotes()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("照样板取、用户没有单独确认的：");
            sb.AppendLine("1. 门洞 400.1097×500，在大板上居中。样板因此左右各 269.77375、上下各 90。用户没给门洞尺寸，也没说边距锁死 90。高度改了仍居中。");
            sb.AppendLine("2. 控制器口在门洞右边 64.236875，上边和门洞上边齐平。用户只确认右边是 88×55 的控制器口。");
            sb.AppendLine("3. 门板 445.1097×495，数量 1。用户说约 445.11×495。刻线长 20 是样板量的，用户只确认两侧 10/25。门板宽比门洞多 45、高少 5，是两个独立的样板尺寸，没有写成联动公式。");
            sb.AppendLine("4. 弯条每种 2 根：弧长 400 的封门洞上下，弧长 395 的封门板上下。数量用户没有单独确认，按这个做。");
            sb.AppendLine("5. 弯条直边平行于弦，离弦 = 名义宽 + 这条弯条自己的弧高。门洞条名义宽 35、两端台阶 15；门板条名义宽 25、台阶 10。弧朝离开直边的方向鼓，半径用当前面的圆弧半径。样板门洞条弧高 11.571，离弦 46.571，端头 31.571。这些用户没确认。");
            sb.AppendLine("6. 弯条弧长 400 和 395 不随对角、边数变。半径随面的圆弧变。用户只说了样板的弧长。");
            sb.AppendLine("7. 开门的是第 1 块大板，其余没有门。用户说只有一块开门，没说是哪一块。");
            sb.AppendLine("8. 4 mm 刻线和样板一样画在轮廓层（图层 1）。门口 35 的折弯线、门板 10/25 刻线在图层 2，切割时可以不选。70 的位置就是开口的右边，不再另画一条重合的线。");
            sb.AppendLine("9. 角部平面长用 86.6，不用样板俯视图量到的 86.6025。弦、弧长、板宽因此大约多 0.002。刻线位置仍是样板的 33.3 / 43.3 / 53.3。");
            sb.AppendLine("10. 零件间距 40，只为排开，不照样板摆放。俯视图只在预览里，不进 DXF。不扣板厚。");
            sb.AppendLine("11. 边数限制在 3 到 24。这是程序限制。");
            sb.AppendLine("12. 奇数边没有正对的角，也没有两根平行弦。对角按角部中点圆的直径 2R，对边按中心到弦距离的两倍，式子和偶数边一样。用户的例子是 8，这条是假设。");
            return sb.ToString();
        }

        public static string OtherSideNotes()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("边数不是 6 时，下面这些照六边样板沿用，用户没有说过要跟着改：");
            sb.AppendLine("- 门洞仍是 400.1097×500，仍居中。仍只开一块。板变窄以后如果放不下，会提示，不缩小、不挪。");
            sb.AppendLine("- 控制器口仍是 88×55，离门洞右边 64.236875，上边对齐。放不进右边就提示。");
            sb.AppendLine("- 留下的 70 和折弯线 35、接缝 6、缺口 20、刻线 4 mm 和 33.3/43.3/53.3。角部 86.6 和弧高 50 仍固定。");
            sb.AppendLine("- 门板 445.1097×495，刻线 10/25。弯条弧长仍是 400 和 395，名义宽 35/25，台阶 15/10，各 2 根。半径改用这一边的圆弧半径。");
            return sb.ToString();
        }
    }
}
