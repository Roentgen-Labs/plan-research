using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PlanResearch.Core;
using PlanResearch.Samples;

namespace PlanResearch.Probe
{
    internal static class Program
    {
        private static int Main(string[] a)
        {
            if (a[0] == "simulate") return Simulate(int.Parse(a[1]), int.Parse(a[2]));
            if (a[0] == "demo") return Demo(a[1]);
            File.WriteAllLines(a[1], File.ReadLines(a[0]).Select(Answer));
            return 0;
        }

        /// <summary>Everything the export makes from the demo, except PNG, into a folder.</summary>
        private static int Demo(string folder)
        {
            StudyFile f = MadeUp.Demo();
            Results r = Results.Of(f);
            List<Finding> fair = Fairness.Check(f);
            foreach (Figure g in Gallery.All(f, r).Concat(new[] { Charts.Patient(f, f.Cases[0], Gallery.Structures(f)), Charts.Band(f, "Heart", true) })) File.WriteAllText(Path.Combine(folder, Paper.FileName(g.Name) + ".svg"), g.Svg());
            File.WriteAllBytes(Path.Combine(folder, "tables.xlsx"), Office.Excel(Paper.Tables(f, r, fair)));
            File.WriteAllBytes(Path.Combine(folder, "report.docx"), Paper.WordFile(f, r, fair));
            File.WriteAllBytes(Path.Combine(folder, "values.csv"), Office.Csv(Paper.Long(f, r)));
            File.WriteAllText(Path.Combine(folder, "demo.study.json"), Json.Write(f));
            Console.WriteLine(Paper.Methods(f, r));
            foreach (EndpointResult e in r.Endpoints) Console.WriteLine(e.Endpoint.Label + ": " + Results.Say(f, e, e.Pairs[0]));
            return 0;
        }

        private static double[] Row(string s) { return s.Split(',').Select(x => double.Parse(x, Txt.Inv)).ToArray(); }
        private static string Out(params double[] v) { return string.Join(",", v.Select(x => x.ToString("R", Txt.Inv))); }

        private static string Answer(string line)
        {
            string[] p = line.Split('|');
            double[] v = p[0] == "friedman" ? null : Row(p[1]);
            switch (p[0])
            {
                case "wilcoxon": return Out(Stats.Wilcoxon(v));
                case "hl": var s = Stats.HodgesLehmann(v); return Out(s.Estimate, s.Low, s.High);
                case "t": var t = Stats.PairedT(v); return Out(t.Mean, t.Low, t.High, t.P);
                case "friedman": return Out(Stats.Friedman(p[1].Split(';').Select(Row).ToList()));
                case "holm": return Out(Stats.Holm(v));
                case "mcnemar": return Out(Stats.McNemar((int)v[0], (int)v[1]));
                case "median": var m = Stats.MedianInterval(v); return Out(m.Estimate, m.Low, m.High);
                case "describe": return Out(Stats.Quantile(v, 0.25), Stats.Median(v), Stats.Quantile(v, 0.75), Stats.Mean(v), Stats.Sd(v));
                case "tails": return Out(Stats.NormalTail(v[0]), Stats.StudentTail(v[0], v[1]), Stats.ChiSquareTail(Math.Abs(v[0]) * 5, v[1]), Stats.StudentQuantile(v[2], v[1]));
            }
            return "?";
        }

        /// <summary>Whole made-up studies through the whole analysis: how often does it see something that is not there, and how often does the interval hold the truth?</summary>
        /// <summary>SplitMix64. The old generator behind new Random(seed) gives related numbers for seeds that follow each other, and that moved the false alarms.</summary>
        private sealed class Mixed : Random
        {
            private ulong x;
            public Mixed(int seed, int i) { x = (ulong)(uint)seed << 32 | (uint)i; x = Next64() ^ (ulong)(uint)i << 17; Next64(); }
            private ulong Next64() { ulong z = x += 0x9E3779B97F4A7C15UL; z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9UL; z = (z ^ z >> 27) * 0x94D049BB133111EBUL; return z ^ z >> 31; }
            protected override double Sample() { return (Next64() >> 11) * (1.0 / (1UL << 53)); }
            public override double NextDouble() { return Sample(); }
        }

