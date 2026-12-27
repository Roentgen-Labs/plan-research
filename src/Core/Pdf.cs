using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace PlanResearch.Core
{
    /// <summary>A small writer for PDF: headings, text, tables and the pictures as lines (not as points), on A4. It uses the fonts that every PDF reader has.</summary>
    public sealed class Pdf
    {
        private const double Wide = 595.28, High = 841.89, Edge = 40, Bottom = 50;
        /// <summary>Widths of the letters 32 to 126 of Arial (the same as Helvetica), in thousandths of the size.</summary>
        internal static readonly int[] Plain = { 278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278, 556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556, 1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556, 333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556, 556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584 }, Bold = { 278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278, 556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611, 975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556, 333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611, 611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584 };
        private readonly List<StringBuilder> pages = new List<StringBuilder>();
        private readonly SortedSet<int> faint = new SortedSet<int>();
        private readonly string foot;
        private StringBuilder page;
        private double y;

        public Pdf(string foot) { this.foot = foot; Next(); }

        public int Pages { get { return pages.Count; } }
        private void Next() { page = new StringBuilder(); pages.Add(page); y = High - Edge; }
        private void Room(double h) { if (y - h < Bottom) Next(); }

        private static string N(double v) { return Math.Round(v, 3).ToString("0.###", Txt.Inv); }
        private static string Ink(string hex, bool fill) { return string.Join(" ", new[] { 1, 3, 5 }.Select(i => N(Convert.ToInt32(hex.Substring(i, 2), 16) / 255.0))) + (fill ? " rg " : " RG "); }

        /// <summary>Only letters that the fonts have. Others get a common spelling, or a question mark that can be seen.</summary>
        private static string Known(string s)
        {
            var b = new StringBuilder();
            foreach (char c in (s ?? "").Replace("\u2264", "<=").Replace("\u2265", ">=").Replace("\u2013", "-").Replace("\u2014", "-").Replace("\u2212", "-").Replace("\u2019", "'").Replace("\u201c", "\"").Replace("\u201d", "\"").Replace("\u2713", "+").Replace("\t", " "))
                b.Append(c >= 32 && c < 127 || c >= 160 && c < 256 ? c : '?');
            return b.ToString();
        }

        public static double Width(string s, double size, bool bold) { int[] w = bold ? Bold : Plain; return Known(s).Sum(c => c < 127 ? w[c - 32] : 556) * size / 1000; }

        private static string Written(string s) { return "(" + Known(s).Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)") + ")"; }

        private void Put(double x, double at, string s, double size, bool bold, string ink) { page.Append(Ink(ink, true) + "BT /" + (bold ? "B" : "F") + " " + N(size) + " Tf " + N(x) + " " + N(at) + " Td " + Written(s) + " Tj ET\n"); }

        private static List<string> Wrap(string s, double room, double size, bool bold)
        {
            var l = new List<string>();
            foreach (string part in (s ?? "").Replace("\r", "").Split('\n'))
            {
                string line = "";
                foreach (string word in part.Split(' '))
                {
                    string w = word;
                    if (line.Length > 0 && Width(line + " " + w, size, bold) > room) { l.Add(line); line = ""; }
                    // A word that is too long for a whole line is cut.
                    while (Width(w, size, bold) > room && w.Length > 1) { int n = w.Length - 1; while (n > 1 && Width(w.Substring(0, n), size, bold) > room) n--; l.Add(w.Substring(0, n)); w = w.Substring(n); }
                    line = line.Length > 0 ? line + " " + w : w;
                }
                l.Add(line);
            }
            return l;
        }

        public void Text(string s, double size = 9.5, bool bold = false, string ink = "#191919", double below = 6)
        {
            foreach (string line in Wrap(s, Wide - 2 * Edge, size, bold)) { Room(size * 1.35); y -= size * 1.35; Put(Edge, y + size * 0.3, line, size, bold, ink); }
            y -= below;
        }

        /// <summary>A heading does not stand alone at the foot of a page.</summary>
        public void Head(string s) { Room(90); y -= 6; Text(s, 13, true, "#191919", 4); }

        public void Table(IList<string[]> rows, params double[] shares)
        {
            const double size = 8, line = 10.4;
            double all = Wide - 2 * Edge, sum = shares.Sum();
            Action<string[], bool> put = (r, head) =>
            {
                List<List<string>> cells = r.Select((c, i) => Wrap(c, all * shares[i] / sum - 6, size, head)).ToList();
                double h = cells.Max(c => c.Count) * line + 4, x = Edge;
                for (int i = 0; i < cells.Count; i++) { for (int k = 0; k < cells[i].Count; k++) Put(x, y - line * (k + 1) + 1, cells[i][k], size, head, head ? "#444444" : "#191919"); x += all * shares[i] / sum; }
                y -= h;
                page.Append(Ink("#d4d4d4", false) + "0.5 w " + N(Edge) + " " + N(y) + " m " + N(Edge + all) + " " + N(y) + " l S\n");
            };
            Room(3 * line);
            put(rows[0], true);
            foreach (string[] r in rows.Skip(1))
            {
                double h = r.Select((c, i) => Wrap(c, all * shares[i] / sum - 6, size, false).Count).Max() * line + 4;
                if (y - h < Bottom) { Next(); put(rows[0], true); }
                put(r, false);
            }
            y -= 8;
        }

        public void Picture(Figure f)
        {
            double k = (Wide - 2 * Edge) / f.W, h = f.H * k;
            Room(h + 4);
            // The picture counts from its upper edge downwards, PDF from below upwards.
            page.Append("q " + N(k) + " 0 0 " + N(k) + " " + N(Edge) + " " + N(y - h) + " cm\n");
            foreach (Mark m in f.Marks)
            {
                Func<double, string> v = t => N(f.H - t);
                page.Append("q ");
                if (m.Opacity < 1) { int o = (int)Math.Round(m.Opacity * 100); faint.Add(o); page.Append("/G" + o + " gs "); }
                if (m.Text != null)
                {
                    double w = Width(m.Text, m.Size, m.Bold), left = m.Align == Side.Left ? 0 : m.Align == Side.Middle ? w / 2 : w;
                    page.Append(Ink(m.Fill, true) + "BT /" + (m.Bold ? "B" : "F") + " " + N(m.Size) + " Tf " + (m.Upright ? "0 1 -1 0 " + N(m.X[0]) + " " + v(m.Y[0] + left) : "1 0 0 1 " + N(m.X[0] - left) + " " + v(m.Y[0])) + " Tm " + Written(m.Text) + " Tj ET Q\n");
                    continue;
                }
                if (m.Fill != null) page.Append(Ink(m.Fill, true));
                if (m.Stroke != null) page.Append(Ink(m.Stroke, false) + N(m.Width) + " w 1 j " + (m.Dashed ? "[6 4] 0 d " : ""));
                if (m.Radius > 0)
                {
                    double x = m.X[0], c = f.H - m.Y[0], r = m.Radius, b = 0.5523 * r;
                    page.Append(N(x + r) + " " + N(c) + " m " + string.Join(" ", new[] { x + r, c + b, x + b, c + r, x, c + r }.Select(N)) + " c " + string.Join(" ", new[] { x - b, c + r, x - r, c + b, x - r, c }.Select(N)) + " c "
                        + string.Join(" ", new[] { x - r, c - b, x - b, c - r, x, c - r }.Select(N)) + " c " + string.Join(" ", new[] { x + b, c - r, x + r, c - b, x + r, c }.Select(N)) + " c h ");
                }
                else for (int i = 0; i < m.X.Length; i++) page.Append(N(m.X[i]) + " " + v(m.Y[i]) + (i == 0 ? " m " : " l "));
                page.Append((m.Closed ? "h " : "") + (m.Fill != null && m.Stroke != null ? "B" : m.Fill != null ? "f" : "S") + " Q\n");
            }
            page.Append("Q\n");
            y -= h + 6;
            Text(f.Caption, 8, false, "#555555", 12);
        }

        private static byte[] Packed(string s)
        {
            byte[] raw = Encoding.GetEncoding(28591).GetBytes(s);
            var m = new MemoryStream();
            m.WriteByte(0x78); m.WriteByte(0x9c);
            using (var d = new DeflateStream(m, CompressionLevel.Optimal, true)) d.Write(raw, 0, raw.Length);
            uint a = 1, b = 0;
            foreach (byte x in raw) { a = (a + x) % 65521; b = (b + a) % 65521; }
            foreach (uint x in new[] { b >> 8, b & 255, a >> 8, a & 255 }) m.WriteByte((byte)x);
            return m.ToArray();
        }

        public byte[] File()
        {
            Encoding latin = Encoding.GetEncoding(28591);
            var o = new MemoryStream();
            var at = new List<long>();
            Action<string> say = s => { byte[] b = latin.GetBytes(s); o.Write(b, 0, b.Length); };
            Action<string> part = s => { at.Add(o.Position); say(at.Count + " 0 obj\n" + s + "\nendobj\n"); };
            say("%PDF-1.4\n%\u00e2\u00e3\u00cf\u00d3\n");
            const int first = 6;
            part("<< /Type /Catalog /Pages 2 0 R >>");
            part("<< /Type /Pages /Count " + pages.Count + " /Kids [" + string.Join(" ", pages.Select((p, i) => first + 2 * i + " 0 R")) + "] >>");
            part("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
            part("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
            part("<< /Producer (" + ToolInfo.Name + " " + ToolInfo.Version + ") >>");
            for (int i = 0; i < pages.Count; i++)
            {
                page = pages[i];
                string n = "page " + (i + 1) + " of " + pages.Count;
                string text = page + Ink("#666666", true) + "BT /F 7.5 Tf " + N(Edge) + " 28 Td " + Written(foot) + " Tj ET BT /F 7.5 Tf " + N(Wide - Edge - Width(n, 7.5, false)) + " 28 Td " + Written(n) + " Tj ET\n";
                part("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + N(Wide) + " " + N(High) + "] /Contents " + (first + 2 * i + 1) + " 0 R /Resources << /Font << /F 3 0 R /B 4 0 R >> /ExtGState << " + string.Join(" ", faint.Select(g => "/G" + g + " << /ca " + N(g / 100.0) + " /CA " + N(g / 100.0) + " >>")) + " >> >> >>");
                byte[] b = Packed(text);
                at.Add(o.Position);
                say(at.Count + " 0 obj\n<< /Length " + b.Length + " /Filter /FlateDecode >>\nstream\n");
                o.Write(b, 0, b.Length);
                say("\nendstream\nendobj\n");
            }
            long start = o.Position;
            say("xref\n0 " + (at.Count + 1) + "\n0000000000 65535 f \n" + string.Concat(at.Select(x => x.ToString("0000000000", Txt.Inv) + " 00000 n \n")) + "trailer\n<< /Size " + (at.Count + 1) + " /Root 1 0 R /Info 5 0 R >>\nstartxref\n" + start + "\n%%EOF\n");
            return o.ToArray();
        }
    }
}
