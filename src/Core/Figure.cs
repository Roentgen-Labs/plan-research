using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PlanResearch.Core
{
    public enum Side { Left, Middle, Right }

    /// <summary>One part of a picture: a line through points, a filled area, a circle or a text.</summary>
    public sealed class Mark
    {
        public double[] X, Y;
        public bool Closed;
        public double Radius;
        public string Stroke, Fill;
        public double Width = 1, Opacity = 1;
        public bool Dashed;
        public string Text;
        public double Size;
        public bool Bold, Upright;
        public Side Align;
    }

    /// <summary>A place of the picture that explains itself when the mouse is over it.</summary>
    public sealed class Spot { public double X, Y, W, H; public string Text; }

    /// <summary>A picture made of a few simple parts. The same picture goes to the screen, to PNG and to SVG, so that they cannot differ.</summary>
    public sealed class Figure
    {
        public const string Ink = "#191919", Soft = "#666666", Grid = "#e7e7e7", Axis = "#c2c2c2", White = "#ffffff", Font = "Arial";
        public readonly double W, H;
        public readonly string Name, Caption;
        public readonly List<Mark> Marks = new List<Mark>();
        public readonly List<Spot> Spots = new List<Spot>();

        public Figure(string name, double w, double h, string caption) { Name = name; W = w; H = h; Caption = caption; }

        public void Line(double x1, double y1, double x2, double y2, string stroke, double width = 1, bool dashed = false) { Marks.Add(new Mark { X = new[] { x1, x2 }, Y = new[] { y1, y2 }, Stroke = stroke, Width = width, Dashed = dashed }); }
        public void Path(double[] x, double[] y, string stroke, double width = 2, double opacity = 1, bool dashed = false) { if (x.Length > 1) Marks.Add(new Mark { X = x, Y = y, Stroke = stroke, Width = width, Opacity = opacity, Dashed = dashed }); }
        public void Area(double[] x, double[] y, string fill, double opacity = 1) { Marks.Add(new Mark { X = x, Y = y, Fill = fill, Opacity = opacity, Closed = true }); }
        public void Box(double x, double y, double w, double h, string fill, double opacity = 1) { if (w > 0 && h > 0) Area(new[] { x, x + w, x + w, x }, new[] { y, y, y + h, y + h }, fill, opacity); }
        /// <summary>A dot with a white ring, so that it can be seen on lines and other dots.</summary>
        public void Dot(double x, double y, double r, string fill, double ring = 1.5) { Marks.Add(new Mark { X = new[] { x }, Y = new[] { y }, Radius = r, Fill = fill, Stroke = ring > 0 ? White : null, Width = ring }); }
        public void Text(double x, double y, string s, double size = 12, Side align = Side.Left, string ink = Ink, bool bold = false, bool upright = false) { if (!string.IsNullOrEmpty(s)) Marks.Add(new Mark { X = new[] { x }, Y = new[] { y }, Text = s, Size = size, Align = align, Fill = ink, Bold = bold, Upright = upright }); }
        public void Tell(double x, double y, double w, double h, string text) { Spots.Add(new Spot { X = x, Y = y, W = w, H = h, Text = text }); }

        /// <summary>Width of a text in Arial, close enough to place other parts beside it.</summary>
        public static double Wide(string s, double size, bool bold = false)
        {
            double w = 0;
            foreach (char c in s ?? "") w += "iljtfI.,:;'|! ()[]/-".IndexOf(c) >= 0 ? 0.31 : "mwMW%".IndexOf(c) >= 0 ? 0.86 : char.IsUpper(c) ? 0.69 : 0.556;
            return w * size * (bold ? 1.07 : 1);
        }

        public string Svg()
        {
            var b = new StringBuilder();
            Func<double, string> n = v => Math.Round(v, 2).ToString("0.##", Txt.Inv);
            b.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"" + n(W) + "\" height=\"" + n(H) + "\" viewBox=\"0 0 " + n(W) + " " + n(H) + "\" font-family=\"Arial, Helvetica, sans-serif\">\n<title>" + Safe(Caption) + "</title>\n<rect width=\"100%\" height=\"100%\" fill=\"#ffffff\"/>\n");
            foreach (Mark m in Marks)
            {
                string look = " fill=\"" + (m.Fill ?? "none") + "\"" + (m.Stroke == null ? "" : " stroke=\"" + m.Stroke + "\" stroke-width=\"" + n(m.Width) + "\" stroke-linejoin=\"round\"") + (m.Opacity < 1 ? " opacity=\"" + n(m.Opacity) + "\"" : "") + (m.Dashed ? " stroke-dasharray=\"6 4\"" : "");
                if (m.Text != null)
                    b.Append("<text x=\"" + n(m.X[0]) + "\" y=\"" + n(m.Y[0]) + "\" font-size=\"" + n(m.Size) + "\"" + (m.Bold ? " font-weight=\"bold\"" : "") + (m.Align == Side.Left ? "" : " text-anchor=\"" + (m.Align == Side.Middle ? "middle" : "end") + "\"")
                        + (m.Upright ? " transform=\"rotate(-90 " + n(m.X[0]) + " " + n(m.Y[0]) + ")\"" : "") + " fill=\"" + m.Fill + "\">" + Safe(m.Text) + "</text>\n");
                else if (m.Radius > 0) b.Append("<circle cx=\"" + n(m.X[0]) + "\" cy=\"" + n(m.Y[0]) + "\" r=\"" + n(m.Radius) + "\"" + look + "/>\n");
                else b.Append("<" + (m.Closed ? "polygon" : "polyline") + " points=\"" + string.Join(" ", m.X.Select((x, i) => n(x) + "," + n(m.Y[i]))) + "\"" + look + "/>\n");
            }
            return b.Append("</svg>\n").ToString();
        }

        public static string Safe(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s ?? "") if (c == '&') b.Append("&amp;"); else if (c == '<') b.Append("&lt;"); else if (c == '>') b.Append("&gt;"); else if (c == '"') b.Append("&quot;"); else if (c >= 32 || c == '\n' || c == '\t') b.Append(c);
            return b.ToString();
        }
    }

    /// <summary>A straight axis with clean numbers.</summary>
    public sealed class Scale
    {
        public readonly double From, To, A, B, Step;

        /// <summary>Values from..to are drawn between the places a and b. The ends are moved outwards to clean numbers unless the axis is fixed.</summary>
        public Scale(double from, double to, double a, double b, int ticks = 5, bool exact = false)
        {
            if (!(to > from)) { double m = Math.Max(1e-6, Math.Abs(from) * 0.1); from -= m; to += m; }
            double raw = (to - from) / ticks, p = Math.Pow(10, Math.Floor(Math.Log10(raw))), f = raw / p;
            Step = (f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10) * p;
            From = exact ? from : Math.Floor(from / Step + 1e-9) * Step;
            To = exact ? to : Math.Ceiling(to / Step - 1e-9) * Step;
            A = a;
            B = b;
        }

        public double At(double v) { return A + (v - From) / (To - From) * (B - A); }
        public IEnumerable<double> Ticks { get { for (double v = Math.Ceiling(From / Step - 1e-9) * Step; v <= To + Step * 1e-6; v += Step) yield return Math.Abs(v) < Step * 1e-6 ? 0 : v; } }
        public string Label(double v) { int d = Math.Max(0, (int)Math.Ceiling(-Math.Log10(Step) - 1e-9)); if (Math.Abs(Step * Math.Pow(10, d) - Math.Round(Step * Math.Pow(10, d))) > 1e-6) d++; return Txt.Fix(v, d); }
    }
}
