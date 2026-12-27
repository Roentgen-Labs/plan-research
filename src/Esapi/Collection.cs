using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using PlanResearch.Core;
using VMS.TPS.Common.Model.API;

namespace PlanResearch.Esapi
{
    /// <summary>
    /// The work of the collector without its window: look for the plans of the patients, then copy the chosen ones into the coded study.
    /// One patient is open at a time and is always closed again.
    /// </summary>
    public sealed class Collection
    {
        private readonly Application app;
        private readonly Action<string, double> step;
        public readonly StudyFile Study;
        public readonly KeyFile Key;
        public readonly List<PatientEntry> Entries = new List<PatientEntry>();
        /// <summary>Clinic's name of a structure (as Names.Key) to the standard name. An empty text means: do not take it.</summary>
        public readonly Dictionary<string, string> StructureNames;
        /// <summary>IDs, names, plan names and users that were seen. They must not get into the study file.</summary>
        public readonly HashSet<string> Secrets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>What Eclipse said, for the screen only.</summary>
        public readonly List<string> Said = new List<string>();
        /// <summary>Called after each patient, so that a crash costs one patient at most.</summary>
        public Action AfterPatient = () => { };

        public Collection(Application app, StudyFile study, KeyFile key, Dictionary<string, string> names, Action<string, double> step)
        {
            this.app = app;
            this.step = step ?? ((t, x) => { });
            Study = study;
            Key = key;
            StructureNames = names ?? new Dictionary<string, string>();
            foreach (KeyEntry e in key.Patients) Secrets.Add(e.PatientId);
            foreach (KeyPerson p in key.Planners) Secrets.Add(p.User);
            try { Study.EclipseVersion = Regex.Match(app.ScriptEnvironment.VersionInfo ?? "", "[0-9]+\\.[0-9]+(\\.[0-9]+)?").Value; }
            catch (Exception) { Study.EclipseVersion = ""; }
        }

