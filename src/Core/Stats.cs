using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Core
{
    /// <summary>
    /// The statistics of the tool, written here because the programs must run in a hospital without R or Python.
    /// tools\check_statistics.py compares every function with SciPy.
    /// </summary>
    public static class Stats
    {
        // ------------------------------------------------------------ describing

        /// <summary>Quantile with linear interpolation, as in Excel, R (type 7) and NumPy.</summary>
        public static double Quantile(IEnumerable<double> values, double q)
        {
            double[] v = values.OrderBy(x => x).ToArray();
            if (v.Length == 0) return double.NaN;
            double at = q * (v.Length - 1);
            int i = (int)Math.Floor(at);
            return i + 1 < v.Length ? v[i] + (at - i) * (v[i + 1] - v[i]) : v[i];
        }

        public static double Median(IEnumerable<double> v) { return Quantile(v, 0.5); }

        public static double Mean(ICollection<double> v) { return v.Count == 0 ? double.NaN : v.Sum() / v.Count; }

        public static double Sd(ICollection<double> v)
        {
            if (v.Count < 2) return double.NaN;
            double m = Mean(v);
            return Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Count - 1));
        }

        // ------------------------------------------------------------ distributions

        private static readonly double[] Lanczos = { 676.5203681218851, -1259.1392167224028, 771.32342877765313, -176.61502916214059, 12.507343278686905, -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7 };

        public static double LogGamma(double x)
        {
            if (x < 0.5) return Math.Log(Math.PI / Math.Abs(Math.Sin(Math.PI * x))) - LogGamma(1 - x);
            x -= 1;
            double a = 0.99999999999980993, t = x + 7.5;
            for (int i = 0; i < 8; i++) a += Lanczos[i] / (x + i + 1);
            return 0.5 * Math.Log(2 * Math.PI) + (x + 0.5) * Math.Log(t) - t + Math.Log(a);
        }

        /// <summary>Regularised upper incomplete gamma function.</summary>
        public static double GammaQ(double a, double x)
        {
            if (x <= 0) return 1;
            double front = Math.Exp(a * Math.Log(x) - x - LogGamma(a));
            if (x < a + 1)
            {
                double sum = 1 / a, term = sum;
                for (int n = 1; n < 10000; n++) { term *= x / (a + n); sum += term; if (Math.Abs(term) < sum * 1e-16) break; }
                return 1 - sum * front;
            }
            double b = x + 1 - a, c = 1e300, d = 1 / b, h = d;
            for (int i = 1; i < 10000; i++)
            {
                double an = -i * (i - a);
                b += 2;
                d = an * d + b; if (Math.Abs(d) < 1e-300) d = 1e-300;
                c = b + an / c; if (Math.Abs(c) < 1e-300) c = 1e-300;
                d = 1 / d;
                double del = d * c;
                h *= del;
                if (Math.Abs(del - 1) < 1e-15) break;
            }
            return front * h;
        }

        public static double ChiSquareTail(double x, double df) { return GammaQ(df / 2, x / 2); }

        /// <summary>P(Z > z) of the normal distribution.</summary>
        public static double NormalTail(double z) { return z >= 0 ? 0.5 * GammaQ(0.5, z * z / 2) : 1 - 0.5 * GammaQ(0.5, z * z / 2); }

        /// <summary>Regularised incomplete beta function.</summary>
        public static double Beta(double a, double b, double x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            double front = Math.Exp(LogGamma(a + b) - LogGamma(a) - LogGamma(b) + a * Math.Log(x) + b * Math.Log(1 - x));
            return x < (a + 1) / (a + b + 2) ? front * BetaFraction(a, b, x) / a : 1 - front * BetaFraction(b, a, 1 - x) / b;
        }

        private static double BetaFraction(double a, double b, double x)
        {
            double c = 1, d = 1 - (a + b) * x / (a + 1);
            if (Math.Abs(d) < 1e-300) d = 1e-300;
            d = 1 / d;
            double h = d;
            for (int m = 1; m < 10000; m++)
            {
                double aa = m * (b - m) * x / ((a + 2 * m - 1) * (a + 2 * m));
                d = 1 + aa * d; if (Math.Abs(d) < 1e-300) d = 1e-300;
                c = 1 + aa / c; if (Math.Abs(c) < 1e-300) c = 1e-300;
                d = 1 / d;
                h *= d * c;
                aa = -(a + m) * (a + b + m) * x / ((a + 2 * m) * (a + 2 * m + 1));
                d = 1 + aa * d; if (Math.Abs(d) < 1e-300) d = 1e-300;
                c = 1 + aa / c; if (Math.Abs(c) < 1e-300) c = 1e-300;
                d = 1 / d;
                double del = d * c;
                h *= del;
                if (Math.Abs(del - 1) < 1e-15) break;
            }
            return h;
        }

        /// <summary>P(T > t) of Student's distribution.</summary>
        public static double StudentTail(double t, double df)
        {
            double half = 0.5 * Beta(df / 2, 0.5, df / (df + t * t));
            return t >= 0 ? half : 1 - half;
        }

        /// <summary>The t with P(T > t) = tail.</summary>
        public static double StudentQuantile(double tail, double df)
        {
            if (tail > 0.5) return -StudentQuantile(1 - tail, df);
            double lo = 0, hi = 1;
            while (StudentTail(hi, df) > tail) hi *= 2;
            for (int i = 0; i < 200 && hi - lo > 1e-14 * hi; i++) { double m = (lo + hi) / 2; if (StudentTail(m, df) > tail) lo = m; else hi = m; }
            return (lo + hi) / 2;
        }

        // ------------------------------------------------------------ pairs

        /// <summary>Ranks 1..n; equal values share the mean of their ranks.</summary>
        public static double[] Ranks(double[] v)
        {
            int n = v.Length;
            int[] order = Enumerable.Range(0, n).OrderBy(i => v[i]).ToArray();
            var r = new double[n];
            for (int i = 0; i < n;)
            {
                int j = i;
                while (j + 1 < n && Equal(v[order[j + 1]], v[order[i]])) j++;
                for (int k = i; k <= j; k++) r[order[k]] = (i + j) / 2.0 + 1;
                i = j + 1;
            }
            return r;
        }

        /// <summary>20.1 - 20 and 30.1 - 30 are the same difference, although the computer stores them differently.</summary>
        private static bool Equal(double a, double b) { return a == b || Math.Abs(a - b) <= 1e-9 * Math.Max(1e-3, Math.Max(Math.Abs(a), Math.Abs(b))); }

        public static bool IsZero(double d) { return Math.Abs(d) <= 1e-9; }

        private const int ExactUpTo = 200;

        /// <summary>
        /// Wilcoxon signed-rank test, two-sided. Differences of zero are left out, as Wilcoxon did. Up to 200 pairs the p-value is exact, also with
        /// equal ranks: every way of giving signs to these ranks is counted. Above, it is the normal approximation with correction for equal ranks.
        /// </summary>
        public static double Wilcoxon(ICollection<double> differences)
        {
            double[] d = differences.Where(x => !IsZero(x)).ToArray();
            int n = d.Length;
            if (n == 0) return 1;
            double[] r = Ranks(d.Select(Math.Abs).ToArray());
            double plus = 0;
            for (int i = 0; i < n; i++) if (d[i] > 0) plus += r[i];
            double all = n * (n + 1) / 2.0, low = Math.Min(plus, all - plus);
            if (n > ExactUpTo)
            {
                double var = r.Sum(x => x * x) / 4;                                  // holds with equal ranks as well
                return Math.Min(1, 2 * NormalTail((all / 2 - low) / Math.Sqrt(var)));
            }
            int[] twice = r.Select(x => (int)Math.Round(2 * x)).ToArray();           // half ranks become whole numbers
            double[] ways = SignedRankShares(twice);
            int to = (int)Math.Round(2 * low);
            double p = 0;
            for (int s = 0; s <= to; s++) p += ways[s];
            return Math.Min(1, 2 * p);
        }

        /// <summary>Probability of each sum of positive ranks when every sign is a coin toss.</summary>
        private static double[] SignedRankShares(int[] ranks)
        {
            var p = new double[ranks.Sum() + 1];
            p[0] = 1;
            int top = 0;
            foreach (int r in ranks)
            {
                top += r;
                for (int s = top; s >= 0; s--) p[s] = 0.5 * p[s] + (s >= r ? 0.5 * p[s - r] : 0);
            }
            return p;
        }

        public sealed class Shift
        {
            /// <summary>Hodges-Lehmann estimate: the median of all means of two differences.</summary>
            public double Estimate = double.NaN, Low = double.NaN, High = double.NaN;
        }

        private static readonly Dictionary<int, int> Cuts = new Dictionary<int, int>();

        /// <summary>How many of the ordered pair means lie outside the 95 % interval at each side, plus one. 0 when there are too few pairs.</summary>
        private static int Cut(int n)
        {
            lock (Cuts)
            {
                int k;
                if (Cuts.TryGetValue(n, out k)) return k;
                if (n > ExactUpTo) k = (int)Math.Floor(n * (n + 1) / 4.0 - 1.959963984540054 * Math.Sqrt(n * (n + 1.0) * (2 * n + 1) / 24));
                else
                {
                    double[] p = SignedRankShares(Enumerable.Range(1, n).ToArray());
                    double sum = 0;
                    k = 0;
                    while (sum + p[k] <= 0.025) sum += p[k++];
                }
                return Cuts[n] = k;
            }
        }

        /// <summary>Median difference with its 95 % interval, from the same reasoning as the Wilcoxon test. All differences are used, also zeros.</summary>
        public static Shift HodgesLehmann(ICollection<double> differences)
        {
            double[] d = differences.ToArray();
            int n = d.Length;
            var s = new Shift();
            if (n == 0) return s;
            var w = new double[n * (n + 1) / 2];
            int m = 0;
            for (int i = 0; i < n; i++) for (int j = i; j < n; j++) w[m++] = (d[i] + d[j]) / 2;
            Array.Sort(w);
            s.Estimate = m % 2 == 1 ? w[m / 2] : (w[m / 2 - 1] + w[m / 2]) / 2;
            int k = Cut(n);
            if (k < 1) return s;
            s.Low = w[k - 1];
            s.High = w[m - k];
            return s;
        }

        public sealed class TTest { public double Mean = double.NaN, Low = double.NaN, High = double.NaN, P = double.NaN; }

        public static TTest PairedT(ICollection<double> d)
        {
            var r = new TTest { Mean = Mean(d) };
            if (d.Count < 2) return r;
            double sd = Sd(d), se = sd / Math.Sqrt(d.Count), df = d.Count - 1;
            if (sd <= 1e-12) { r.Low = r.High = r.Mean; r.P = IsZero(r.Mean) ? 1 : 0; return r; }
            r.P = 2 * StudentTail(Math.Abs(r.Mean / se), df);
            double t = StudentQuantile(0.025, df);
            r.Low = r.Mean - t * se;
            r.High = r.Mean + t * se;
            return r;
        }

        // ------------------------------------------------------------ three or more arms

        /// <summary>Friedman test with correction for equal values, chi-square approximation. One row for each patient.</summary>
        public static double Friedman(IList<double[]> rows)
        {
            int n = rows.Count, k = n == 0 ? 0 : rows[0].Length;
            if (n < 2 || k < 3) return double.NaN;
            var sum = new double[k];
            double ties = 0;
            foreach (double[] row in rows)
            {
                double[] r = Ranks(row);
                for (int j = 0; j < k; j++) sum[j] += r[j];
                foreach (var g in r.GroupBy(x => x)) { double t = g.Count(); ties += t * t * t - t; }
            }
            double c = 1 - ties / (n * k * (k * k - 1.0));
            if (c <= 1e-12) return 1;
            double q = (12.0 / (n * k * (k + 1)) * sum.Sum(x => x * x) - 3 * n * (k + 1)) / c;
            return ChiSquareTail(Math.Max(0, q), k - 1);
        }

        /// <summary>Holm's correction. Values that are not a number stay so and are not counted.</summary>
        public static double[] Holm(IList<double> p)
        {
            int[] order = Enumerable.Range(0, p.Count).Where(i => !double.IsNaN(p[i])).OrderBy(i => p[i]).ToArray();
            double[] r = Enumerable.Repeat(double.NaN, p.Count).ToArray();
            double most = 0;
            for (int i = 0; i < order.Length; i++) { most = Math.Max(most, Math.Min(1, (order.Length - i) * p[order[i]])); r[order[i]] = most; }
            return r;
        }

        // ------------------------------------------------------------ yes or no

        /// <summary>P(X at most k) for n coin tosses.</summary>
        public static double HalfBinomial(int k, int n)
        {
            double sum = 0;
            for (int i = 0; i <= k; i++) sum += Math.Exp(LogGamma(n + 1) - LogGamma(i + 1) - LogGamma(n - i + 1) - n * Math.Log(2));
            return Math.Min(1, sum);
        }

        /// <summary>Exact McNemar test: how many patients keep the limit only in the first, and how many only in the second arm.</summary>
        public static double McNemar(int onlyFirst, int onlySecond)
        {
            int n = onlyFirst + onlySecond;
            return n == 0 ? 1 : Math.Min(1, 2 * HalfBinomial(Math.Min(onlyFirst, onlySecond), n));
        }

        // ------------------------------------------------------------ size of a study

        /// <summary>For normal data the Wilcoxon test needs 1/0.955 as many patients as the t-test.</summary>
        private const double Efficiency = 0.95493;

        /// <summary>The smallest true difference that a study of n pairs finds with a chance of 80 %.</summary>
        public static double Detectable(double sd, int n)
        {
            if (n < 6 || !(sd > 0)) return double.NaN;
            return (StudentQuantile(0.025, n - 1) + StudentQuantile(0.2, n - 1)) * sd / Math.Sqrt(n * Efficiency);
        }

        /// <summary>How many pairs are needed to find this difference with a chance of 80 %.</summary>
        public static int PairsNeeded(double sd, double difference)
        {
            if (!(sd > 0) || !(difference > 0)) return 0;
            for (int n = 6; n <= 100000; n = n < 1000 ? n + 1 : n + n / 100) if (Detectable(sd, n) <= difference) return n;
            return 100000;
        }

        // ------------------------------------------------------------ curves

        /// <summary>Median with an exact 95 % interval from the ordered values. No interval below 6 values.</summary>
        public static Shift MedianInterval(IEnumerable<double> values)
        {
            double[] v = values.OrderBy(x => x).ToArray();
            var s = new Shift();
            int n = v.Length;
            if (n == 0) return s;
            s.Estimate = n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2;
            int k = 0;
            while (k < n / 2 && HalfBinomial(k, n) <= 0.025) k++;
            if (k < 1) return s;
            s.Low = v[k - 1];
            s.High = v[n - k];
            return s;
        }
    }
}
