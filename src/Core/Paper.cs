using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PlanResearch.Core
{
    /// <summary>Everything a paper needs from the study: tables, methods text, RATING checklist, data for other programs.</summary>
    public static class Paper
    {
        private static string Range(Summary s, int g) { return s.N == 0 ? "-" : Txt.Fix(s.Median, g) + " (" + Txt.Fix(s.Q1, g) + "-" + Txt.Fix(s.Q3, g) + ")"; }

        public static Sheet Endpoints(StudyFile f, Results r)
        {
            bool many = f.Design.Arms.Count > 2;
            var t = new Sheet("Results of all endpoints", new object[] { "Endpoint", "Unit" }.Concat(f.Design.Arms.Select(a => (object)(a + ", median (IQR)"))).Concat(many ? new object[] { "Comparison" } : new object[0]).Concat(new object[] { "n", "Median difference (95 % CI)", "p", "p corrected", "Judgement" }).ToArray());
            foreach (EndpointResult e in r.Endpoints)
            {
                if (e.Error != null) { t.Add(e.Endpoint.Label, e.Error); continue; }
                foreach (PairResult p in e.Pairs)
                {
                    int g = e.Metric.Digits;
                    var row = new List<object> { e.Endpoint.Label + (e.Primary ? " *" : ""), e.Metric.Unit };
                    row.AddRange(e.Arms.Select(a => (object)Range(a, g)));
                    if (many) row.Add(f.Design.Arms[p.Second] + " - " + f.Design.Arms[p.First]);
                    row.Add(p.N.ToString(Txt.Inv));
                    row.Add(p.N == 0 ? "-" : Charts.Signed(p.Difference, g) + (double.IsNaN(p.Low) ? "" : " (" + Txt.Fix(p.Low, g) + " to " + Txt.Fix(p.High, g) + ")"));
                    row.Add(Txt.P(p.P));
                    row.Add(e.Primary && !many ? "-" : Txt.P(p.Adjusted));
                    row.Add(Word(p.Relevance));
                    t.Add(row.ToArray());
                }
            }
            t.Note = "* primary endpoint. IQR: interquartile range. The difference is " + (many ? "the second minus the first arm of the comparison" : f.Design.Arms[1] + " minus " + f.Design.Arms[0]) + " (Hodges-Lehmann). CI: confidence interval of a single endpoint. Judgement: position of the interval to the relevant difference that was set before."
                     + (f.Design.HandPicked ? " No tests, because the patients were chosen by hand." : "");
            return t;
        }

        public static string Word(Relevance r)
        {
            switch (r)
            {
                case Relevance.Relevant: return "relevant";
                case Relevance.NotRelevant: return "not relevant";
                case Relevance.Unclear: return "open";
                case Relevance.TooFew: return "no interval";
                default: return "-";
            }
        }

        public static Sheet Limits(StudyFile f, Results r)
        {
            var t = new Sheet("Limits", new object[] { "Limit" }.Concat(f.Design.Arms.Select(a => (object)(a + ": met / minor / major / not known"))).Concat(new object[] { "p (McNemar, exact)" }).ToArray());
            foreach (LimitResult l in r.Limits)
                t.Add(l.Error != null ? new object[] { l.Limit.Label, l.Error } : new object[] { l.Limit.Label }.Concat(l.Counts.Select(c => (object)string.Join(" / ", c))).Concat(new object[] { string.Join("; ", l.Tests.Select(x => (l.Tests.Count > 1 ? x.Key + ": " : "") + Txt.P(x.Value))) }).ToArray());
            t.Note = "Number of patients. The p-values compare how many meet the limit and are not corrected for the number of limits.";
            return t;
        }

        public static Sheet Fair(List<Finding> l)
        {
            var t = new Sheet("Fairness check", "Result", "Finding", "Why it matters", "What to do", "Where");
            foreach (Finding x in l) t.Add(x.Weight == Weight.Good ? "good" : x.Weight == Weight.Note ? "note" : "check", x.Title, x.Why, x.Do, string.Join("; ", x.Who));
            return t;
        }

        /// <summary>One value in each row, so that R, SPSS or Python can read it at once.</summary>
        public static Sheet Long(StudyFile f, Results r)
        {
            var t = new Sheet("Values", "patient", "arm", "structure", "metric", "unit", "value", "missing_reason", "primary");
            foreach (EndpointResult e in r.Endpoints.Where(e => e.Error == null))
                for (int i = 0; i < e.Values.Length; i++)
                    for (int a = 0; a < f.Design.Arms.Count; a++)
                    {
                        Reading v = e.Values[i][a];
                        t.Add(e.Codes[i], f.Design.Arms[a], e.Endpoint.Structure, e.Metric.Text, e.Metric.Unit, v.Ok ? (object)v.Value : "", v.Missing ?? "", e.Primary ? 1 : 0);
                    }
            return t;
        }

        public static Sheet Plans(StudyFile f)
        {
            var t = new Sheet("Plans", "patient", "left_out", "arm", "dose_gy", "fractions", "technique", "energies", "algorithm", "version", "heterogeneity", "grid_mm", "slice_mm", "normalization", "mu", "fields", "arcs", "planner", "months_later", "target_cc");
            foreach (Case c in f.Cases)
            {
                if (c.Plans.Count == 0) t.Add(c.Code, c.LeftOut);
                foreach (PlanRecord p in c.Plans)
                {
                    StructureRecord s = p.Structure(p.Target) ?? p.Structure(Names.Target);
                    t.Add(c.Code, c.LeftOut, f.Design.Arms[p.Arm], p.PrescribedGy ?? double.NaN, p.Fractions.HasValue ? (object)p.Fractions.Value : "", p.Technique, string.Join(" ", p.Energies), p.Algorithm, p.AlgorithmVersion, p.Heterogeneity, p.GridMm ?? double.NaN, p.SliceMm ?? double.NaN, p.Normalization ?? double.NaN, p.Mu ?? double.NaN, p.Fields, p.Arcs, p.Planner, p.MonthsLater.HasValue ? (object)p.MonthsLater.Value : "", s == null ? double.NaN : s.VolumeCc);
                }
            }
            return t;
        }

        public static Sheet Columns()
        {
            var t = new Sheet("Columns", "column", "meaning");
            foreach (string[] x in new[]
            {
                new[] { "patient", "Code of the patient. The same code in two rows is the same patient: use it for paired tests." }, new[] { "arm", "Name of the arm." }, new[] { "structure", "Standard name in the manner of AAPM TG-263; empty for values of the whole plan." },
                new[] { "metric", "Value in the spelling of AAPM TG-263, or HI, CI, GI, MU, MU/Gy, Fields, MCS, LT, SAS10, EM." }, new[] { "unit", "Unit of the value." }, new[] { "value", "Empty when there is none. It is never written as 0." }, new[] { "missing_reason", "Why there is no value." }, new[] { "primary", "1 for the primary endpoint." },
                new[] { "left_out", "Why the patient is not in the analysis; empty when included." }, new[] { "dose_gy, fractions", "Prescription; for plan sums the sum of the parts." }, new[] { "months_later", "Whole months between this plan and the oldest one of the same patient." }, new[] { "planner", "Code of the person who created the plan." }, new[] { "normalization", "Plan normalisation value of Eclipse." }, new[] { "target_cc", "Volume of the target of the plan." }
            }) t.Add(x[0], x[1]);
            return t;
        }

        // ------------------------------------------------------------ text

        private static string List(IEnumerable<string> l) { List<string> d = l.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(); return d.Count == 0 ? "[please fill in]" : string.Join(", ", d); }
        private static string Fill(string s, string what) { return string.IsNullOrWhiteSpace(s) ? "[" + what + "]" : s.Trim().TrimEnd('.'); }

        public static string Methods(StudyFile f, Results r)
        {
            Design d = f.Design;
            List<Case> cases = f.Included.ToList();
            List<PlanRecord> plans = cases.SelectMany(c => c.Plans).ToList();
            var b = new StringBuilder();
            if (f.MadeUp) b.Append("ATTENTION: these patients are made up.\n");
            b.Append("Patients. " + cases.Count + " patients included" + (f.Cases.Count > cases.Count ? ", " + (f.Cases.Count - cases.Count) + " left out (" + string.Join("; ", f.Cases.Where(c => c.LeftOut.Length > 0).GroupBy(c => c.LeftOut).Select(g => g.Key + ": " + g.Count())) + ")" : "") + ". " + Fill(d.Criteria, "inclusion and exclusion criteria, disease, stage") + ". " + (d.HandPicked ? "The patients were chosen by hand. " : "") + "Ethics: " + Fill(d.Ethics, "approval") + ".\n");
            var volumes = cases.Select(c => c.Plan(0)).Where(p => p != null).Select(p => p.Structure(p.Target) ?? p.Structure(Names.Target)).Where(s => s != null).Select(s => s.VolumeCc).ToList();
            if (volumes.Count > 0) b.Append("The median target volume was " + Txt.Num(Stats.Median(volumes), 1) + " cc (range " + Txt.Num(volumes.Min(), 1) + "-" + Txt.Num(volumes.Max(), 1) + " cc).\n");
            b.Append("Plans. The arms " + string.Join(" and ", d.Arms) + " were compared within the same patients. The prescription was " + List(plans.Where(p => p.PrescribedGy.HasValue).Select(p => Txt.Num(p.PrescribedGy.Value) + " Gy in " + p.Fractions + " fractions")) + ". Machine: " + Fill(d.Machine, "machine and MLC") + "; energies " + List(plans.SelectMany(p => p.Energies)) + ". ");
            for (int a = 0; a < d.Arms.Count; a++) { var l = plans.Where(p => p.Arm == a).ToList(); b.Append(d.Arms[a] + ": " + List(l.Select(p => p.Technique)) + ", " + List(l.Select(p => (p.Algorithm + " " + p.AlgorithmVersion).Trim())) + ", dose grid " + List(l.Where(p => p.GridMm.HasValue).Select(p => Txt.Num(p.GridMm.Value) + " mm")) + ", correction for heterogeneity " + List(l.Select(p => p.Heterogeneity)) + ". "); }
            var norm = plans.Where(p => p.Normalization.HasValue).Select(p => p.Normalization.Value).ToList();
            if (norm.Count > 0) b.Append("The plan normalisation values lay between " + Txt.Num(norm.Min(), 1) + " % and " + Txt.Num(norm.Max(), 1) + " %. ");
            b.Append("Conditions of planning: " + Fill(d.Bias, "who planned the arms, when, and whether the other plan was known") + ".\n");
            b.Append("Evaluation. Cumulative dose-volume histograms were taken from Eclipse " + (f.EclipseVersion.Length > 0 ? f.EclipseVersion + " " : "") + "(Varian Medical Systems, Palo Alto, CA) with " + ToolInfo.Name + " " + ToolInfo.Version + " (Roentgen Labs), in steps of 0.01 Gy with absolute volumes and straight lines between the points; minimum, mean and maximum dose are those of Eclipse. Names of dose-volume values follow AAPM TG-263. ");
            var kinds = new HashSet<MetricKind>(r.Endpoints.Where(e => e.Metric != null).Select(e => e.Metric.Kind));
            if (kinds.Contains(MetricKind.Homogeneity)) b.Append("Homogeneity index: (D2% - D98%) / D50% (ICRU 83). ");
            if (kinds.Contains(MetricKind.Conformity)) b.Append("Conformity index (Paddick): TV_PIV^2 / (TV x PIV), where TV is the target volume, PIV the volume of the prescription isodose and TV_PIV the target volume inside it. ");
            if (kinds.Contains(MetricKind.Gradient)) b.Append("Gradient index: volume of half the prescription isodose divided by that of the prescription isodose (Paddick and Lippitz 2006). ");
            if (kinds.Contains(MetricKind.Mcs)) b.Append("Modulation complexity score: McNiven 2010, for arcs in the form of Masi 2013; mean of the fields weighted with their MU. ");
            if (kinds.Contains(MetricKind.LeafTravel)) b.Append("Leaf travel: mean path of the leaves that open at least once (Masi 2013). ");
            if (kinds.Contains(MetricKind.SmallAperture)) b.Append("Small aperture score: share of open leaf pairs below 10 mm (Crowe 2014). ");
            if (kinds.Contains(MetricKind.Edge)) b.Append("Edge metric: Younge 2012 with C1 = 0 and C2 = 1. ");
            if (plans.Any(p => p.IsSum)) b.Append("In plan sums the physical dose was added without correction for the fractions. ");
            b.Append("\nPopulation histograms show, at each dose, the median of all patients with a 95 % confidence interval from the ordered values. This interval holds for each dose by itself.\n");
            b.Append("Statistics. ");
            if (d.HandPicked) b.Append("Because the patients were chosen by hand, no tests were made; values are described only.");
            else
            {
                if (d.Primary != null) b.Append("The primary endpoint was " + d.Primary.Label + (d.Primary.Relevant.HasValue ? ", with a relevant difference of " + Txt.Num(d.Primary.Relevant.Value, 3) + " " + Metric.Need(d.Primary.Metric).Unit : "") + "; it was " + (d.Locked ? "fixed before the results were seen. " : "[NOT fixed before the results were seen]. "));
                b.Append("Differences are given as the Hodges-Lehmann median of the paired differences with a 95 % confidence interval and were tested with the two-sided exact Wilcoxon signed-rank test (differences of zero left out, ties with mean ranks). ");
                if (d.Arms.Count > 2) b.Append("With " + d.Arms.Count + " arms, the Friedman test was used for all arms, then the Wilcoxon test for each pair with Holm's correction within an endpoint. ");
                int others = d.Endpoints.Count - 1;
                if (others > 0) b.Append("The primary endpoint was not corrected; " + (d.Arms.Count > 2 ? "the Friedman tests of the " : "the tests of the ") + others + " further endpoints were corrected by the method of Holm. ");
                if (d.Limits.Count > 0) b.Append("The number of patients that meet a limit was compared with the exact McNemar test. ");
                PairResult p = r.Primary == null || r.Primary.Pairs.Count == 0 ? null : r.Primary.Pairs[0];
                if (p != null && !double.IsNaN(p.Detectable)) b.Append("With " + p.N + " patients, a difference of " + Txt.Fix(p.Detectable, r.Primary.Metric.Digits) + " " + r.Primary.Metric.Unit + " in the primary endpoint would be found with a power of 80 %. ");
                b.Append("p < 0.05 was called significant.");
            }
            if (d.Changes.Count > 0) b.Append("\nChanges after the results had been seen: " + string.Join("; ", d.Changes) + ".");
            return b.ToString().Trim();
        }

        /// <summary>
        /// The questions of RATING (Hansen et al. 2020) that this tool can help with, in short words of our own. The other questions are only counted: they are
        /// about aim, literature, planning and discussion, and only the authors can answer them.
        /// </summary>
        public static Sheet Rating(StudyFile f, Results r, List<Finding> fair)
        {
            Design d = f.Design;
            var t = new Sheet("RATING checklist", "Question", "About (in short)", "State", "Where or what is missing");
            Action<int, string, bool, string, string> q = (n, what, done, where, missing) => t.Add(n.ToString(Txt.Inv), what, done ? "prepared" : "OPEN", done ? where : missing);
            Func<string, bool> has = s => !string.IsNullOrWhiteSpace(s);
            List<PlanRecord> plans = f.Included.SelectMany(c => c.Plans).ToList();
            var kinds = new HashSet<MetricKind>(r.Endpoints.Where(e => e.Metric != null).Select(e => e.Metric.Kind));
            bool tested = r.Primary != null && !double.IsNaN(r.Primary.P);
            q(6, "Inclusion and exclusion criteria", has(d.Criteria), "Methods, Patients", "Fill in the criteria.");
            q(8, "Number of patients and why", tested && d.Primary.Relevant.HasValue, "Methods, Statistics: difference that this number can show", "Set the relevant difference of the primary endpoint; the tool then shows whether the number is enough.");
            q(9, "Ethics", has(d.Ethics), "Methods, Patients", "Fill in the ethics approval.");
            q(12, "Machine, energy, MLC", has(d.Machine), "Methods, Plans", "Fill in the machine and the MLC.");
            q(17, "Size of the PTVs", plans.Any(p => p.Structure(p.Target) != null || p.Structure(Names.Target) != null), "Methods, Patients; table Plans", "No target was recognised.");
            q(20, "Dose calculation algorithm", plans.All(p => p.Algorithm.Length > 0 && p.Algorithm != "Other"), "Methods, Plans", "The algorithm of some plans is not known.");
            q(21, "Maker and version of the programs", f.EclipseVersion.Length > 0, "Methods, Evaluation", "Write the version of Eclipse.");
            q(22, "Settings: grid and others", plans.All(p => p.GridMm.HasValue), "Methods, Plans; table Plans", "The grid of some plans is not known.");
            q(23, "All volumes evaluated in the same way", true, "Methods, Evaluation", "");
            q(26, "Prescription", plans.All(p => p.PrescribedGy.HasValue) && plans.Count > 0, "Methods, Plans", "The prescription of some plans is not known.");
            q(29, "Details that let the reader see bias", has(d.Bias), "Methods, Plans; fairness check", "Write who planned, when, and whether the other plan was known.");
            q(33, "Normalisation", plans.Any(p => p.Normalization.HasValue), "Methods, Plans: values. Add how it was chosen.", "Write how the plans were normalised.");
            q(34, "Enough dose-volume values", d.Endpoints.Count >= 5, d.Endpoints.Count + " endpoints. Check that all organs of the site are there.", "Only " + d.Endpoints.Count + " endpoints.");
            q(35, "How the population DVH is made", true, "Methods, Evaluation", "");
            q(36, "What the confidence intervals are", !d.HandPicked, "Methods, Statistics", "No intervals with patients chosen by hand.");
            q(41, "Complexity and how it is calculated", kinds.Contains(MetricKind.Mcs) || kinds.Contains(MetricKind.SmallAperture) || kinds.Contains(MetricKind.Edge), "Methods, Evaluation. Measured QA results have to be added.", "Add MCS, LT[mm], SAS10 or EM[1/mm] to the endpoints.");
            q(46, "Statistical methods", tested, "Methods, Statistics", d.HandPicked ? "Patients chosen by hand: only describe." : "Too few patients for a test.");
            q(47, "Many tests", tested, "Methods, Statistics: Holm", "No tests.");
            q(49, "Summary of the whole dose", kinds.Contains(MetricKind.Mean) && kinds.Contains(MetricKind.VolumeAtDose), "Table of results and DVH pictures", "Add low, mean and high doses of target and organs.");
            q(51, "One patient as an example", f.Included.Any(c => c.Plans.Count > 1), "Picture of one patient. A dose distribution must come from Eclipse.", "No patient has two plans.");
            q(52, "Acceptable plans for each arm", d.Limits.Count > 0, "Table Limits", "Enter the limits of your protocol.");
            q(53, "Which limits were missed and how often", d.Limits.Count > 0, "Table Limits", "Enter the limits of your protocol.");
            q(54, "Minor and major deviations", d.Limits.Any(l => l.Major.HasValue), "Table Limits", "Give the limits a border for a major deviation.");
            q(58, "Differences between patients", r.Primary != null, "Picture of each patient, interquartile ranges", "No endpoint.");
            var out1 = r.Primary == null ? new List<string>() : r.Primary.Pairs.SelectMany(p => p.Outliers).Distinct().ToList();
            q(59, "Outliers and patients left out", true, (out1.Count == 0 ? "No outlier in the primary endpoint" : "Unusual in the primary endpoint: " + string.Join(", ", out1) + ". They stay in the analysis; explain them") + "; patients left out: see Methods", "");
            q(60, "p-values", tested, "Table of results: as numbers", "No tests.");
            q(61, "Confidence intervals", tested, "Table of results", "No intervals.");
            t.Note = "RATING: Hansen et al., Radiother Oncol 2020;153:67-78, doi 10.1016/j.radonc.2020.09.033. It has 76 numbered questions; the " + (t.Rows.Count - 1) + " above are those where this tool can help. \"Prepared\" means that text or numbers are there, not that they are good enough. Read the original wording before you give points.";
            return t;
        }

        // ------------------------------------------------------------ all files

        public static List<Sheet> Tables(StudyFile f, Results r, List<Finding> fair)
        {
            var l = new List<Sheet> { Endpoints(f, r) };
            if (r.Limits.Count > 0) l.Add(Limits(f, r));
            l.AddRange(new[] { Long(f, r), Plans(f), Fair(fair), Rating(f, r, fair), Columns() });
            return l;
        }

        public static byte[] WordFile(StudyFile f, Results r, List<Finding> fair)
        {
            var c = new List<object> { "# " + (f.Design.Title.Length > 0 ? f.Design.Title : "Plan comparison"), "# Materials and methods (draft)", Methods(f, r), "# Results", Endpoints(f, r) };
            foreach (EndpointResult e in r.Endpoints.Where(e => e.Primary && e.Error == null)) foreach (PairResult p in e.Pairs) c.Add(e.Endpoint.Label + ": " + Results.Say(f, e, p));
            if (r.Limits.Count > 0) c.Add(Limits(f, r));
            c.Add("# Checklist"); c.Add(Rating(f, r, fair)); c.Add(Fair(fair));
            return Office.WordFile(c);
        }

        /// <summary>For each value the middle of each arm and, where the same patients are in two arms, the middle difference. For the screen and the PDF.</summary>
        public static List<string[]> Short(StudyFile f, Results r)
        {
            bool one = f.Included.Count() == 1;
            var l = new List<string[]> { new[] { "Value" }.Concat(f.Design.Arms.Select(a => a + (one ? "" : ", median (IQR), n"))).Concat(f.Design.Arms.Count > 1 ? new[] { one ? "Difference" : "Median difference, n" } : new string[0]).ToArray() };
            foreach (EndpointResult e in r.Endpoints.Where(e => e.Error == null && e.Arms.Any(a => a.N > 0)))
            {
                int g = e.Metric.Digits;
                string unit = e.Metric.Unit.Length > 0 ? " " + e.Metric.Unit : "";
                var row = new List<string> { e.Endpoint.Label };
                row.AddRange(e.Arms.Select(a => a.N == 0 ? "-" : one || a.N == 1 ? Txt.Fix(a.Median, g) + (one ? "" : ", n = 1") : Range(a, g) + ", n = " + a.N));
                if (e.Arms.Count > 1) row.Add(string.Join("\n", e.Pairs.Select(p => (e.Pairs.Count > 1 ? f.Design.Arms[p.Second] + " - " + f.Design.Arms[p.First] + ": " : "") + (p.N == 0 ? "-" : Charts.Signed(p.Difference, g) + unit + (one ? "" : ", n = " + p.N)))));
                l.Add(row.ToArray());
            }
            return l;
        }

        /// <summary>The report as PDF. Patients stand in it with their codes only.</summary>
        public static byte[] PdfFile(StudyFile f, Results r, List<Finding> fair, IEnumerable<Figure> figures)
        {
            var p = new Pdf(ToolInfo.Name + " " + ToolInfo.Version + ". For research only, not for a decision about the treatment of a patient.");
            p.Text(f.Design.Title.Length > 0 ? f.Design.Title : "Plan comparison", 18, true, "#191919", 4);
            int n = f.Included.Count();
            p.Text(n + (n == 1 ? " patient" : " patients") + ". " + string.Join(", ", f.Design.Arms.Select((a, i) => a + ": " + f.Included.Count(c => c.Plan(i) != null) + " plans")) + "." + (f.MadeUp ? " ATTENTION: these patients are made up." : ""), 10);
            if (f.Design.HandPicked) p.Text("The plans were chosen by hand, so there are no p-values. The report describes these patients; it proves no general difference between techniques.", 9.5, false, "#7a4b00");
            if (f.Design.Arms.Count > 1 && !f.Included.Any(c => c.Plans.Count > 1)) p.Text("No patient has plans in two groups. So different patients are compared, and a difference may come from the patients and not from the technique.", 9.5, true, "#7a4b00");
            p.Head("Is the comparison fair?");
            foreach (Finding x in fair.Where(x => x.Weight != Weight.Good))
            {
                p.Text((x.Weight == Weight.Check ? "Look at this: " : "Note: ") + x.Title, 9.5, true, "#191919", 1);
                p.Text(x.Why + (x.Do.Length > 0 ? " " + x.Do : "") + (x.Who.Count > 0 ? "\n" + string.Join("; ", x.Who) : ""), 9);
            }
            List<Finding> good = fair.Where(x => x.Weight == Weight.Good).ToList();
            if (good.Count > 0) p.Text("In order: " + string.Join("; ", good.Select(x => x.Title)) + ".", 9);
            p.Head("Values");
            List<string[]> rows = Short(f, r);
            if (rows.Count > 1) p.Table(rows, new[] { 2.0 }.Concat(rows[0].Skip(1).Select(x => 1.7)).ToArray()); else p.Text("None of the values could be calculated.");
            foreach (EndpointResult e in r.Endpoints.Where(e => e.Primary && e.Error == null && !f.Design.HandPicked)) foreach (PairResult x in e.Pairs) p.Text(e.Endpoint.Label + ": " + Results.Say(f, e, x));
            foreach (Figure g in figures) p.Picture(g);
            return p.File();
        }

        /// <summary>A name that Windows accepts.</summary>
        public static string FileName(string s) { return new string((s ?? "").Replace("[%]", "_pct").Replace("[", "_").Replace("]", "").Replace("%", "pct").Replace(' ', '_').Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '_').ToArray()); }
    }
}
