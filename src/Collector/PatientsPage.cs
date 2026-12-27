using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using PlanResearch.Core;
using PlanResearch.Esapi;
using PlanResearch.Samples;
using PlanResearch.Ui;

namespace PlanResearch.Collector
{
    /// <summary>
    /// The page "Open patients": the plans of one or many patients in one tree, without the window of Eclipse. Plans are ticked and put into groups, and all of them
    /// are compared in one run. Everything stays in the memory of the program, except a PDF when the person saves one.
    /// </summary>
    internal sealed partial class CollectorWindow
    {
        private const int Open = -1;
        /// <summary>The order matters: a difference is always the later group minus the earlier one.</summary>
        internal static readonly string[] Groups = { "3D-CRT", "Conformal arc", "IMRT", "VMAT", "Electrons", "Mixed", "Other", "Plan sum", "Group A", "Group B", "Group C" };

        private sealed class Tick { public bool On; public string Group; }

        private string wanted = "", site = "Lung", tab = "", bandOf;
        private bool everyVx, openPdf = true, onlyOwn;
        /// <summary>The person's own values: as typed, as last read without a mistake, and what is to be said about them.</summary>
        private string own = "", ownTrouble = "";
        private List<Endpoint> ownList = new List<Endpoint>();
        private Collection found;
        private readonly Dictionary<Candidate, Tick> ticks = new Dictionary<Candidate, Tick>();
        private readonly HashSet<string> closed = new HashSet<string>();
        private StudyFile quick;
        private Results quickResults;
        private List<Finding> quickFair;
        private Dictionary<string, string> idOf = new Dictionary<string, string>();
        private HashSet<string> quickShown;
        /// <summary>The ticked plans, for the pages of the study: patient ID, then group, then "course / plan".</summary>
        private Dictionary<string, Dictionary<string, string>> carried = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gives the patients in the order of the list. Here no code leaves the screen without its patient, so the order need not be hidden.</summary>
        private sealed class InOrder : Random { public override int Next() { return 0; } }

        internal void LoadPlans(List<string> l)
        {
            quick = null;
            ticks.Clear();
            closed.Clear();
            carried.Clear();
            treeView = null;
            treeAt = 0;
            found = new Collection(eclipse, StudyFile.New(new Design()), new KeyFile(), names, Step);
            Busy(() => found.Look(l, new ArmRule[0]));
            foreach (PatientEntry e in found.Entries)
                foreach (Candidate c in e.Candidates)
                {
                    string t = c.IsSum ? "Plan sum" : c.Technique;
                    ticks[c] = new Tick { Group = Groups.Contains(t) ? t : "Other" };
                    // QA plans are seldom wanted, so their course begins closed.
                    if (Regex.IsMatch(c.Course, "(^|[^A-Za-z])QA([^A-Za-z]|$)", RegexOptions.IgnoreCase)) closed.Add(e.Id + "\n" + c.Course);
                }
        }

        private List<PatientEntry> Ticked() { return found == null ? new List<PatientEntry>() : found.Entries.Where(e => e.Candidates.Any(c => ticks[c].On)).ToList(); }

        // ------------------------------------------------------------ the page

        private void PatientsPage(Panel c)
        {
            c.Children.Add(Kit.Text("Plans of one or many patients, compared in one run. The Eclipse window need not be open. Nothing in Eclipse is changed.", 13, false, Kit.Muted, 8));
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
            top.ColumnDefinitions.Add(new ColumnDefinition());
            UIElement left = Kit.At(Kit.Card(IdPart(), 0x257DE0), 0, 0, 10), right = Kit.Card(TreePart(), 0x257DE0);
            Grid.SetColumn(right, 1);
            top.Children.Add(left);
            top.Children.Add(right);
            c.Children.Add(top);
            if (found == null) return;

            int plans = ticks.Values.Count(t => t.On);
            Button run = Kit.MainButton("Compare the ticked plans", () => { Run(); Show(Open); });
            run.IsEnabled = plans > 0;
            StackPanel row = Kit.Row(run, Kit.At(Kit.Text(plans + (plans == 1 ? " plan" : " plans") + " of " + Ticked().Count + (Ticked().Count == 1 ? " patient" : " patients"), 12.5, false, Kit.Muted), 4, 7, 10));
            if (plans > 0) row.Children.Add(Kit.Link("Use them for a study...", ToStudy));
            c.Children.Add(Kit.At(row, 0, 4, 0, 10));
            if (quick != null) ResultPart(c);
        }

