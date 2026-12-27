using System;
using System.Collections.Generic;
using System.Linq;
using PlanResearch.Core;
using PlanResearch.Samples;
using Xunit;

namespace PlanResearch.CoreTests
{
    public class AnalysisTests
    {
        private static StudyFile Pairs(params double[][] rows)
        {
            StudyFile f = StudyFile.New(new Design { Arms = Enumerable.Range(0, rows[0].Length).Select(i => "A" + i).ToList(), Endpoints = new List<Endpoint> { new Endpoint { Structure = "Heart", Metric = "Mean[Gy]" } } });
            for (int i = 0; i < rows.Length; i++)
            {
                var c = new Case { Code = "P" + (i + 1).ToString("000") };
                for (int a = 0; a < rows[i].Length; a++) if (!double.IsNaN(rows[i][a])) c.Plans.Add(new PlanRecord { Arm = a, DoseValid = true, Structures = new List<StructureRecord> { new StructureRecord { Name = "Heart", MeanGy = rows[i][a], VolumeCc = 500 } } });
                f.Cases.Add(c);
            }
            return f;
        }

        [Fact]
        public void The_order_of_patients_and_plans_does_not_matter()
        {
            // Pairing by row instead of by patient is a common fault: with another order of the rows the p-value changed from 0.001 to 0.73.
            StudyFile f = MadeUp.Demo();
            Results a = Results.Of(f);
            var r = new Random(2);
            for (int round = 0; round < 20; round++)
            {
                StudyFile g = Json.Copy(f);
                g.Cases = g.Cases.OrderBy(x => r.Next()).ToList();
                foreach (Case c in g.Cases) c.Plans = c.Plans.OrderBy(x => r.Next()).ToList();
                Results b = Results.Of(g);
                for (int i = 0; i < a.Endpoints.Count; i++)
                {
                    PairResult x = a.Endpoints[i].Pairs[0], y = b.Endpoints[i].Pairs[0];
                    Assert.Equal(x.P, y.P, 12); Assert.Equal(x.Difference, y.Difference, 9); Assert.Equal(x.Low, y.Low, 9); Assert.Equal(x.N, y.N);
                }
            }
        }

        [Fact]
        public void A_missing_plan_only_takes_away_its_own_patient()
        {
            StudyFile f = Pairs(new[] { 10, 12.0 }, new[] { 20, 21.0 }, new[] { 15, double.NaN }, new[] { 30, 33.0 }, new[] { 5, 9.0 }, new[] { 8, 13.0 }, new[] { 9, 15.0 });
            PairResult p = Results.Of(f).Primary.Pairs[0];
            Assert.Equal("2 1 3 4 5 6", string.Join(" ", p.Differences));
            Assert.DoesNotContain("P003", p.Codes);
            Assert.Equal(3.5, p.Difference);
            Assert.Equal(1 / 32.0, p.P, 12);
            Assert.Equal(1, p.Low); Assert.Equal(6, p.High);
            Assert.Contains("P003 A1: there is no plan", Results.Of(f).Primary.Missing);
        }

        [Fact]
        public void No_test_with_few_or_hand_picked_patients()
        {
            StudyFile five = Pairs(Enumerable.Range(0, 5).Select(i => new double[] { i, i + 3 }).ToArray());
            EndpointResult e = Results.Of(five).Primary;
            Assert.True(double.IsNaN(e.P) && double.IsNaN(e.Pairs[0].Low));
            Assert.Equal(3, e.Pairs[0].Difference);
            Assert.Contains("too few", Results.Say(five, e, e.Pairs[0]));
            StudyFile picked = MadeUp.Demo();
            picked.Design.HandPicked = true;
            picked.Design.Limits.Add(new Limit { Structure = "SpinalCord", Metric = "D0.1cc[Gy]", Goal = 45 });
            Results r = Results.Of(picked);
            Assert.All(r.Endpoints, x => Assert.True(double.IsNaN(x.P) && double.IsNaN(x.Pairs[0].P) && double.IsNaN(x.Pairs[0].T.P)));
            Assert.Empty(r.Limits[0].Tests);
            Assert.Contains("by hand", Results.Say(picked, r.Primary, r.Primary.Pairs[0]));
        }

