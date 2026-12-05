using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ConeRib
{
    /// <summary>Minimal AutoCAD R12 (AC1009) ASCII DXF writer, units mm, ANSI_936/GBK.</summary>
    public static class Dxf
    {
        static string F(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }
        static void G(StringBuilder sb, int code, string val) { sb.Append(code).Append("\r\n").Append(val).Append("\r\n"); }

        /// <summary>Whole numbers as integers; otherwise trim trailing zeros (e.g. 1200, 685.5).</summary>
        public static string FmtDim(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            double r = Math.Round(v);
            if (Math.Abs(v - r) < 1e-9) return r.ToString("0", CultureInfo.InvariantCulture);
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        public static string[] AnnotationLines(Inputs i)
        {
            if (i == null) return new string[0];
            string l1 = FmtDim(i.d) + "X" + FmtDim(i.D);
            string l2 = i.UseH ? ("垂直高" + FmtDim(i.H)) : ("斜长" + FmtDim(i.L));
            string l3 = "分了" + i.p.ToString(CultureInfo.InvariantCulture) + "份";
            return new string[] { l1, l2, l3 };
        }

        public static string Build(Result r) { return Build(r, null); }

        public static string Build(Result r, Inputs i)
        {
            bool textOn = i != null && i.TextOn;
            string[] lines = textOn ? AnnotationLines(i) : new string[0];
            double th = 0, gap = 0, spacing = 0, cx = 0, firstTop = 0;
            if (textOn && r != null && r.Ok && r.BBoxW > 1e-6)
            {
                th = r.BBoxW / 9.0;
                if (th < 1) th = 1;
                gap = 0.5 * th;
                spacing = 1.5 * th;
                cx = (r.MinX + r.MaxX) / 2.0;
                firstTop = r.MinY - gap;
            }
            else textOn = false;

            double extMinX = r.DxfMinX, extMinY = r.DxfMinY, extMaxX = r.DxfMaxX, extMaxY = r.DxfMaxY;
            if (textOn)
            {
                // Line tops at firstTop, firstTop-spacing, firstTop-2*spacing; each line is th tall.
                double bot = firstTop - 2 * spacing - th;
                extMinY = Math.Min(extMinY, bot);
                for (int k = 0; k < lines.Length; k++)
                {
                    double half = 0.5 * lines[k].Length * th;
                    extMinX = Math.Min(extMinX, cx - half);
                    extMaxX = Math.Max(extMaxX, cx + half);
                }
            }

            StringBuilder sb = new StringBuilder();
            G(sb, 0, "SECTION"); G(sb, 2, "HEADER");
            G(sb, 9, "$ACADVER"); G(sb, 1, "AC1009");
            G(sb, 9, "$DWGCODEPAGE"); G(sb, 3, "ANSI_936");
            G(sb, 9, "$INSBASE"); G(sb, 10, "0.0"); G(sb, 20, "0.0"); G(sb, 30, "0.0");
            G(sb, 9, "$EXTMIN"); G(sb, 10, F(extMinX - 10)); G(sb, 20, F(extMinY - 10)); G(sb, 30, "0.0");
            G(sb, 9, "$EXTMAX"); G(sb, 10, F(extMaxX + 10)); G(sb, 20, F(extMaxY + 10)); G(sb, 30, "0.0");
            G(sb, 9, "$LTSCALE"); G(sb, 40, "1.0");
            G(sb, 0, "ENDSEC");
            G(sb, 0, "SECTION"); G(sb, 2, "TABLES");
            G(sb, 0, "TABLE"); G(sb, 2, "LTYPE"); G(sb, 70, "2");
            G(sb, 0, "LTYPE"); G(sb, 2, "CONTINUOUS"); G(sb, 70, "0"); G(sb, 3, "Solid line"); G(sb, 72, "65"); G(sb, 73, "0"); G(sb, 40, "0.0");
            // Visible when zoomed to extents (dashes ~30 mm)
            G(sb, 0, "LTYPE"); G(sb, 2, "DASHED"); G(sb, 70, "0"); G(sb, 3, "Dashed __ __"); G(sb, 72, "65"); G(sb, 73, "2"); G(sb, 40, "45.0");
            G(sb, 49, "30.0"); G(sb, 49, "-15.0");
            G(sb, 0, "ENDTAB");
            string[] layers = { "0", "CUT", "BEND", "RIB", "MARK", "CENTER", "TEXT" };
            int[] colors = { 7, 7, 3, 8, 1, 4, 7 };
            string[] lts = { "CONTINUOUS", "CONTINUOUS", "CONTINUOUS", "CONTINUOUS", "CONTINUOUS", "DASHED", "CONTINUOUS" };
            G(sb, 0, "TABLE"); G(sb, 2, "LAYER"); G(sb, 70, layers.Length.ToString());
            for (int li = 0; li < layers.Length; li++)
            { G(sb, 0, "LAYER"); G(sb, 2, layers[li]); G(sb, 70, "0"); G(sb, 62, colors[li].ToString()); G(sb, 6, lts[li]); }
            G(sb, 0, "ENDTAB");
            // Chinese CAD: shape font + bigfont (same pair the user's CAD uses).
            G(sb, 0, "TABLE"); G(sb, 2, "STYLE"); G(sb, 70, "1");
            G(sb, 0, "STYLE"); G(sb, 2, "STANDARD"); G(sb, 70, "0");
            G(sb, 40, "0.0"); G(sb, 41, "1.0"); G(sb, 50, "0.0"); G(sb, 71, "0"); G(sb, 42, "2.5");
            G(sb, 3, "txt.shx"); G(sb, 4, "gbcbig.shx");
            G(sb, 0, "ENDTAB");
            G(sb, 0, "ENDSEC");
            G(sb, 0, "SECTION"); G(sb, 2, "BLOCKS"); G(sb, 0, "ENDSEC");
            G(sb, 0, "SECTION"); G(sb, 2, "ENTITIES");
            List<Seg> all = new List<Seg>(r.Cut); all.AddRange(r.Extra); all.AddRange(r.Center);
            foreach (Seg s in all)
            {
                string lt = s.Layer == "CENTER" ? "DASHED" : "CONTINUOUS";
                if (s.IsCircle)
                {
                    G(sb, 0, "CIRCLE"); G(sb, 8, s.Layer); G(sb, 6, lt);
                    G(sb, 10, F(s.C.X)); G(sb, 20, F(s.C.Y)); G(sb, 30, "0.0"); G(sb, 40, F(s.R));
                }
                else if (s.IsArc)
                {
                    G(sb, 0, "ARC"); G(sb, 8, s.Layer); G(sb, 6, lt);
                    G(sb, 10, F(s.C.X)); G(sb, 20, F(s.C.Y)); G(sb, 30, "0.0");
                    G(sb, 40, F(s.R)); G(sb, 50, F(Norm(s.A0Deg))); G(sb, 51, F(Norm(s.A1Deg)));
                }
                else
                {
                    G(sb, 0, "LINE"); G(sb, 8, s.Layer); G(sb, 6, lt);
                    G(sb, 10, F(s.A.X)); G(sb, 20, F(s.A.Y)); G(sb, 30, "0.0");
                    G(sb, 11, F(s.B.X)); G(sb, 21, F(s.B.Y)); G(sb, 31, "0.0");
                }
            }
            if (textOn)
            {
                for (int k = 0; k < lines.Length; k++)
                {
                    double y = firstTop - k * spacing;
                    // 72=1 center, 73=3 top: alignment point (11,21) is top-center of the line.
                    G(sb, 0, "TEXT"); G(sb, 8, "TEXT"); G(sb, 7, "STANDARD");
                    G(sb, 10, F(cx)); G(sb, 20, F(y)); G(sb, 30, "0.0");
                    G(sb, 40, F(th)); G(sb, 1, lines[k]); G(sb, 50, "0.0");
                    G(sb, 72, "1");
                    G(sb, 11, F(cx)); G(sb, 21, F(y)); G(sb, 31, "0.0");
                    G(sb, 73, "3");
                }
            }
            G(sb, 0, "ENDSEC"); G(sb, 0, "EOF");
            return sb.ToString();
        }
        static double Norm(double a) { while (a < 0) a += 360; while (a >= 360) a -= 360; return a; }

        public static Encoding Gbk()
        {
            return Encoding.GetEncoding(936);
        }

        public static void Save(Result r, string path) { Save(r, null, path); }

        public static void Save(Result r, Inputs i, string path)
        {
            // No BOM. Old Chinese CAD reads this as ANSI_936 / GBK.
            byte[] bytes = Gbk().GetBytes(Build(r, i));
            File.WriteAllBytes(path, bytes);
        }

        public static string DefaultName(Inputs i, Result r)
        {
            string h = i.UseH ? "H" + F0(i.H) : "L" + F0(i.L);
            return "cone_D" + F0(i.D) + "_d" + F0(i.d) + "_" + h + "_t" + F0(i.t) + "_n" + i.n + "_p" + i.p + "_x" + i.p + ".dxf";
        }
        static string F0(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
    }
}
