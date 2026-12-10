// 角柱六边筒。输入是外圆直径和边数（默认 6）：角柱两个外角落在这个圆上。
// 两侧壁竖直、相距 103、长 57，柱子不随直径变，也不随边数变。
// 板身宽 W = 2*y*sin(π/n) - 103*cos(π/n)，y = sqrt(R^2-51.5^2)-57。
// n=6 时就是 sqrt(R^2-51.5^2)-57-103*sqrt(3)/2。
// 直径 2000 / 1800 / 2200、六边时，四舍五入到 0.001 mm 是 852.472 / 752.325 / 952.593。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Sheet;

namespace CornerHex
{
    public class Settings
    {
        public double hem = 20;           // 大板折边。用户确认上下各 20；左右照样板也是 20
        public double holeDia = 10;       // 样板 φ10，用户没给孔径
        public double holeFromEnd = 71;   // 孔心离板身 / 角柱上下边
        public double holeFromSide = 10;  // 角柱离左右边；大板离板身，伸进左右折边
        public double tickLen = 2;
        public double doorW = 406;
        public double doorH = 506;
        public double ctrlGap = 76;       // 控制器口离门洞右边
        public double ctrlW = 55;
        public double ctrlH = 88;
        public double panelW = 450;       // 门板外廓，取样板台阶片，用户没确认
        public double panelH = 550;
        public double panelCut = 35;      // 四角 45°，直角边长。样板角部占直边 35
        public double layoutGap = 40;
        public bool textOn = false;

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public static string[] Keys = {
            "hem", "holeDia", "holeFromEnd", "holeFromSide", "tickLen",
            "doorW", "doorH", "ctrlGap", "ctrlW", "ctrlH",
            "panelW", "panelH", "panelCut", "layoutGap" };

        public double Get(string k) { return (double)typeof(Settings).GetField(k).GetValue(this); }
        public void Set(string k, double v) { typeof(Settings).GetField(k).SetValue(this, v); }
    }

    public class Inputs
    {
        public double D = 2000;
        public double H = 680;
        public int N = 6;
        public Inputs Clone() { return (Inputs)MemberwiseClone(); }
    }

    public class Result
    {
        public bool Ok;
        public string Error = "";
        public List<Piece> Pieces = new List<Piece>();
        public List<Pt> Plan = new List<Pt>();
        public List<Pt> PlanPink = new List<Pt>();
        public string Summary = "";

        public int N;
        public double Diameter, Height, BodyW, OutlineW, OutlineH;
        public double ColumnW, ColumnH, CapH;
        public double DoorW, DoorH, DoorMarginX, DoorMarginY;
        public double CtrlW, CtrlH, CtrlGap;
        public double PanelW, PanelH, PanelCut;
        public double PlanEdge, OuterCornerR;
        public int PlateCount, DoorPlates, Columns, Caps;
    }

    public static class Model
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public const double WallGap = 103;
        public const double WallLen = 57;
        public const double EndLap = 20;
        public const double NotchDepth = 10;
        public const double CapBottom = 106;
        public const double CapTop = 86;
        public const double CapChamfer = 20;
        /// <summary>封口片竖直边。用户没给，从样板量的。</summary>
        public const double CapSide = 56.66852264521;
        public const double PinkLen = 20;

        // 展开顺序：左侧壁、外平边走到凹口再出来、右侧壁。和样板刻线间距一致。
        static readonly double[] Profile = { 57, 19, 10, 20, 10, 25, 10, 20, 10, 19, 57 };
        static readonly double[] FaceDx = { 19, 0, 20, 0, 25, 0, 20, 0, 19 };
        static readonly double[] FaceDy = { 0, -10, 0, 10, 0, -10, 0, 10, 0 };

        public static string Fmt(double v) { return v.ToString("0.######", IC); }

        public static double CapRun() { return (CapBottom - CapTop) / 2.0; }

