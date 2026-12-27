using System;
using System.Collections.Generic;
using System.Linq;
using PlanResearch.Core;
using VMS.TPS.Common.Model.API;
using VMS.TPS.Common.Model.Types;

namespace PlanResearch.Esapi
{
    /// <summary>Lists the plans of a patient. It only reads.</summary>
    public static class Finder
    {
        /// <summary>All plans and plan sums, with the object of Eclipse at the same place in the second list.</summary>
        public static List<Candidate> Plans(Patient patient, List<PlanningItem> items)
        {
            var l = new List<Candidate>();
            var sets = new Dictionary<string, List<KeyValuePair<string, string>>>();
            foreach (Course c in patient.Courses)
            {
                if (c == null) continue;
                foreach (PlanSetup p in c.PlanSetups) if (p != null) Add(l, items, sets, c, p);
                foreach (PlanSum p in c.PlanSums) if (p != null) Add(l, items, sets, c, p);
            }
            return l;
        }

        private static void Add(List<Candidate> l, List<PlanningItem> items, Dictionary<string, List<KeyValuePair<string, string>>> sets, Course course, PlanningItem item)
        {
            var plan = item as PlanSetup;
            if (plan is BrachyPlanSetup) return;
            var c = new Candidate { Course = course.Id ?? "", Plan = item.Id ?? "", IsSum = plan == null };
            c.Created = Try(() => item.CreationDateTime);
            if (plan != null)
            {
                c.DoseValid = Try(() => plan.IsDoseValid) && Try(() => plan.Dose != null);
                c.Approved = Reader.IsApproved(Try(() => plan.ApprovalStatus));
                c.Technique = Try(() => Reader.TechniqueOf(plan.Beams.Where(b => !b.IsSetupField).ToList())) ?? "Other";
                c.PrescribedGy = Try(() => Reader.Gy(plan.TotalDose));
                c.Fractions = Try(() => plan.NumberOfFractions);
            }
            else
            {
                List<PlanSetup> parts = Try(() => ((PlanSum)item).PlanSetups.ToList()) ?? new List<PlanSetup>();
                c.DoseValid = parts.Count > 0 && parts.All(p => Try(() => p.IsDoseValid)) && Try(() => item.Dose != null);
                c.Approved = parts.Count > 0 && parts.All(p => Reader.IsApproved(Try(() => p.ApprovalStatus)));
                List<double?> rx = parts.Select(p => Try(() => Reader.Gy(p.TotalDose))).ToList();
                List<int?> n = parts.Select(p => Try(() => p.NumberOfFractions)).ToList();
                if (rx.Count > 0 && rx.All(x => x.HasValue)) c.PrescribedGy = rx.Sum();
                if (n.Count > 0 && n.All(x => x.HasValue)) c.Fractions = n.Sum();
            }
            if (c.DoseValid)
            {
                StructureSet set = Try(() => item.StructureSet);
                if (set != null)
                {
                    string uid = Try(() => set.UID) ?? "";
                    List<KeyValuePair<string, string>> names;
                    if (uid.Length == 0 || !sets.TryGetValue(uid, out names))
                    {
                        names = Try(() => set.Structures.Where(s => !s.IsEmpty).Select(s => new KeyValuePair<string, string>(s.Id ?? "", s.DicomType ?? "")).ToList()) ?? new List<KeyValuePair<string, string>>();
                        if (uid.Length > 0) sets[uid] = names;
                    }
                    c.Structures = names;
                }
            }
            l.Add(c);
            items.Add(item);
        }

        private static T Try<T>(Func<T> read)
        {
            try { return read(); }
            catch (Exception) { return default(T); }
        }
    }
}
