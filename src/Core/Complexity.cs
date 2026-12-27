using System;
using System.Collections.Generic;

namespace PlanResearch.Core
{
    /// <summary>
    /// How complicated the openings of a plan are. Written from the published formulas:
    /// MCS McNiven 2010, for arcs MCSv Masi 2013; leaf travel Masi 2013; small aperture score Crowe 2014; edge metric Younge 2012 (C1 = 0, C2 = 1).
    /// No value is known to tell for sure whether a plan can be delivered.
    /// </summary>
    public sealed class Complexity
    {
        /// <summary>Why there are no values.</summary>
        public string Missing { get; set; }
        public double Mcs { get; set; }
        public double LeafTravelMm { get; set; }
        /// <summary>Share of open leaf pairs below 10 mm.</summary>
        public double Sas10 { get; set; }
        public double EdgeMetric { get; set; }

        public static Complexity No(string why) { return new Complexity { Missing = why }; }

        /// <summary>Mean of the fields, weighted with their MU.</summary>
        public static Complexity Of(List<MlcField> fields)
        {
            if (fields == null || fields.Count == 0) return No("no leaf positions");
            var sum = new Complexity();
            double mu = 0;
            foreach (MlcField f in fields)
            {
                if (f.Edges == null) return No("this MLC is not known to the tool (two layers, for example Halcyon, come in a later version)");
                if (!(f.Mu > 0)) return No("a field has no MU");
                Complexity c = One(f);
                if (c == null) return No("a field has no opening");
                mu += f.Mu;
                sum.Mcs += f.Mu * c.Mcs;
                sum.LeafTravelMm += f.Mu * c.LeafTravelMm;
                sum.Sas10 += f.Mu * c.Sas10;
                sum.EdgeMetric += f.Mu * c.EdgeMetric;
            }
            sum.Mcs = Math.Round(sum.Mcs / mu, 6);
            sum.LeafTravelMm = Math.Round(sum.LeafTravelMm / mu, 4);
            sum.Sas10 = Math.Round(sum.Sas10 / mu, 6);
            sum.EdgeMetric = Math.Round(sum.EdgeMetric / mu, 7);
            return sum;
        }

        private const double Open = 0.1;       // mm; a pair with less counts as closed