        /// <summary>Opens each patient and lists the plans. Patients who are in the study already are not taken again.</summary>
        public void Look(IList<string> ids, IList<ArmRule> rules)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                step("Patient " + (i + 1) + " of " + ids.Count + ": looking for plans", (double)i / ids.Count);
                string id = ids[i];
                Secrets.Add(id);
                if (Entries.Any(x => Same(x.Id, id))) continue;
                var e = new PatientEntry { Id = id };
                Entries.Add(e);
                if (Key.Patients.Any(k => Same(k.PatientId, id))) { e.Problem = "is in the study already"; continue; }
                With(e, p => e.Candidates = Finder.Plans(p, new List<PlanningItem>()));
                foreach (Candidate c in e.Candidates) { Secrets.Add(c.Course); Secrets.Add(c.Plan); }
                ArmRule.Propose(e, rules);
                if (e.Problem.Length == 0 && e.Candidates.Count == 0) e.Problem = "has no plan";
            }
            step("", 1);
        }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        private void With(PatientEntry e, Action<Patient> work)
        {
            Patient p = null;
            try
            {
                p = app.OpenPatientById(e.Id);
                if (p == null) { e.Problem = "was not found in Eclipse"; return; }
                foreach (string n in new[] { p.LastName, p.FirstName, p.Id }) if (!string.IsNullOrWhiteSpace(n)) Secrets.Add(n);
                work(p);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception x) { e.Problem = "could not be read"; Said.Add(x.Message); }
            finally { try { app.ClosePatient(); } catch (Exception x) { Said.Add(x.Message); } }
        }

        /// <summary>The structure names of all chosen plans that are not matched yet, with the number of patients that have them.</summary>
        public List<KeyValuePair<string, int>> OpenNames() { return Count(true); }

        /// <summary>All structure names of all chosen plans.</summary>
        public List<KeyValuePair<string, int>> AllNames() { return Count(false); }

        private List<KeyValuePair<string, int>> Count(bool open)
        {
            return Entries.Where(e => e.LeftOut.Length == 0).SelectMany(e => Enumerable.Range(0, e.Chosen.Length).Select(e.Of).Where(c => c != null).SelectMany(c => c.Structures)
                    .Where(s => s.Value != "EXTERNAL" && s.Value != "SUPPORT" && (!open || Names.Propose(s.Key, s.Value, StructureNames) == null)).Select(s => s.Key).Distinct(StringComparer.OrdinalIgnoreCase))
                .GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Copies the chosen plans. The codes are given in a random order, so that they do not follow the order of the hospital's list.</summary>
        public void Collect(Random random)
        {
            List<PatientEntry> l = Entries.Where(e => e.Problem.Length == 0 && (e.LeftOut.Length > 0 || e.Chosen.Any(c => c >= 0))).OrderBy(e => random.Next()).ToList();
            for (int i = 0; i < l.Count; i++)
            {
                PatientEntry e = l[i];
                step("Patient " + (i + 1) + " of " + l.Count + ": reading dose and structures", (double)i / l.Count);
                var c = new Case { Code = NextCode(), LeftOut = e.LeftOut };
                if (e.LeftOut.Length == 0)
                {
                    With(e, p => c.Plans = Copy(p, e));
                    if (e.Problem.Length > 0) continue;                                      // named on the screen, not in the study
                }
                Study.Cases.Add(c);
                Key.Patients.Add(new KeyEntry { Code = c.Code, PatientId = e.Id, Plans = Enumerable.Range(0, e.Chosen.Length).Select(a => e.Of(a) == null ? "" : e.Of(a).Label).ToList() });
                Study.Cases.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
                AfterPatient();
            }
            step("", 1);
        }

        private List<PlanRecord> Copy(Patient p, PatientEntry e)
        {
            var items = new List<PlanningItem>();
            List<Candidate> now = Finder.Plans(p, items);
            var plans = new List<PlanningItem>();
            var arms = new List<int>();
            for (int a = 0; a < e.Chosen.Length; a++)
            {
                Candidate want = e.Of(a);
                if (want == null) continue;
                int at = now.FindIndex(c => c.Course == want.Course && c.Plan == want.Plan && c.IsSum == want.IsSum);
                if (at < 0) throw new InvalidOperationException("A chosen plan is no longer there.");
                plans.Add(items[at]);
                arms.Add(a);
            }
            return new Reader(StandardName, Planner, Said.Add).Read(plans, arms);
        }

        private string StandardName(string id, string type)
        {
            string n = Names.Propose(id, type, StructureNames);
            return string.IsNullOrEmpty(n) ? null : n;
        }

        private string Planner(string user)
        {
            if (string.IsNullOrWhiteSpace(user)) return "";
            Secrets.Add(user);
            Secrets.Add(user.Substring(user.LastIndexOf('\\') + 1));
            KeyPerson p = Key.Planners.FirstOrDefault(x => Same(x.User, user));
            if (p == null) Key.Planners.Add(p = new KeyPerson { Code = "U" + (Key.Planners.Count + 1), User = user });
            return p.Code;
        }

        private string NextCode()
        {
            int n = Study.Cases.Select(c => c.Code).Concat(Key.Patients.Select(k => k.Code)).Select(c => { int v; return int.TryParse(c.Substring(1), out v) ? v : 0; }).DefaultIfEmpty(0).Max();
            return "P" + (n + 1).ToString("000", Txt.Inv);
        }

        // ------------------------------------------------------------ for a message to the maker of the tool

        /// <summary>
        /// Did it work here? Only fixed sentences with yes or no: no names, no counts, no dose values, no versions. Two hospitals where everything works get the
        /// same text, letter by letter. It is only shown on the screen.
        /// </summary>
        public string TestReport()
        {
            List<PlanRecord> p = Study.Cases.SelectMany(c => c.Plans).ToList();
            var l = new List<string> { ToolInfo.Name + " " + ToolInfo.Version + ", test report without data of patients or of the hospital" };
            Action<string, bool> say = (what, ok) => l.Add((ok ? "yes  " : "NO   ") + what);
            say("At least one patient was collected", Study.Cases.Any(c => c.Plans.Count > 0));
            say("Every patient that was chosen could be read", !Entries.Any(e => e.Problem == "could not be read"));
            say("All doses are valid", p.All(x => x.DoseValid));
            say("Every plan has a prescription", p.All(x => x.PrescribedGy > 0));
            say("Every plan has structures with dose curves", p.All(x => x.Structures.Count > 0 && x.Structures.All(Dvh.Usable)));
            say("Every plan has a body", p.All(x => x.Structure(Names.Body) != null));
            say("Our doses agree with Eclipse within 0.1 Gy", p.All(x => !(x.OffGy > 0.1)) && p.Any(x => x.OffGy.HasValue));
            say("Our volumes agree with Eclipse within 0.5 %", p.All(x => !(x.OffPercent > 0.5)) && p.Any(x => x.OffPercent.HasValue));
            say("The edge of the dose grid could be read", p.All(x => x.EdgeGy.HasValue));
            say("The highest dose was given in Gy or could be converted", p.All(x => x.MaxGy.HasValue));
            say("The calculation model is known", p.All(x => x.Algorithm.Length > 0 && x.Algorithm != "Other"));
            say("The setting for density correction was found", p.All(x => x.IsSum || x.Heterogeneity.Length > 0));
            say("The MU are known", p.All(x => x.IsSum || x.Mu > 0));
            say("The complexity could be calculated", p.All(x => x.IsSum || x.Technique == "Electrons" || x.Complexity != null && x.Complexity.Missing == null));
            foreach (string t in Told.All) if (p.Any(x => x.Problems.Contains(t))) l.Add("NO   Problem while reading: " + t);
            return string.Join("\r\n", l);
        }
    }
}