        public static double CapRise()
        {
            double run = CapRun();
            return Math.Sqrt(CapChamfer * CapChamfer - run * run);
        }

        public static double ColumnWidth()
        {
            double w = EndLap * 2;
            for (int i = 0; i < Profile.Length; i++) w += Profile[i];
            return w;
        }

        public static double[] ColumnTickX()
        {
            double[] t = new double[Profile.Length + 1];
            double x = EndLap;
            for (int i = 0; i < t.Length; i++)
            {
                t[i] = x;
                if (i < Profile.Length) x += Profile[i];
            }
            return t;
        }

        /// <summary>
        /// 外圆直径和边数 → 大板板身宽。角柱固定。
        /// 六边仍用 y - 103*√3/2，和改边数之前的式子相同。
        /// </summary>
        public static bool TryBodyWidth(double diameter, int n, out double width, out string error)
        {
            width = 0;
            error = null;
            if (n < 3 || n > 24) { error = "边数要在 3 到 24 之间"; return false; }
            if (!(diameter > WallGap)) { error = "外圆直径太小，角柱两个外角放不进圆"; return false; }
            double R = diameter / 2.0;
            double half = WallGap / 2.0;
            double d = Math.Sqrt(R * R - half * half);
            double yIn = d - WallLen;
            if (n == 6)
                width = yIn - WallGap * Math.Sqrt(3.0) / 2.0;
            else
                width = 2.0 * yIn * Math.Sin(Math.PI / n) - WallGap * Math.Cos(Math.PI / n);
            if (!(width > 1)) { error = "这个直径和边数下，大板板身没有宽度"; return false; }
            return true;
        }

