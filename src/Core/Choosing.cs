using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Core
{
    /// <summary>A plan that Eclipse has for a patient. With its real names, so it is never saved in the study file.</summary>
    public sealed class Candidate
    {
        public string Course, Plan;
        public bool IsSum, Approved, DoseValid;
        public string Technique = "";
        public DateTime? Created;
        public double? PrescribedGy;
        public int? Fractions;
        /// <summary>Name and DICOM type of each structure that is not empty.</summary>
        public List<KeyValuePair<string, string>> Structures = new List<KeyValuePair<string, string>>();

        public string Label { get { return Course + " / " + Plan; } }
        public string Words
        {
            get
            {
                var w = new List<string> { IsSum ? "plan sum" : Technique, PrescribedGy.HasValue ? Txt.Num(PrescribedGy.Value) + " Gy in " + (Fractions.HasValue ? Fractions.ToString() : "?") : "no prescription", Approved ? "approved" : "not approved", DoseValid ? "" : "NO VALID DOSE" };
                if (Created.HasValue) w.Add(Created.Value.ToString("yyyy-MM-dd", Txt.Inv));
                return string.Join(", ", w.Where(x => x.Length > 0));
            }
        }
    }

    public sealed class PatientEntry
    {
        public string Id;
        public List<Candidate> Candidates = new List<Candidate>();
        /// <summary>For each arm the number of the candidate, or -1.</summary>
        public int[] Chosen = new int[0];
        public string LeftOut = "", Problem = "";

        public Candidate Of(int arm) { return arm < Chosen.Length && Chosen[arm] >= 0 ? Candidates[Chosen[arm]] : null; }
        public bool Complete { get { return Chosen.Length > 0 && Chosen.All(c => c >= 0); } }
    }

    /// <summary>How the plan of an arm is recognised. It only proposes: with none or several fitting plans, the user chooses.</summary>
    public sealed class ArmRule
    {
        /// <summary>Words in the name of course or plan, separated by commas; one is enough. A word with a minus in front must not be there.</summary>
        public string Contains = "";
        /// <summary>Empty, or a technique from the list.</summary>
        public string Technique = "";
        public bool OnlyApproved;

        public bool Fits(Candidate c)
        {
            if (!c.DoseValid || OnlyApproved && !c.Approved) return false;
            if (Technique.Length > 0 && (c.IsSum ? "Plan sum" : c.Technique) != Technique) return false;
            string[] w = Contains.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray(), no = w.Where(x => x[0] == '-' && x.Length > 1).Select(x => x.Substring(1)).ToArray(), yes = w.Where(x => x[0] != '-').ToArray();
            Func<string, bool> has = x => (c.Course + " " + c.Plan).IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0;
            return !no.Any(has) && (yes.Length == 0 || yes.Any(has));
        }

        public static void Propose(PatientEntry e, IList<ArmRule> rules)
        {
            var fits = rules.Select(r => Enumerable.Range(0, e.Candidates.Count).Where(i => r.Fits(e.Candidates[i])).ToList()).ToList();
            e.Chosen = fits.Select(f => f.Count == 1 ? f[0] : -1).ToArray();
            // One plan cannot stand for two arms. Then no rule is clear enough, and both stay open.
            for (int a = 0; a < e.Chosen.Length; a++)
                for (int b = a + 1; b < e.Chosen.Length; b++)
                    if (e.Chosen[a] >= 0 && e.Chosen[a] == e.Chosen[b]) e.Chosen[a] = e.Chosen[b] = -1;
        }

        /// <summary>One or several patient IDs, one in each line or separated by comma, semicolon or tab. Double ones count once.</summary>
        public static List<string> Ids(string text) { return (text ?? "").Split('\n', '\r', ',', ';', '\t').Select(x => x.Trim().Trim('"')).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); }
    }
}
