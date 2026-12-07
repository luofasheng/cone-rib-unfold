using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Bbq
{
    /// <summary>AutoCAD R12 (AC1009) ASCII DXF writer (same format as the cone tool, read by LogiTRACE 14.2.2). Units mm, GBK.</summary>
    public static class Dxf
    {
        static string F(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }
        static void G(StringBuilder sb, int code, string val) { sb.Append(code).Append("\r\n").Append(val).Append("\r\n"); }

        public static string Label(Piece p)
        {
            return p.Name + "  " + Model.F(p.W) + "×" + Model.F(p.H);
        }

        public static void Extents(Part pt, out double x0, out double y0, out double x1, out double y1)
        {
            x0 = double.MaxValue; y0 = double.MaxValue; x1 = double.MinValue; y1 = double.MinValue;
            foreach (Piece p in pt.Pieces)
                foreach (Seg s in p.Segs)
                {
                    if (s.Kind == 0)
                    {
                        x0 = Math.Min(x0, Math.Min(s.A.X, s.B.X) + p.OffX); x1 = Math.Max(x1, Math.Max(s.A.X, s.B.X) + p.OffX);
                        y0 = Math.Min(y0, Math.Min(s.A.Y, s.B.Y) + p.OffY); y1 = Math.Max(y1, Math.Max(s.A.Y, s.B.Y) + p.OffY);
                    }
                    else
                    {
                        x0 = Math.Min(x0, s.C.X - s.R + p.OffX); x1 = Math.Max(x1, s.C.X + s.R + p.OffX);
                        y0 = Math.Min(y0, s.C.Y - s.R + p.OffY); y1 = Math.Max(y1, s.C.Y + s.R + p.OffY);
                    }
                }
            if (x0 > x1) { x0 = y0 = 0; x1 = y1 = 1; }
        }

        public static string Build(Part pt, Settings set)
        {
            return Build(new Part[] { pt }, new double[] { 0 }, null, set);
        }

        /// <summary>合并排版：各组（零件类别）从左到右排开，组间距 groupGap；返回每组的 X 平移。</summary>
        public static double[] GroupOffsets(IList<Part> parts, Settings set)
        {
            double[] gx = new double[parts.Count]; double cur = 0;
            for (int k = 0; k < parts.Count; k++)
            {
                double x0, y0, x1, y1; Extents(parts[k], out x0, out y0, out x1, out y1);
                gx[k] = cur - x0;
                double w = x1 - x0;
                if (set.textOn) w = Math.Max(w, Model.GroupTitle(parts[k]).Length * GroupTh * 1.0);
                cur += w + set.groupGap;
            }
            return gx;
        }
        public const double GroupTh = 30;

        public static string Build(IList<Part> parts, double[] gx, string[] titles, Settings set)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            for (int k = 0; k < parts.Count; k++)
            {
                double a0, b0, a1, b1; Extents(parts[k], out a0, out b0, out a1, out b1);
                x0 = Math.Min(x0, a0 + gx[k]); x1 = Math.Max(x1, a1 + gx[k]); y0 = Math.Min(y0, b0); y1 = Math.Max(y1, b1);
                if (titles != null && set.textOn) { y1 = Math.Max(y1, b1 + GroupTh * 2.5); x1 = Math.Max(x1, a0 + gx[k] + titles[k].Length * GroupTh); }
            }
            double th = 20;
            if (set.textOn) y0 -= th * 2;
            StringBuilder sb = new StringBuilder();
            G(sb, 0, "SECTION"); G(sb, 2, "HEADER");
            G(sb, 9, "$ACADVER"); G(sb, 1, "AC1009");
            G(sb, 9, "$DWGCODEPAGE"); G(sb, 3, "ANSI_936");
            G(sb, 9, "$INSBASE"); G(sb, 10, "0.0"); G(sb, 20, "0.0"); G(sb, 30, "0.0");
            G(sb, 9, "$EXTMIN"); G(sb, 10, F(x0 - 10)); G(sb, 20, F(y0 - 10)); G(sb, 30, "0.0");
            G(sb, 9, "$EXTMAX"); G(sb, 10, F(x1 + 10)); G(sb, 20, F(y1 + 10)); G(sb, 30, "0.0");
            G(sb, 9, "$LTSCALE"); G(sb, 40, "1.0");
            G(sb, 0, "ENDSEC");
            G(sb, 0, "SECTION"); G(sb, 2, "TABLES");
            G(sb, 0, "TABLE"); G(sb, 2, "LTYPE"); G(sb, 70, "1");
            G(sb, 0, "LTYPE"); G(sb, 2, "CONTINUOUS"); G(sb, 70, "0"); G(sb, 3, "Solid line"); G(sb, 72, "65"); G(sb, 73, "0"); G(sb, 40, "0.0");
            G(sb, 0, "ENDTAB");
            // 0 = 切割轮廓, 1 = 托碳盘孔, 2 = 托碳盘外形（同原图）, BEND = 折弯线(不切), MARK = 刻线/标记(不切), TEXT = 文字(不切)
            string[] layers = { "0", "1", "2", "BEND", "MARK", "TEXT" };
            int[] colors = { 7, 7, 7, 2, 1, 3 };
            G(sb, 0, "TABLE"); G(sb, 2, "LAYER"); G(sb, 70, layers.Length.ToString());
            for (int li = 0; li < layers.Length; li++)
            { G(sb, 0, "LAYER"); G(sb, 2, layers[li]); G(sb, 70, "0"); G(sb, 62, colors[li].ToString()); G(sb, 6, "CONTINUOUS"); }
            G(sb, 0, "ENDTAB");
            G(sb, 0, "TABLE"); G(sb, 2, "STYLE"); G(sb, 70, "1");
            G(sb, 0, "STYLE"); G(sb, 2, "STANDARD"); G(sb, 70, "0");
            G(sb, 40, "0.0"); G(sb, 41, "1.0"); G(sb, 50, "0.0"); G(sb, 71, "0"); G(sb, 42, "2.5");
            G(sb, 3, "txt.shx"); G(sb, 4, "gbcbig.shx");
            G(sb, 0, "ENDTAB");
            G(sb, 0, "ENDSEC");
            G(sb, 0, "SECTION"); G(sb, 2, "BLOCKS"); G(sb, 0, "ENDSEC");
            G(sb, 0, "SECTION"); G(sb, 2, "ENTITIES");
            for (int k = 0; k < parts.Count; k++)
            {
            Part pt = parts[k]; double gdx = gx[k];
            if (titles != null && set.textOn)
            {
                double a0, b0, a1, b1; Extents(pt, out a0, out b0, out a1, out b1);
                G(sb, 0, "TEXT"); G(sb, 8, "TEXT"); G(sb, 7, "STANDARD");
                G(sb, 10, F(a0 + gdx)); G(sb, 20, F(b1 + GroupTh)); G(sb, 30, "0.0");
                G(sb, 40, F(GroupTh)); G(sb, 1, titles[k]); G(sb, 50, "0.0");
            }
            foreach (Piece p in pt.Pieces)
            {
                foreach (Seg s in p.Segs)
                {
                    double dx = p.OffX + gdx, dy = p.OffY;
                    if (s.Kind == 2)
                    {
                        G(sb, 0, "CIRCLE"); G(sb, 8, s.Layer); if (s.Color != 256) G(sb, 62, s.Color.ToString());
                        G(sb, 10, F(s.C.X + dx)); G(sb, 20, F(s.C.Y + dy)); G(sb, 30, "0.0"); G(sb, 40, F(s.R));
                    }
                    else if (s.Kind == 1)
                    {
                        G(sb, 0, "ARC"); G(sb, 8, s.Layer); if (s.Color != 256) G(sb, 62, s.Color.ToString());
                        G(sb, 10, F(s.C.X + dx)); G(sb, 20, F(s.C.Y + dy)); G(sb, 30, "0.0");
                        G(sb, 40, F(s.R)); G(sb, 50, F(Norm(s.A0))); G(sb, 51, F(Norm(s.A1)));
                    }
                    else
                    {
                        G(sb, 0, "LINE"); G(sb, 8, s.Layer); if (s.Color != 256) G(sb, 62, s.Color.ToString());
                        G(sb, 10, F(s.A.X + dx)); G(sb, 20, F(s.A.Y + dy)); G(sb, 30, "0.0");
                        G(sb, 11, F(s.B.X + dx)); G(sb, 21, F(s.B.Y + dy)); G(sb, 31, "0.0");
                    }
                }
                if (set.textOn)
                {
                    G(sb, 0, "TEXT"); G(sb, 8, "TEXT"); G(sb, 7, "STANDARD");
                    G(sb, 10, F(p.OffX + gdx)); G(sb, 20, F(p.OffY - th * 1.4)); G(sb, 30, "0.0");
                    G(sb, 40, F(th)); G(sb, 1, Label(p)); G(sb, 50, "0.0");
                }
            }
            }
            G(sb, 0, "ENDSEC"); G(sb, 0, "EOF");
            return sb.ToString();
        }
        static double Norm(double a) { while (a < 0) a += 360; while (a >= 360) a -= 360; return a; }

        public static void SaveMerged(IList<Part> parts, Settings set, string path)
        {
            string[] titles = new string[parts.Count];
            for (int k = 0; k < parts.Count; k++) titles[k] = Model.GroupTitle(parts[k]);
            byte[] bytes = Encoding.GetEncoding(936).GetBytes(Build(parts, GroupOffsets(parts, set), titles, set));
            File.WriteAllBytes(path, bytes);
        }

        public static void Save(Part pt, Settings set, string path)
        {
            byte[] bytes = Encoding.GetEncoding(936).GetBytes(Build(pt, set));
            File.WriteAllBytes(path, bytes);
        }
    }
}