        private static int Simulate(int studies, int seed)
        {
            int n = 20, falsePrimary = 0, falseOther = 0, held = 0, heldNull = 0, found = 0, three = 0;
            const double shift = 1.0, sd = 1.5;
            Parallel.For(0, studies, i =>
            {
                var r = new Mixed(seed, i);
                Results none = Results.Of(Study(r, n, 2, 0, sd)), some = Results.Of(Study(r, n, 2, shift, sd)), arms = Results.Of(Study(r, n, 3, 0, sd));
                PairResult p = none.Primary.Pairs[0], q = some.Primary.Pairs[0];
                if (p.P < 0.05) Interlocked.Increment(ref falsePrimary);
                if (none.Endpoints.Any(e => !e.Primary && e.Adjusted < 0.05)) Interlocked.Increment(ref falseOther);
                if (p.Low <= 0 && p.High >= 0) Interlocked.Increment(ref heldNull);
                if (q.Low <= shift && q.High >= shift) Interlocked.Increment(ref held);
                if (q.P < 0.05) Interlocked.Increment(ref found);
                if (arms.Primary.Pairs.Any(x => x.Adjusted < 0.05)) Interlocked.Increment(ref three);
            });
            // Power at the difference that the tool itself calls detectable.
            double d = Stats.Detectable(sd, n);
            int power = 0;
            Parallel.For(0, studies, i => { if (Results.Of(Study(new Mixed(seed + 1, i), n, 2, d, sd)).Primary.P < 0.05) Interlocked.Increment(ref power); });
            Func<int, string> share = k => { double x = (double)k / studies; return (100 * x).ToString("0.00", Txt.Inv) + " % (+- " + (196 * Math.Sqrt(x * (1 - x) / studies)).ToString("0.0", Txt.Inv) + ")"; };
            Console.WriteLine("studies " + studies + ", first seed " + seed + ", " + n + " patients each");
            Console.WriteLine("false alarm, primary endpoint            " + share(falsePrimary));
            Console.WriteLine("false alarm, any of 8 others after Holm  " + share(falseOther));
            Console.WriteLine("false alarm, 3 arms, any pair after Holm " + share(three));
            Console.WriteLine("95 % interval holds a difference of 0    " + share(heldNull));
            Console.WriteLine("95 % interval holds a difference of 1    " + share(held));
            Console.WriteLine("difference of " + Txt.Num(d) + " (\"detectable\") is found " + share(power));
            Func<int, double> part = k => (double)k / studies;
            bool ok = part(falsePrimary) <= 0.055 && part(falseOther) <= 0.055 && part(three) <= 0.055 && part(held) >= 0.93 && part(held) <= 0.97 && part(heldNull) >= 0.93 && part(heldNull) <= 0.97 && part(power) > 0.76 && part(power) < 0.84;
            Console.WriteLine(ok ? "ok" : "NOT AS EXPECTED");
            return ok ? 0 : 1;
        }

        private static StudyFile Study(Random r, int n, int arms, double shift, double sd)
        {
            var d = new Design { Arms = Enumerable.Range(0, arms).Select(i => "Arm" + i).ToList() };
            for (int e = 0; e < 9; e++) d.Endpoints.Add(new Endpoint { Structure = "Organ" + e, Metric = "Mean[Gy]" });
            StudyFile f = StudyFile.New(d);
            for (int i = 0; i < n; i++)
            {
                var c = new Case { Code = "P" + i };
                for (int a = 0; a < arms; a++) c.Plans.Add(new PlanRecord { Arm = a, DoseValid = true });
                for (int e = 0; e < 9; e++)
                {
                    double own = 20 + 6 * MadeUp.Normal(r);
                    for (int a = 0; a < arms; a++) c.Plans[a].Structures.Add(new StructureRecord { Name = "Organ" + e, MeanGy = own + a * shift + sd / Math.Sqrt(2) * MadeUp.Normal(r) });
                }
                f.Cases.Add(c);
            }
            return f;
        }
    }
}
