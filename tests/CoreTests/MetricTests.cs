using System;
using System.Collections.Generic;
using System.Linq;
using PlanResearch.Core;
using PlanResearch.Samples;
using Xunit;

namespace PlanResearch.CoreTests
{
    public class MetricTests
    {
        /// <summary>100 cc whose dose rises evenly from 20 to 60 Gy: V(d) = 100 (60 - d) / 40.</summary>
        private static PlanRecord Even(double rx = 50)
        {
            var s = new StructureRecord { Name = "Heart", VolumeCc = 100, MinGy = 20, MeanGy = 40, MaxGy = 60, Gy = new double[] { 0, 20, 60 }, Cc = new double[] { 100, 100, 0 } };
            return new PlanRecord { DoseValid = true, PrescribedGy = rx, Fractions = 25, Mu = 500, Structures = new List<StructureRecord> { s } };
        }

        [Theory]
        [InlineData("D95%[Gy]", 22)] [InlineData("D50%[Gy]", 40)] [InlineData("D2%[Gy]", 59.2)] [InlineData("D50%[%]", 80)] [InlineData("D10cc[Gy]", 56)] [InlineData("D100%[Gy]", 20)] [InlineData("D100cc[Gy]", 20)]
        [InlineData("V20Gy[%]", 100)] [InlineData("V40Gy[%]", 50)] [InlineData("V40Gy[cc]", 50)] [InlineData("V4000cGy[cc]", 50)] [InlineData("V100%[%]", 25)] [InlineData("V60Gy[%]", 0)] [InlineData("V70Gy[%]", 0)] [InlineData("V0Gy[%]", 100)]
        [InlineData("CV40Gy[cc]", 50)] [InlineData("CV30Gy[%]", 25)] [InlineData("DC25cc[Gy]", 30)] [InlineData("Mean[%]", 80)] [InlineData("Max[Gy]", 60)] [InlineData("Min[Gy]", 20)] [InlineData("Volume[cc]", 100)] [InlineData("hi", 0.96)]
        [InlineData("MU", 500)] [InlineData("mu/gy", 250)]
        public void Known_answers(string metric, double want)
        {
            Metric m = Metric.Need(metric);
            Reading r = m.Of(Even(), m.OfPlan ? "" : "Heart");
            Assert.True(r.Ok, r.Missing);
            Assert.Equal(want, r.Value, 9);
            Assert.Equal(m.Text, Metric.Need(m.Text).Text);
        }

        [Theory]
        [InlineData("D95")] [InlineData("D95%")] [InlineData("D95%[cc]")] [InlineData("V20Gy[Gy]")] [InlineData("V20cc[%]")] [InlineData("D20Gy[Gy]")] [InlineData("D0%[Gy]")] [InlineData("D101%[Gy]")] [InlineData("Mean[cc]")] [InlineData("Volume[Gy]")] [InlineData("")] [InlineData(null)] [InlineData("v20Gy[%]")]
        public void Unclear_metrics_are_refused_with_a_reason(string metric)
        {
            string why;
            Assert.Null(Metric.Parse(metric, out why));
            Assert.False(string.IsNullOrEmpty(why));
        }

        [Fact]
        public void A_missing_value_has_a_reason_and_is_never_zero()
        {
            PlanRecord p = Even();
            Action<string, string, string> no = (m, s, why) => { Reading r = Metric.Need(m).Of(p, s); Assert.False(r.Ok); Assert.True(double.IsNaN(r.Value)); Assert.Contains(why, r.Missing); };
            no("Mean[Gy]", "Liver", "not in the plan");
            no("D200cc[Gy]", "Heart", "smaller than");
            no("MCS", "", "leaf");
            no("CI", "Heart", "body");
            p.PrescribedGy = null;
            no("D95%[%]", "Heart", "prescribed");
            no("V95%[%]", "Heart", "prescribed");
            no("MU/Gy", "", "not known");
            p.DoseValid = false;
            no("Mean[Gy]", "Heart", "not valid");
            Assert.False(Metric.Need("MU").Of(null, "").Ok);
        }

        [Fact]
        public void The_isodose_must_lie_inside_the_grid()
        {
            PlanRecord p = MadeUp.Demo().Cases[0].Plans[0];
            p.EdgeGy = 35;
            Assert.True(Metric.Need("CI").Of(p, "PTV_High").Ok);
            Assert.Contains("edge of the dose grid", Metric.Need("GI").Of(p, "PTV_High").Missing);
            p.EdgeGy = null;
            Assert.False(Metric.Need("CI").Of(p, "PTV_High").Ok);
        }