        private StackPanel IdPart()
        {
            var c = Kit.Column(Kit.Text("1.  Patient IDs", 14, true, null, 2), Kit.Text("One in each line, or separated by commas.", 12, false, Kit.Muted, 4));
            TextBox t = Kit.Lines(wanted, 110);
            t.TextChanged += (s, e) => wanted = t.Text;
            c.Children.Add(t);
            Button go = Kit.MainButton("Load courses and plans", () =>
            {
                List<string> l = ArmRule.Ids(wanted);
                if (l.Count == 0) message = "There is no patient ID yet."; else LoadPlans(l);
                Show(Open);
            });
            c.Children.Add(Kit.At(go, 0, 8, 0, 10));
            c.Children.Add(Kit.Text("Values for", 12.5, true, null, 3));
            c.Children.Add(Lead(Kit.Choice(Presets.Sites, site, 160, x => { site = x; Again(); })));
            c.Children.Add(Kit.Tick("Also V5 to V60 Gy of every organ", everyVx, x => { everyVx = x; Again(); }));
            OwnPart(c);
            return c;
        }

        /// <summary>Other values of plans that were read already need no second reading.</summary>
        private void Again() { TakeOwn(); if (quick != null) Calculate(); Show(Open); }

        private void OwnPart(Panel c)
        {
            c.Children.Add(Kit.At(Kit.Text("My own values", 12.5, true, null, 1), 0, 8));
            c.Children.Add(Kit.Text("One in each line, such as\nHeart V30Gy[%]\nPTV D95%[Gy]\nCord D0.1cc[Gy]\nMU/Gy", 12, false, Kit.Muted, 4));
            TextBox t = Kit.Lines(own, 90);
            t.TextChanged += (s, e) => own = t.Text;
            if (found != null)
            {
                List<string> l = found.Entries.SelectMany(e => e.Candidates).SelectMany(p => p.Structures).Where(s => s.Value != "SUPPORT")
                    .Select(s => { string n = Names.Propose(s.Key, s.Value, names); return string.IsNullOrEmpty(n) ? Plain(s.Key) : n; }).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
                ComboBox pick = null;
                pick = Kit.Choice(l, null, 150, s =>
                {
                    t.Text = (t.Text.TrimEnd().Length > 0 ? t.Text.TrimEnd() + "\r\n" : "") + s + " ";
                    pick.SelectedIndex = -1;
                    t.Focus();
                    t.CaretIndex = t.Text.Length;
                });
                c.Children.Add(Kit.At(Kit.Row(Kit.At(Kit.Text("Structure", 12), 0, 5, 8), pick), 0, 0, 0, 4));
            }
            c.Children.Add(t);
            c.Children.Add(Kit.Tick("Show only my own values", onlyOwn, x => { onlyOwn = x; Again(); }));
            if (quick != null) c.Children.Add(Lead(Kit.Button("Use these values", Again)));
        }

        /// <summary>False when a line cannot be read. Then the values of before stay.</summary>
        private bool TakeOwn()
        {
            var errors = new List<string>();
            List<Endpoint> l = Presets.Endpoints(own, errors);
            if (errors.Count > 0) { message = "My own values: " + string.Join("\n", errors); return false; }
            ownList = l;
            return true;
        }

        /// <summary>The name in the plans for a name that was typed: "cord" stands for SpinalCord. Null when no plan has it.</summary>
        private string InPlans(string typed, IEnumerable<string> have)
        {
            string n = Names.Propose(typed, "", names);
            return have.FirstOrDefault(h => string.Equals(h, typed, StringComparison.OrdinalIgnoreCase)) ?? have.FirstOrDefault(h => string.Equals(h, n, StringComparison.OrdinalIgnoreCase)) ?? have.FirstOrDefault(h => Names.Key(h) == Names.Key(typed));
        }