        [Fact]
        public void The_primary_endpoint_is_not_corrected_and_the_others_are()
        {
            Results r = Results.Of(MadeUp.Demo());
            Assert.Equal(r.Primary.P, r.Primary.Adjusted);
            List<EndpointResult> o = r.Endpoints.Skip(1).ToList();
            double[] holm = Stats.Holm(o.Select(e => e.P).ToList());
            for (int i = 0; i < o.Count; i++) { Assert.Equal(holm[i], o[i].Adjusted); Assert.True(!(o[i].Adjusted < o[i].P)); Assert.Equal(o[i].Adjusted, o[i].Pairs[0].Adjusted); }
        }

        [Fact]
        public void The_demo_shows_what_was_put_into_it()
        {
            StudyFile f = MadeUp.Demo();
            Results r = Results.Of(f);
            Func<string, PairResult> of = l => r.Endpoints.Single(e => e.Endpoint.Label == l).Pairs[0];
            Assert.All(r.Endpoints, e => Assert.True(e.Error == null && e.Pairs[0].N == 18, e.Endpoint.Label + " " + e.Error + string.Join(" ", e.Missing)));
            Assert.True(of("Lungs-GTV V20Gy[%]").Difference < 0 && of("Lungs-GTV V5Gy[%]").Difference > 0 && of("SpinalCord D0.1cc[Gy]").Difference < 0 && of("MU").Difference > 0);
            var ids = Fairness.Check(f).Where(x => x.Weight != Weight.Good).Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal);
            Assert.Equal("bias grid pairs volumes", string.Join(" ", ids));
        }

        [Fact]
        public void Relevance_needs_the_whole_interval()
        {
            Func<double, double, Relevance> of = (shift, margin) =>
            {
                StudyFile f = Pairs(Enumerable.Range(0, 12).Select(i => new[] { 20 + i, 20 + i + shift + 0.1 * (i % 5 - 2) }).ToArray());
                f.Design.Endpoints[0].Relevant = margin;
                return Results.Of(f).Primary.Pairs[0].Relevance;
            };
            Assert.Equal(Relevance.Relevant, of(2, 1)); Assert.Equal(Relevance.Relevant, of(-2, 1)); Assert.Equal(Relevance.NotRelevant, of(0.3, 1)); Assert.Equal(Relevance.Unclear, of(1, 1));
        }

        [Fact]
        public void Three_arms()
        {
            StudyFile f = Pairs(Enumerable.Range(0, 10).Select(i => new double[] { 10 + i, 10.2 + i + 0.3 * (i % 3), 14 + i + 0.1 * i }).ToArray());
            EndpointResult e = Results.Of(f).Primary;
            Assert.Equal(3, e.Pairs.Count);
            Assert.True(e.P < 0.001);
            Assert.Equal(new[] { 3 * 1 / 512.0, 3 * 1 / 512.0, 3 * 1 / 512.0 }, e.Pairs.Select(p => p.Adjusted).ToArray());
            Assert.Equal("0-1 0-2 1-2", string.Join(" ", e.Pairs.Select(p => p.First + "-" + p.Second)));
        }

        [Fact]
        public void Limits_are_counted_and_compared_within_patients()
        {
            StudyFile f = Pairs(Enumerable.Range(0, 10).Select(i => new double[] { i < 8 ? 31 : 20, i == 0 ? 40 : 20 }).ToArray());
            f.Design.Limits.Add(new Limit { Structure = "Heart", Metric = "Mean[Gy]", Goal = 30, Major = 35 });
            LimitResult l = Results.Of(f).Limits[0];
            Assert.Equal("2 8 0 0", string.Join(" ", l.Counts[0]));
            Assert.Equal("9 0 1 0", string.Join(" ", l.Counts[1]));
            Assert.Equal(2 / 128.0, l.Tests[0].Value, 12);                                // 7 against 0
            Assert.Equal(0, new Limit { Upper = false, Goal = 95 }.Judge(95)); Assert.Equal(2, new Limit { Upper = false, Goal = 95 }.Judge(94.9)); Assert.Equal(1, new Limit { Upper = false, Goal = 95, Major = 90 }.Judge(90));
        }

