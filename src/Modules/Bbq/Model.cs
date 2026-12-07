using System;
using System.Collections.Generic;
using System.Globalization;

namespace Bbq
{
    public struct Pt
    {
        public double X, Y;
        public Pt(double x, double y) { X = x; Y = y; }
    }

    /// <summary>One drawing primitive. Kind: 0 line, 1 arc, 2 circle.</summary>
    public class Seg
    {
        public int Kind; public string Layer = "0"; public int Color = 256;
        public Pt A, B;              // line
        public Pt C; public double R, A0, A1;  // arc / circle (degrees, CCW from A0 to A1)
        public static Seg Line(double x1, double y1, double x2, double y2, string layer, int color)
        { Seg s = new Seg(); s.Kind = 0; s.A = new Pt(x1, y1); s.B = new Pt(x2, y2); s.Layer = layer; s.Color = color; return s; }
        public static Seg Arc(double cx, double cy, double r, double a0, double a1, string layer)
        { Seg s = new Seg(); s.Kind = 1; s.C = new Pt(cx, cy); s.R = r; s.A0 = a0; s.A1 = a1; s.Layer = layer; return s; }
        public static Seg Circle(double cx, double cy, double r, string layer)
        { Seg s = new Seg(); s.Kind = 2; s.C = new Pt(cx, cy); s.R = r; s.Layer = layer; return s; }
    }

