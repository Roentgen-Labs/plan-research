using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Core
{
    /// <summary>
    /// Starter sets of endpoints. They are common values from the literature on plan comparisons, not a protocol; the user checks them. Limits are
    /// left empty on purpose: they come from the protocol of the study.
    /// </summary>
    public static class Presets
    {
        private const string Target = "PTV_High D95%[%] higher|PTV_High D2%[%] lower|PTV_High HI lower|PTV_High CI higher|PTV_High GI lower|", Plan = "MU lower|MCS";

        private static readonly Dictionary<string, string> Sets = new Dictionary<string, string>
        {
            { "Head and neck", "Parotid_L Mean[Gy] lower|" + Target + "Parotid_R Mean[Gy] lower|SpinalCord D0.1cc[Gy] lower|Brainstem D0.1cc[Gy] lower|Cavity_Oral Mean[Gy] lower|Larynx Mean[Gy] lower|" + Plan },
            { "Breast", "Heart Mean[Gy] lower|" + Target + "Lung_L V20Gy[%] lower|Lung_L V5Gy[%] lower|A_LAD Mean[Gy] lower|Breast_R Mean[Gy] lower|" + Plan },
            { "Lung", "Lungs-GTV V20Gy[%] lower|" + Target + "Lungs-GTV Mean[Gy] lower|Lungs-GTV V5Gy[%] lower|Heart Mean[Gy] lower|SpinalCord D0.1cc[Gy] lower|Esophagus Mean[Gy] lower|" + Plan },
            { "Prostate", "Rectum V70Gy[%] lower|" + Target + "Rectum V50Gy[%] lower|Rectum Mean[Gy] lower|Bladder V65Gy[%] lower|Bladder Mean[Gy] lower|Femur_Head_L D2%[Gy] lower|Femur_Head_R D2%[Gy] lower|" + Plan },
            { "Cervix", "Bag_Bowel V45Gy[cc] lower|" + Target + "Rectum V40Gy[%] lower|Bladder V45Gy[%] lower|BoneMarrow V20Gy[%] lower|BoneMarrow V10Gy[%] lower|Femur_Head_L D2%[Gy] lower|Femur_Head_R D2%[Gy] lower|" + Plan }
        };

        public static IEnumerable<string> Sites { get { return Sets.Keys; } }

        public static Design Of(string site)
        {
            var d = new Design();
            d.Endpoints = Endpoints(string.Join("\n", Sets[site].Split('|')), new List<string>());
            return d;
        }

        /// <summary>One endpoint in each line: structure, value, "lower" or "higher", and the relevant difference, for example "Heart Mean[Gy] lower 1.5".</summary>
        public static List<Endpoint> Endpoints(string text, List<string> errors)
        {
            var l = new List<Endpoint>();
            foreach (string line in Lines(text))
            {
                List<string> w = line.Split(new[] { ' ', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                var e = new Endpoint();
                double x;
                if (w.Count > 1 && Txt.Try(w[w.Count - 1], out x))
                {
                    if (x <= 0) { errors.Add("\"" + line + "\": the relevant difference must be above 0."); continue; }
                    e.Relevant = x;
                    w.RemoveAt(w.Count - 1);
                }
                string last = w.Count > 1 ? w[w.Count - 1].ToLowerInvariant() : "";
                if (last == "lower" || last == "higher") { e.Better = last; w.RemoveAt(w.Count - 1); }
                string why;
                Metric m = Metric.Parse(w[w.Count - 1], out why);
                if (m == null) { errors.Add(why); continue; }
                w.RemoveAt(w.Count - 1);
                e.Metric = m.Text;
                e.Structure = string.Join("_", w);
                if (m.OfPlan != (e.Structure.Length == 0)) { errors.Add("\"" + line + "\": " + (m.OfPlan ? m.Text + " belongs to the whole plan, so no structure stands before it." : "the name of the structure is missing.")); continue; }
                if (!m.OfPlan && !Names.Allowed(e.Structure)) { errors.Add("\"" + e.Structure + "\" is no name of a structure: letters, digits, _ + and - only."); continue; }
                if (l.Any(e.Same)) { errors.Add("\"" + e.Label + "\" stands there twice."); continue; }
                l.Add(e);
            }
            return l;
        }

        public static string Write(IEnumerable<Endpoint> l)
        {
            return string.Join("\r\n", l.Select(e => (e.Label + " " + e.Better).Trim() + (e.Relevant.HasValue ? " " + e.Relevant.Value.ToString("R", Txt.Inv) : "")));
        }

        /// <summary>One limit in each line, for example "SpinalCord D0.1cc[Gy] &lt;= 45 major 50" or "PTV_High D95%[%] &gt;= 95 major 90".</summary>
        public static List<Limit> Limits(string text, List<string> errors)
        {
            var l = new List<Limit>();
            foreach (string line in Lines(text))
            {
                string[] w = line.Replace("<=", " <= ").Replace(">=", " >= ").Split(new[] { ' ', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries);
                double goal, major = 0;
                bool withMajor = w.Length == 6 && w[4].ToLowerInvariant() == "major";
                if (!(w.Length == 4 || withMajor) || w[2] != "<=" && w[2] != ">=" || !Txt.Try(w[3], out goal) || withMajor && !Txt.Try(w[5], out major)) { errors.Add("\"" + line + "\" cannot be read. Example: SpinalCord D0.1cc[Gy] <= 45 major 50"); continue; }
                string why;
                Metric m = Metric.Parse(w[1], out why);
                if (m == null) { errors.Add(why); continue; }
                if (m.OfPlan || !Names.Allowed(w[0])) { errors.Add("\"" + line + "\": a limit needs a structure and one of its values."); continue; }
                bool upper = w[2] == "<=";
                if (withMajor && (upper ? major < goal : major > goal)) { errors.Add("\"" + line + "\": the border of a major deviation must lie beyond the limit."); continue; }
                l.Add(new Limit { Structure = w[0], Metric = m.Text, Upper = upper, Goal = goal, Major = withMajor ? major : (double?)null });
            }
            return l;
        }

        public static string Write(IEnumerable<Limit> l)
        {
            return string.Join("\r\n", l.Select(x => x.Structure + " " + x.Metric + (x.Upper ? " <= " : " >= ") + x.Goal.ToString("R", Txt.Inv) + (x.Major.HasValue ? " major " + x.Major.Value.ToString("R", Txt.Inv) : "")));
        }

        private static IEnumerable<string> Lines(string s) { return (s ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0 && x[0] != '#'); }
    }
}