        private static Complexity One(MlcField f)
        {
            int pairs = f.Edges.Length - 1, n = f.Points.Count;
            var left = new double[n, pairs];
            var right = new double[n, pairs];
            var gap = new double[n, pairs];
            var width = new double[n, pairs];
            double minL = double.MaxValue, maxL = double.MinValue, minR = double.MaxValue, maxR = double.MinValue;
            var widest = new double[pairs];
            var seen = new bool[pairs];
            var w = new double[n];
            double all = 0;
            for (int i = 0; i < n; i++)
            {
                MlcPoint p = f.Points[i];
                w[i] = i == 0 ? Math.Max(0, p.Weight) : Math.Max(0, p.Weight - f.Points[i - 1].Weight);
                all += w[i];
                for (int k = 0; k < pairs; k++)
                {
                    left[i, k] = Math.Max(p.Left[k], p.X1);
                    right[i, k] = Math.Min(p.Right[k], p.X2);
                    width[i, k] = Math.Max(0, Math.Min(f.Edges[k + 1], p.Y2) - Math.Max(f.Edges[k], p.Y1));
                    if (width[i, k] <= 0) continue;
                    seen[k] = true;
                    minL = Math.Min(minL, left[i, k]); maxL = Math.Max(maxL, left[i, k]);
                    minR = Math.Min(minR, right[i, k]); maxR = Math.Max(maxR, right[i, k]);
                    double g = right[i, k] - left[i, k];
                    if (g > Open) { gap[i, k] = g; widest[k] = Math.Max(widest[k], g); }
                }
            }
            double wide = 0;
            for (int k = 0; k < pairs; k++) if (seen[k]) wide += widest[k];
            if (wide <= 0) return null;
            for (int i = 0; i < n; i++) w[i] = all > 0 ? w[i] / all : 1.0 / n;

            var lsv = new double[n];
            var aav = new double[n];
            var r = new Complexity();
            double edge = 0, edgeWeight = 0;
            for (int i = 0; i < n; i++)
            {
                lsv[i] = Variability(left, width, i, pairs, maxL - minL) * Variability(right, width, i, pairs, maxR - minR);
                double sum = 0, area = 0, sides = 0;
                int open = 0, small = 0;
                for (int k = 0; k < pairs; k++)
                {
                    sum += gap[i, k];
                    area += gap[i, k] * width[i, k];
                    if (gap[i, k] > 0) { open++; if (gap[i, k] < 10) small++; }
                    if (k == 0) sides += gap[i, 0];
                    if (k == pairs - 1) { sides += gap[i, k]; continue; }
                    double a = gap[i, k], b = gap[i, k + 1];
                    double common = a > 0 && b > 0 ? Math.Max(0, Math.Min(right[i, k], right[i, k + 1]) - Math.Max(left[i, k], left[i, k + 1])) : 0;
                    sides += a + b - 2 * common;
                }
                aav[i] = sum / wide;
                if (open > 0) r.Sas10 += w[i] * small / open;
                if (area > 0) { edge += w[i] * sides / area; edgeWeight += w[i]; }
            }
            r.EdgeMetric = edgeWeight > 0 ? edge / edgeWeight : 0;

            if (f.Moving && n > 1)
            {
                double part = 0;
                for (int i = 0; i + 1 < n; i++) { r.Mcs += (aav[i] + aav[i + 1]) / 2 * (lsv[i] + lsv[i + 1]) / 2 * w[i + 1]; part += w[i + 1]; }
                if (part > 0) r.Mcs /= part;
            }
            else for (int i = 0; i < n; i++) r.Mcs += aav[i] * lsv[i] * w[i];

            int counted = 0;
            for (int k = 0; k < pairs; k++)
            {
                if (widest[k] <= 0) continue;                                       // only leaves that open at least once
                counted += 2;
                for (int i = 1; i < n; i++) r.LeafTravelMm += Math.Abs(f.Points[i].Left[k] - f.Points[i - 1].Left[k]) + Math.Abs(f.Points[i].Right[k] - f.Points[i - 1].Right[k]);
            }
            if (counted > 0) r.LeafTravelMm /= counted;
            return r;
        }

        private static double Variability(double[,] at, double[,] width, int i, int pairs, double range)
        {
            int last = -1, count = 0;
            double sum = 0;
            for (int k = 0; k < pairs; k++)
            {
                if (width[i, k] <= 0) continue;
                if (last >= 0) { sum += Math.Max(0, range - Math.Abs(at[i, k] - at[i, last])); count++; }
                last = k;
            }
            return count == 0 || range <= 0 ? 1 : sum / (count * range);
        }

        /// <summary>Leaf edges in mm for MLCs with one layer. Null when the model is not known.</summary>
        public static double[] LeafEdges(int pairs, string model)
        {
            string m = (model ?? "").ToUpperInvariant();
            double[] w = null;
            if (pairs == 60 && (m.Contains("HIGH DEFINITION") || m.Contains("HD"))) w = Widths(14, 5, 32, 2.5);
            else if (pairs == 60) w = Widths(10, 10, 40, 5);
            else if (pairs == 40 || pairs == 26) w = Widths(0, 0, pairs, 10);
            if (w == null) return null;
            double total = 0;
            foreach (double x in w) total += x;
            var e = new double[w.Length + 1];
            e[0] = -total / 2;
            for (int i = 0; i < w.Length; i++) e[i + 1] = e[i] + w[i];
            return e;
        }

        private static double[] Widths(int outer, double wide, int inner, double narrow)
        {
            var w = new double[2 * outer + inner];
            for (int i = 0; i < w.Length; i++) w[i] = i < outer || i >= outer + inner ? wide : narrow;
            return w;
        }
    }

    /// <summary>Leaf positions of one field. They are used once and not saved.</summary>
    public sealed class MlcField
    {
        public double Mu;
        /// <summary>The leaves move while the beam is on: VMAT and sliding window.</summary>
        public bool Moving;
        public double[] Edges;
        public List<MlcPoint> Points = new List<MlcPoint>();
    }

    public sealed class MlcPoint
    {
        /// <summary>Share of the MU given up to here, 0 to 1.</summary>
        public double Weight;
        public double X1, X2, Y1, Y2;
        public double[] Left, Right;
    }
}
