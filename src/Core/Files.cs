using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PlanResearch.Core
{
    /// <summary>Reads and writes the files of the tool. All writing of the programs goes through Safely.</summary>
    public static class Files
    {
        public const string StudyEnd = ".study.json", KeyEnd = ".key.json";

        public static StudyFile Study(string path)
        {
            StudyFile f = Json.Read<StudyFile>(File.ReadAllText(path, Encoding.UTF8));
            if (f == null || f.Tool != ToolInfo.Name || f.Design == null || f.Cases == null) throw new JsonException("This is not a study file of " + ToolInfo.Name + ".");
            foreach (Case c in f.Cases)
                foreach (PlanRecord p in c.Plans)
                    if (p.Arm < 0 || p.Arm >= f.Design.Arms.Count) throw new JsonException(c.Code + " has a plan for an arm that the study does not have.");
            if (f.Cases.GroupBy(c => c.Code).Any(g => g.Count() > 1)) throw new JsonException("Two patients have the same code.");
            return f;
        }

        public static KeyFile Key(string path) { return Json.Read<KeyFile>(File.ReadAllText(path, Encoding.UTF8)); }

        /// <summary>Writes the study only when the guard finds nothing that names anybody.</summary>
        public static void Save(string path, StudyFile f, IEnumerable<string> secrets)
        {
            List<string> bad = Guard.Problems(f, secrets);
            if (bad.Count > 0) throw new InvalidOperationException("The study file was not written, because it could name somebody:\n" + string.Join("\n", bad));
            Safely(path, Encoding.UTF8.GetBytes(Json.Write(f)));
        }

        public static void Save(string path, KeyFile k) { Safely(path, Encoding.UTF8.GetBytes(Json.Write(k))); }

        /// <summary>First a new file, then the exchange: a power cut leaves the old file whole.</summary>
        public static void Safely(string path, byte[] content)
        {
            string fresh = path + ".new";
            File.WriteAllBytes(fresh, content);
            if (File.Exists(path)) File.Replace(fresh, path, null); else File.Move(fresh, path);
        }

        public static bool SameFolder(string a, string b) { return string.Equals(Path.GetDirectoryName(Path.GetFullPath(a)), Path.GetDirectoryName(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase); }
    }

    /// <summary>
    /// The last look before a study file is written. Texts from Eclipse are allowed only in the exact forms below; everything the user typed is searched
    /// for the IDs, names, plan names and users that were seen while collecting.
    /// </summary>
    public static class Guard
    {
        public static readonly string[] Techniques = { "VMAT", "IMRT", "3D-CRT", "Conformal arc", "Electrons", "Mixed", "Plan sum", "Other", "" }, Algorithms = { "AAA", "AcurosXB", "eMC", "PBC", "Other", "" };

        public static List<string> Problems(StudyFile f, IEnumerable<string> secrets)
        {
            var bad = new List<string>();
            Action<string, string, string> form = (where, text, pattern) => { if (!Regex.IsMatch(text ?? "", "^(?:" + pattern + ")$")) bad.Add(where + " has a text that is not allowed there."); };
            foreach (Case c in f.Cases)
            {
                form("The code of a patient", c.Code, "P[0-9]{3,5}");
                foreach (PlanRecord p in c.Plans)
                {
                    string at = c.Code + ": ";
                    if (!Techniques.Contains(p.Technique)) bad.Add(at + "the technique is not in the list.");
                    if (!Algorithms.Contains(p.Algorithm)) bad.Add(at + "the algorithm is not in the list.");
                    form(at + "the version of the algorithm", p.AlgorithmVersion, "[0-9.]{0,12}");
                    form(at + "the correction for density", p.Heterogeneity, "on|off|");
                    form(at + "the CT", p.Ct, "[A-Z]?");
                    form(at + "the structure set", p.StructureSet, "[A-Z]?");
                    form(at + "the planner", p.Planner, "(U[0-9]{1,4})?");
                    foreach (string e in p.Energies) form(at + "an energy", e, "[0-9]{1,3}(X|E)(-FFF)?|other");
                    if (p.Target.Length > 0 && !Names.Allowed(p.Target)) bad.Add(at + "the name of the target is not allowed.");
                    foreach (StructureRecord s in p.Structures) if (!Names.Allowed(s.Name)) bad.Add(at + "the name of a structure is not allowed.");
                    foreach (string x in p.Problems) if (!Told.All.Contains(x)) bad.Add(at + "a problem is not in the words of the tool.");
                    if (p.Complexity != null && p.Complexity.Missing != null && p.Complexity.Missing.Any(char.IsDigit)) bad.Add(at + "the complexity has a text that is not allowed.");
                }
            }
            form("The version of Eclipse", f.EclipseVersion, "[0-9.]{0,16}");

            // What the user typed, and the standard names he made up.
            Design d = f.Design;
            var typed = new List<KeyValuePair<string, string>>();
            Action<string, string> add = (where, text) => { if (!string.IsNullOrEmpty(text)) typed.Add(new KeyValuePair<string, string>(where, text)); };
            add("The title", d.Title); add("The ethics text", d.Ethics); add("The criteria", d.Criteria); add("The machine", d.Machine); add("The text about bias", d.Bias);
            foreach (string a in d.Arms) add("The name of an arm", a);
            foreach (string x in d.Changes) add("A note about a change", x);
            foreach (Endpoint e in d.Endpoints) add("An endpoint", e.Structure);
            foreach (Limit l in d.Limits) add("A limit", l.Structure);
            foreach (Case c in f.Cases) add("The reason why " + c.Code + " is left out", c.LeftOut);
            foreach (string n in f.Cases.SelectMany(c => c.Plans).SelectMany(p => p.Structures).Select(s => s.Name).Distinct()) add("The structure name " + n, n);
            List<string> look = (secrets ?? new string[0]).Where(s => s != null && s.Trim().Length >= 3).Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var t in typed)
                foreach (string s in look)
                    if (Regex.IsMatch(t.Value, "(?<![\\p{L}\\p{N}])" + Regex.Escape(s) + "(?![\\p{L}\\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) { bad.Add(t.Key + " contains the ID or the name of a patient or of a user."); break; }
            return bad.Distinct().ToList();
        }
    }

    /// <summary>All sentences about reading problems that may stand in a study file. Eclipse's own messages stay on the screen, since they can hold names.</summary>
    public static class Told
    {
        public const string NoCurve = "a dose curve was not given", Prescription = "the prescription was not given", Fields = "the fields could not be read", Dose = "the dose grid could not be read",
            Calculation = "the calculation model was not given", Structures = "the structures could not be read", SumParts = "the plan sum subtracts or weights a part, so it has no simple prescription", Twice = "two structures have the same standard name, the first one was taken", Unit = "the unit of the dose is not known", Other = "a value was not given";
        public static readonly string[] All = { NoCurve, Prescription, Fields, Dose, Calculation, Structures, SumParts, Twice, Unit, Other };
    }
}