        public static Result Build(Inputs inp, Settings s)
        {
            Result r = new Result();
            if (inp == null || s == null) { r.Error = "没有参数"; return r; }
            string err;
            double bodyW;
            int n = inp.N;
            if (!TryBodyWidth(inp.D, n, out bodyW, out err)) { r.Error = err; return r; }
            if (!(inp.H > 1)) { r.Error = "成品高要大于 0"; return r; }
            if (s.hem < 0 || s.tickLen < 0 || s.holeDia <= 0) { r.Error = "折边、刻线、孔径不对"; return r; }
            if (s.holeFromEnd <= 0 || s.holeFromSide <= 0) { r.Error = "孔的位置不对"; return r; }
            if (!(s.doorW > 1) || !(s.doorH > 1)) { r.Error = "门洞尺寸不对"; return r; }
            if (s.doorW > bodyW + 1e-6 || s.doorH > inp.H + 1e-6) { r.Error = "门洞比板身大，放不下"; return r; }
            if (!(s.ctrlW > 1) || !(s.ctrlH > 1)) { r.Error = "控制器口尺寸不对"; return r; }
            if (s.ctrlGap < 0) { r.Error = "控制器口不能落到门洞上"; return r; }
            double marginX = (bodyW - s.doorW) / 2.0;
            double marginY = (inp.H - s.doorH) / 2.0;
            double ctrlLeft = marginX + s.doorW + s.ctrlGap;
            double ctrlRight = ctrlLeft + s.ctrlW;
            double ctrlBottom = marginY + s.doorH - s.ctrlH;
            if (ctrlRight > bodyW + 1e-6)
            {
                r.Error = "控制器口出了板身右边。板身宽 " + Fmt(bodyW)
                    + "，门洞居中后右边只剩 " + Fmt(bodyW - (marginX + s.doorW))
                    + "，控制器口还要离门洞 " + Fmt(s.ctrlGap) + "、再加宽 " + Fmt(s.ctrlW)
                    + "。位置仍按六边那组数，没有挪。";
                return r;
            }
            if (ctrlBottom < -1e-6) { r.Error = "控制器口出了板身下边"; return r; }
            if (!(s.panelW > 1) || !(s.panelH > 1)) { r.Error = "门板尺寸不对"; return r; }
            if (s.panelCut < 0) { r.Error = "门板切角不能是负数"; return r; }
            if (s.panelCut * 2 >= s.panelW - 1e-6 || s.panelCut * 2 >= s.panelH - 1e-6)
            { r.Error = "门板四角切得太多，直边没有了"; return r; }
            if (s.layoutGap < 0) { r.Error = "间距不能是负数"; return r; }

            double rad = s.holeDia / 2.0;
            if (s.holeFromEnd < rad || inp.H - s.holeFromEnd < rad)
            { r.Error = "孔离上下边太近，出了板"; return r; }
            if (s.hem + 1e-9 < s.holeFromSide + rad)
            { r.Error = "大板折边太窄，孔出了折边"; return r; }
            if (EndLap + 1e-9 < s.holeFromSide + rad)
            { r.Error = "角柱两端留边太窄，孔出了边"; return r; }
            if (s.tickLen > 30) { r.Error = "刻线太长"; return r; }

            string geo;
            if (!GeometryAgrees(out geo)) { r.Error = geo; return r; }

            double colW = ColumnWidth();
            if (Math.Abs(colW - 297) > 1e-6) { r.Error = "角柱展开宽不是 297"; return r; }

            r.N = n;
            r.Diameter = inp.D;
            r.Height = inp.H;
            r.BodyW = bodyW;
            r.OutlineW = bodyW + 2 * s.hem;
            r.OutlineH = inp.H + 2 * s.hem;
            r.ColumnW = colW;
            r.ColumnH = inp.H;
            r.CapH = CapSide + CapRise();
            r.DoorW = s.doorW;
            r.DoorH = s.doorH;
            r.DoorMarginX = marginX;
            r.DoorMarginY = marginY;
            r.CtrlW = s.ctrlW;
            r.CtrlH = s.ctrlH;
            r.CtrlGap = s.ctrlGap;
            r.PanelW = s.panelW;
            r.PanelH = s.panelH;
            r.PanelCut = s.panelCut;

            List<Pt> plan, pink;
            double edge, cornerR;
            BuildPlan(inp.D, n, out plan, out pink, out edge, out cornerR);
            if (Math.Abs(edge - bodyW) > 1e-4)
            { r.Error = "俯视边长和板身宽对不上"; return r; }
            if (Math.Abs(cornerR - inp.D / 2.0) > 1e-4)
            { r.Error = "角柱外角没有落在外圆上"; return r; }
            r.Plan = plan;
            r.PlanPink = pink;
            r.PlanEdge = edge;
            r.OuterCornerR = cornerR;

            List<Piece> plates = new List<Piece>();
            plates.Add(MakePlate(true, bodyW, inp.H, s, "开门大板"));
            for (int i = 1; i < n; i++)
                plates.Add(MakePlate(false, bodyW, inp.H, s, "大板"));
            List<Piece> cols = new List<Piece>();
            for (int i = 0; i < n; i++)
                cols.Add(MakeColumn(inp.H, s));
            List<Piece> caps = new List<Piece>();
            for (int i = 0; i < n * 2; i++)
                caps.Add(MakeCap());
            Piece door = MakeDoorPanel(s);

            double y = 0;
            PlaceRow(plates, y, s.layoutGap);
            y += r.OutlineH + s.layoutGap;
            PlaceRow(cols, y, s.layoutGap);
            y += inp.H + s.layoutGap;
            PlaceRow(caps, y, s.layoutGap);
            y += r.CapH + s.layoutGap;
            door.OffX = 0;
            door.OffY = y;

            r.Pieces.AddRange(plates);
            r.Pieces.AddRange(cols);
            r.Pieces.AddRange(caps);
            r.Pieces.Add(door);

            r.PlateCount = plates.Count;
            r.DoorPlates = 1;
            r.Columns = cols.Count;
            r.Caps = caps.Count;
            r.Ok = true;
            r.Summary = "外圆 " + Fmt(inp.D)
                + "  边数 " + n
                + "  成品高 " + Fmt(inp.H)
                + "  板身 " + Fmt(bodyW) + "×" + Fmt(inp.H)
                + "  外形 " + Fmt(r.OutlineW) + "×" + Fmt(r.OutlineH)
                + "  角柱 " + n + "×" + Fmt(colW) + "×" + Fmt(inp.H)
                + "  封口片 " + r.Caps
                + "  开门大板 1  门板 1";
            return r;
        }

