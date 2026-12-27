using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Samples
{
    using Core;

    /// <summary>All pictures of a study, for the export and for looking at them.</summary>
    public static class Gallery
    {
        public static List<Figure> All(StudyFile f, Results r)
        {
            var l = new List<Figure>();
            if (f.Design.Arms.Count > 1) for (int i = 0; i < f.Design.Arms.Count * (f.Design.Arms.Count - 1) / 2; i++) l.Add(Charts.Overview(f, r, i));
            foreach (EndpointResult e in r.Endpoints.Where(e => e.Error == null)) foreach (PairResult p in e.Pairs) if (e.Primary || e.Pairs.Count == 1) l.Add(Charts.Patients(f, e, p));
            foreach (string s in Structures(f)) l.Add(Charts.Band(f, s, false));
            if (r.Limits.Count > 0) l.Add(Charts.Limits(f, r));
            return l;
        }

        /// <summary>Structures that have curves, those of the endpoints first.</summary>
        public static List<string> Structures(StudyFile f)
        {
            var have = f.Included.SelectMany(c => c.Plans).SelectMany(p => p.Structures).Where(Dvh.Usable).Select(s => s.Name).Distinct().ToList();
            return f.Design.Endpoints.Select(e => e.Structure).Where(have.Contains).Concat(have.Where(h => h != Names.Body).OrderBy(x => x)).Distinct().ToList();
        }
    }
}