        [Fact]
        public void The_band_holds_the_middle_curve()
        {
            StudyFile f = MadeUp.Demo();
            CurveBand b = Results.Band(f, 0, "Heart", Results.TopDose(f, "Heart"));
            Assert.Equal(19, b.N);
            Assert.Equal(100, b.Median[0]);
            for (int i = 0; i < b.Gy.Length; i++) Assert.True(b.Low[i] <= b.Median[i] && b.Median[i] <= b.High[i]);
            Assert.Equal(0, b.Median[b.Median.Length - 1]);
        }

        // ------------------------------------------------------------ fairness: one planted flaw at a time

        [Theory]
        [InlineData("pairs")] [InlineData("ct")] [InlineData("volumes")] [InlineData("prescription")] [InlineData("coverage")] [InlineData("algorithm")] [InlineData("grid")] [InlineData("heterogeneity")] [InlineData("valid")] [InlineData("covered")] [InlineData("small")] [InlineData("sums")] [InlineData("agree")] [InlineData("read")] [InlineData("bias")]
        public void Each_flaw_is_found_and_only_that_one(string flaw)
        {
            StudyFile f = MadeUp.Demo(12, 7, false);
            foreach (PlanRecord q in f.Cases.SelectMany(c => c.Plans)) { q.Approved = true; q.MonthsLater = 0; q.Planner = "U1"; }
            Assert.All(Fairness.Check(f), x => Assert.Equal(Weight.Good, x.Weight));
            PlanRecord p = f.Cases[3].Plans[1];
            switch (flaw)
            {
                case "pairs": f.Cases[3].Plans.RemoveAt(1); break;
                case "ct": p.Ct = "B"; break;
                case "volumes": p.Structure("Heart").VolumeCc *= 1.02; break;
                case "prescription": p.Fractions = 28; break;
                case "coverage": foreach (Case c in f.Cases) { StructureRecord t = c.Plans[1].Structure("PTV_High"); t.Gy = t.Gy.Select(g => g * 0.97).ToArray(); } break;
                case "algorithm": p.AlgorithmVersion = "15.6.0"; break;
                case "grid": p.GridMm = 1; break;
                case "heterogeneity": p.Heterogeneity = "off"; break;
                case "valid": p.DoseValid = false; break;
                case "covered": p.Structure("Heart").Coverage = 0.9; break;
                case "small": foreach (PlanRecord q in f.Cases[3].Plans) q.Structures.Add(new StructureRecord { Name = "Lens_L", VolumeCc = 0.2 }); break;
                case "sums": p.IsSum = true; break;
                case "agree": p.OffGy = 0.3; break;
                case "read": p.Problems.Add(Told.Other); break;
                case "bias": foreach (Case c in f.Cases) c.Plans[1].MonthsLater = 8; break;
            }
            List<Finding> l = Fairness.Check(f).Where(x => x.Weight != Weight.Good).ToList();
            Assert.Equal(flaw, string.Join(" ", l.Select(x => x.Id)));
            Assert.True(l[0].Why.Length > 20 && l[0].Do.Length > 5 && l[0].Who.Count > 0);
        }

        // ------------------------------------------------------------ names, rules, texts