        [Fact]
        public void Thinned_curves_give_the_same_values()
        {
            // 300 curves of many shapes, thinned and not, for all the values that papers use.
            var r = new Random(3);
            string[] metrics = { "D98%[Gy]", "D95%[Gy]", "D50%[Gy]", "D2%[Gy]", "D1%[Gy]", "D0.1cc[Gy]", "V5Gy[%]", "V20Gy[%]", "V40Gy[%]", "V95%[%]" };
            int before = 0, after = 0;
            for (int i = 0; i < 300; i++)
            {
                double cc = Math.Pow(10, 0.3 + 3 * r.NextDouble()), mid = 5 + 50 * r.NextDouble(), k = 0.15 + 6 * r.NextDouble(), k2 = 0.3 + 3 * r.NextDouble(), part = r.NextDouble(), mid2 = 60 * r.NextDouble(), top = 62 + 8 * r.NextDouble();
                int n = (int)(top / 0.01);
                Func<double, double> f = d => part / (1 + Math.Exp((d - mid) / k)) + (1 - part) / (1 + Math.Exp((d - mid2) / k2));
                double[] gy = Enumerable.Range(0, n + 1).Select(j => j * 0.01).ToArray(), v = gy.Select(d => cc * (f(d) - f(n * 0.01)) / (f(0) - f(n * 0.01))).ToArray(), a, b;
                Dvh.Thin(gy, v, out a, out b);
                before += gy.Length; after += a.Length;
                var full = new PlanRecord { DoseValid = true, PrescribedGy = 60, Structures = new List<StructureRecord> { new StructureRecord { Name = "X", Gy = gy, Cc = v } } };
                var thin = new PlanRecord { DoseValid = true, PrescribedGy = 60, Structures = new List<StructureRecord> { new StructureRecord { Name = "X", Gy = a, Cc = b } } };
                foreach (string m in metrics)
                {
                    double x = Metric.Need(m).Of(full, "X").Value, y = Metric.Need(m).Of(thin, "X").Value;
                    // Volumes within 0.02 %. For doses: the answer must lie between those for 0.02 % more and 0.02 % less volume, or within half a step.
                    if (m[0] == 'V') { Assert.True(Math.Abs(x - y) < 0.02, m + " " + x + " " + y); continue; }
                    double want = m.Contains("%[") && !m.Contains("cc") ? cc * double.Parse(m.Substring(1, m.IndexOf('%') - 1), Txt.Inv) / 100 : 0.1;
                    StructureRecord s = full.Structures[0];
                    double tol = 3e-4 * Math.Min(want, cc - want), hi = Dvh.DoseAt(s, want - tol), lo = Dvh.DoseAt(s, want + tol);
                    Assert.True(y <= hi + 0.005 && y >= lo - 0.005, m + ": " + y + " instead of " + x);
                }
            }
            Assert.True(after * 10 < before, "Only from " + before + " to " + after + " points.");
        }

        [Theory]
        [InlineData(0.0004, "<0.001")] [InlineData(0.001, "0.001")] [InlineData(0.0496, "0.0496")] [InlineData(0.05, "0.050")] [InlineData(0.0504, "0.0504")] [InlineData(0.049, "0.049")] [InlineData(0.31, "0.31")] [InlineData(1, "1.00")]
        public void P_values_are_shown_as_numbers(double p, string want) { Assert.Equal(want, Txt.P(p)); }

        // ------------------------------------------------------------ complexity by hand

        private static MlcField Slit(double mu, bool moving, params double[][] gaps)
        {
            // Four leaf pairs of 10 mm behind jaws of 40 x 40 mm; each point gives left and right for all pairs.
            var f = new MlcField { Mu = mu, Moving = moving, Edges = new double[] { -20, -10, 0, 10, 20 } };
            for (int i = 0; i < gaps.Length; i++) f.Points.Add(new MlcPoint { Weight = gaps.Length == 1 ? 1 : (double)i / (gaps.Length - 1), X1 = -20, X2 = 20, Y1 = -20, Y2 = 20, Left = Enumerable.Repeat(gaps[i][0], 4).ToArray(), Right = Enumerable.Repeat(gaps[i][1], 4).ToArray() });
            return f;
        }

        [Fact]
        public void Complexity_worked_out_by_hand()
        {
            // An open square of 40 mm: no variation, so MCS 1; no short gaps; the leaf ends make up the edges at top and bottom: 80 mm for 1600 mm2.
            Complexity open = Complexity.Of(new List<MlcField> { Slit(100, false, new double[] { -30, 30 }, new double[] { -30, 30 }) });
            Assert.Null(open.Missing);
            Assert.Equal(1, open.Mcs, 6); Assert.Equal(0, open.Sas10); Assert.Equal(0, open.LeafTravelMm); Assert.Equal(80.0 / 1600, open.EdgeMetric, 6);
            // A slit of 8 mm that moves by 20 mm: always below 10 mm, each leaf travels 20 mm. LSV is 1 because all leaves of a bank stand together, AAV is 8/8.
            Complexity slit = Complexity.Of(new List<MlcField> { Slit(100, true, new double[] { -14, -6 }, new double[] { 6, 14 }) });
            Assert.Equal(1, slit.Sas10); Assert.Equal(20, slit.LeafTravelMm); Assert.Equal(1, slit.Mcs, 6); Assert.Equal(16.0 / 320, slit.EdgeMetric, 6);
            // Two fields are weighted with their MU: (300 x 0 + 100 x 1) / 400.
            Complexity both = Complexity.Of(new List<MlcField> { Slit(300, false, new double[] { -30, 30 }, new double[] { -30, 30 }), Slit(100, true, new double[] { -14, -6 }, new double[] { 6, 14 }) });
            Assert.Equal(0.25, both.Sas10); Assert.Equal(5, both.LeafTravelMm);
            // One pair stands 10 mm behind the others: posmax of the left bank is 10, one step of 10 in two of three neighbours, so LSV = (0 + 0 + 10) / 30.
            MlcField step = Slit(100, false, new double[] { -10, 10 }, new double[] { -10, 10 });
            foreach (MlcPoint p in step.Points) p.Left[1] = 0;
            Assert.Equal(1.0 / 3, Complexity.Of(new List<MlcField> { step }).Mcs, 6);
        }

        [Fact]
        public void An_unknown_mlc_gives_a_reason()
        {
            Assert.Null(Complexity.LeafEdges(57, "SX2"));
            Assert.Equal(61, Complexity.LeafEdges(60, "Varian High Definition 120").Length);
            Assert.Equal(-110, Complexity.LeafEdges(60, "Varian High Definition 120")[0]);
            Assert.Equal(-200, Complexity.LeafEdges(60, "Millennium 120")[0]);
            Assert.Contains("not known", Complexity.Of(new List<MlcField> { new MlcField { Mu = 1 } }).Missing);
        }
    }
}