        static bool GeometryAgrees(out string error)
        {
            error = null;
            double face = 0;
            for (int i = 0; i < FaceDx.Length; i++)
                face += Math.Sqrt(FaceDx[i] * FaceDx[i] + FaceDy[i] * FaceDy[i]);
            double prof = 0;
            for (int i = 0; i < Profile.Length; i++) prof += Profile[i];
            if (Math.Abs(face - (prof - 2 * WallLen)) > 1e-6)
            { error = "角柱展开和俯视断面不一致"; return false; }
            if (Math.Abs(19 + 20 + 25 + 20 + 19 - WallGap) > 1e-6)
            { error = "外平边分段加起来不是 103"; return false; }
            return true;
        }

        static void BuildPlan(double diameter, int n, out List<Pt> loop, out List<Pt> pink, out double edge, out double cornerR)
        {
            double R = diameter / 2.0;
            double half = WallGap / 2.0;
            double dOuter = Math.Sqrt(R * R - half * half);
            double yIn = dOuter - WallLen;
            List<Pt> face = new List<Pt>();
            double fx = -half, fy = dOuter;
            face.Add(new Pt(fx, fy));
            for (int i = 0; i < FaceDx.Length; i++)
            {
                fx += FaceDx[i];
                fy += FaceDy[i];
                face.Add(new Pt(fx, fy));
            }

            loop = new List<Pt>();
            double step = (n == 6) ? (Math.PI / 3.0) : (2.0 * Math.PI / n);
            for (int k = 0; k < n; k++)
            {
                double ang = Math.PI / 2.0 - k * step;
                double s = Math.Sin(ang), c = Math.Cos(ang);
                loop.Add(World(s, c, -half, yIn));
                for (int i = 0; i < face.Count; i++)
                    loop.Add(World(s, c, face[i].X, face[i].Y));
                loop.Add(World(s, c, half, yIn));
            }

            int per = loop.Count / n;
            Pt right0 = loop[per - 1];
            Pt left1 = loop[per];
            edge = Dist(right0, left1);
            cornerR = Dist0(loop[1]);

            pink = new List<Pt>();
            for (int k = 0; k < n; k++)
            {
                int a = k * per + (per - 1);
                int b = ((k + 1) * per) % loop.Count;
                AddPink(pink, loop[a], loop[b]);
                AddPink(pink, loop[b], loop[a]);
            }
        }