        [Theory]
        [InlineData("Cord", "ORGAN", "SpinalCord")] [InlineData("SPINAL_CORD", "ORGAN", "SpinalCord")] [InlineData("cord PRV", "ORGAN", "SpinalCord_PRV")] [InlineData("Bladder wall", "ORGAN", "Bladder_Wall")] [InlineData("Lt Parotid", "ORGAN", "Parotid_L")] [InlineData("PAROTID-R", "ORGAN", "Parotid_R")] [InlineData("Right Lung", "ORGAN", "Lung_R")]
        [InlineData("skin", "EXTERNAL", "Body")] [InlineData("cord+5", "ORGAN", null)] [InlineData("LungsGTV", "ORGAN", null)] [InlineData("Lungs - GTV", "ORGAN", "Lungs-GTV")] [InlineData("Heart opt", "ORGAN", null)] [InlineData("Parotid", "ORGAN", null)] [InlineData("Lung", "ORGAN", null)] [InlineData("PTV eval", "PTV", null)]
        public void Structure_names(string id, string type, string want) { Assert.Equal(want, Names.Propose(id, type, null)); }

        [Fact]
        public void Every_name_in_the_presets_is_a_standard_name_and_can_be_written_and_read()
        {
            Assert.All(Names.Standard, n => { Assert.True(Names.Allowed(n), n); Assert.Equal(n, Names.Propose(n, "", null)); });
            foreach (string site in Presets.Sites)
            {
                Design d = Presets.Of(site);
                Assert.True(d.Endpoints.Count > 8);
                Assert.All(d.Endpoints.Where(e => e.Structure.Length > 0), e => Assert.Contains(e.Structure, Names.Standard));
                var errors = new List<string>();
                Assert.Equal(Json.Write(d.Endpoints), Json.Write(Presets.Endpoints(Presets.Write(d.Endpoints), errors)));
                Assert.Empty(errors);
            }
        }

        [Fact]
        public void Lines_of_the_user()
        {
            var bad = new List<string>();
            List<Endpoint> l = Presets.Endpoints("# comment\nSpinal Cord D0.1cc[Gy] lower 2,5\nMU\n\nHeart Mean[Gy]", bad);
            Assert.Equal("SpinalCord", l[0].Structure.Replace("_", ""));
            Assert.Equal(2.5, l[0].Relevant);
            Assert.Equal("lower", l[0].Better);
            Assert.Equal(3, l.Count);
            Assert.Empty(bad);
            Assert.Empty(Presets.Endpoints("Heart\nHeart D95\nHeart MU\nMean[Gy]\nHeart Mean[Gy] lower -1", bad));
            Assert.Equal(5, bad.Count);
            bad.Clear();
            List<Limit> m = Presets.Limits("SpinalCord D0.1cc[Gy]<=45 major 50\nPTV_High D95%[%] >= 95 major 90\nPTV_High D95%[%] >= 95 major 97\nx", bad);
            Assert.Equal(2, m.Count); Assert.Equal(2, bad.Count);
            Assert.Equal(Json.Write(m), Json.Write(Presets.Limits(Presets.Write(m), bad)));
        }

        [Fact]
        public void Plans_are_only_proposed_when_the_rule_is_clear()
        {
            Func<string, string, bool, Candidate> c = (n, t, ok) => new Candidate { Course = "C1", Plan = n, Technique = t, DoseValid = ok, Approved = true };
            var e = new PatientEntry { Candidates = { c("Lung_3D", "3D-CRT", true), c("Lung_RA", "VMAT", true), c("Lung_RA QA", "VMAT", true), c("Lung_RA2", "VMAT", false) } };
            Func<string, string, string> chosen = (a, b) => { ArmRule.Propose(e, new[] { new ArmRule { Contains = a }, new ArmRule { Contains = b, Technique = "VMAT" } }); return string.Join(" ", e.Chosen); };
            Assert.Equal("0 -1", chosen("3d", "RA"));
            Assert.Equal("0 1", chosen("3d", "RA, -QA"));
            Assert.Equal("-1 -1", chosen("RA, -qa", "RA, -QA"));
            Assert.Equal("a b c", string.Join(" ", ArmRule.Ids("a\r\nb, a;\t\"c\"")));
        }
    }
}
