using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Core
{
    public enum Relevance { NotAsked, TooFew, Relevant, NotRelevant, Unclear }

    public sealed class Summary
    {
        public int N;
        public double Median = double.NaN, Q1 = double.NaN, Q3 = double.NaN, Mean = double.NaN, Sd = double.NaN, Min = double.NaN, Max = double.NaN;

        public static Summary Of(List<double> v)
        {
            var s = new Summary { N = v.Count };
            if (v.Count == 0) return s;
            s.Median = Stats.Median(v); s.Q1 = Stats.Quantile(v, 0.25); s.Q3 = Stats.Quantile(v, 0.75);
            s.Mean = Stats.Mean(v); s.Sd = Stats.Sd(v); s.Min = v.Min(); s.Max = v.Max();
            return s;
        }
    }

    /// <summary>Two arms, compared within the same patients. Every difference is "second minus first".</summary>
    public sealed class PairResult
    {
        public int First, Second;
        public List<string> Codes = new List<string>();
        public List<double> Differences = new List<double>();
        public int N { get { return Differences.Count; } }
        /// <summary>Hodges-Lehmann median difference and its 95 % interval.</summary>
        public double Difference = double.NaN, Low = double.NaN, High = double.NaN;
        public double P = double.NaN, Adjusted = double.NaN;
        public Stats.TTest T = new Stats.TTest();
        /// <summary>Smallest difference that this number of patients shows with a chance of 80 %.</summary>
        public double Detectable = double.NaN;
        public Relevance Relevance;
        public List<string> Outliers = new List<string>();
    }

    public sealed class EndpointResult
    {
        public Endpoint Endpoint;
        public Metric Metric;
        public string Error;
        public bool Primary;
        /// <summary>Value of each included patient (row) in each arm (column).</summary>
        public Reading[][] Values;
        public List<string> Codes;
        public List<Summary> Arms = new List<Summary>();
        public List<PairResult> Pairs = new List<PairResult>();
        /// <summary>Friedman for three or more arms, else the Wilcoxon test of the one pair.</summary>
        public double P = double.NaN;
        /// <summary>Corrected for the number of further endpoints. The primary endpoint is not corrected.</summary>
        public double Adjusted = double.NaN;
        /// <summary>Patients that have a value in every arm.</summary>
        public int Complete;
        public List<string> Missing = new List<string>();
    }

    public sealed class LimitResult
    {
        public Limit Limit;
        public string Error;
        /// <summary>For each arm: met, minor deviation, major deviation, not known.</summary>
        public int[][] Counts;
        /// <summary>For each pair of arms the exact McNemar test for "met".</summary>
        public List<KeyValuePair<string, double>> Tests = new List<KeyValuePair<string, double>>();
    }

    public sealed class CurveBand
    {
        public double[] Gy, Median, Low, High;
        public int N;
        public List<double[]> Single = new List<double[]>();
        public List<string> Codes = new List<string>();
    }

    public sealed class Results
    {
        /// <summary>With fewer pairs a two-sided Wilcoxon test cannot reach p below 0.05 at all.</summary>
        public const int LeastPairs = 6;

        public List<EndpointResult> Endpoints = new List<EndpointResult>();
        public List<LimitResult> Limits = new List<LimitResult>();
        public EndpointResult Primary { get { return Endpoints.FirstOrDefault(e => e.Primary); } }

        public static Results Of(StudyFile f)
        {
            var r = new Results();
            List<Case> cases = f.Included.ToList();
            for (int i = 0; i < f.Design.Endpoints.Count; i++) r.Endpoints.Add(One(f, cases, f.Design.Endpoints[i], i == 0));
            List<EndpointResult> others = r.Endpoints.Where(e => !e.Primary).ToList();
            double[] holm = Stats.Holm(others.Select(e => e.P).ToList());
            for (int i = 0; i < others.Count; i++) others[i].Adjusted = holm[i];
            if (r.Primary != null) r.Primary.Adjusted = r.Primary.P;
            foreach (EndpointResult e in r.Endpoints)
            {
                if (f.Design.Arms.Count > 2)
                {
                    double[] h = Stats.Holm(e.Pairs.Select(p => p.P).ToList());
                    for (int i = 0; i < h.Length; i++) e.Pairs[i].Adjusted = h[i];
                }
                else foreach (PairResult p in e.Pairs) p.Adjusted = e.Adjusted;
            }
            foreach (Limit l in f.Design.Limits) r.Limits.Add(Judge(f, cases, l));
            return r;
        }

        private static EndpointResult One(StudyFile f, List<Case> cases, Endpoint e, bool primary)
        {
            int arms = f.Design.Arms.Count;
            var r = new EndpointResult { Endpoint = e, Primary = primary, Codes = cases.Select(c => c.Code).ToList() };
            r.Metric = Metric.Parse(e.Metric, out r.Error);
            if (r.Metric == null) { r.Values = new Reading[0][]; return r; }
            r.Values = cases.Select(c => Enumerable.Range(0, arms).Select(a => r.Metric.Of(c.Plan(a), e.Structure)).ToArray()).ToArray();
            for (int i = 0; i < cases.Count; i++)
                for (int a = 0; a < arms; a++)
                    if (!r.Values[i][a].Ok) r.Missing.Add(cases[i].Code + " " + f.Design.Arms[a] + ": " + r.Values[i][a].Missing);
            for (int a = 0; a < arms; a++) r.Arms.Add(Summary.Of(r.Values.Where(v => v[a].Ok).Select(v => v[a].Value).ToList()));

            for (int a = 0; a < arms; a++)
                for (int b = a + 1; b < arms; b++) r.Pairs.Add(Pair(r, a, b, f.Design.HandPicked));

            List<double[]> whole = r.Values.Where(v => v.All(x => x.Ok)).Select(v => v.Select(x => x.Value).ToArray()).ToList();
            r.Complete = whole.Count;
            if (arms == 2) r.P = r.Pairs[0].P;
            else if (!f.Design.HandPicked && whole.Count >= LeastPairs) r.P = Stats.Friedman(whole);
            return r;
        }

        private static PairResult Pair(EndpointResult e, int a, int b, bool handPicked)
        {
            var p = new PairResult { First = a, Second = b };
            for (int i = 0; i < e.Values.Length; i++)                                 // the row is the patient, so values are always of the same patient
            {
                if (!e.Values[i][a].Ok || !e.Values[i][b].Ok) continue;
                p.Codes.Add(e.Codes[i]);
                p.Differences.Add(e.Values[i][b].Value - e.Values[i][a].Value);
            }
            if (p.N == 0) return p;
            Stats.Shift s = Stats.HodgesLehmann(p.Differences);
            p.Difference = s.Estimate;
            if (p.N >= 4)
            {
                double q1 = Stats.Quantile(p.Differences, 0.25), q3 = Stats.Quantile(p.Differences, 0.75), far = 1.5 * (q3 - q1);
                for (int i = 0; i < p.N; i++) if (p.Differences[i] < q1 - far - 1e-9 || p.Differences[i] > q3 + far + 1e-9) p.Outliers.Add(p.Codes[i]);
            }
            double? relevant = e.Endpoint.Relevant;
            p.Relevance = relevant > 0 ? Relevance.TooFew : Relevance.NotAsked;
            if (handPicked || p.N < LeastPairs) return p;
            p.Low = s.Low;
            p.High = s.High;
            p.P = Stats.Wilcoxon(p.Differences);
            p.T = Stats.PairedT(p.Differences);
            p.Detectable = Stats.Detectable(Stats.Sd(p.Differences), p.N);
            if (relevant > 0) p.Relevance = p.Low >= relevant || p.High <= -relevant ? Relevance.Relevant : p.Low > -relevant && p.High < relevant ? Relevance.NotRelevant : Relevance.Unclear;
            return p;
        }

        private static LimitResult Judge(StudyFile f, List<Case> cases, Limit l)
        {
            int arms = f.Design.Arms.Count;
            var r = new LimitResult { Limit = l, Counts = Enumerable.Range(0, arms).Select(a => new int[4]).ToArray() };
            Metric m = Metric.Parse(l.Metric, out r.Error);
            if (m == null) return r;
            var met = new bool?[cases.Count, arms];
            for (int i = 0; i < cases.Count; i++)
                for (int a = 0; a < arms; a++)
                {
                    Reading v = m.Of(cases[i].Plan(a), l.Structure);
                    int j = v.Ok ? l.Judge(v.Value) : 3;
                    r.Counts[a][j]++;
                    if (v.Ok) met[i, a] = j == 0;
                }
            if (f.Design.HandPicked) return r;
            for (int a = 0; a < arms; a++)
                for (int b = a + 1; b < arms; b++)
                {
                    int first = 0, second = 0, both = 0;
                    for (int i = 0; i < cases.Count; i++)
                    {
                        if (!met[i, a].HasValue || !met[i, b].HasValue) continue;
                        both++;
                        if (met[i, a] == true && met[i, b] == false) first++;
                        if (met[i, a] == false && met[i, b] == true) second++;
                    }
                    r.Tests.Add(new KeyValuePair<string, double>(f.Design.Arms[b] + " against " + f.Design.Arms[a], both >= LeastPairs ? Stats.McNemar(first, second) : double.NaN));
                }
            return r;
        }

        // ------------------------------------------------------------ curves

        /// <summary>
        /// Median curve of one arm. At each dose the volumes of all patients are ordered; median and interval are read from that order. The interval holds
        /// for each dose by itself, not for the whole curve at once.
        /// </summary>
        public static CurveBand Band(StudyFile f, int arm, string structure, double topGy, int points = 240)
        {
            var b = new CurveBand { Gy = Enumerable.Range(0, points + 1).Select(i => topGy * i / points).ToArray() };
            foreach (Case c in f.Included)
            {
                PlanRecord p = c.Plan(arm);
                StructureRecord s = p == null || !p.DoseValid ? null : p.Structure(structure);
                if (!Dvh.Usable(s)) continue;
                b.Codes.Add(c.Code);
                b.Single.Add(b.Gy.Select(g => 100 * Dvh.VolumeAt(s, g) / s.Cc[0]).ToArray());
            }
            b.N = b.Single.Count;
            b.Median = new double[points + 1]; b.Low = new double[points + 1]; b.High = new double[points + 1];
            for (int i = 0; i <= points; i++)
            {
                Stats.Shift m = Stats.MedianInterval(b.Single.Select(s => s[i]));
                b.Median[i] = m.Estimate; b.Low[i] = m.Low; b.High[i] = m.High;
            }
            return b;
        }

        public static double TopDose(StudyFile f, string structure)
        {
            double top = f.Included.SelectMany(c => c.Plans).Select(p => p.Structure(structure)).Where(Dvh.Usable).Select(s => s.Gy[s.Gy.Length - 1]).DefaultIfEmpty(1).Max();
            return Math.Max(1, Math.Ceiling(top * 1.02));
        }

        // ------------------------------------------------------------ words

        /// <summary>What the numbers say, in one or two sentences, and never more than they say.</summary>
        public static string Say(StudyFile f, EndpointResult e, PairResult p)
        {
            string a = f.Design.Arms[p.First], b = f.Design.Arms[p.Second], u = e.Metric.Unit == "%" ? " percentage points" : e.Metric.Unit.Length > 0 ? " " + e.Metric.Unit : "";
            int g = e.Metric.Digits;
            if (p.N == 0) return "No patient has this value in both arms.";
            string dir = Math.Abs(p.Difference) < 0.5 * Math.Pow(10, -g) ? "The typical difference is 0" + u : "With " + b + " it is typically " + Txt.Fix(Math.Abs(p.Difference), g) + u + (p.Difference > 0 ? " higher" : " lower") + " than with " + a;
            if (f.Design.HandPicked) return dir + " (" + p.N + " patients chosen by hand, so there is no test).";
            if (p.N < LeastPairs) return dir + " (" + p.N + " pairs: too few for a test, at least " + LeastPairs + " are needed).";
            string s = dir + " (95 % interval " + Txt.Fix(p.Low, g) + " to " + Txt.Fix(p.High, g) + u + ", " + p.N + " patients, p " + Is(p.Adjusted) + ").";
            switch (p.Relevance)
            {
                case Relevance.Relevant: s += " The whole interval lies beyond the difference of " + Txt.Num(e.Endpoint.Relevant.Value, 3) + u + " that you called relevant."; break;
                case Relevance.NotRelevant: s += " The whole interval lies within " + Txt.Num(e.Endpoint.Relevant.Value, 3) + u + ", so a relevant difference is unlikely."; break;
                case Relevance.Unclear: s += " The interval reaches both sides of your relevant difference of " + Txt.Num(e.Endpoint.Relevant.Value, 3) + u + ", so it stays open whether it matters."; break;
            }
            if (p.Adjusted >= 0.05 && !double.IsNaN(p.Detectable)) s += " This is not a proof of equality: with " + p.N + " patients only a difference of about " + Txt.Fix(p.Detectable, g) + u + " or more would have been found reliably.";
            return s;
        }

        public static string Is(double p) { string s = Txt.P(p); return s.StartsWith("<", StringComparison.Ordinal) ? "< " + s.Substring(1) : "= " + s; }
    }
}
