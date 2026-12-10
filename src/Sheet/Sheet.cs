using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Sheet
{
    /// <summary>
    /// 以后各展开模块共用的图元和 DXF。压筋圆锥、烧烤炉仍用自己的写法，这里不改它们。
    /// </summary>
    public struct Pt
    {
        public double X, Y;
        public Pt(double x, double y) { X = x; Y = y; }
    }

    /// <summary>
    /// Kind: 0 直线, 2 圆, 3 轻量多段线（可带凸度，腰孔用）。
    /// </summary>
    public class Seg
    {
        public int Kind;
        public string Layer = "0";
        public int Color = 256;
        public Pt A, B;
        public Pt C;
        public double R;
        public List<Pt> P = new List<Pt>();
        public List<double> Bulge = new List<double>();
        public bool Closed;

        public static Seg Line(double x1, double y1, double x2, double y2, string layer)
        {
            Seg s = new Seg();
            s.Kind = 0; s.A = new Pt(x1, y1); s.B = new Pt(x2, y2); s.Layer = layer;
            return s;
        }

        public static Seg Circle(double cx, double cy, double r, string layer)
        {
            Seg s = new Seg();
            s.Kind = 2; s.C = new Pt(cx, cy); s.R = r; s.Layer = layer;
            return s;
        }

        public static Seg Poly(IList<Pt> pts, IList<double> bulge, bool closed, string layer)
        {
            Seg s = new Seg();
            s.Kind = 3; s.Closed = closed; s.Layer = layer;
            for (int i = 0; i < pts.Count; i++)
            {
                s.P.Add(pts[i]);
                s.Bulge.Add(bulge != null && i < bulge.Count ? bulge[i] : 0);
            }
            return s;
        }

        /// <summary>竖向腰孔：宽 width，总长 total（含两端半圆）。中心 (cx,cy)。</summary>
        public static Seg ObroundV(double cx, double cy, double width, double total, string layer)
        {
            if (total < width + 1e-6)
                return Circle(cx, cy, width / 2.0, layer);
            double R = width / 2.0;
            double straight = total - width;
            double yT = cy + straight / 2.0, yB = cy - straight / 2.0;
            double xL = cx - R, xR = cx + R;
            // 上、下各一个半圆。bulge -1：从左到右的弦，顺时针半圆经过上方。
            Pt[] p = { new Pt(xL, yT), new Pt(xR, yT), new Pt(xR, yB), new Pt(xL, yB) };
            double[] b = { -1, 0, -1, 0 };
            return Poly(p, b, true, layer);
        }

        /// <summary>横向腰孔：总长 total（水平），宽 width（竖直）。</summary>
        public static Seg ObroundH(double cx, double cy, double total, double width, string layer)
        {
            if (total < width + 1e-6)
                return Circle(cx, cy, width / 2.0, layer);
            double R = width / 2.0;
            double straight = total - width;
            double xL = cx - straight / 2.0, xR = cx + straight / 2.0;
            double yB = cy - R, yT = cy + R;
            // 左端半圆向外（向左），右端半圆向外（向右）。
            Pt[] p = { new Pt(xL, yB), new Pt(xL, yT), new Pt(xR, yT), new Pt(xR, yB) };
            double[] b = { -1, 0, -1, 0 };
            return Poly(p, b, true, layer);
        }

        public void Expand(ref double x0, ref double y0, ref double x1, ref double y1)
        {
            if (Kind == 0)
            {
                Acc(ref x0, ref y0, ref x1, ref y1, A.X, A.Y);
                Acc(ref x0, ref y0, ref x1, ref y1, B.X, B.Y);
            }
            else if (Kind == 2)
            {
                Acc(ref x0, ref y0, ref x1, ref y1, C.X - R, C.Y - R);
                Acc(ref x0, ref y0, ref x1, ref y1, C.X + R, C.Y + R);
            }
            else
            {
                int n = P.Count;
                for (int i = 0; i < n; i++)
                {
                    Acc(ref x0, ref y0, ref x1, ref y1, P[i].X, P[i].Y);
                    int j = (i + 1) % n;
                    if (!Closed && i == n - 1) break;
                    double bul = i < Bulge.Count ? Bulge[i] : 0;
                    if (Math.Abs(bul) < 1e-12) continue;
                    // 圆弧中点：半圆（|bulge|=1）时弓高 = 弦长/2，正凸度在行进方向左侧。
                    double dx = P[j].X - P[i].X, dy = P[j].Y - P[i].Y;
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 1e-12) continue;
                    double theta = 4.0 * Math.Atan(bul);
                    double Rarc = len * (1.0 + bul * bul) / (4.0 * Math.Abs(bul));
                    double mx = (P[i].X + P[j].X) / 2.0, my = (P[i].Y + P[j].Y) / 2.0;
                    // 负凸度（顺时针）偏到行进方向的左侧。ezdxf 对过腰孔核对过。
                    double nx = -dy / len, ny = dx / len;
                    double sag = Rarc - Math.Sqrt(Math.Max(0, Rarc * Rarc - (len / 2.0) * (len / 2.0)));
                    if (Math.Abs(theta) > Math.PI) sag = 2 * Rarc - sag;
                    double sgn = bul < 0 ? 1 : -1;
                    Acc(ref x0, ref y0, ref x1, ref y1, mx + nx * sag * sgn, my + ny * sag * sgn);
                }
            }
        }

        static void Acc(ref double x0, ref double y0, ref double x1, ref double y1, double x, double y)
        {
            if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y;
        }
    }

    public class Piece
    {
        public string Name = "";
        public string Group = "";
        public double W, H, OffX, OffY;
        public List<Seg> Segs = new List<Seg>();

        public void Line(double x1, double y1, double x2, double y2, string layer)
        {
            if (Math.Abs(x1 - x2) < 1e-9 && Math.Abs(y1 - y2) < 1e-9) return;
            Segs.Add(Seg.Line(x1, y1, x2, y2, layer));
        }

        public void Circle(double cx, double cy, double r, string layer)
        {
            if (r <= 1e-9) return;
            Segs.Add(Seg.Circle(cx, cy, r, layer));
        }

        public void Poly(IList<Pt> pts, bool closed, string layer)
        {
            Segs.Add(Seg.Poly(pts, null, closed, layer));
        }

        public void Add(Seg s) { Segs.Add(s); }
    }

    /// <summary>
    /// AutoCAD 2000（AC1015）ASCII DXF。单位毫米，代码页 ANSI_936（GBK）。
    /// 腰孔用 LWPOLYLINE 凸度，柏楚 CypCut 和 AutoCAD 都能当闭合轮廓切。
    /// </summary>
    public static class DxfWriter
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public static string F(double v)
        {
            return v.ToString("0.######", IC);
        }

        static void G(StringBuilder sb, int code, string val)
        {
            sb.Append(code).Append("\r\n").Append(val).Append("\r\n");
        }

        public static void Extents(IList<Piece> pieces, out double x0, out double y0, out double x1, out double y1)
        {
            x0 = double.MaxValue; y0 = double.MaxValue; x1 = double.MinValue; y1 = double.MinValue;
            foreach (Piece p in pieces)
                foreach (Seg s in p.Segs)
                {
                    if (s.Layer == "LOGO" || s.Layer == "TEXT") continue;
                    double a = double.MaxValue, b = double.MaxValue, c = double.MinValue, d = double.MinValue;
                    s.Expand(ref a, ref b, ref c, ref d);
                    if (a > c) continue;
                    x0 = Math.Min(x0, a + p.OffX); y0 = Math.Min(y0, b + p.OffY);
                    x1 = Math.Max(x1, c + p.OffX); y1 = Math.Max(y1, d + p.OffY);
                }
            if (x0 > x1) { x0 = y0 = 0; x1 = y1 = 1; }
        }

        public static string Build(IList<Piece> pieces, bool textOn, string markLayer, bool logoOn)
        {
            return Build(pieces, textOn, markLayer, logoOn, null);
        }

        /// <summary>
        /// extraLayers 为 null 时图层表与原来完全一致（0 / 1 / TEXT / LOGO）。
        /// 普通圆锥用它追加图层 2（门板刻线），不改变超市购物台已经写出的字节。
        /// </summary>
        public static string Build(IList<Piece> pieces, bool textOn, string markLayer, bool logoOn, string[] extraLayers)
        {
            double x0, y0, x1, y1;
            Extents(pieces, out x0, out y0, out x1, out y1);
            if (textOn) y0 -= 28;
            StringBuilder sb = new StringBuilder();
            G(sb, 0, "SECTION"); G(sb, 2, "HEADER");
            G(sb, 9, "$ACADVER"); G(sb, 1, "AC1015");
            G(sb, 9, "$DWGCODEPAGE"); G(sb, 3, "ANSI_936");
            G(sb, 9, "$INSUNITS"); G(sb, 70, "4");
            G(sb, 9, "$MEASUREMENT"); G(sb, 70, "1");
            G(sb, 9, "$INSBASE"); G(sb, 10, "0.0"); G(sb, 20, "0.0"); G(sb, 30, "0.0");
            G(sb, 9, "$EXTMIN"); G(sb, 10, F(x0 - 10)); G(sb, 20, F(y0 - 10)); G(sb, 30, "0.0");
            G(sb, 9, "$EXTMAX"); G(sb, 10, F(x1 + 10)); G(sb, 20, F(y1 + 10)); G(sb, 30, "0.0");
            G(sb, 9, "$LIMMIN"); G(sb, 10, "0.0"); G(sb, 20, "0.0");
            G(sb, 9, "$LIMMAX"); G(sb, 10, "420.0"); G(sb, 20, "297.0");
            G(sb, 9, "$LTSCALE"); G(sb, 40, "1.0");
            G(sb, 0, "ENDSEC");

            G(sb, 0, "SECTION"); G(sb, 2, "TABLES");
            Vport(sb);
            G(sb, 0, "TABLE"); G(sb, 2, "LTYPE"); G(sb, 70, "1");
            G(sb, 0, "LTYPE"); G(sb, 2, "CONTINUOUS"); G(sb, 70, "0"); G(sb, 3, "Solid line");
            G(sb, 72, "65"); G(sb, 73, "0"); G(sb, 40, "0.0");
            G(sb, 0, "ENDTAB");

            string[] layers;
            int[] colors;
            if (extraLayers == null || extraLayers.Length == 0)
            {
                layers = new string[] { "0", "1", "TEXT", "LOGO" };
                colors = new int[] { 7, 7, 3, 1 };
            }
            else
            {
                layers = new string[4 + extraLayers.Length];
                colors = new int[layers.Length];
                layers[0] = "0"; layers[1] = "1"; layers[2] = "TEXT"; layers[3] = "LOGO";
                colors[0] = 7; colors[1] = 7; colors[2] = 3; colors[3] = 1;
                for (int ei = 0; ei < extraLayers.Length; ei++) { layers[4 + ei] = extraLayers[ei]; colors[4 + ei] = 7; }
            }
            G(sb, 0, "TABLE"); G(sb, 2, "LAYER"); G(sb, 70, layers.Length.ToString(IC));
            for (int i = 0; i < layers.Length; i++)
            {
                G(sb, 0, "LAYER"); G(sb, 2, layers[i]); G(sb, 70, "0");
                G(sb, 62, colors[i].ToString(IC)); G(sb, 6, "CONTINUOUS");
            }
            G(sb, 0, "ENDTAB");

            G(sb, 0, "TABLE"); G(sb, 2, "STYLE"); G(sb, 70, "1");
            G(sb, 0, "STYLE"); G(sb, 2, "STANDARD"); G(sb, 70, "0");
            G(sb, 40, "0.0"); G(sb, 41, "1.0"); G(sb, 50, "0.0"); G(sb, 71, "0"); G(sb, 42, "2.5");
            G(sb, 3, "txt"); G(sb, 4, "");
            G(sb, 0, "ENDTAB");
            EmptyTable(sb, "VIEW");
            EmptyTable(sb, "UCS");
            G(sb, 0, "TABLE"); G(sb, 2, "APPID"); G(sb, 70, "1");
            G(sb, 0, "APPID"); G(sb, 2, "ACAD"); G(sb, 70, "0");
            G(sb, 0, "ENDTAB");
            G(sb, 0, "TABLE"); G(sb, 2, "DIMSTYLE"); G(sb, 70, "1");
            G(sb, 0, "DIMSTYLE"); G(sb, 2, "STANDARD"); G(sb, 70, "0");
            G(sb, 0, "ENDTAB");
            G(sb, 0, "TABLE"); G(sb, 2, "BLOCK_RECORD"); G(sb, 70, "2");
            G(sb, 0, "BLOCK_RECORD"); G(sb, 2, "*MODEL_SPACE");
            G(sb, 0, "BLOCK_RECORD"); G(sb, 2, "*PAPER_SPACE");
            G(sb, 0, "ENDTAB");
            G(sb, 0, "ENDSEC");

            G(sb, 0, "SECTION"); G(sb, 2, "BLOCKS");
            Block(sb, "*MODEL_SPACE");
            Block(sb, "*PAPER_SPACE");
            G(sb, 0, "ENDSEC");

            G(sb, 0, "SECTION"); G(sb, 2, "ENTITIES");
            foreach (Piece p in pieces)
            {
                double dx = p.OffX, dy = p.OffY;
                foreach (Seg s in p.Segs)
                {
                    string layer = s.Layer;
                    if (layer == "MARK") layer = string.IsNullOrEmpty(markLayer) ? "0" : markLayer;
                    if (layer == "LOGO" && !logoOn) continue;
                    if (s.Kind == 2)
                    {
                        G(sb, 0, "CIRCLE"); Ent(sb, layer, s.Color); G(sb, 100, "AcDbCircle");
                        G(sb, 10, F(s.C.X + dx)); G(sb, 20, F(s.C.Y + dy)); G(sb, 30, "0.0");
                        G(sb, 40, F(s.R));
                    }
                    else if (s.Kind == 3)
                    {
                        G(sb, 0, "LWPOLYLINE"); Ent(sb, layer, s.Color); G(sb, 100, "AcDbPolyline");
                        G(sb, 90, s.P.Count.ToString(IC));
                        G(sb, 70, s.Closed ? "1" : "0");
                        for (int i = 0; i < s.P.Count; i++)
                        {
                            G(sb, 10, F(s.P[i].X + dx));
                            G(sb, 20, F(s.P[i].Y + dy));
                            double bul = i < s.Bulge.Count ? s.Bulge[i] : 0;
                            if (Math.Abs(bul) > 1e-12) G(sb, 42, F(bul));
                        }
                    }
                    else
                    {
                        G(sb, 0, "LINE"); Ent(sb, layer, s.Color); G(sb, 100, "AcDbLine");
                        G(sb, 10, F(s.A.X + dx)); G(sb, 20, F(s.A.Y + dy)); G(sb, 30, "0.0");
                        G(sb, 11, F(s.B.X + dx)); G(sb, 21, F(s.B.Y + dy)); G(sb, 31, "0.0");
                    }
                }
                if (textOn && !string.IsNullOrEmpty(p.Name))
                {
                    G(sb, 0, "TEXT"); Ent(sb, "TEXT", 256); G(sb, 100, "AcDbText");
                    G(sb, 10, F(p.OffX)); G(sb, 20, F(p.OffY - 22)); G(sb, 30, "0.0");
                    G(sb, 40, "16"); G(sb, 1, p.Name + "  " + Fmt(p.W) + "x" + Fmt(p.H)); G(sb, 50, "0.0");
                }
            }
            G(sb, 0, "ENDSEC");
            G(sb, 0, "EOF");
            return sb.ToString();
        }

        static string Fmt(double v) { return v.ToString("0.##", IC); }

        static void Ent(StringBuilder sb, string layer, int color)
        {
            G(sb, 100, "AcDbEntity");
            G(sb, 8, layer);
            if (color != 256) G(sb, 62, color.ToString(IC));
        }

        static void Vport(StringBuilder sb)
        {
            G(sb, 0, "TABLE"); G(sb, 2, "VPORT"); G(sb, 70, "1");
            G(sb, 0, "VPORT"); G(sb, 2, "*ACTIVE"); G(sb, 70, "0");
            G(sb, 10, "0.0"); G(sb, 20, "0.0");
            G(sb, 11, "1.0"); G(sb, 21, "1.0");
            G(sb, 12, "0.0"); G(sb, 22, "0.0");
            G(sb, 13, "0.0"); G(sb, 23, "0.0");
            G(sb, 14, "1.0"); G(sb, 24, "1.0");
            G(sb, 15, "0.0"); G(sb, 25, "0.0");
            G(sb, 16, "0.0"); G(sb, 26, "0.0"); G(sb, 36, "1.0");
            G(sb, 17, "0.0"); G(sb, 27, "0.0"); G(sb, 37, "0.0");
            G(sb, 40, "1000.0"); G(sb, 41, "1.0"); G(sb, 42, "50.0"); G(sb, 43, "0.0"); G(sb, 44, "0.0");
            G(sb, 50, "0.0"); G(sb, 51, "0.0");
            G(sb, 71, "0"); G(sb, 72, "1000"); G(sb, 73, "1"); G(sb, 74, "3");
            G(sb, 75, "0"); G(sb, 76, "0"); G(sb, 77, "0"); G(sb, 78, "0");
            G(sb, 0, "ENDTAB");
        }

        static void EmptyTable(StringBuilder sb, string name)
        {
            G(sb, 0, "TABLE"); G(sb, 2, name); G(sb, 70, "0"); G(sb, 0, "ENDTAB");
        }

        static void Block(StringBuilder sb, string name)
        {
            G(sb, 0, "BLOCK"); G(sb, 2, name); G(sb, 70, "0");
            G(sb, 10, "0.0"); G(sb, 20, "0.0"); G(sb, 30, "0.0");
            G(sb, 3, name); G(sb, 1, "");
            G(sb, 0, "ENDBLK");
        }

        public static void Save(IList<Piece> pieces, string path, bool textOn, string markLayer, bool logoOn)
        {
            Save(pieces, path, textOn, markLayer, logoOn, null);
        }

        public static void Save(IList<Piece> pieces, string path, bool textOn, string markLayer, bool logoOn, string[] extraLayers)
        {
            byte[] bytes = Encoding.GetEncoding(936).GetBytes(Build(pieces, textOn, markLayer, logoOn, extraLayers));
            File.WriteAllBytes(path, bytes);
        }

        /// <summary>
        /// 在既有 DXF 上追加 TEXT。notes 为空时和 Save 写出来的字节相同，
        /// 超市购物台、普通圆锥不走这里。
        /// </summary>
        public static void SaveWithNotes(IList<Piece> pieces, string path, bool textOn, string markLayer, bool logoOn, string[] extraLayers, IList<Note> notes)
        {
            if (notes == null || notes.Count == 0)
            {
                Save(pieces, path, textOn, markLayer, logoOn, extraLayers);
                return;
            }
            string dxf = Build(pieces, textOn, markLayer, logoOn, extraLayers);
            StringBuilder sb = new StringBuilder();
            foreach (Note n in notes)
            {
                if (n == null || string.IsNullOrEmpty(n.Text)) continue;
                G(sb, 0, "TEXT");
                G(sb, 100, "AcDbEntity");
                G(sb, 8, string.IsNullOrEmpty(n.Layer) ? "TEXT" : n.Layer);
                G(sb, 100, "AcDbText");
                G(sb, 10, F(n.X));
                G(sb, 20, F(n.Y));
                G(sb, 30, "0.0");
                G(sb, 40, F(n.H > 0 ? n.H : 16));
                G(sb, 1, n.Text);
                G(sb, 50, "0.0");
            }
            const string tail = "0\r\nENDSEC\r\n0\r\nEOF\r\n";
            int i = dxf.LastIndexOf(tail, StringComparison.Ordinal);
            if (i >= 0) dxf = dxf.Substring(0, i) + sb.ToString() + dxf.Substring(i);
            File.WriteAllBytes(path, Encoding.GetEncoding(936).GetBytes(dxf));
        }
    }

    /// <summary>DXF TEXT。角度字用它，不进切割图层。</summary>
    public class Note
    {
        public double X, Y, H;
        public string Text = "";
        public string Layer = "TEXT";
    }
}