        static void AddPink(List<Pt> pink, Pt from, Pt to)
        {
            double dx = to.X - from.X, dy = to.Y - from.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-9) return;
            double px = -dy / len, py = dx / len;
            if (px * from.X + py * from.Y > 0) { px = -px; py = -py; }
            pink.Add(from);
            pink.Add(new Pt(from.X + px * PinkLen, from.Y + py * PinkLen));
        }

        static Pt World(double s, double c, double lx, double ly)
        {
            return new Pt(lx * s + ly * c, -lx * c + ly * s);
        }

        static double Dist(Pt a, Pt b)
        {
            double dx = a.X - b.X, dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        static double Dist0(Pt a) { return Math.Sqrt(a.X * a.X + a.Y * a.Y); }

        static Seg Rect(double x, double y, double w, double h)
        {
            Pt[] p = {
                new Pt(x, y), new Pt(x + w, y), new Pt(x + w, y + h), new Pt(x, y + h)
            };
            return Seg.Poly(p, null, true, "1");
        }

        static Seg Outline(double hem, double bodyW, double bodyH)
        {
            if (hem <= 1e-9) return Rect(0, 0, bodyW, bodyH);
            double x1 = hem, x2 = hem + bodyW, x3 = hem + bodyW + hem;
            double y1 = hem, y2 = hem + bodyH, y3 = hem + bodyH + hem;
            Pt[] p = {
                new Pt(x1, 0), new Pt(x2, 0), new Pt(x2, y1), new Pt(x3, y1),
                new Pt(x3, y2), new Pt(x2, y2), new Pt(x2, y3), new Pt(x1, y3),
                new Pt(x1, y2), new Pt(0, y2), new Pt(0, y1), new Pt(x1, y1)
            };
            return Seg.Poly(p, null, true, "1");
        }

        static Piece MakePlate(bool door, double bodyW, double bodyH, Settings s, string name)
        {
            Piece p = new Piece();
            p.Name = name;
            p.Group = door ? "开门大板" : "大板";
            p.W = bodyW + 2 * s.hem;
            p.H = bodyH + 2 * s.hem;
            p.Add(Outline(s.hem, bodyW, bodyH));
            double hr = s.holeDia / 2.0;
            double hxL = s.hem - s.holeFromSide;
            double hxR = s.hem + bodyW + s.holeFromSide;
            double hyB = s.hem + s.holeFromEnd;
            double hyT = s.hem + bodyH - s.holeFromEnd;
            p.Circle(hxL, hyB, hr, "1");
            p.Circle(hxL, hyT, hr, "1");
            p.Circle(hxR, hyB, hr, "1");
            p.Circle(hxR, hyT, hr, "1");
            if (s.tickLen > 1e-9)
            {
                double t = s.tickLen;
                p.Line(s.hem, s.hem, s.hem, s.hem + t, "1");
                p.Line(s.hem, s.hem + bodyH, s.hem, s.hem + bodyH - t, "1");
                p.Line(s.hem + bodyW, s.hem, s.hem + bodyW, s.hem + t, "1");
                p.Line(s.hem + bodyW, s.hem + bodyH, s.hem + bodyW, s.hem + bodyH - t, "1");
            }
            if (door)
            {
                double x = s.hem + (bodyW - s.doorW) / 2.0;
                double y = s.hem + (bodyH - s.doorH) / 2.0;
                p.Add(Rect(x, y, s.doorW, s.doorH));
                double cx = x + s.doorW + s.ctrlGap;
                double cy = y + s.doorH - s.ctrlH;
                p.Add(Rect(cx, cy, s.ctrlW, s.ctrlH));
            }
            return p;
        }

        static Piece MakeColumn(double bodyH, Settings s)
        {
            Piece p = new Piece();
            p.Name = "角柱";
            p.Group = "角柱";
            double w = ColumnWidth();
            p.W = w;
            p.H = bodyH;
            p.Add(Rect(0, 0, w, bodyH));
            double hr = s.holeDia / 2.0;
            p.Circle(s.holeFromSide, s.holeFromEnd, hr, "1");
            p.Circle(w - s.holeFromSide, s.holeFromEnd, hr, "1");
            p.Circle(s.holeFromSide, bodyH - s.holeFromEnd, hr, "1");
            p.Circle(w - s.holeFromSide, bodyH - s.holeFromEnd, hr, "1");
            if (s.tickLen > 1e-9)
            {
                double[] xs = ColumnTickX();
                for (int i = 0; i < xs.Length; i++)
                {
                    p.Line(xs[i], 0, xs[i], s.tickLen, "1");
                    p.Line(xs[i], bodyH, xs[i], bodyH - s.tickLen, "1");
                }
            }
            return p;
        }

        static Piece MakeCap()
        {
            Piece p = new Piece();
            p.Name = "封口片";
            p.Group = "封口片";
            double run = CapRun();
            double rise = CapRise();
            double top = CapSide + rise;
            p.W = CapBottom;
            p.H = top;
            Pt[] pts = {
                new Pt(0, 0),
                new Pt(CapBottom, 0),
                new Pt(CapBottom, CapSide),
                new Pt(CapBottom - run, top),
                new Pt(run, top),
                new Pt(0, CapSide)
            };
            p.Add(Seg.Poly(pts, null, true, "1"));
            return p;
        }

        static Piece MakeDoorPanel(Settings s)
        {
            Piece p = new Piece();
            p.Name = "门板";
            p.Group = "门板";
            p.W = s.panelW;
            p.H = s.panelH;
            double c = s.panelCut;
            Pt[] pts;
            if (c <= 1e-9)
            {
                pts = new Pt[] {
                    new Pt(0, 0), new Pt(s.panelW, 0), new Pt(s.panelW, s.panelH), new Pt(0, s.panelH)
                };
            }
            else
            {
                pts = new Pt[] {
                    new Pt(c, 0),
                    new Pt(s.panelW - c, 0),
                    new Pt(s.panelW, c),
                    new Pt(s.panelW, s.panelH - c),
                    new Pt(s.panelW - c, s.panelH),
                    new Pt(c, s.panelH),
                    new Pt(0, s.panelH - c),
                    new Pt(0, c)
                };
            }
            p.Add(Seg.Poly(pts, null, true, "1"));
            return p;
        }

        static void PlaceRow(List<Piece> row, double y, double gap)
        {
            double x = 0;
            for (int i = 0; i < row.Count; i++)
            {
                row[i].OffX = x;
                row[i].OffY = y;
                x += row[i].W + gap;
            }
        }

        public static string FileName(Inputs inp)
        {
            string tail = inp.N == 6 ? "" : "_n" + inp.N.ToString(IC);
            return "角柱六边筒_D" + Fmt(inp.D) + "_H" + Fmt(inp.H) + tail + ".dxf";
        }

        public static void Save(Result r, Settings s, string path)
        {
            bool text = s != null && s.textOn;
            DxfWriter.Save(r.Pieces, path, text, "0", false, null);
        }

        public static string Report(Result r, Inputs inp)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("外圆直径 " + Fmt(inp.D) + "  边数 " + inp.N + "  成品高 " + Fmt(inp.H));
            sb.AppendLine("板身 " + Fmt(r.BodyW) + " × " + Fmt(r.Height)
                + "  外形 " + Fmt(r.OutlineW) + " × " + Fmt(r.OutlineH));
            sb.AppendLine("俯视边长 " + Fmt(r.PlanEdge) + "  外角到圆心 " + Fmt(r.OuterCornerR));
            sb.AppendLine("角柱 " + Fmt(r.ColumnW) + " × " + Fmt(r.ColumnH) + " × " + r.Columns
                + "  封口片 " + Fmt(CapBottom) + "/" + Fmt(CapTop) + " 斜切 " + Fmt(CapChamfer)
                + " 高 " + Fmt(r.CapH) + " × " + r.Caps);
            sb.AppendLine("门洞 " + Fmt(r.DoorW) + " × " + Fmt(r.DoorH)
                + "  左右边距 " + Fmt(r.DoorMarginX) + "  上下边距 " + Fmt(r.DoorMarginY));
            sb.AppendLine("控制器口 " + Fmt(r.CtrlW) + " × " + Fmt(r.CtrlH)
                + "  离门洞右边 " + Fmt(r.CtrlGap) + "  上边和门洞上边对齐");
            sb.AppendLine("门板 " + Fmt(r.PanelW) + " × " + Fmt(r.PanelH)
                + "  四角 45° 直角边 " + Fmt(r.PanelCut));
            sb.AppendLine("件数 大板 " + r.PlateCount + "（开门 " + r.DoorPlates + "） 角柱 "
                + r.Columns + " 封口片 " + r.Caps + " 门板 1");
            return sb.ToString();
        }

        public static string UnconfirmedNotes()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("照样板取、用户没有单独确认的：");
            sb.AppendLine("1. 大板左右折边也是 20，四角缺 20×20。用户只确认上下各 20。样板左右同样 20，孔开在左右折边上。");
            sb.AppendLine("2. 孔 φ10。角柱孔离左右边 10、离上下边 71。大板孔离板身 10、离板身上下边 71。用户只说两边的孔对齐。");
            sb.AppendLine("3. 刻线长 2。角柱上下各 12 条，从左边起 20,77,96,106,126,136,161,171,191,201,220,277。大板四角各 1 条，在板身左右边上朝里 2。");
            sb.AppendLine("4. 角柱外平边上两个凹口：103 = 19+20+25+20+19，凹口 20 宽、10 深。用户只确认两侧壁相距 103、侧壁 57、展开宽 297。");
            sb.AppendLine("5. 角柱两端各留 20（297 = 20+257+20）。257 是断面展开，含凹口多走的长度。用户确认的是总宽 297。");
            sb.AppendLine("6. 封口片竖直边 56.668523，总高约 73.989。用户只说底 106、顶 86、斜切 20。斜边水平 10、竖直 10×√3，由这三个数决定。");
            sb.AppendLine("7. 门板外廓 450×550、45° 切角直角边 35、数量 1。样板那块台阶片的用途和数量用户没确认。见验收里的对照。");
            sb.AppendLine("8. 成品高可以改，默认 680。改了以后板身和角柱一起变高，孔仍离上下边 71。用户没有说高度能不能改。");
            sb.AppendLine("9. 俯视图里每个角两条长 20 的短线。六边样板是 12 条，用途未知，不写入切割 DXF。");
            sb.AppendLine("10. 零件间距 40，只为排开，不照样板摆放。孤立标注 210 对不上任何边，没有使用。不扣板厚。");
            sb.AppendLine("11. 边数输入限制在 3 到 24。这是程序限制，不是样板规定。");
            return sb.ToString();
        }

        public static string WidthAlgorithmText()
        {
            return "板身宽：外圆半径 R=直径/2。角柱两侧壁相距 103、长 57，两个外角落在圆上，外平边是弦。"
                + "弦心距 d=√(R²−51.5²)，侧壁内端到圆心 y=d−57。"
                + "边数 n 的板身宽 W=2·y·sin(π/n)−103·cos(π/n)。"
                + "n=6 时 sin(π/6)=1/2、cos(π/6)=√3/2，W=y−103·√3/2=√(R²−51.5²)−57−103·√3/2。"
                + "六边仍用这个式子，不改走通用三角函数。";
        }

        public static string OtherSideNotes()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("边数不是 6 时，下面这些照六边沿用，用户没有说过边数变了要跟着改：");
            sb.AppendLine("- 门洞仍是 406×506，仍在板身上居中。板身变窄以后左右边距变小。");
            sb.AppendLine("- 控制器口仍是宽 55、高 88，离门洞右边 76，上边和门洞上边对齐。放不进板身就提示，不挪位置、不改大小。");
            sb.AppendLine("- 折边 20、四角缺 20×20、孔 φ10、孔离侧边 10、离上下边 71、刻线长 2、角柱刻线位置。");
            sb.AppendLine("- 角柱断面和展开宽 297。用户确认了柱子尺寸固定；凹口分段 19/20/25/10 仍是样板反推的。");
            sb.AppendLine("- 封口片底 106、顶 86、斜切 20。用户确认了封口片固定。每根上下各一块，数量随边数变。");
            sb.AppendLine("- 门板外廓 450×550、45° 直角边 35、数量 1。六边时也没确认。");
            sb.AppendLine("- 成品高仍单独输入，默认 680。");
            sb.AppendLine("- 俯视预览里每个角仍画两条长 20 的短线，不进 DXF。");
            return sb.ToString();
        }
    }
}
