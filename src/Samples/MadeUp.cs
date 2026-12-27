using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Samples
{
    using Core;

    /// <summary>Made-up patients with curves that look like real ones. The true differences are known, so the analysis can be tested on them.</summary>
    public static class MadeUp
    {
        public static double Normal(Random r) { return Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()); }

        /// <summary>A smooth cumulative curve: volume times the share that lies above each dose, for doses spread around a middle.</summary>
        public static StructureRecord Organ(string name, double cc, double middle, double steep, double top)
        {
            double bin = 0.05;
            int n = (int)Math.Ceiling(top / bin);
            var gy = new double[n + 1];
            var v = new double[n + 1];
            Func<double, double> share = d => 1 / (1 + Math.Exp((d - middle) / steep));
            double first = share(0), last = share(top);
            for (int i = 0; i <= n; i++)
            {
                gy[i] = Math.Min(top, i * bin);
                v[i] = cc * Math.Max(0, (share(gy[i]) - last) / (first - last));
            }
            double mean = 0;
            for (int i = 1; i <= n; i++) mean += (v[i] + v[i - 1]) / 2 * (gy[i] - gy[i - 1]) / cc;
            int low = 0;
            while (low < n && v[low + 1] >= cc * 0.9999) low++;
            double[] a, b;
            Dvh.Thin(gy, v, out a, out b);
            return new StructureRecord { Name = name, VolumeCc = Math.Round(cc, 3), MinGy = Math.Round(gy[low], 3), MeanGy = Math.Round(mean, 4), MaxGy = Math.Round(top, 3), Coverage = 1, Sampling = 1, Gy = a, Cc = b };
        }

        /// <summary>
        /// Lung cancer, 60 Gy in 30, 3D-CRT against VMAT. VMAT spares cord, heart and the high lung doses and gives more of the lung a low dose.
        /// A few things are wrong on purpose, so that the fairness check has something to show.
        /// </summary>
        public static StudyFile Demo(int patients = 20, int seed = 7, bool flaws = true)
        {
            var r = new Random(seed);
            Design d = Presets.Of("Lung");
            d.Title = "3D-CRT against VMAT in lung cancer (made-up patients)";
            d.Arms = new List<string> { "3D-CRT", "VMAT" };
            d.Ethics = "Not needed: made-up data";
            d.Criteria = "Made-up patients, stage III lung cancer, 60 Gy in 30 fractions.";
            d.Machine = "Linac with a 120-leaf MLC, 6 MV";
            d.Locked = true;
            d.Primary.Relevant = 3;
            foreach (Endpoint e in d.Endpoints) if (e.Label == "Heart Mean[Gy]" || e.Label == "SpinalCord D0.1cc[Gy]") e.Relevant = 2;
            d.Limits = Presets.Limits("Lungs-GTV V20Gy[%] <= 30 major 35\nSpinalCord D0.1cc[Gy] <= 45 major 50\nHeart Mean[Gy] <= 12 major 20\nPTV_High D95%[%] >= 95 major 90", new List<string>());
            StudyFile f = StudyFile.New(d);
            f.EclipseVersion = "16.1";
            f.MadeUp = true;
            for (int i = 0; i < patients; i++)
            {
                var c = new Case { Code = "P" + (i + 1).ToString("000") };
                double ptv = 180 + 320 * r.NextDouble(), lung = 2600 + 1800 * r.NextDouble(), size = (ptv - 180) / 320;
                double heartCc = 600 + 250 * r.NextDouble(), cordCc = 35 + 20 * r.NextDouble(), esoCc = 28 + 16 * r.NextDouble(), near = Normal(r);
                for (int arm = 0; arm < 2; arm++)
                {
                    bool vmat = arm == 1;
                    double noise = Normal(r);
                    var p = new PlanRecord
                    {
                        Arm = arm, DoseValid = true, Approved = !vmat, PrescribedGy = 60, Fractions = 30, Target = Names.Target, Technique = vmat ? "VMAT" : "3D-CRT", Energies = new List<string> { "6X" },
                        Algorithm = "AAA", AlgorithmVersion = "16.1.0", Heterogeneity = "on", GridMm = 2.5, SliceMm = 3, Normalization = 100, Mu = Math.Round(vmat ? 480 + 45 * noise : 255 + 20 * noise, 1),
                        Fields = vmat ? 2 : 4, Arcs = vmat ? 2 : 0, Ct = "A", StructureSet = "A", MonthsLater = vmat ? 9 : 0, Planner = "U" + (vmat ? 2 : 1), EdgeGy = 8,
                        Complexity = new Complexity { Mcs = Math.Round((vmat ? 0.27 : 0.78) + 0.03 * noise, 4), LeafTravelMm = vmat ? Math.Round(410 + 40 * noise, 1) : 0, Sas10 = Math.Round(vmat ? 0.18 + 0.03 * noise : 0.02, 4), EdgeMetric = Math.Round((vmat ? 0.11 : 0.04) + 0.004 * noise, 5) }
                    };
                    double hot = vmat ? 64.2 + 0.5 * noise : 65.6 + 0.6 * noise;
                    p.MaxGy = Math.Round(hot, 2);
                    double highLung = (vmat ? 0.155 : 0.20) + 0.07 * size + 0.012 * noise;
                    p.Structures.Add(Target(ptv, (vmat ? 60.9 : 61.4) + 0.12 * Normal(r), (vmat ? 0.42 : 0.62) * (1 + 0.1 * Normal(r)), hot));
                    p.Structures.Add(Mix("Lungs-GTV", lung, new[] { vmat ? 0.42 : 0.55, vmat ? 0.36 : 0.18, highLung }, new[] { 1.4, 9.5 + near, 36 + 3 * size }, new[] { 0.7, 2.6, 8.5 }, hot - 0.4));
                    p.Structures.Add(Mix("Heart", heartCc, new[] { 0.62, 0.38 }, new[] { 2.5, (vmat ? 15 : 19) + 4 * near + 1.5 * noise }, new[] { 1.0, 5.5 }, Math.Min(hot - 1, 48 + 6 * size + 2 * noise)));
                    p.Structures.Add(Mix("SpinalCord", cordCc, new[] { 0.45, 0.55 }, new[] { 2.0, (vmat ? 21 : 29) + 2.5 * near }, new[] { 0.9, 4.2 }, (vmat ? 37.5 : 43.5) + 2.2 * noise + near));
                    p.Structures.Add(Mix("Esophagus", esoCc, new[] { 0.40, 0.60 }, new[] { 3.0, (vmat ? 34 : 36) + 5 * near + 1.5 * noise }, new[] { 1.5, 8 }, hot - 2));
                    double isodose = ptv * ((vmat ? 1.12 : 1.62) + 0.04 * Normal(r)), half = ptv * ((vmat ? 5.4 : 5.9) + 0.35 * Normal(r));
                    p.Structures.Add(BodyOf(22000 + 9000 * r.NextDouble(), isodose, half, hot));
                    c.Plans.Add(p);
                }
                f.Cases.Add(c);
            }
            if (!flaws) return f;
            f.Cases[4].Plans[1].Structure("Esophagus").VolumeCc *= 1.14;                       // drawn again
            f.Cases[11].Plans[1].GridMm = 1.5;
            if (patients > 16) f.Cases[16].Plans.RemoveAt(1);                                   // no VMAT plan
            if (patients > 18) f.Cases[18].LeftOut = "Earlier radiotherapy of the chest";
            return f;
        }

        private static StructureRecord Target(double cc, double middle, double spread, double hot)
        {
            StructureRecord s = Organ(Names.Target, cc, middle, spread, hot);
            s.MinGy = Math.Round(middle - 9 * spread, 2);
            return s;
        }

        /// <summary>The body with the volumes of the 100 % and of the 50 % isodose that the plan needs.</summary>
        private static StructureRecord BodyOf(double cc, double isodose, double half, double hot)
        {
            double[] gy = { 0, 0.5, 3, 12, 30, 60, 0.5 * (60 + hot), hot }, v = { cc, 0.55 * cc, 0.33 * cc, 0.33 * cc * 0.4 + half * 0.6, half, isodose, 0.22 * isodose, 0 };
            double mean = 0;
            for (int i = 1; i < gy.Length; i++) mean += (v[i] + v[i - 1]) / 2 * (gy[i] - gy[i - 1]) / cc;
            return new StructureRecord { Name = Names.Body, VolumeCc = Math.Round(cc, 1), MinGy = 0, MeanGy = Math.Round(mean, 3), MaxGy = Math.Round(hot, 2), Coverage = 0.97, Sampling = 1, Gy = gy, Cc = v.Select(x => Math.Round(x, 3)).ToArray() };
        }

        private static StructureRecord Mix(string name, double cc, double[] share, double[] middle, double[] steep, double top)
        {
            double total = share.Sum(), bin = 0.05;
            int n = (int)Math.Ceiling(top / bin);
            var gy = new double[n + 1];
            var v = new double[n + 1];
            Func<double, double> at = d => share.Select((s, i) => s / total / (1 + Math.Exp((d - middle[i]) / steep[i]))).Sum();
            double first = at(0), last = at(top);
            for (int i = 0; i <= n; i++) { gy[i] = Math.Min(top, i * bin); v[i] = cc * (at(gy[i]) - last) / (first - last); }
            v[n] = 0;
            double mean = 0;
            for (int i = 1; i <= n; i++) mean += (v[i] + v[i - 1]) / 2 * (gy[i] - gy[i - 1]) / cc;
            double[] a, b;
            Dvh.Thin(gy, v, out a, out b);
            return new StructureRecord { Name = name, VolumeCc = Math.Round(cc, 3), MinGy = 0.1, MeanGy = Math.Round(mean, 4), MaxGy = Math.Round(top, 3), Coverage = 1, Sampling = 1, Gy = a, Cc = b };
        }
    }
}
