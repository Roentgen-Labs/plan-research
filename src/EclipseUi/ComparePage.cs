using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PlanResearch.Core;
using PlanResearch.Esapi;
using PlanResearch.Samples;
using PlanResearch.Ui;
using VMS.TPS.Common.Model.API;

namespace PlanResearch.EclipseUi
{
    /// <summary>What was chosen for a patient, so that it is still there when the patient is opened again.</summary>
    internal sealed class PlanChoice
    {
        public bool Made;
        public int First = -1, Second = -1;
        public string Site = "Lung";
    }

    /// <summary>One plan, or two beside each other, of the patient that is open. It saves nothing.</summary>
    internal sealed class ComparePage : ContentControl
    {
        private readonly List<PlanningItem> items = new List<PlanningItem>();
        private readonly List<Candidate> plans;
        private readonly PlanChoice choice;
        private readonly string one, two;
        private string problem = "";
        private StudyFile study;
        private HashSet<string> shown;

        /// <param name="open">The plan on the screen of Eclipse, or null when there is none.</param>
        public ComparePage(Patient patient, PlanningItem open, PlanChoice choice, string one, string two)
        {
            this.choice = choice;
            this.one = one;
            this.two = two;
            Focusable = false;
            plans = Finder.Plans(patient, items);
            if (!choice.Made)
            {
                List<int> valid = Enumerable.Range(0, plans.Count).Where(i => plans[i].DoseValid).ToList();
                if (open != null)
                {
                    string course = open.Course == null ? "" : open.Course.Id ?? "";
                    choice.First = plans.FindIndex(p => p.Plan == open.Id && p.IsSum == open is PlanSum && (course.Length == 0 || p.Course == course));
                }
                else if (valid.Count > 0) choice.First = valid[0];
                // Between several others the person decides.
                List<int> other = valid.Where(i => i != choice.First).ToList();
                if (other.Count == 1) choice.Second = other[0];
                choice.Made = true;
            }
            Compare();
        }

        private void Compare()
        {
            study = null;
            problem = "";
            bool pair = choice.Second >= 0 && choice.Second != choice.First;
            if (choice.First >= 0 && plans[choice.First].DoseValid && (!pair || plans[choice.Second].DoseValid))
            {
                var said = new List<string>();
                Design d = Presets.Of(choice.Site);
                d.Arms = new List<string> { one, two };
                d.HandPicked = true;
                var c = new Case { Code = "This patient", Plans = new Reader((id, type) => NameOf(id, type), null, said.Add).Read(pair ? new[] { items[choice.First], items[choice.Second] } : new[] { items[choice.First] }, pair ? new[] { 0, 1 } : new[] { 0 }) };
                // Only values of structures that this patient has; and all others with their mean and highest dose.
                var have = new HashSet<string>(c.Plans.SelectMany(p => p.Structures).Select(s => s.Name));
                d.Endpoints = d.Endpoints.Where(e => e.Structure.Length == 0 || have.Contains(e.Structure)).ToList();
                foreach (string s in have.Where(h => h != Names.Body && d.Endpoints.All(e => e.Structure != h)).OrderBy(h => h)) foreach (string m in new[] { "Mean[Gy]", "Max[Gy]" }) d.Endpoints.Add(new Endpoint { Structure = s, Metric = m });
                study = StudyFile.New(d);
                study.Cases.Add(c);
                problem = string.Join("\n", said.Distinct().Take(5));
            }
            Build();
        }

        /// <summary>Here every structure is wanted, also those without a standard name: this is one patient on the screen, and nothing is saved.</summary>
        private static string NameOf(string id, string type) { return type == "SUPPORT" ? null : Names.Propose(id, type, null) ?? id; }

        private void Build()
        {
            var c = new StackPanel { MaxWidth = 880, HorizontalAlignment = HorizontalAlignment.Left };
                        c.Children.Add(Kit.Text("Difference is always \"" + two.ToLowerInvariant() + " minus " + one.ToLowerInvariant() + "\". Nothing is saved. One patient shows no general difference between two techniques.", 13, false, Kit.Muted, 8));
            List<string> labels = plans.Select(p => p.Label + "   (" + p.Words + ")").ToList();
            const string none = "(none)";
            Action<string, int, Action<int>> row = (label, at, set) =>
            {
                TextBlock t = Kit.At(Kit.Text(label, 12.5, true), 0, 5);
                t.Width = 90;
                c.Children.Add(Kit.At(Kit.Row(t, Kit.Choice(new[] { none }.Concat(labels), at < 0 ? none : labels[at], 640, x => { set(labels.IndexOf(x)); Compare(); })), 0, 0, 0, 5));
            };
            row(one, choice.First, i => choice.First = i);
            row(two, choice.Second, i => choice.Second = i);
            TextBlock s = Kit.At(Kit.Text("Values for", 12.5, true), 0, 5);
            s.Width = 90;
            c.Children.Add(Kit.At(Kit.Row(s, Kit.Choice(Presets.Sites, choice.Site, 160, x => { choice.Site = x; Compare(); })), 0, 0, 0, 8));
            if (plans.Count == 0) c.Children.Add(Kit.Note("This patient has no plan.", 0xE4EEF9, 0x1B5EA8));
            else if (study == null) c.Children.Add(Kit.Note(choice.First < 0 ? "Choose a plan." : "A chosen plan has no valid dose, so there is nothing to show. Choose another one.", 0xFDF0D5, 0x7A4B00));
            else
            {
                if (problem.Length > 0) c.Children.Add(Kit.Note("Eclipse did not give everything:\n" + problem, 0xFDF0D5, 0x7A4B00));
                List<string> all = Gallery.Structures(study);
                if (shown == null || !all.Any(shown.Contains)) shown = new HashSet<string>(all.Take(6));
                c.Children.Add(Pages.Patient(study, study.Cases[0], all, shown, Build));
                if (choice.Second < 0 || choice.Second == choice.First) { c.Children.Add(Kit.Note("Choose a second plan above to compare it with this one.", 0xE4EEF9, 0x1B5EA8)); Content = c; return; }
                c.Children.Add(Kit.At(Kit.Text("Is the comparison fair?", 15, true), 0, 6, 0, 6));
                c.Children.Add(Pages.Fair(Fairness.Check(study).Where(f => f.Id != "bias" && f.Id != "pairs").ToList()));
            }
            Content = c;
        }
    }
}