    public class Piece
    {
        public string Name;          // e.g. 长直墙
        public List<Seg> Segs = new List<Seg>();
        public double W, H;          // nominal outline size (piece local coords, origin lower-left)
        public double OffX, OffY;    // placement in the part drawing
        public void L(double x1, double y1, double x2, double y2) { Segs.Add(Seg.Line(x1, y1, x2, y2, "0", 256)); }
        public void L(double x1, double y1, double x2, double y2, string layer, int color) { Segs.Add(Seg.Line(x1, y1, x2, y2, layer, color)); }
        public void Poly(IList<Pt> p, bool closed) { Poly(p, closed, "0", 256); }
        public void Poly(IList<Pt> p, bool closed, string layer, int color)
        {
            int n = p.Count;
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                Pt a = p[i], b = p[(i + 1) % n];
                if (Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9) continue;
                Segs.Add(Seg.Line(a.X, a.Y, b.X, b.Y, layer, color));
            }
        }
        public void Rect(double x0, double y0, double x1, double y1, string layer, int color)
        {
            Poly(new Pt[] { new Pt(x0, y0), new Pt(x1, y0), new Pt(x1, y1), new Pt(x0, y1) }, true, layer, color);
        }
        public void MirrorX()
        {
            foreach (Seg s in Segs)
            {
                s.A.X = W - s.A.X; s.B.X = W - s.B.X; s.C.X = W - s.C.X;
                if (s.Kind == 1) { double a0 = 180 - s.A1, a1 = 180 - s.A0; s.A0 = a0; s.A1 = a1; }
            }
        }
        public void MirrorY()
        {
            foreach (Seg s in Segs)
            {
                s.A.Y = H - s.A.Y; s.B.Y = H - s.B.Y; s.C.Y = H - s.C.Y;
                if (s.Kind == 1) { double a0 = -s.A1, a1 = -s.A0; s.A0 = a0; s.A1 = a1; }
            }
        }
    }

    public class Part
    {
        public string Name, Material; public double Thick;
        public List<Piece> Pieces = new List<Piece>();
        public double TotalW, TotalH;
    }

    /// <summary>Fixed values (设置). Defaults = measured from 烧烤12-5.dxf.</summary>
    public class Settings
    {
        public double t = 2.5;            // 主体铁板厚（墙长 = L − 2t，托碳盘 = 内尺寸）
        public double capTop = 19.8;      // 上折边：顶直段（竖向）
        public double slopeV = 31;        // 上折边：斜边竖向
        public double slopeH = 5;         // 上折边：斜边横向
        public double slopeLen = 31.4;    // 斜边实长（展开用）
        public double stripTop = 20;      // 长墙展开条顶平段
        public double flange = 15;        // 顶翻边
        public double chamfer = 5;        // 顶翻边倒角 5×5
        public double bottomCut = 20;     // 底部 20×20 切角 / 包主体底回折
        public double holeH = 50, holeBottom = 50, holeSide = 30;   // 端板孔
        public double post = 50;          // 立柱 / 榫宽
        public double openH = 39.5;       // 托盘口高
        public double winH = 42, winBottom = 16.5;   // 包主体窗
        public double wrapMidTrim = 0;    // 包主体中段微调
        public double trayLenAdd = 73, trayWAdd = 102.06;
        public double doorWAdd = 43, doorH = 60, stripWAdd = 20, stripH = 25, doorR = 5;
        public double circD = 12, circPitch = 32, circRow = 16, circCellX = 160, circCellY = 64;
        public double sqSize = 10, sqPitch = 40, sqRow = 17, sqCellX = 160, sqCellY = 85;
        public double slotStraight = 10;  // 腰形孔直段（原图 10，总长 = 直段 + 孔宽 = 20）
        public bool slotRound = true;     // true = 腰形孔（原图），false = 正方形
        public double holeEdge = 20;      // 孔心离托碳盘边 ≥
        public bool textOn = true;        // TEXT 层标注
        public double gap = 60;           // 图纸内零件间距
        public double tickLen = 10;       // 折弯线两端板边上的短刻线长度（原图端盖翻边刻线 10）
        public bool bendFull = true;      // 导出通长折弯线（BEND 层）
        public bool tickOn = true;        // 导出折弯刻线（MARK 层短刻线）
        public bool mergeOne = true;      // 导出合并成一个 DXF（false = 每类零件一个文件）
        public double groupGap = 300;     // 合并文件里零件类别（组）之间的间距

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public static string[] Keys = {
            "t","capTop","slopeV","slopeH","slopeLen","stripTop","flange","chamfer","bottomCut",
            "holeH","holeBottom","holeSide","post","openH","winH","winBottom","wrapMidTrim",
            "trayLenAdd","trayWAdd","doorWAdd","doorH","stripWAdd","stripH","doorR",
            "circD","circPitch","circRow","circCellX","circCellY","sqSize","sqPitch","sqRow","sqCellX","sqCellY","slotStraight","holeEdge","gap","tickLen","groupGap" };

        public double Get(string k)
        {
            return (double)typeof(Settings).GetField(k).GetValue(this);
        }
        public void Set(string k, double v) { typeof(Settings).GetField(k).SetValue(this, v); }
    }

    public class Inputs
    {
        public bool Step = false;   // false 长方形, true 大小头
        public double L = 2000, H = 218, W = 240;      // 长方形
        public double Wb = 320, Ws = 240, Lb = 300;     // 大小头
        public int N = 2;            // 长方形托盘数
        public int Nb = 1, Ns = 1;   // 大小头：大头段、小头段托盘数
        public bool Square = false;  // false 圆孔 φ12, true 10×10 方孔
        public bool FlipX = false;   // 大头在右
        public bool FlipY = false;   // 台阶在上
        public Inputs Clone() { return (Inputs)MemberwiseClone(); }
    }

    /// <summary>一个截面（端板）的推算尺寸，界面上的截面示意图直接用它；Cap / 门 / 托碳盘也用它算。</summary>
    public class EndDims
    {
        public double W, H, T, InnerW, Top, SlopeV, SlopeH, SlopeLen, Angle, Mid, HoleW, HoleH, HoleBottom, HoleSide;
    }

    public class Result
    {
        public EndDims EndBig, EndSmall;                 // 长方形时两者相同
        public List<double[]> OpenBig = new List<double[]>(), OpenSmall = new List<double[]>();   // 托盘口（外形长度坐标）
        public double TrayBig, TraySmall;                // 托盘长（取自生成的托盘零件）
        public bool Ok; public string Error = "";
        public List<Part> Parts = new List<Part>();
        public List<string> Warnings = new List<string>();
        public List<Pt> Plan = new List<Pt>();   // plan-view outline (托碳盘) for orientation preview
        public int Holes;
    }

    public static class Model
    {
        public static string F(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        /// <summary>截面推算（唯一一处公式）：中段 = H − 上折边顶直段 − 斜边竖向；孔宽 = W − 2×孔离边；内宽 = W − 2t。</summary>
        public static EndDims End(double W, double H, Settings s)
        {
            EndDims d = new EndDims();
            d.W = W; d.H = H; d.T = s.t;
            d.InnerW = W - 2 * s.t;
            d.Top = s.capTop; d.SlopeV = s.slopeV; d.SlopeH = s.slopeH; d.SlopeLen = s.slopeLen;
            d.Angle = 180 - Math.Atan2(s.slopeH, s.slopeV) * 180 / Math.PI;
            d.Mid = H - s.capTop - s.slopeV;
            d.HoleW = W - 2 * s.holeSide; d.HoleH = s.holeH; d.HoleBottom = s.holeBottom; d.HoleSide = s.holeSide;
            return d;
        }

        // ---------------- section / post logic (outer coordinates along the length) ----------------
        /// <summary>Posts of one section [s,e] with n trays: returns post intervals (outer coords) and openings.</summary>
        static void Section(double s, double e, int n, double post, List<double[]> posts, List<double[]> opens)
        {
            double open = (e - s - post * (n + 1)) / n;
            double x = s;
            for (int k = 0; k <= n; k++)
            {
                posts.Add(new double[] { x, x + post });
                x += post;
                if (k < n) { opens.Add(new double[] { x, x + open }); x += open; }
            }
        }

        /// <summary>Tabs of a wall piece occupying outer range [ps,pe]: posts clipped/extended to the piece ends.</summary>
        static List<double[]> Tabs(List<double[]> posts, double s, double e, double ps, double pe)
        {
            List<double[]> r = new List<double[]>();
            for (int i = 0; i < posts.Count; i++)
            {
                double a = posts[i][0], b = posts[i][1];
                if (Math.Abs(a - s) < 1e-9) a = ps;      // first post runs to the piece start
                if (Math.Abs(b - e) < 1e-9) b = pe;      // last post runs to the piece end
                a = Math.Max(a, ps); b = Math.Min(b, pe);
                if (b > a + 1e-9) r.Add(new double[] { a - ps, b - ps });
            }
            return r;
        }

        /// <summary>Edge profile along x from 0..len: inside zones y=yZone, else y=yOut. Returns points from x=0 to len.</summary>
        static List<Pt> Profile(double len, List<double[]> zones, double yZone, double yOut)
        {
            List<double[]> z = new List<double[]>(zones);
            z.Sort(delegate(double[] a, double[] b) { return a[0].CompareTo(b[0]); });
            List<Pt> p = new List<Pt>();
            double x = 0;
            foreach (double[] q in z)
            {
                if (q[0] > x + 1e-9) { Add(p, x, yOut); Add(p, q[0], yOut); }
                Add(p, q[0], yZone); Add(p, q[1], yZone);
                x = q[1];
            }
            if (x < len - 1e-9) { Add(p, x, yOut); Add(p, len, yOut); }
            return p;
        }
        static void Add(List<Pt> p, double x, double y)
        {
            if (p.Count > 0 && Math.Abs(p[p.Count - 1].X - x) < 1e-9 && Math.Abs(p[p.Count - 1].Y - y) < 1e-9) return;
            p.Add(new Pt(x, y));
        }

        // ---------------- pieces ----------------
        /// <summary>主体墙（展开条）。tabs: piece-local x intervals; opening=true → 托盘口（空档高 openH）。</summary>
        static Piece Wall(string name, double len, Inputs i, Settings s, List<double[]> tabs, bool opening)
        {
            double mid = i.H - s.stripTop - s.slopeV;          // H−51
            double hw = mid + s.slopeLen + s.stripTop;          // H+0.4
            Piece p = new Piece(); p.Name = name; p.W = len; p.H = hw;
            List<Pt> bot = Profile(len, tabs, 0, opening ? s.openH : s.t);
            List<Pt> o = new List<Pt>();
            o.Add(new Pt(0, hw));
            foreach (Pt a in bot) o.Add(a);
            o.Add(new Pt(len, hw));
            // ensure vertical sides reach the bottom profile ends
            p.Poly(o, true);
            p.L(0, mid, len, mid, "BEND", 256);
            p.L(0, mid + s.slopeLen, len, mid + s.slopeLen, "BEND", 256);
            return p;
        }

        static Piece Cap(string name, double W, Inputs i, Settings s)
        {
            double H = i.H;
            Piece p = new Piece(); p.Name = name; p.W = W; p.H = H;
            double y1 = End(W, H, s).Mid, y2 = H - s.capTop;
            p.Poly(new Pt[] { new Pt(0, 0), new Pt(W, 0), new Pt(W, y1), new Pt(W - s.slopeH, y2), new Pt(W - s.slopeH, H),
                new Pt(s.slopeH, H), new Pt(s.slopeH, y2), new Pt(0, y1) }, true);
            p.Rect(s.holeSide, s.holeBottom, W - s.holeSide, s.holeBottom + s.holeH, "0", 256);
            return p;
        }

        static Piece StepPlate(double d, Inputs i, Settings s)
        {
            double H = i.H;
            Piece p = new Piece(); p.Name = "台阶板"; p.W = d + s.slopeH; p.H = H;
            double y1 = H - s.capTop - s.slopeV, y2 = H - s.capTop;
            p.Poly(new Pt[] { new Pt(0, 0), new Pt(d, 0), new Pt(d, y1), new Pt(d + s.slopeH, y2), new Pt(d + s.slopeH, H),
                new Pt(s.slopeH, H), new Pt(s.slopeH, y2), new Pt(0, y1) }, true);
            return p;
        }

        /// <summary>包主体长条（长直包 / 段包）。ear=true: 左端为 20×20 凸耳（小头段包）。windows: piece-local x intervals.</summary>
        static Piece Wrap(string name, double len, Inputs i, Settings s, bool ear, List<double[]> windows)
        {
            double c = s.bottomCut, mid = i.H - s.capTop - s.slopeV + s.wrapMidTrim;
            double y1 = c + mid, y2 = y1 + s.slopeLen, y3 = y2 + s.capTop, y4 = y3 + s.chamfer, y5 = y4 + s.flange;
            Piece p = new Piece(); p.Name = name; p.W = len; p.H = y5;
            double lx = ear ? c : 0;            // x of the left wall line
            List<Pt> o = new List<Pt>();
            if (ear) { o.Add(new Pt(0, 0)); o.Add(new Pt(len - c, 0)); }
            else { o.Add(new Pt(c, 0)); o.Add(new Pt(len - c, 0)); }
            o.Add(new Pt(len, c)); o.Add(new Pt(len, y3)); o.Add(new Pt(len - s.chamfer, y4)); o.Add(new Pt(len - s.chamfer, y5));
            double fx = ear ? lx - s.chamfer : lx + s.chamfer;   // 凸耳件左端斜向外（与台阶处咬合）
            o.Add(new Pt(fx, y5)); o.Add(new Pt(fx, y4)); o.Add(new Pt(lx, y3)); o.Add(new Pt(lx, c));
            p.Poly(o, true);
            p.L(lx, c, len, c, "BEND", 2);
            p.L(lx, y1, len, y1, "BEND", 2);
            p.L(lx, y2, len, y2, "BEND", 256);
            p.L(lx, y3, len, y3, "BEND", 256);
            p.L(fx, y4, len - s.chamfer, y4, "BEND", 256);
            if (windows != null)
                foreach (double[] w in windows)
                    p.Rect(w[0], s.winBottom, w[1], s.winBottom + s.winH, "0", 1);
            return p;
        }

        /// <summary>包主体端盖（W 宽）。</summary>
        static Piece Cover(string name, double W, Inputs i, Settings s)
        {
            double H = i.H, c = s.bottomCut, m = s.slopeH;
            double y1 = c + H - s.capTop - s.slopeV, y2 = c + H - s.capTop, y3 = c + H, y4 = y3 + s.chamfer, y5 = y4 + s.flange;
            Piece p = new Piece(); p.Name = name; p.W = W; p.H = y5;
            p.Poly(new Pt[] { new Pt(c, 0), new Pt(W - c, 0), new Pt(W, c), new Pt(W, y1), new Pt(W - m, y2), new Pt(W - m, y3),
                new Pt(W - m - s.chamfer, y4), new Pt(W - m - s.chamfer, y5), new Pt(m + s.chamfer, y5), new Pt(m + s.chamfer, y4),
                new Pt(m, y3), new Pt(m, y2), new Pt(0, y1), new Pt(0, c) }, true);
            double hb = c + s.holeBottom, ht = hb + s.holeH;
            p.Rect(s.holeSide, hb, W - s.holeSide, ht, "0", 256);
            Brackets(p, s.holeSide, hb, W - s.holeSide, ht);
            FoldTicks(p, W, s, H, false);
            return p;
        }

        static void Brackets(Piece p, double x0, double y0, double x1, double y1)
        {
            double o = 10, oy = 9.6, l = 20;
            double ax = x0 - o, bx = x1 + o, ay = y0 - oy, by = y1 + oy;
            p.Poly(new Pt[] { new Pt(ax, ay + l), new Pt(ax, ay), new Pt(ax + l, ay) }, false, "MARK", 256);
            p.Poly(new Pt[] { new Pt(ax, by - l), new Pt(ax, by), new Pt(ax + l, by) }, false, "MARK", 256);
            p.Poly(new Pt[] { new Pt(bx, ay + l), new Pt(bx, ay), new Pt(bx - l, ay) }, false, "MARK", 256);
            p.Poly(new Pt[] { new Pt(bx, by - l), new Pt(bx, by), new Pt(bx - l, by) }, false, "MARK", 256);
        }

        /// <summary>端盖/台阶盖上的折弯短刻线（与原图一致）。stepRight: 右侧为外斜（台阶盖）。</summary>
        static void FoldTicks(Piece p, double W, Settings s, double H, bool stepRight)
        {
            double c = s.bottomCut, m = s.slopeH, y3 = c + H, y4 = y3 + s.chamfer;
            p.L(0, c, 7.07, c, "MARK", 256);
            p.L(m + 14.14, y3, m, y3, "MARK", 256);
            p.L(m + s.chamfer, y4, m + s.chamfer + 10, y4, "MARK", 256);
            if (!stepRight)
            {
                p.L(W - 7.07, c, W, c, "MARK", 256);
                p.L(W - m - 14.14, y3, W - m, y3, "MARK", 256);
                p.L(W - m - s.chamfer, y4, W - m - s.chamfer - 10, y4, "MARK", 256);
            }
        }

        static Piece StepCover(double d, Inputs i, Settings s)
        {
            double H = i.H, c = s.bottomCut, m = s.slopeH;
            double y1 = c + H - s.capTop - s.slopeV, y2 = c + H - s.capTop, y3 = c + H, y4 = y3 + s.chamfer, y5 = y4 + s.flange;
            Piece p = new Piece(); p.Name = "台阶盖"; p.W = d + c; p.H = y5;
            p.Poly(new Pt[] { new Pt(c, 0), new Pt(d + c, 0), new Pt(d, c), new Pt(d, y1), new Pt(d + m, y2), new Pt(d + m, y3),
                new Pt(d + m + s.chamfer, y4), new Pt(d + m + s.chamfer, y5), new Pt(m + s.chamfer, y5), new Pt(m + s.chamfer, y4),
                new Pt(m, y3), new Pt(m, y2), new Pt(0, y1), new Pt(0, c) }, true);
            FoldTicks(p, d + c, s, H, true);
            p.L(d - 5, c, d, c, "MARK", 256);
            p.L(d + m, y3, d + m - 14.14, y3, "MARK", 256);
            p.L(d + m - 9.14, y4, d + m + 0.86, y4, "MARK", 256);
            return p;
        }

        static Piece DoorPlate(double hw, Settings s)
        {
            double w = hw + s.doorWAdd, h = s.doorH, r = s.doorR;
            Piece p = new Piece(); p.Name = "门板"; p.W = w; p.H = h;
            p.L(w, h, r, h); p.Segs.Add(Seg.Arc(r, h - r, r, 90, 180, "0"));
            p.L(0, h - r, 0, r); p.Segs.Add(Seg.Arc(r, r, r, 180, 270, "0"));
            p.L(r, 0, w, 0); p.L(w, 0, w, h);
            foreach (double x in new double[] { hw + 20, hw + 35 })
            { p.L(x, h, x, h - 4, "MARK", 1); p.L(x, 0, x, 4, "MARK", 1); }
            return p;
        }

        static Piece DoorStrip(double hw, Settings s)
        {
            double w = hw + s.stripWAdd, h = s.stripH, r = s.doorR;
            Piece p = new Piece(); p.Name = "门条"; p.W = w; p.H = h;
            p.L(0, h, 0, r); p.Segs.Add(Seg.Arc(r, r, r, 180, 270, "0"));
            p.L(r, 0, w - r, 0); p.Segs.Add(Seg.Arc(w - r, r, r, 270, 360, "0"));
            p.L(w, r, w, h); p.L(w, h, 0, h);
            p.L(0, 15, 4, 15, "MARK", 256); p.L(w - 4, 15, w, 15, "MARK", 256);
            return p;
        }

        static Piece Tray(string name, double len, double wsec, Settings s)
        {
            double W = wsec + s.trayWAdd, Lt = len;
            Piece p = new Piece(); p.Name = name; p.W = Lt; p.H = W;
            for (int side = 0; side < 2; side++)
            {
                Piece q = new Piece(); q.W = Lt; q.H = W;
                q.Poly(new Pt[] { new Pt(0, W - 39), new Pt(39, W - 39), new Pt(39, W - 10), new Pt(40, W - 10), new Pt(40, W) }, false);
                q.L(49, 0, 49, 7);
                q.Segs.Add(Seg.Arc(49, 17, 10, 180, 270, "0"));   // R10 圆角（原图 bulge 0.4142）
                q.Poly(new Pt[] { new Pt(39, 17), new Pt(39, 73.06), new Pt(10, 92.39), new Pt(10, 93.06), new Pt(0, 93.06) }, false);
                q.L(0, 93.06, 0, W - 39);
                q.L(39, 37, 49, 37, "MARK", 256); q.L(39, 17, 49, 17, "MARK", 256);
                q.Poly(new Pt[] { new Pt(39, 85.07), new Pt(39, 73.06), new Pt(49, 73.06) }, false, "MARK", 256);
                q.Poly(new Pt[] { new Pt(49, W - 39), new Pt(39, W - 39), new Pt(39, W - 49) }, false, "MARK", 256);
                q.L(49, 7, 56.5, 7, "MARK", 256);
                q.L(10, 93.06, 10, 103.06, "MARK", 256); q.L(10, W - 49, 10, W - 39, "MARK", 256);
                q.L(40, W - 10, 50, W - 10, "MARK", 256);
                if (side == 1) q.MirrorX();
                p.Segs.AddRange(q.Segs);
            }
            p.L(40, W, Lt - 40, W); p.L(49, 0, Lt - 49, 0);
            return p;
        }

        // ---------------- 托碳盘 holes ----------------
        static bool Pip(double x, double y, List<Pt> poly)
        {
            bool c = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Pt a = poly[i], b = poly[j];
                if ((a.Y > y) != (b.Y > y) && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X) c = !c;
            }
            return c;
        }
        static double DSeg(double px, double py, Pt a, Pt b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            double t = l2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((px - a.X) * dx + (py - a.Y) * dy) / l2));
            double qx = a.X + t * dx - px, qy = a.Y + t * dy - py;
            return Math.Sqrt(qx * qx + qy * qy);
        }
        public static List<Pt> HoleCenters(List<Pt> poly, bool square, Settings s)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (Pt q in poly) { x0 = Math.Min(x0, q.X); y0 = Math.Min(y0, q.Y); x1 = Math.Max(x1, q.X); y1 = Math.Max(y1, q.Y); }
            double w = x1 - x0, h = y1 - y0;
            double pc = square ? s.sqPitch : s.circPitch, pr = square ? s.sqRow : s.circRow;
            double cx = square ? s.sqCellX : s.circCellX, cy = square ? s.sqCellY : s.circCellY;
            int phase = square ? 1 : 0;
            double spx = Math.Floor(w / cx + 1e-9) * cx, spy = Math.Floor(h / cy + 1e-9) * cy;
            double ox = (w - spx) / 2, top = h - (h - spy) / 2;
            int nx = (int)Math.Round(spx / pc), ny = (int)Math.Round(spy / pr);
            List<Pt> r = new List<Pt>();
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    if ((i + j) % 2 != phase) continue;
                    double x = x0 + ox + i * pc, y = y0 + top - j * pr;
                    if (!Pip(x, y, poly)) continue;
                    double dmin = double.MaxValue;
                    for (int k = 0; k < poly.Count; k++) dmin = Math.Min(dmin, DSeg(x, y, poly[k], poly[(k + 1) % poly.Count]));
                    if (dmin >= s.holeEdge - 1e-6) r.Add(new Pt(x, y));
                }
            return r;
        }

        // ---------------- build everything ----------------
        public static Result Build(Inputs i, Settings s)
        {
            Result res = new Result();
            try
            {
                string err = Validate(i, s);
                if (err != null) { res.Error = err; return res; }
                double L = i.L, H = i.H, t = s.t, P = s.post;
                double Wb = i.Step ? i.Wb : i.W, Ws = i.Step ? i.Ws : i.W;
                double Lb = i.Step ? i.Lb : 0, Ls = L - Lb, d = Wb - Ws;

                // ---- posts / openings (outer coordinates) ----
                List<double[]> postsBig = new List<double[]>(), opBig = new List<double[]>();
                List<double[]> postsSmall = new List<double[]>(), opSmall = new List<double[]>();
                List<double[]> postsPlain = new List<double[]>(), opPlain = new List<double[]>();
                if (i.Step)
                {
                    Section(0, Lb, i.Nb, P, postsBig, opBig);
                    Section(Lb, L, i.Ns, P, postsSmall, opSmall);
                    Section(0, L, i.Nb + i.Ns, P, postsPlain, opPlain);
                }
                else
                {
                    Section(0, L, i.N, P, postsSmall, opSmall);
                    Section(0, L, i.N, P, postsPlain, opPlain);
                }

                // ================= 主体 =================
                Part body = new Part(); body.Name = "主体"; body.Material = "铁板"; body.Thick = 2.5;
                List<double[]> tabsPlain = Tabs(postsPlain, 0, L, t, L - t);
                body.Pieces.Add(Wall(i.Step ? "长直墙" : "墙A(平)", L - 2 * t, i, s, tabsPlain, false));
                List<double[]> tabsBig = null, tabsSmall;
                if (i.Step)
                {
                    tabsBig = Tabs(postsBig, 0, Lb, t, Lb - t);
                    tabsSmall = Tabs(postsSmall, Lb, L, Lb - t, L - t);
                    body.Pieces.Add(Wall("大头段墙", Lb - 2 * t, i, s, tabsBig, true));
                    body.Pieces.Add(Wall("小头段墙", Ls, i, s, tabsSmall, true));
                    body.Pieces.Add(StepPlate(d, i, s));
                }
                else
                {
                    tabsSmall = Tabs(postsSmall, 0, L, t, L - t);
                    body.Pieces.Add(Wall("墙B(带托盘口)", L - 2 * t, i, s, tabsSmall, true));
                }
                // 底板（floor coords = outer − t）
                Piece fl = new Piece(); fl.Name = "底板"; fl.W = L - 2 * t; fl.H = Wb;
                {
                    List<Pt> o = new List<Pt>();
                    double Lf = L - 2 * t;
                    List<double[]> topZ = tabsPlain;                    // same coords (piece starts at outer t)
                    if (i.Step)
                    {
                        List<Pt> bb = Profile(Lb - 2 * t, tabsBig, t, 0);  // bottom of big section
                        List<Pt> sb = Profile(Ls, tabsSmall, d + t, d);     // step edge (small section)
                        foreach (Pt a in bb) o.Add(a);
                        o.Add(new Pt(Lb - 2 * t, d + t));
                        foreach (Pt a in sb) o.Add(new Pt(a.X + Lb - 2 * t, a.Y));
                    }
                    else
                    {
                        List<Pt> bb = Profile(Lf, tabsSmall, t, 0);
                        foreach (Pt a in bb) o.Add(a);
                    }
                    List<Pt> tp = Profile(Lf, topZ, Wb - t, Wb);
                    for (int k = tp.Count - 1; k >= 0; k--) o.Add(tp[k]);
                    fl.Poly(o, true);
                }
                body.Pieces.Add(fl);
                body.Pieces.Add(Cap(i.Step ? "大头端板" : "端板", Wb, i, s));
                body.Pieces.Add(Cap(i.Step ? "小头端板" : "端板", Ws, i, s));
                res.Parts.Add(body);

                // ================= 包主体 =================
                Part wrap = new Part(); wrap.Name = "包主体"; wrap.Material = "不锈钢"; wrap.Thick = 0.6;
                wrap.Pieces.Add(Wrap(i.Step ? "长直包" : "长直包(平)", L, i, s, false, null));
                if (i.Step)
                {
                    wrap.Pieces.Add(Wrap("大头段包", Lb, i, s, false, opBig));
                    List<double[]> ws = new List<double[]>();
                    foreach (double[] o in opSmall) ws.Add(new double[] { o[0] - (Lb - s.bottomCut), o[1] - (Lb - s.bottomCut) });
                    wrap.Pieces.Add(Wrap("小头段包", Ls + s.bottomCut, i, s, true, ws));
                    wrap.Pieces.Add(StepCover(d, i, s));
                }
                else wrap.Pieces.Add(Wrap("长直包(带窗)", L, i, s, false, opSmall));
                wrap.Pieces.Add(Cover(i.Step ? "大头端盖" : "端盖", Wb, i, s));
                wrap.Pieces.Add(Cover(i.Step ? "小头端盖" : "端盖", Ws, i, s));
                res.Parts.Add(wrap);

                // ================= 进风门 =================
                Part door = new Part(); door.Name = "进风门"; door.Material = "不锈钢"; door.Thick = 1.0;
                res.EndBig = End(Wb, H, s); res.EndSmall = End(Ws, H, s);
                res.OpenBig = i.Step ? opBig : opSmall; res.OpenSmall = opSmall;
                double[] hws = { res.EndBig.HoleW, res.EndSmall.HoleW };
                string[] dn = i.Step ? new string[] { "大头", "小头" } : new string[] { "", "" };
                for (int k = 0; k < 2; k++)
                {
                    Piece pl = DoorPlate(hws[k], s); pl.Name = dn[k] + "门板"; door.Pieces.Add(pl);
                    for (int m = 0; m < 2; m++) { Piece st = DoorStrip(hws[k], s); st.Name = dn[k] + "门条"; door.Pieces.Add(st); }
                }
                res.Parts.Add(door);

                // ================= 托盘 =================
                Part tray = new Part(); tray.Name = "托盘"; tray.Material = "镀锌板"; tray.Thick = 1.0;
                if (i.Step)
                {
                    foreach (double[] o in opBig) tray.Pieces.Add(Tray("大头段托盘", o[1] - o[0] + s.trayLenAdd, Wb, s));
                    foreach (double[] o in opSmall) tray.Pieces.Add(Tray("小头段托盘", o[1] - o[0] + s.trayLenAdd, Ws, s));
                }
                else foreach (double[] o in opSmall) tray.Pieces.Add(Tray("托盘", o[1] - o[0] + s.trayLenAdd, Wb, s));
                res.TrayBig = tray.Pieces[0].W; res.TraySmall = tray.Pieces[tray.Pieces.Count - 1].W;
                res.Parts.Add(tray);

                // ================= 托碳盘 =================
                Part coal = new Part(); coal.Name = "托碳盘"; coal.Material = "铁板"; coal.Thick = 6.0;
                Piece cp = new Piece(); cp.Name = !i.Square ? "托碳盘(圆孔φ" + F(s.circD) + ")" : s.slotRound ? "托碳盘(腰形孔" + F(s.slotStraight + s.sqSize) + "×" + F(s.sqSize) + ")" : "托碳盘(方孔" + F(s.sqSize) + "×" + F(s.sqSize) + ")";
                cp.W = L - 2 * t; cp.H = res.EndBig.InnerW;
                List<Pt> poly = new List<Pt>();
                if (i.Step)
                {
                    poly.Add(new Pt(0, 0)); poly.Add(new Pt(Lb - 2 * t, 0)); poly.Add(new Pt(Lb - 2 * t, d)); poly.Add(new Pt(L - 2 * t, d));
                    poly.Add(new Pt(L - 2 * t, Wb - 2 * t)); poly.Add(new Pt(0, Wb - 2 * t));
                }
                else { poly.Add(new Pt(0, 0)); poly.Add(new Pt(L - 2 * t, 0)); poly.Add(new Pt(L - 2 * t, Wb - 2 * t)); poly.Add(new Pt(0, Wb - 2 * t)); }
                cp.Poly(poly, true, "2", 256);
                List<Pt> hc = HoleCenters(poly, i.Square, s);
                foreach (Pt c in hc)
                {
                    if (i.Square && s.slotRound)
                    {
                        double a = s.sqSize / 2, h = s.slotStraight / 2;
                        cp.L(c.X - h, c.Y - a, c.X + h, c.Y - a, "1", 256);
                        cp.Segs.Add(Seg.Arc(c.X + h, c.Y, a, 270, 90, "1"));
                        cp.L(c.X + h, c.Y + a, c.X - h, c.Y + a, "1", 256);
                        cp.Segs.Add(Seg.Arc(c.X - h, c.Y, a, 90, 270, "1"));
                    }
                    else if (i.Square) { double a = s.sqSize / 2; cp.Rect(c.X - a, c.Y - a, c.X + a, c.Y + a, "1", 256); }
                    else cp.Segs.Add(Seg.Circle(c.X, c.Y, s.circD / 2, "1"));
                }
                res.Holes = hc.Count;
                coal.Pieces.Add(cp);
                res.Parts.Add(coal);
                res.Plan = poly;

                // ---- orientation (大小头) ----
                if (i.Step && (i.FlipX || i.FlipY))
                {
                    // 平面件（托碳盘、底板）按所选方向整块镜像；
                    if (i.FlipX) { fl.MirrorX(); cp.MirrorX(); }
                    if (i.FlipY) { fl.MirrorY(); cp.MirrorY(); }
                    List<Pt> pl2 = new List<Pt>();
                    foreach (Pt q in poly) pl2.Add(new Pt(i.FlipX ? cp.W - q.X : q.X, i.FlipY ? cp.H - q.Y : q.Y));
                    res.Plan = pl2;
                    // 侧面件：只有手性改变（只翻一次）时才需要镜像；左右+上下都翻 = 原方向转 180°，侧面件不变。
                    if (i.FlipX ^ i.FlipY)
                        foreach (Part pt in new Part[] { body, wrap })
                            foreach (Piece pc in pt.Pieces)
                                if (pc != fl && (pc.Name == "小头段墙" || pc.Name == "大头段墙" || pc.Name == "长直墙" || pc.Name == "台阶板" || pc.Name == "小头段包" || pc.Name == "台阶盖"))
                                    pc.MirrorX();
                }

                // ---- 折弯线两端板边上的短刻线（MARK）；可选去掉通长折弯线 ----
                foreach (Part pt in res.Parts)
                    foreach (Piece pc in pt.Pieces) BendTicks(pc, s);

                // ---- warnings ----
                foreach (double[] o in opSmall) if (o[1] - o[0] < 100) { res.Warnings.Add("托盘口只有 " + F(o[1] - o[0]) + " mm，偏短"); break; }
                foreach (double[] o in opBig) if (o[1] - o[0] < 100) { res.Warnings.Add("大头段托盘口只有 " + F(o[1] - o[0]) + " mm，偏短"); break; }

                foreach (Part pt in res.Parts) Layout(pt, s);
                res.Ok = true;
            }
            catch (Exception ex) { res.Ok = false; res.Error = ex.Message; }
            return res;
        }

        /// <summary>
        /// 每条 BEND 线两端：沿折弯线方向，从实际板边（外轮廓与折弯线所在直线的交点）往里画 tickLen 长的刻线（MARK 层）。
        /// 板边在端点处是倒角/切角/榫时，交点就是实际板边，刻线不会画到板外。bendFull=false 时去掉通长 BEND 线。
        /// </summary>
        static void BendTicks(Piece p, Settings s)
        {
            List<Seg> bends = new List<Seg>(), outline = new List<Seg>();
            foreach (Seg g in p.Segs)
            {
                if (g.Kind != 0) continue;
                if (g.Layer == "BEND") bends.Add(g);
                else if ((g.Layer == "0" || g.Layer == "2") && g.Color != 1) outline.Add(g);
            }
            if (bends.Count == 0) return;
            foreach (Seg b in bends)
            {
                double dx = b.B.X - b.A.X, dy = b.B.Y - b.A.Y, len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-6) continue;
                double ux = dx / len, uy = dy / len;
                List<double> ts = new List<double>();
                foreach (Seg o in outline)
                {
                    double ex = o.B.X - o.A.X, ey = o.B.Y - o.A.Y;
                    double den = ux * ey - uy * ex;
                    if (Math.Abs(den) < 1e-12) continue;     // 平行（含共线）不算
                    double wx = o.A.X - b.A.X, wy = o.A.Y - b.A.Y;
                    double t = (wx * ey - wy * ex) / den, v = (wx * uy - wy * ux) / den;
                    if (v < -1e-7 || v > 1 + 1e-7) continue;
                    ts.Add(t);
                }
                double t0 = 0, t1 = len, best0 = double.MaxValue, best1 = double.MaxValue;
                foreach (double t in ts)
                {
                    if (t <= len / 2 && Math.Abs(t) < best0) { best0 = Math.Abs(t); t0 = t; }
                    if (t >= len / 2 && Math.Abs(t - len) < best1) { best1 = Math.Abs(t - len); t1 = t; }
                }
                double tl = Math.Min(s.tickLen, (t1 - t0) / 2);
                if (tl <= 1e-6 || !s.tickOn) continue;
                p.L(b.A.X + ux * t0, b.A.Y + uy * t0, b.A.X + ux * (t0 + tl), b.A.Y + uy * (t0 + tl), "MARK", 256);
                p.L(b.A.X + ux * t1, b.A.Y + uy * t1, b.A.X + ux * (t1 - tl), b.A.Y + uy * (t1 - tl), "MARK", 256);
            }
            if (!s.bendFull) p.Segs.RemoveAll(delegate(Seg g) { return g.Layer == "BEND"; });
        }

        static string Validate(Inputs i, Settings s)
        {
            if (i.H < 80) return "高 H 太小（至少 80）";
            if (i.H - s.capTop - s.slopeV < s.holeBottom + s.holeH) return "高 H 太小，放不下端板孔";
            if (i.L < 300) return "总长 L 太小";
            if (i.Step)
            {
                if (i.Wb <= i.Ws) return "大头宽必须大于小头宽";
                if (i.Ws < 2 * s.holeSide + 20) return "小头宽太小";
                if (i.Lb < 2 * s.post + 20 + 2 * s.t) return "大头段长太小";
                if (i.L - i.Lb < 2 * s.post + 20) return "小头段太短（总长 − 大头段长）";
                if (i.Nb < 1 || i.Ns < 1 || i.Nb > 20 || i.Ns > 20) return "托盘数量要在 1–20";
                if ((i.Lb - s.post * (i.Nb + 1)) / i.Nb < 20) return "大头段托盘数太多，托盘口小于 20";
                if ((i.L - i.Lb - s.post * (i.Ns + 1)) / i.Ns < 20) return "小头段托盘数太多，托盘口小于 20";
            }
            else
            {
                if (i.W < 2 * s.holeSide + 20) return "宽 W 太小";
                if (i.N < 1 || i.N > 20) return "托盘数量要在 1–20";
                if ((i.L - s.post * (i.N + 1)) / i.N < 20) return "托盘数太多，托盘口小于 20";
            }
            return null;
        }

        /// <summary>Stack pieces vertically (top to bottom) inside one part drawing.</summary>
        static void Layout(Part pt, Settings s)
        {
            double y = 0, maxW = 0;
            double th = 20;
            foreach (Piece p in pt.Pieces)
            {
                double label = s.textOn ? th * 1.8 : 0;
                y -= p.H;
                p.OffX = 0; p.OffY = y;
                y -= label + s.gap;
                maxW = Math.Max(maxW, p.W);
            }
            pt.TotalW = maxW; pt.TotalH = -y;
        }

        public static int Count(Part p) { return p.Pieces.Count; }

        public static string TypeTag(Inputs i)
        {
            return (i.Step ? ("大小头L" + F(i.L) + "_大头" + F(i.Wb) + "x" + F(i.Lb) + "_小头" + F(i.Ws)) : ("长方形L" + F(i.L) + "_W" + F(i.W))) + "_H" + F(i.H);
        }
        public static string MergedFileName(Inputs i) { return "烧烤炉整套5类零件_" + TypeTag(i) + ".dxf"; }
        public static string GroupTitle(Part p) { return p.Name + " " + p.Material + F(p.Thick) + "mm 共" + p.Pieces.Count + "块"; }

        public static string FileName(Part p, Inputs i)
        {
            string type = i.Step ? ("大小头L" + F(i.L) + "_大头" + F(i.Wb) + "x" + F(i.Lb) + "_小头" + F(i.Ws)) : ("长方形L" + F(i.L) + "_W" + F(i.W));
            return p.Name + "_" + p.Material + F(p.Thick) + "mm_共" + p.Pieces.Count + "块_" + type + "_H" + F(i.H) + ".dxf";
        }
    }

}