        private UIElement TreePart()
        {
            var c = Kit.Column(Kit.Text("2.  Tick the plans and choose their groups", 14, true, null, 2));
            if (found == null) { c.Children.Add(Kit.Text("The courses and plans of all patients appear here.", 12.5, false, Kit.Muted)); return c; }
            c.Children.Add(Kit.Text("The group is proposed from the fields of the plan. Change it where it is wrong, or use Group A, B and C, for example for two VMAT plans.", 12, false, Kit.Muted, 4));
            c.Children.Add(Kit.Row(Kit.Link("Tick all that are clear", () => { TickClear(); Changed(); }), Kit.Link("Untick all", () => { foreach (Tick t in ticks.Values) t.On = false; Changed(); })));
            var tree = new StackPanel();
            foreach (PatientEntry e in found.Entries)
            {
                tree.Children.Add(Kit.At(Kit.Text("Patient " + e.Id, 13, true), 0, 8, 0, 2));
                if (e.Candidates.Count == 0) { tree.Children.Add(Kit.At(Kit.Text("This patient " + e.Problem + ".", 12.5, false, Kit.Bad), 16)); continue; }
                foreach (var course in e.Candidates.GroupBy(x => x.Course))
                {
                    string key = e.Id + "\n" + course.Key;
                    bool shut = closed.Contains(key);
                    Button b = Kit.Link((shut ? "\u25B8  " : "\u25BE  ") + "Course " + course.Key + (shut ? "   (" + course.Count() + (course.Count() == 1 ? " plan)" : " plans)") : ""), () => { if (!closed.Remove(key)) closed.Add(key); Show(Open); });
                    tree.Children.Add(Kit.At(Lead(b), 8));
                    if (!shut) foreach (Candidate p in course) tree.Children.Add(PlanRow(p));
                }
            }
            // Every tick draws the page anew; the tree stays where it was.
            var view = new ScrollViewer { Content = tree, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            treeView = view;
            c.Children.Add(view);
            return c;
        }

        private ScrollViewer treeView;
        private double treeAt;
        /// <summary>To be called before the page is taken off the screen, because then the place in the tree is lost.</summary>
        private void KeepPlace() { if (treeView != null) treeAt = treeView.VerticalOffset; treeView = null; }
        private void BackToPlace() { if (treeView != null && treeAt > 0) { treeView.UpdateLayout(); treeView.ScrollToVerticalOffset(treeAt); treeView.UpdateLayout(); } }
        /// <summary>The ticks or groups are no longer those of the result on the screen.</summary>
        private bool old;
        private void Changed() { old = quick != null; Show(Open); }

        private UIElement PlanRow(Candidate p)
        {
            Tick t = ticks[p];
            var g = new Grid { Margin = new Thickness(30, 1, 6, 1) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            CheckBox b = Kit.Tick("", t.On, on => { t.On = on; Changed(); });
            b.Content = Kit.Column(Kit.Text(p.Plan, 13), Kit.Text(p.Words, 11.5, false, p.DoseValid ? Kit.Muted : Kit.Bad));
            b.IsEnabled = p.DoseValid;
            g.Children.Add(b);
            ComboBox box = Kit.Choice(Groups, t.Group, 124, x => { t.Group = x; if (t.On) Changed(); });
            box.IsEnabled = p.DoseValid;
            Grid.SetColumn(box, 1);
            g.Children.Add(box);
            return g;
        }

        /// <summary>Clear means: the only plan of its group in this patient. Between two of them the person decides.</summary>
        private void TickClear()
        {
            int open = 0;
            foreach (PatientEntry e in found.Entries)
                foreach (var same in e.Candidates.Where(p => p.DoseValid && !p.IsSum && !closed.Contains(e.Id + "\n" + p.Course)).GroupBy(p => ticks[p].Group))
                    if (same.Count() == 1) ticks[same.First()].On = true; else if (!same.Any(p => ticks[p].On)) open++;
            if (open > 0) message = open + (open == 1 ? " time" : " times") + " a patient has several plans of one group. There you choose. Plan sums and closed courses are not ticked either.";
        }

        // ------------------------------------------------------------ the run

        internal void Run()
        {
            if (!TakeOwn()) return;
            quick = null;
            List<PatientEntry> chosen = Ticked();
            List<string> arms = Groups.Where(g => chosen.Any(e => e.Candidates.Any(c => ticks[c].On && ticks[c].Group == g))).ToList();
            if (arms.Count > 3) { message = "The ticked plans are in " + arms.Count + " groups (" + string.Join(", ", arms) + "). At most three can be compared at once."; return; }
            List<string> twice = chosen.Where(e => e.Candidates.Where(c => ticks[c].On).GroupBy(c => ticks[c].Group).Any(g => g.Count() > 1)).Select(e => e.Id).ToList();
            if (twice.Count > 0) { message = "Two plans of one patient are in the same group: " + string.Join(", ", twice.Take(8)) + (twice.Count > 8 ? " and " + (twice.Count - 8) + " more" : "") + ". Untick one, or give it another group, such as Group A and Group B."; return; }

            // Names that are not known keep the clinic's spelling, because this is not a study file. Helper structures of the optimiser are left out.
            var known = new Dictionary<string, string>(names);
            foreach (var s in chosen.SelectMany(e => e.Candidates.Where(c => ticks[c].On)).SelectMany(c => c.Structures).Where(s => s.Value != "SUPPORT" && s.Value != "CONTROL" && Names.Propose(s.Key, s.Value, known) == null))
                known[Names.Key(s.Key)] = Plain(s.Key);
            // What the person typed is read in any case, also a helper structure.
            var typed = new HashSet<string>(ownList.Where(e => e.Structure.Length > 0).Select(e => Names.Key(e.Structure)));
            foreach (var s in chosen.SelectMany(e => e.Candidates.Where(c => ticks[c].On)).SelectMany(c => c.Structures).Where(s => typed.Contains(Names.Key(Plain(s.Key))) && string.IsNullOrEmpty(Names.Propose(s.Key, s.Value, known))))
                known[Names.Key(s.Key)] = Plain(s.Key);
            StudyFile f = StudyFile.New(new Design { Title = "Plan comparison", Arms = arms, HandPicked = true });
            var key = new KeyFile();
            var c2 = new Collection(eclipse, f, key, known, Step);
            foreach (PatientEntry e in chosen)
                c2.Entries.Add(new PatientEntry { Id = e.Id, Candidates = e.Candidates, Chosen = arms.Select(a => e.Candidates.FindIndex(c => ticks[c].On && ticks[c].Group == a)).ToArray() });
            Busy(() => c2.Collect(new InOrder()));
            List<PatientEntry> bad = c2.Entries.Where(e => e.Problem.Length > 0).ToList();
            if (bad.Count > 0) message += (message.Length > 0 ? "\n" : "") + "Not read: " + string.Join("; ", bad.Select(e => e.Id + " " + e.Problem)) + (c2.Said.Count > 0 ? "\nEclipse said: " + string.Join("\n", c2.Said.Distinct().Take(4)) : "");
            if (f.Cases.Count == 0) return;
            quick = f;
            old = false;
            idOf = key.Patients.ToDictionary(k => k.Code, k => k.PatientId);
            quickShown = null;
            bandOf = null;
            tab = f.Cases.Count == 1 ? f.Cases[0].Code : "all";
            Calculate();
        }

        private static string Plain(string id)
        {
            string s = Regex.Replace(id, "[^A-Za-z0-9_+-]", "_");
            if (!Regex.IsMatch(s, "^[A-Za-z]")) s = "S_" + s;
            return s.Length > 30 ? s.Substring(0, 30) : s;
        }

        private void Calculate()
        {
            Design d = quick.Design;
            var have = new HashSet<string>(quick.Cases.SelectMany(c => c.Plans).SelectMany(p => p.Structures).Select(s => s.Name));
            d.Endpoints = new List<Endpoint>();
            var absent = new List<string>();
            foreach (Endpoint e in ownList)
            {
                string s = e.Structure.Length == 0 ? "" : InPlans(e.Structure, have);
                var mine = new Endpoint { Structure = s, Metric = e.Metric, Better = e.Better, Relevant = e.Relevant };
                if (s == null) absent.Add(e.Structure); else if (!d.Endpoints.Any(mine.Same)) d.Endpoints.Add(mine);
            }
            int count = d.Endpoints.Count;
            bool rest = !onlyOwn || ownList.Count == 0;
            if (rest) d.Endpoints.AddRange(Presets.Of(site).Endpoints.Where(e => (e.Structure.Length == 0 || have.Contains(e.Structure)) && !d.Endpoints.Any(e.Same)).ToList());
            Action<string, string> add = (s, m) => { if (!d.Endpoints.Any(e => e.Structure == s && e.Metric == m)) d.Endpoints.Add(new Endpoint { Structure = s, Metric = m }); };
            if (rest) foreach (string s in have.Where(h => h != Names.Body).OrderBy(h => h, StringComparer.OrdinalIgnoreCase))
            {
                if (d.Endpoints.Skip(count).All(e => e.Structure != s)) { add(s, "Mean[Gy]"); add(s, "Max[Gy]"); }
                if (everyVx && !Names.IsTarget(s)) for (int v = 5; v <= 60; v += 5) add(s, "V" + v + "Gy[%]");
            }
            quickResults = Results.Of(quick);
            quickFair = Fairness.Check(quick);
            var say = new List<string>();
            if (absent.Count > 0) say.Add("Not in the plans that were read: " + string.Join(", ", absent.Distinct(StringComparer.OrdinalIgnoreCase)) + ". Choose the name from the list \"Structure\". If it is a helper structure, press \"Compare the ticked plans\" again.");
            foreach (Endpoint e in d.Endpoints.Take(count))
            {
                Metric m = Metric.Need(e.Metric);
                List<Reading> v = quick.Cases.SelectMany(k => k.Plans).Select(p => m.Of(p, e.Structure)).ToList();
                if (v.All(x => !x.Ok)) say.Add(e.Label + " could not be calculated: " + string.Join("; ", v.Select(x => x.Missing).Distinct()) + ".");
            }
            ownTrouble = string.Join("\n", say);
        }

        // ------------------------------------------------------------ the results

        private void ResultPart(Panel c)
        {
            int look = quickFair.Count(x => x.Weight == Weight.Check);
            var tabs = new WrapPanel();
            Action<string, string> one = (key, label) => { Button b = key == tab ? Kit.MainButton(label, () => { }) : Kit.Button(label, () => { tab = key; Show(Open); }); b.Margin = new Thickness(0, 0, 6, 6); tabs.Children.Add(b); };
            if (quick.Cases.Count > 1) one("all", "All patients");
            one("fair", "Is it fair?" + (look > 0 ? "  (" + look + " to look at)" : ""));
            foreach (Case k in quick.Cases) one(k.Code, idOf[k.Code]);
            c.Children.Add(Kit.Text("3.  Result", 16, true, null, 6));
            if (old) c.Children.Add(Kit.Note("The ticks or groups were changed after this result. Press \"Compare the ticked plans\" again.", 0xFDF0D5, 0x7A4B00));
            c.Children.Add(tabs);
            c.Children.Add(Kit.At(Kit.Row(Kit.Button("Save as PDF...", SavePdf), Kit.At(Kit.Tick("open it afterwards", openPdf, x => openPdf = x), 4)), 0, 2, 0, 8));

            if (ownTrouble.Length > 0) c.Children.Add(Kit.Note(ownTrouble, 0xFDF0D5, 0x7A4B00));
            List<string> all = Gallery.Structures(quick);
            if (quickShown == null) quickShown = new HashSet<string>(all.Take(6));
            Case one1 = quick.Cases.FirstOrDefault(k => k.Code == tab);
            if (one1 != null) { c.Children.Add(Kit.Text("Patient " + idOf[one1.Code] + (quick.Cases.Count > 1 ? "   (" + one1.Code + " in the PDF)" : ""), 15, true, null, 4)); c.Children.Add(Pages.Patient(quick, one1, all, quickShown, () => Show(Open))); return; }
            if (tab == "fair") { c.Children.Add(Pages.Fair(quickFair)); return; }

            c.Children.Add(Kit.Note("This describes the patients you chose. For p-values and a paper, use the plans for a study: there the question is fixed before the results are seen.", 0xE4EEF9, 0x1B5EA8));
            if (quick.Design.Arms.Count > 1 && !Paired()) c.Children.Add(Kit.Note("No patient has plans in two groups. So different patients are compared, and a difference may come from the patients and not from the technique.", 0xFDF0D5, 0x7A4B00));
            List<string[]> rows = Paper.Short(quick, quickResults);
            if (rows.Count > 1) c.Children.Add(Kit.Card(Kit.Table(rows, new[] { 1.7 }.Concat(rows[0].Skip(1).Select(x => 1.6)).ToArray()), 0x257DE0));
            else c.Children.Add(Kit.Note("None of these values could be calculated. Choose another site or other values at the top.", 0xFDF0D5, 0x7A4B00));
            if (all.Count > 0)
            {
                if (bandOf == null || !all.Contains(bandOf)) bandOf = all[0];
                c.Children.Add(Kit.At(Kit.Row(Kit.At(Kit.Text("Curves of", 12.5, true), 0, 6, 8), Kit.Choice(all, bandOf, 200, x => { bandOf = x; Show(Open); })), 0, 4, 0, 6));
                c.Children.Add(Pages.Framed(new FigureView(Charts.Band(quick, bandOf, true))));
            }
            if (Paired()) for (int i = 0; i < quick.Design.Arms.Count * (quick.Design.Arms.Count - 1) / 2; i++) c.Children.Add(Pages.Framed(new FigureView(Charts.Overview(quick, quickResults, i))));
        }

        private bool Paired() { return quick.Cases.Any(k => k.Plans.Count > 1); }

        internal byte[] Pdf()
        {
            var l = new List<Figure>();
            List<string> all = Gallery.Structures(quick);
            if (Paired() && quick.Cases.Count > 1) for (int i = 0; i < quick.Design.Arms.Count * (quick.Design.Arms.Count - 1) / 2; i++) l.Add(Charts.Overview(quick, quickResults, i));
            if (quick.Cases.Count > 1) foreach (string s in all) l.Add(Charts.Band(quick, s, true));
            foreach (Case k in quick.Cases) l.Add(Charts.Patient(quick, k, all.Where(quickShown.Contains).ToList()));
            return Paper.PdfFile(quick, quickResults, quickFair, l);
        }

        private void SavePdf()
        {
            var d = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = "plan comparison.pdf" };
            if (d.ShowDialog(this) != true) return;
            try
            {
                Files.Safely(d.FileName, Pdf());
                message = "The report was saved: " + d.FileName + "\nPatients stand in it as " + string.Join(", ", quick.Cases.Take(6).Select(k => k.Code + " = " + idOf[k.Code])) + (quick.Cases.Count > 6 ? ", and so on in the order of your list" : "") + ". This list is only on the screen.";
                if (openPdf) System.Diagnostics.Process.Start(d.FileName);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { message = "The PDF could not be saved: " + e.Message; }
            catch (System.ComponentModel.Win32Exception) { message += "\nWindows has no program for PDF files, so it was not opened."; }
            Show(Open);
        }

        // ------------------------------------------------------------ on to a study

        private void ToStudy()
        {
            List<PatientEntry> l = Ticked();
            List<string> arms = Groups.Where(g => l.Any(e => e.Candidates.Any(c => ticks[c].On && ticks[c].Group == g))).ToList();
            ids = string.Join("\r\n", l.Select(e => e.Id));
            carried = l.ToDictionary(e => e.Id, e => e.Candidates.Where(c => ticks[c].On).GroupBy(c => ticks[c].Group).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First().Label), StringComparer.OrdinalIgnoreCase);
            if (study.Cases.Count == 0 && arms.Count >= 2 && arms.Count <= 3) { study.Design.Arms = arms; Take(study, key); }
            Show(0);
        }

        /// <summary>The plans that were ticked on this page are chosen on the page "Plans", where the arm has the name of their group.</summary>
        private void Carry()
        {
            foreach (PatientEntry e in work.Entries)
            {
                Dictionary<string, string> mine;
                if (!carried.TryGetValue(e.Id, out mine)) continue;
                for (int a = 0; a < e.Chosen.Length; a++)
                {
                    string label;
                    if (!mine.TryGetValue(study.Design.Arms[a], out label)) continue;
                    int at = e.Candidates.FindIndex(c => c.Label == label && c.DoseValid);
                    if (at < 0) continue;
                    for (int b = 0; b < e.Chosen.Length; b++) if (e.Chosen[b] == at) e.Chosen[b] = -1;
                    e.Chosen[a] = at;
                }
            }
        }
    }
}
