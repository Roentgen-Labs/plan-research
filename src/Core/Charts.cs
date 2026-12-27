using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Core
{
    /// <summary>
    /// All pictures of the tool. The colours were checked for colour-blind readers with the validator of the chart guidance (worst pair 12.6, at least 8 is
    /// needed); in addition every arm has its name beside it, so that no picture depends on colour.
    /// </summary>
    public static class Charts
    {
        /// <summary>One colour for each arm; at most three arms can be told apart safely.</summary>
        public static readonly string[] Arms = { "#257de0", "#f47230", "#00b894" };
        /// <summary>For structures in the picture of one patient.</summary>
        public static readonly string[] Organs = { "#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647" };
        private const double Wide = 680;

        private static string Unit(Metric m) { return m.Unit.Length > 0 ? " (" + m.Unit + ")" : ""; }
        private static string Name(Endpoint e, Metric m) { string t = m.Text; int k = t.IndexOf('['); if (k > 0) t = t.Substring(0, k); return (e.Structure.Length > 0 ? e.Structure + " " : "") + t; }

        // ------------------------------------------------------------ one endpoint

        /// <summary>Left: each patient as a line from one arm to the other. Right: the differences with their interval and the relevant difference.</summary>
        public static Figure Patients(StudyFile f, EndpointResult e, PairResult p)
        {
            string a = f.Design.Arms[p.First], b = f.Design.Arms[p.Second], unit = Unit(e.Metric);
            int g = e.Metric.Digits;
            var fig = new Figure("patients-" + e.Endpoint.Label + (f.Design.Arms.Count > 2 ? "-arms-" + (p.First + 1) + "-" + (p.Second + 1) : ""), Wide, 380, Name(e.Endpoint, e.Metric) + ": each line is one patient (left); differences " + b + " minus " + a + " (right)" + (double.IsNaN(p.Low) ? "" : " with the Hodges-Lehmann median difference and its 95 % confidence interval") + (e.Endpoint.Relevant.HasValue ? "; the grey band holds differences below the relevant one of " + Txt.Num(e.Endpoint.Relevant.Value, 3) + " " + e.Metric.Unit : "") + ". n = " + p.N + ".");
            fig.Text(14, 22, Name(e.Endpoint, e.Metric), 14, Side.Left, Figure.Ink, true);
            if (p.N == 0) { fig.Text(14, 60, "No patient has this value in both arms.", 12, Side.Left, Figure.Soft); return fig; }
            const double top = 62, bottom = 336;

            // left
            var rows = Enumerable.Range(0, e.Values.Length).Where(i => e.Values[i][p.First].Ok && e.Values[i][p.Second].Ok).ToList();
            var all = rows.SelectMany(i => new[] { e.Values[i][p.First].Value, e.Values[i][p.Second].Value }).ToList();
            var y = new Scale(all.Min(), all.Max(), bottom, top);
            YAxis(fig, y, 60, 330, Name(e.Endpoint, e.Metric) + unit, 14);
            double xa = 130, xb = 270;
            foreach (int i in rows)
            {
                double u = e.Values[i][p.First].Value, v = e.Values[i][p.Second].Value;
                fig.Line(xa, y.At(u), xb, y.At(v), "#9c9c9c", 1);
            }
            foreach (int i in rows)
            {
                double u = e.Values[i][p.First].Value, v = e.Values[i][p.Second].Value;
                fig.Dot(xa, y.At(u), 4, Arms[p.First]);
                fig.Dot(xb, y.At(v), 4, Arms[p.Second]);
                string tip = e.Codes[i] + ": " + a + " " + Txt.Fix(u, g) + ", " + b + " " + Txt.Fix(v, g) + " " + e.Metric.Unit;
                fig.Tell(xa - 9, y.At(u) - 7, 18, 14, tip);
                fig.Tell(xb - 9, y.At(v) - 7, 18, 14, tip);
            }
            fig.Text(xa, bottom + 20, Cut(a, 132, 12, false), 12, Side.Middle);
            fig.Text(xb, bottom + 20, Cut(b, 132, 12, false), 12, Side.Middle);

            // right
            double x0 = 400, x1 = 664, mid = 500, est = 595, rel = e.Endpoint.Relevant ?? 0;
            var d = p.Differences.Concat(new[] { 0.0, rel, -rel }).Concat(double.IsNaN(p.Low) ? new double[0] : new[] { p.Low, p.High }).ToList();
            var s = new Scale(d.Min(), d.Max(), bottom, top);
            if (rel > 0) fig.Box(x0, s.At(rel), x1 - x0, s.At(-rel) - s.At(rel), "#efefef");
            YAxis(fig, s, x0, x1, "Difference" + unit + ", " + Minus(b, a, 170), 354);
            fig.Line(x0, s.At(0), x1, s.At(0), Figure.Soft, 1.5);
            // Dots that would hide each other stand side by side.
            var placed = new List<KeyValuePair<double, double>>();
            foreach (int i in Enumerable.Range(0, p.N).OrderBy(k => p.Differences[k]))
            {
                double py = s.At(p.Differences[i]), px = mid;
                for (int k = 1; placed.Any(q => Math.Abs(q.Value - py) < 8 && Math.Abs(q.Key - px) < 8) && k < 14; k++) px = mid + (k % 2 == 1 ? 1 : -1) * 8.5 * ((k + 1) / 2);
                placed.Add(new KeyValuePair<double, double>(px, py));
                fig.Dot(px, py, 4, "#8a8a8a", 1);
                fig.Tell(px - 6, py - 6, 12, 12, p.Codes[i] + ": " + Signed(p.Differences[i], g) + " " + e.Metric.Unit);
            }
            if (!double.IsNaN(p.Low))
            {
                fig.Line(est, s.At(p.Low), est, s.At(p.High), Figure.Ink, 2);
                fig.Line(est - 6, s.At(p.Low), est + 6, s.At(p.Low), Figure.Ink, 2);
                fig.Line(est - 6, s.At(p.High), est + 6, s.At(p.High), Figure.Ink, 2);
            }
            fig.Dot(est, s.At(p.Difference), 5, Figure.Ink);
            fig.Tell(est - 10, Math.Min(s.At(p.Difference), double.IsNaN(p.High) ? 1e9 : s.At(p.High)) - 8, 20, (double.IsNaN(p.Low) ? 0 : s.At(p.Low) - s.At(p.High)) + 16, "Median difference " + Signed(p.Difference, g) + (double.IsNaN(p.Low) ? "" : ", 95 % interval " + Signed(p.Low, g) + " to " + Signed(p.High, g)) + " " + e.Metric.Unit);
            fig.Text(mid, bottom + 20, "patients", 12, Side.Middle);
            fig.Text(est, bottom + 20, double.IsNaN(p.Low) ? "median" : "median, 95 % CI", 12, Side.Middle);
            string better = e.Endpoint.Better == "lower" ? "lower is better" : e.Endpoint.Better == "higher" ? "higher is better" : "";
            fig.Text(14, 40, "n = " + p.N + (better.Length > 0 ? ", " + better : ""), 11.5, Side.Left, Figure.Soft);
            fig.Text(x0, 40, double.IsNaN(p.P) ? "no test" : "p " + Results.Is(p.Adjusted) + (e.Primary || f.Design.Arms.Count == 2 && double.IsNaN(p.Adjusted) ? "" : " (Holm)"), 11.5, Side.Left, Figure.Soft);
            if (rel > 0) fig.Text(664, 40, "grey: not relevant", 11.5, Side.Right, Figure.Soft);
            return fig;
        }

        private static void YAxis(Figure fig, Scale y, double x0, double x1, string title, double titleX)
        {
            foreach (double t in y.Ticks)
            {
                fig.Line(x0, y.At(t), x1, y.At(t), Figure.Grid);
                fig.Text(x0 - 6, y.At(t) + 4, y.Label(t), 11, Side.Right, Figure.Soft);
            }
            fig.Line(x0, y.At(y.From), x1, y.At(y.From), Figure.Axis);
            fig.Text(titleX + 4, (y.A + y.B) / 2, title, 11.5, Side.Middle, Figure.Soft, false, true);
        }

        private static void XAxis(Figure fig, Scale x, double y0, double y1, string title)
        {
            foreach (double t in x.Ticks)
            {
                fig.Line(x.At(t), y0, x.At(t), y1, Figure.Grid);
                fig.Text(x.At(t), y0 + 16, x.Label(t), 11, Side.Middle, Figure.Soft);
            }
            fig.Line(x.A, y0, x.B, y0, Figure.Axis);
            fig.Text((x.A + x.B) / 2, y0 + 34, title, 11.5, Side.Middle, Figure.Soft);
        }

        public static string Signed(double v, int digits) { string s = Txt.Fix(v, digits); return v > 0 && s.Trim('0', '.').Length > 0 ? "+" + s : s; }

        // ------------------------------------------------------------ all endpoints

        /// <summary>One row for each endpoint. The place shows the difference in percent of the first arm, so that Gy, % and MU fit one axis; the real numbers stand beside it.</summary>
        public static Figure Overview(StudyFile f, Results r, int pair)
        {
            var rows = r.Endpoints.Where(e => e.Error == null && e.Pairs[pair].N > 0).ToList();
            double h = 98 + 24 * rows.Count + 44;
            bool hand = f.Design.HandPicked;
            string a = rows.Count == 0 ? "" : f.Design.Arms[rows[0].Pairs[pair].First], b = rows.Count == 0 ? "" : f.Design.Arms[rows[0].Pairs[pair].Second];
            var fig = new Figure("overview" + (pair > 0 ? "-" + (pair + 1) : ""), Wide, h, "All endpoints: Hodges-Lehmann median difference " + b + " minus " + a + (hand ? "" : " with 95 % confidence interval") + ", in percent of the median of " + a + "." + (hand ? " The patients were chosen by hand, so there are no intervals and no p-values." : " The first row is the primary endpoint. p-values of the other rows are corrected for multiple testing (Holm)."));
            fig.Text(14, 22, "All endpoints, " + b + " minus " + a, 14, Side.Left, Figure.Ink, true);
            if (hand) fig.Text(14, 42, "median difference of the chosen patients, without interval and test", 11.5, Side.Left, Figure.Soft);
            else {
            fig.Dot(20, 38, 4, Figure.Ink, 0); fig.Text(29, 42, "the 95 % interval does not hold 0", 11.5, Side.Left, Figure.Soft);
            fig.Dot(228, 38, 4, "#a8a8a8", 0); fig.Text(237, 42, "it holds 0, so the direction is not sure", 11.5, Side.Left, Figure.Soft);
            }
            if (rows.Count == 0) { fig.Text(14, 80, "Nothing to show.", 12, Side.Left, Figure.Soft); return fig; }

            const double x0 = 172, x1 = 392;
            Func<EndpointResult, double, double> part = (e, v) => { double m = Math.Abs(e.Arms[e.Pairs[pair].First].Median); return m > 1e-9 ? 100 * v / m : double.NaN; };
            var seen = rows.SelectMany(e => { PairResult p = e.Pairs[pair]; return new[] { part(e, p.Difference), part(e, p.Low), part(e, p.High) }; }).Where(v => !double.IsNaN(v)).Select(v => Math.Max(-100, Math.Min(100, v))).ToList();
            double far = Math.Max(10, seen.Count == 0 ? 10 : seen.Max(v => Math.Abs(v)));
            var x = new Scale(-far, far, x0, x1, 4);
            double top = 72, bottom = top + 24 * rows.Count + 4;
            XAxis(fig, x, bottom, top - 6, "Difference in % of the median of " + a);
            fig.Line(x.At(0), top - 6, x.At(0), bottom, Figure.Soft, 1.5);
            fig.Text(518, top - 12, hand ? "difference" : "difference [95 % CI]", 11, Side.Right, Figure.Soft);
            fig.Text(526, top - 12, "unit", 11, Side.Left, Figure.Soft);
            if (!hand) fig.Text(598, top - 12, "p", 11, Side.Right, Figure.Soft);
            if (!hand) fig.Text(610, top - 12, Cut(b + " is", 66, 11, false), 11, Side.Left, Figure.Soft);
            for (int i = 0; i < rows.Count; i++)
            {
                EndpointResult e = rows[i];
                PairResult p = e.Pairs[pair];
                double y = top + 24 * i + 12;
                fig.Text(14, y + 4, Cut(Name(e.Endpoint, e.Metric), 154, 11.5, e.Primary && !hand), 11.5, Side.Left, Figure.Ink, e.Primary && !hand);
                bool clear = !double.IsNaN(p.Low) && (p.Low > 0 || p.High < 0), good = e.Endpoint.Better == "lower" == p.Difference < 0;
                string ink = clear || hand ? Figure.Ink : "#a8a8a8";
                double m = part(e, p.Difference), lo = part(e, p.Low), hi = part(e, p.High);
                Func<double, double> put = v => x.At(Math.Max(x.From, Math.Min(x.To, v)));
                if (!double.IsNaN(lo)) fig.Line(put(lo), y, put(hi), y, ink, 2.5);
                if (!double.IsNaN(m)) { if (Math.Abs(m) <= x.To) fig.Dot(x.At(m), y, 3.2, ink, 0); else fig.Text(put(m) + (m > 0 ? -4 : 4), y - 5, "beyond the axis", 9.5, m > 0 ? Side.Right : Side.Left, Figure.Soft); }
                int g = e.Metric.Digits;
                fig.Text(518, y + 4, Signed(p.Difference, g) + (double.IsNaN(p.Low) ? "" : " [" + Txt.Fix(p.Low, g) + "; " + Txt.Fix(p.High, g) + "]"), 10.5, Side.Right);
                fig.Text(526, y + 4, e.Metric.Unit, 10.5, Side.Left, Figure.Soft);
                if (!hand) fig.Text(598, y + 4, Txt.P(p.Adjusted), 10.5, Side.Right);
                if (clear && e.Endpoint.Better.Length > 0) fig.Text(610, y + 4, good ? "better" : "worse", 10.5, Side.Left, Figure.Ink, true);
                fig.Tell(0, y - 12, Wide, 24, e.Endpoint.Label + ": " + a + " " + Txt.Fix(e.Arms[p.First].Median, g) + ", " + b + " " + Txt.Fix(e.Arms[p.Second].Median, g) + " " + e.Metric.Unit + " (medians), n = " + p.N + (hand ? "" : ", p without correction " + Txt.P(p.P)));
            }
            return fig;
        }

        /// <summary>"B minus A" with names that fit; the caption has the full names.</summary>
        private static string Minus(string b, string a, double room) { double each = (room - 38) / 2; return Cut(b, each, 11.5, false) + " minus " + Cut(a, each, 11.5, false); }

        private static string Cut(string s, double room, double size, bool bold)
        {
            if (Figure.Wide(s, size, bold) <= room) return s;
            while (s.Length > 3 && Figure.Wide(s + "...", size, bold) > room) s = s.Substring(0, s.Length - 1);
            return s + "...";
        }

        // ------------------------------------------------------------ curves of all patients

        public static Figure Band(StudyFile f, string structure, bool single)
        {
            double topDose = Results.TopDose(f, structure);
            List<CurveBand> bands = Enumerable.Range(0, f.Design.Arms.Count).Select(a => Results.Band(f, a, structure, topDose)).ToList();
            bool two = bands.Count == 2;
            int inBoth = two ? bands[0].Codes.Count(bands[1].Codes.Contains) : 0;
            bool interval = inBoth >= Results.LeastPairs && !f.Design.HandPicked;
            var fig = new Figure("dvh-" + structure + (single ? "-single" : ""), Wide, two ? 500 : 400, "Dose-volume histograms of " + structure + ": median volume of all patients at each dose" + (bands.All(b => b.N >= 6) ? ", with its 95 % confidence interval from the ordered values" : "") + (single ? "; thin lines are single patients" : "") + (inBoth > 0 ? ". Below: Hodges-Lehmann median of the paired differences" + (interval ? " with 95 % interval" : "") : "") + "." + (interval || bands.All(b => b.N >= 6) ? " The intervals hold for each dose by itself and are not corrected for the many doses." : "") + " " + string.Join(", ", bands.Select((b, i) => f.Design.Arms[i] + " n = " + b.N)) + ".");
            fig.Text(14, 22, "DVH of " + structure, 14, Side.Left, Figure.Ink, true);
            double at = 14;
            for (int a = 0; a < bands.Count; a++)
            {
                fig.Line(at, 38, at + 18, 38, Arms[a], 3);
                string t = Cut(f.Design.Arms[a], 650 / bands.Count - 94, 11.5, false) + " (n = " + bands[a].N + ")";
                fig.Text(at + 24, 42, t, 11.5, Side.Left, Figure.Soft);
                at += 24 + Figure.Wide(t, 11.5) + 20;
            }
            double bottom = 340;
            var x = new Scale(0, topDose, 60, 664, 7, true);
            var y = new Scale(0, 100, bottom, 58, 5, true);
            YAxis(fig, y, 60, 664, "Volume (%)", 14);
            XAxis(fig, x, bottom, 58, two ? "" : "Dose (Gy)");
            for (int a = 0; a < bands.Count; a++)
            {
                CurveBand b = bands[a];
                if (b.N == 0) continue;
                double[] px = b.Gy.Select(x.At).ToArray();
                if (single) foreach (double[] s in b.Single) fig.Path(px, s.Select(y.At).ToArray(), Arms[a], 0.8, 0.35);
                else if (b.N >= 6) fig.Area(px.Concat(px.Reverse()).ToArray(), b.High.Select(y.At).Concat(b.Low.Reverse().Select(y.At)).ToArray(), Arms[a], 0.18);
            }
            for (int a = 0; a < bands.Count; a++) if (bands[a].N > 0) fig.Path(bands[a].Gy.Select(x.At).ToArray(), bands[a].Median.Select(y.At).ToArray(), Arms[a], 2.2);

            Stats.Shift[] diff = null;
            if (two)
            {
                var both = bands[0].Codes.Where(bands[1].Codes.Contains).Select(c => new[] { bands[0].Single[bands[0].Codes.IndexOf(c)], bands[1].Single[bands[1].Codes.IndexOf(c)] }).ToList();
                if (both.Count > 0)
                {
                    diff = Enumerable.Range(0, bands[0].Gy.Length).Select(i => Stats.HodgesLehmann(both.Select(b => b[1][i] - b[0][i]).ToList())).ToArray();
                    bool ci = interval;
                    var v = diff.Select(s => s.Estimate).Concat(ci ? diff.SelectMany(s => new[] { s.Low, s.High }) : new double[0]).Concat(new[] { -1.0, 1 }).ToList();
                    var dy = new Scale(v.Min(), v.Max(), 456, 372, 3);
                    YAxis(fig, dy, 60, 664, "Difference (%)", 14);
                    fig.Line(60, dy.At(0), 664, dy.At(0), Figure.Soft, 1.5);
                    double[] px = bands[0].Gy.Select(x.At).ToArray();
                    if (ci) fig.Area(px.Concat(px.Reverse()).ToArray(), diff.Select(s => dy.At(s.High)).Concat(diff.Reverse().Select(s => dy.At(s.Low))).ToArray(), "#666666", 0.25);
                    fig.Path(px, diff.Select(s => dy.At(s.Estimate)).ToArray(), Figure.Ink, 2);
                    fig.Text(660, 384, f.Design.Arms[1] + " minus " + f.Design.Arms[0], 11, Side.Right, Figure.Soft);
                }
                foreach (double t in x.Ticks) fig.Text(x.At(t), 472, x.Label(t), 11, Side.Middle, Figure.Soft);
                fig.Text(362, 491, "Dose (Gy)", 11.5, Side.Middle, Figure.Soft);
            }
            int step = 4;
            for (int i = 0; i < bands[0].Gy.Length; i += step)
            {
                double w = (664 - 60) * (double)step / (bands[0].Gy.Length - 1);
                fig.Tell(x.At(bands[0].Gy[i]) - w / 2, 58, w, (two ? 456 : bottom) - 58, Txt.Fix(bands[0].Gy[i], 1) + " Gy: " + string.Join(", ", bands.Select((b, a) => b.N == 0 ? "" : f.Design.Arms[a] + " " + Txt.Fix(b.Median[i], 1) + " %").Where(t => t.Length > 0)) + (diff == null ? "" : ", difference " + Signed(diff[i].Estimate, 1) + " %"));
            }
            return fig;
        }

        // ------------------------------------------------------------ one patient

        /// <summary>All curves of one patient. The colour is the structure, the kind of line is the arm.</summary>
        public static Figure Patient(StudyFile f, Case c, IList<string> structures)
        {
            List<string> show = structures.Take(Organs.Length).ToList();
            var fig = new Figure("patient-" + c.Code, Wide, 420, "Dose-volume histograms of patient " + c.Code + ": " + string.Join(", ", c.Plans.OrderBy(p => p.Arm).Select(p => f.Design.Arms[p.Arm] + (p.Arm == 0 ? " solid" : p.Arm == 1 ? " dashed" : " thin"))) + ".");
            fig.Text(14, 22, (c.Code.Contains(" ") ? "DVH of " + c.Code.ToLowerInvariant() : "DVH of patient " + c.Code), 14, Side.Left, Figure.Ink, true);
            double at = 14;
            foreach (PlanRecord p in c.Plans.OrderBy(p => p.Arm))
            {
                fig.Line(at, 38, at + 28, 38, Figure.Soft, p.Arm == 2 ? 1 : 2.2, p.Arm == 1);
                string arm = Cut(f.Design.Arms[p.Arm], 650 / c.Plans.Count - 54, 11.5, false);
                fig.Text(at + 34, 42, arm, 11.5, Side.Left, Figure.Soft);
                at += 34 + Figure.Wide(arm, 11.5) + 20;
            }
            double top = c.Plans.SelectMany(p => p.Structures).Where(s => show.Contains(s.Name) && Dvh.Usable(s)).Select(s => s.Gy[s.Gy.Length - 1]).DefaultIfEmpty(1).Max();
            var x = new Scale(0, Math.Ceiling(top * 1.02), 60, 540, 6, true);
            var y = new Scale(0, 100, 370, 58, 5, true);
            YAxis(fig, y, 60, 540, "Volume (%)", 14);
            XAxis(fig, x, 370, 58, "Dose (Gy)");
            for (int k = 0; k < show.Count; k++)
            {
                fig.Line(556, 68 + 22 * k, 574, 68 + 22 * k, Organs[k], 3);
                fig.Text(580, 72 + 22 * k, Cut(show[k], 96, 11.5, false), 11.5);
                foreach (PlanRecord p in c.Plans)
                {
                    StructureRecord s = p.DoseValid ? p.Structure(show[k]) : null;
                    if (!Dvh.Usable(s)) continue;
                    int n = 300;
                    double end = s.Gy[s.Gy.Length - 1];
                    double[] gy = Enumerable.Range(0, n + 1).Select(i => end * i / n).ToArray();
                    fig.Path(gy.Select(x.At).ToArray(), gy.Select(g => y.At(100 * Dvh.VolumeAt(s, g) / s.Cc[0])).ToArray(), Organs[k], p.Arm == 2 ? 1 : 2, 1, p.Arm == 1);
                }
            }
            for (int i = 0; i < 60; i++)
            {
                double g = x.To * (i + 0.5) / 60;
                fig.Tell(60 + 8 * i, 58, 8, 312, Txt.Fix(g, 1) + " Gy\n" + string.Join("\n", show.Select(n => n + ": " + string.Join(", ", c.Plans.OrderBy(p => p.Arm).Where(p => Dvh.Usable(p.Structure(n))).Select(p => f.Design.Arms[p.Arm] + " " + Txt.Fix(100 * Dvh.VolumeAt(p.Structure(n), g) / p.Structure(n).Cc[0], 1) + " %")))));
            }
            return fig;
        }

        // ------------------------------------------------------------ limits

        public static Figure Limits(StudyFile f, Results r)
        {
            string[] ink = { "#0aac23", "#fbb315", "#dc3c3d", "#d9d9d9" }, words = { "met", "minor deviation", "major deviation", "not known" };
            List<LimitResult> l = r.Limits.Where(x => x.Error == null).ToList();
            int arms = f.Design.Arms.Count;
            double row = 22 * arms + 30;
            var fig = new Figure("limits", Wide, 62 + row * l.Count + 6, "Number of patients that meet each limit, for each arm.");
            fig.Text(14, 22, "Limits: how many patients meet them", 14, Side.Left, Figure.Ink, true);
            double at = 14;
            for (int i = 0; i < 4; i++) { fig.Box(at, 33, 10, 10, ink[i]); fig.Text(at + 15, 42, words[i], 11.5, Side.Left, Figure.Soft); at += 15 + Figure.Wide(words[i], 11.5) + 18; }
            for (int k = 0; k < l.Count; k++)
            {
                double y = 62 + row * k;
                Metric m = Metric.Need(l[k].Limit.Metric);
                fig.Text(14, y + 12, l[k].Limit.Label + (l[k].Limit.Major.HasValue ? ", major beyond " + Txt.Num(l[k].Limit.Major.Value) : ""), 12, Side.Left, Figure.Ink, true);
                if (l[k].Tests.Count == 1 && !double.IsNaN(l[k].Tests[0].Value)) fig.Text(664, y + 12, "p " + Results.Is(l[k].Tests[0].Value) + " (McNemar)", 11, Side.Right, Figure.Soft);
                for (int a = 0; a < arms; a++)
                {
                    int[] n = l[k].Counts[a];
                    double total = Math.Max(1, n.Sum()), x = 130, yy = y + 20 + 22 * a;
                    fig.Text(122, yy + 13, Cut(f.Design.Arms[a], 104, 11.5, false), 11.5, Side.Right);
                    for (int j = 0; j < 4; j++)
                    {
                        if (n[j] == 0) continue;
                        double w = 534 * n[j] / total;
                        fig.Box(x, yy, w - 2, 18, ink[j]);
                        if (w > 18) fig.Text(x + w / 2 - 1, yy + 13, n[j].ToString(Txt.Inv), 11.5, Side.Middle, j == 1 || j == 3 ? "#0b0b0b" : Figure.White, true);
                        fig.Tell(x, yy, w, 18, f.Design.Arms[a] + ": " + n[j] + " of " + n.Sum() + " " + words[j]);
                        x += w;
                    }
                }
            }
            return fig;
        }
    }
}
