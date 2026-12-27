using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Core
{
    public enum Weight { Good, Note, Check }

    public sealed class Finding
    {
        public string Id;
        public Weight Weight;
        public string Title, Why, Do;
        /// <summary>Which patients, with a few words each.</summary>
        public List<string> Who = new List<string>();
    }

    /// <summary>Is the comparison fair? Shown before any result.</summary>
    public static class Fairness
    {
        public static List<Finding> Check(StudyFile f)
        {
            var l = new List<Finding>();
            Design d = f.Design;
            List<Case> cases = f.Included.ToList();
            int arms = d.Arms.Count;

            var lacking = new List<string>();
            foreach (Case c in cases)
            {
                var no = Enumerable.Range(0, arms).Where(a => c.Plan(a) == null).Select(a => d.Arms[a]).ToList();
                if (no.Count > 0) lacking.Add(c.Code + ": no plan for " + string.Join(", ", no));
            }
            Add(l, "pairs", "Every patient has a plan in every arm", "Patients without a plan in every arm", "They are left out of the paired tests that need the missing plan.", "Add the plan, or say in the paper why it is missing.", lacking, Weight.Check);

            List<Case> full = cases.Where(c => c.Plans.Count > 1).ToList();
            Add(l, "ct", "The plans of each patient use the same CT", "Plans on different CTs", "Part of the difference then comes from another anatomy, not from the arm.", "Use plans on the same CT, or make this the question of the study.",
                full.Where(c => c.Plans.Select(p => p.Ct).Distinct().Count() > 1).Select(c => c.Code), Weight.Check);

            var volumes = new List<string>();
            foreach (Case c in full)
                foreach (string s in c.Plans.SelectMany(p => p.Structures).Select(s => s.Name).Distinct())
                {
                    if (s == Names.Body) continue;
                    List<double> v = c.Plans.Select(p => p.Structure(s)).Where(x => x != null).Select(x => x.VolumeCc).ToList();
                    if (v.Count > 1 && v.Max() > 0 && 100 * (v.Max() - v.Min()) / v.Max() > d.Settings.VolumeDifferencePercent) volumes.Add(c.Code + " " + s + ": " + Txt.Num(v.Min()) + " to " + Txt.Num(v.Max()) + " cc");
                }
            Add(l, "volumes", "Each structure has the same volume in all arms", "The same structure has another volume", "Then it was drawn again or it is not the same structure, and the doses do not belong to the same tissue.", "Look at the structure table and at the contours of these patients.", volumes, Weight.Check);

            if (d.Differs != "Prescription")
                Add(l, "prescription", "Dose and fractions are the same in all arms", "Different dose or fractions", "Doses in Gy then differ already because of the prescription.", "Compare in percent of the prescribed dose, or leave these patients out.",
                    full.Where(c => c.Plans.Select(p => Txt.Num(p.PrescribedGy ?? -1) + "/" + p.Fractions).Distinct().Count() > 1).Select(c => c.Code + ": " + string.Join(" and ", c.Plans.Select(p => Txt.Num(p.PrescribedGy ?? double.NaN) + " Gy in " + (p.Fractions.HasValue ? p.Fractions.ToString() : "?")).Distinct())), Weight.Check);

            Coverage(f, l, cases);

            Different(l, full, d.Differs == "Algorithm", "algorithm", "dose calculation", p => (p.Algorithm + " " + p.AlgorithmVersion).Trim(), "Algorithms can differ by several percent in lung and near metal.");
            Different(l, full, d.Differs == "Algorithm", "grid", "dose grid", p => p.GridMm.HasValue ? Txt.Num(p.GridMm.Value) + " mm" : "", "A coarser grid smooths steep dose edges and changes D2% and small organs.");
            Different(l, full, d.Differs == "Algorithm", "heterogeneity", "correction for tissue density", p => p.Heterogeneity, "Without the correction, doses in and behind lung or bone are different.");

            Add(l, "valid", "All doses are valid", "Plans without a valid dose", "They give no dose values.", "Calculate the dose in Eclipse and collect again.", cases.SelectMany(c => c.Plans.Where(p => !p.DoseValid).Select(p => c.Code + " " + d.Arms[p.Arm])), Weight.Check);

            Add(l, "agree", "The values agree with Eclipse's own answers", "Values that differ from Eclipse's own answers", "While collecting, D98%, D95%, D50%, D2% and one volume of each structure were also asked from Eclipse directly. More than 0.1 Gy or 0.5 % difference should not happen.", "Compare these values by hand in Eclipse before you use them.",
                cases.SelectMany(c => c.Plans.Where(p => p.OffGy > 0.1 || p.OffPercent > 0.5).Select(p => c.Code + " " + d.Arms[p.Arm] + ": up to " + Txt.Num(p.OffGy ?? 0) + " Gy and " + Txt.Num(p.OffPercent ?? 0) + " %")), Weight.Check);
            Add(l, "read", "Everything could be read", "Eclipse did not give everything", "The values that need it are missing, with the reason in the table.", "Look at these plans in Eclipse.",
                cases.SelectMany(c => c.Plans.Where(p => p.Problems.Count > 0).Select(p => c.Code + " " + d.Arms[p.Arm] + ": " + string.Join("; ", p.Problems))), Weight.Note);

            double least = d.Settings.LeastCoverage;
            Add(l, "covered", "The dose grid covers all structures", "Structures that are partly outside the dose grid", "The curve is made only from the part inside, so mean dose and volumes in percent are wrong.", "Make the dose grid larger and calculate again, or do not use this structure.",
                cases.SelectMany(c => c.Plans.SelectMany(p => p.Structures.Where(s => s.Name != Names.Body && (s.Coverage < least || s.Sampling < least)).Select(s => c.Code + " " + d.Arms[p.Arm] + " " + s.Name + ": " + Txt.Num(100 * Math.Min(s.Coverage ?? 1, s.Sampling ?? 1), 1) + " %"))), Weight.Check);

            Add(l, "small", "No very small structures", "Very small structures (below " + Txt.Num(d.Settings.SmallVolumeCc) + " cc)", "Programs disagree by many percent about the volume and dose of such structures (Stanley 2021).", "Use Max or Mean, and say in the paper that the values are uncertain.",
                cases.SelectMany(c => c.Plans.SelectMany(p => p.Structures.Where(s => s.VolumeCc < d.Settings.SmallVolumeCc).Select(s => c.Code + " " + s.Name + ": " + Txt.Num(s.VolumeCc) + " cc"))).Distinct(), Weight.Note);

            bool apart = full.Any(c => c.Plans.Max(p => p.MonthsLater ?? 0) >= d.Settings.MonthsApart), mixed = full.Any(c => c.Plans.Select(p => p.Approved).Distinct().Count() > 1);
            bool planners = d.Differs != "Planner" && full.Any(c => c.Plans.Select(p => p.Planner).Where(x => !string.IsNullOrEmpty(x)).Distinct().Count() > 1);
            var why = new List<string>();
            if (apart) why.Add("in some patients the plans were made " + Txt.Num(d.Settings.MonthsApart) + " months or more apart");
            if (mixed) why.Add("in some patients only one of the plans is approved, so one arm may be clinical and the other made for the study");
            if (planners) why.Add("different people planned the arms");
            Add(l, "bias", "Nothing in the data points to a bias between the arms", "Were the arms planned under the same conditions?", "A new plan that is made with the old one in view, with more time or by another planner, is often better for that reason alone (RATING, questions 29 and 30).",
                string.IsNullOrWhiteSpace(d.Bias) ? "Write on the page Question who planned, when, and whether the other plan was known. It goes into the methods text." : "Your answer goes into the methods text: \"" + d.Bias + "\"", why, string.IsNullOrWhiteSpace(d.Bias) ? Weight.Check : Weight.Note);

            var sums = cases.SelectMany(c => c.Plans.Where(p => p.IsSum).Select(p => c.Code + " " + d.Arms[p.Arm]));
            Add(l, "sums", "No plan sums", "Plan sums", "The physical dose is added. Parts with different fractions have another effect than this sum says.", "Say in the paper that the doses are not corrected for the fractions.", sums, Weight.Note);
            return l.OrderByDescending(x => x.Weight).ToList();
        }

        /// <summary>The metric that tells whether the target is covered equally, for the target of each plan.</summary>
        private static void Coverage(StudyFile f, List<Finding> l, List<Case> cases)
        {
            Design d = f.Design;
            Metric d95 = Metric.Need("D95%[%]");
            var who = new List<string>();
            int seen = 0;
            for (int a = 0; a < d.Arms.Count; a++)
                for (int b = a + 1; b < d.Arms.Count; b++)
                {
                    var diff = new List<double>();
                    foreach (Case c in cases)
                    {
                        PlanRecord p = c.Plan(a), q = c.Plan(b);
                        if (p == null || q == null) continue;
                        string t = p.Structure(p.Target) != null ? p.Target : Names.Target;
                        Reading x = d95.Of(p, t), y = d95.Of(q, t);
                        if (x.Ok && y.Ok) diff.Add(y.Value - x.Value);
                    }
                    seen += diff.Count;
                    if (diff.Count == 0) continue;
                    double m = Stats.Mean(diff);
                    if (Math.Abs(m) > d.Settings.CoverageDifferencePercent) who.Add(d.Arms[b] + " against " + d.Arms[a] + ": D95% of the target is on average " + Txt.Num(Math.Abs(m), 1) + " % of the prescribed dose " + (m > 0 ? "higher" : "lower"));
                }
            if (seen == 0)
            {
                l.Add(new Finding { Id = "coverage", Weight = Weight.Check, Title = "It is not known whether the targets are covered equally", Why = "A plan that covers the target less spares the organs without being better.", Do = "Give the target of the plans the name " + Names.Target + " in the structure table." });
                return;
            }
            Add(l, "coverage", "The targets are covered equally in all arms", "The targets are not covered equally", "A plan that covers the target less spares the organs without being better. The organ doses are not directly comparable.", "Bring the plans to the same coverage in Eclipse, or show target and organs together and say so.", who, Weight.Check);
        }

        private static void Different(List<Finding> l, List<Case> cases, bool wanted, string id, string what, Func<PlanRecord, string> of, string why)
        {
            var who = cases.Where(c => c.Plans.Select(of).Where(x => !string.IsNullOrEmpty(x)).Distinct().Count() > 1).Select(c => c.Code + ": " + string.Join(" and ", c.Plans.Select(of).Where(x => !string.IsNullOrEmpty(x)).Distinct()));
            Add(l, id, "The " + what + " is the same in all arms", "The " + what + " differs between the arms", wanted ? "This is what the study compares." : why, wanted ? "Nothing." : "Calculate all plans in the same way, unless this is the question of the study.", who, wanted ? Weight.Note : Weight.Check);
        }

        private static void Add(List<Finding> l, string id, string good, string bad, string why, string todo, IEnumerable<string> who, Weight weight)
        {
            List<string> w = who.ToList();
            l.Add(w.Count == 0 ? new Finding { Id = id, Weight = Weight.Good, Title = good, Why = "", Do = "" } : new Finding { Id = id, Weight = weight, Title = bad, Why = why, Do = todo, Who = w });
        }
    }
}
