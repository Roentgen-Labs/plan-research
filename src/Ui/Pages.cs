using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PlanResearch.Core;

namespace PlanResearch.Ui
{
    /// <summary>Parts that the study program and the script inside Eclipse share.</summary>
    internal static class Pages
    {
        /// <summary>The fairness findings: first what needs a look, then the good ones in one card.</summary>
        public static UIElement Fair(List<Finding> l)
        {
            var c = new StackPanel();
            foreach (Finding f in l.Where(x => x.Weight != Weight.Good))
            {
                bool check = f.Weight == Weight.Check;
                var s = new StackPanel();
                s.Children.Add(Kit.Row(Badge(check ? "Look at this" : "Note", check ? 0xFDF0D5 : 0xE9ECF0, check ? 0x7A4B00 : 0x3A424E), Kit.At(Kit.Text(f.Title, 14, true), 10)));
                if (f.Why.Length > 0) s.Children.Add(Kit.At(Kit.Text(f.Why, 12.5), 0, 7));
                if (f.Do.Length > 0) s.Children.Add(Kit.At(Kit.Text("What to do: " + f.Do, 12.5, true), 0, 4));
                string who = string.Join("\n", f.Who.Take(8)) + (f.Who.Count > 8 ? "\nand " + (f.Who.Count - 8) + " more (all are in the Excel file)" : "");
                if (who.Length > 0) s.Children.Add(Kit.At(Kit.Text(who, 12, false, Kit.Muted), 0, 6));
                c.Children.Add(Kit.Card(s, check ? 0xE8A317 : 0x9AA3AF));
            }
            List<Finding> good = l.Where(x => x.Weight == Weight.Good).ToList();
            if (good.Count > 0) c.Children.Add(Kit.Card(Kit.Column(new UIElement[] { Kit.Text("In order", 14, true, null, 4) }.Concat(good.Select(g => (UIElement)Kit.At(Kit.Text("\u2713  " + g.Title, 12.5), 0, 2))).ToArray()), 0x2E8B57));
            return c;
        }

        public static Border Badge(string text, int paper, int ink)
        {
            return new Border { Background = Kit.Of(paper), CornerRadius = new CornerRadius(3), Padding = new Thickness(7, 2, 7, 2), VerticalAlignment = VerticalAlignment.Center, Child = Kit.Text(text, 11.5, true, Kit.Of(ink)) };
        }

        /// <summary>One patient: curves of all arms, the values beside each other, and limits.</summary>
        public static UIElement Patient(StudyFile f, Case c, List<string> structures, HashSet<string> shown, Action again)
        {
            var page = new StackPanel();
            var pick = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (string s in structures)
            {
                string name = s;
                CheckBox b = Kit.Tick(name, shown.Contains(name), on => { if (on) shown.Add(name); else shown.Remove(name); again(); });
                b.Margin = new Thickness(0, 2, 14, 2);
                b.IsEnabled = shown.Contains(name) || shown.Count < Charts.Organs.Length;
                pick.Children.Add(b);
            }
            page.Children.Add(pick);
            page.Children.Add(Framed(new FigureView(Charts.Patient(f, c, structures.Where(shown.Contains).ToList()))));

            List<PlanRecord> plans = c.Plans.OrderBy(p => p.Arm).ToList();
            bool two = plans.Count == 2;
            var rows = new List<string[]> { new[] { "Value" }.Concat(plans.Select(p => f.Design.Arms[p.Arm])).Concat(two ? new[] { "Difference" } : new string[0]).ToArray() };
            foreach (Endpoint e in f.Design.Endpoints)
            {
                string why;
                Metric m = Metric.Parse(e.Metric, out why);
                if (m == null) continue;
                List<Reading> v = plans.Select(p => m.Of(p, e.Structure)).ToList();
                rows.Add(new[] { e.Label }.Concat(v.Select(x => x.Ok ? Txt.Fix(x.Value, m.Digits) : x.Missing)).Concat(two ? new[] { v[0].Ok && v[1].Ok ? Charts.Signed(v[1].Value - v[0].Value, m.Digits) + " " + m.Unit : "-" } : new string[0]).ToArray());
            }
            if (rows.Count > 1) page.Children.Add(Kit.Card(Kit.Table(rows, new[] { 2.2 }.Concat(rows[0].Skip(1).Select(x => 1.4)).ToArray()), 0x257DE0));

            if (f.Design.Limits.Count > 0)
            {
                var l = new List<string[]> { new[] { "Limit" }.Concat(plans.Select(p => f.Design.Arms[p.Arm])).ToArray() };
                foreach (Limit x in f.Design.Limits)
                {
                    string why;
                    Metric m = Metric.Parse(x.Metric, out why);
                    if (m == null) continue;
                    l.Add(new[] { x.Label }.Concat(plans.Select(p => { Reading r = m.Of(p, x.Structure); return !r.Ok ? r.Missing : Txt.Fix(r.Value, m.Digits) + (x.Judge(r.Value) == 0 ? "  \u2713 met" : x.Judge(r.Value) == 1 ? "  ! minor deviation" : "  \u2717 major deviation"); })).ToArray());
                }
                page.Children.Add(Kit.Card(Kit.Table(l, new[] { 2.2 }.Concat(l[0].Skip(1).Select(x => 1.4)).ToArray()), 0x257DE0));
            }
            var t = new List<string[]> { new[] { "Plan" }.Concat(plans.Select(p => f.Design.Arms[p.Arm])).ToArray() };
            Action<string, Func<PlanRecord, string>> add = (n, g) => t.Add(new[] { n }.Concat(plans.Select(g)).ToArray());
            add("Prescription", p => p.PrescribedGy.HasValue ? Txt.Num(p.PrescribedGy.Value) + " Gy in " + p.Fractions : "not known");
            add("Technique", p => p.Technique + ", " + string.Join(" ", p.Energies) + ", " + p.Fields + " fields");
            add("Dose calculation", p => p.Algorithm + " " + p.AlgorithmVersion + (p.GridMm.HasValue ? ", grid " + Txt.Num(p.GridMm.Value) + " mm" : ""));
            if (plans.Any(p => p.Problems.Count > 0)) add("Not read", p => string.Join("; ", p.Problems));
            page.Children.Add(Kit.Card(Kit.Table(t, new[] { 2.2 }.Concat(t[0].Skip(1).Select(x => 1.4)).ToArray()), 0x9AA3AF));
            return page;
        }

        public static Border Framed(FigureView v)
        {
            return new Border { Background = Brushes.White, BorderBrush = Kit.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(6), Margin = new Thickness(0, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Left, Child = new Viewbox { Child = v, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly } };
        }
    }
}
