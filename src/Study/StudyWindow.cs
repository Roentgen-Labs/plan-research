using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using PlanResearch.Core;
using PlanResearch.Samples;
using PlanResearch.Ui;

namespace PlanResearch.Study
{
    /// <summary>The window of the study. At the left the steps in their order, at the right the page.</summary>
    internal sealed class StudyWindow : Window
    {
        public static readonly string[] Steps = { "Question", "Patients", "Is it fair?", "Results", "Curves", "One patient", "Limits", "For the paper" };

        private StudyFile study;
        private string path;
        private bool dirty;
        private Results results;
        private List<Finding> fair;
        private int page;
        private readonly Grid root = new Grid();
        // what the pages remember
        private int endpoint, pair;
        private string structure, patient;
        private bool single, changing;
        private HashSet<string> shown;
        private string message = "";
        /// <summary>Takes over what was typed on the page "Question"; null while nothing is open. False when there is a mistake in it.</summary>
        private Func<bool> typed;

        public StudyWindow()
        {
            Title = ToolInfo.Name;
            Width = 1180;
            Height = 860;
            MinWidth = 900;
            MinHeight = 600;
            Background = Kit.Page;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Content = root;
            Closing += (s, e) => { if (!MayLeave()) e.Cancel = true; };
            Show(0);
        }

        // ------------------------------------------------------------ files

        public void OpenDemo() { Take(MadeUp.Demo(), null); Show(3); }

        public void OpenFile(string file)
        {
            try { Take(Files.Study(file), file); Show(study.Design.Locked ? 3 : 0); }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException) { MessageBox.Show(this.IsLoaded ? this : null, "This file could not be opened.\n\n" + e.Message, Title); }
        }

        private void Take(StudyFile f, string file)
        {
            study = f; path = file; dirty = false; typed = null; endpoint = 0; pair = 0; structure = null; patient = null; shown = null; changing = false; message = "";
            Calculate();
        }

        private void Calculate() { fair = Fairness.Check(study); results = Results.Of(study); }

        private bool MayLeave()
        {
            if (typed != null && !typed())
            {
                if (MessageBox.Show(this, "What you typed on the page \"Question\" has a mistake and cannot be kept. Leave anyway?", Title, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return false;
                typed = null;
            }
            if (!dirty) return true;
            MessageBoxResult r = MessageBox.Show(this, "The study was changed. Save it?", Title, MessageBoxButton.YesNoCancel);
            return r == MessageBoxResult.No || r == MessageBoxResult.Yes && Save();
        }

        private bool Save()
        {
            if (typed != null && !typed()) return false;
            if (path == null)
            {
                var d = new SaveFileDialog { Filter = "Study|*" + Files.StudyEnd, FileName = "study" + Files.StudyEnd };
                if (d.ShowDialog(this) != true) return false;
                path = d.FileName;
            }
            try { Files.Save(path, study, null); dirty = false; return true; }
            catch (Exception e) when (e is IOException || e is InvalidOperationException || e is UnauthorizedAccessException) { MessageBox.Show(this, "The study could not be saved.\n\n" + e.Message, Title); return false; }
        }

        private void Open()
        {
            if (!MayLeave()) return;
            var d = new OpenFileDialog { Filter = "Study|*" + Files.StudyEnd };
            if (d.ShowDialog(this) == true) OpenFile(d.FileName);
        }

        // ------------------------------------------------------------ frame

        public void Show(int to)
        {
            // Nothing that was typed may get lost by a click on another page.
            if (typed != null && !typed()) return;
            page = to;
            root.Children.Clear();
            root.ColumnDefinitions.Clear();
            if (study == null) { root.Children.Add(Start()); return; }
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(212) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel { Margin = new Thickness(10, 14, 8, 10) };
            left.Children.Add(Kit.At(Kit.Text(study.Design.Title.Length > 0 ? study.Design.Title : "New study", 13.5, true), 8, 0, 4, 4));
            left.Children.Add(Kit.At(Kit.Text(study.Included.Count() + " patients, " + string.Join(" / ", study.Design.Arms), 12, false, Kit.Muted), 8, 0, 4, 10));
            if (study.MadeUp) left.Children.Add(Kit.Note("Made-up patients", 0xFDF0D5, 0x7A4B00));
            for (int i = 0; i < Steps.Length; i++)
            {
                int k = i;
                var text = Kit.Text((i + 1) + "   " + Steps[i], 13, i == page, i > 2 && !study.Design.Locked ? Kit.Muted : Kit.Ink);
                left.Children.Add(Kit.RowButton(text, i == page, () => Show(k)));
            }
            left.Children.Add(Kit.At(Kit.Button("Save", () => { if (Save()) Show(page); }), 0, 16, 0, 6));
            left.Children.Add(Kit.At(Kit.Button("Open another study", Open), 0, 0, 0, 6));
            root.Children.Add(new Border { Background = Kit.White, BorderBrush = Kit.Border, BorderThickness = new Thickness(0, 0, 1, 0), Child = left });
            UIElement body = page > 2 && page != 7 && !study.Design.Locked ? NotYet() : page == 0 ? Question() : page == 1 ? Patients() : page == 2 ? Fair() : page == 3 ? ResultPage() : page == 4 ? Curves() : page == 5 ? One() : page == 6 ? LimitPage() : study.Design.Locked ? Export() : NotYet();
            ScrollViewer s = Kit.Scroll(body);
            Grid.SetColumn(s, 1);
            root.Children.Add(s);
        }

        private UIElement Start()
        {
            var c = new StackPanel { Width = 620, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            c.Children.Add(Kit.Text(ToolInfo.Name, 26, true, null, 4));
            c.Children.Add(Kit.Text("Compare treatment plans of many patients, and see whether the comparison is fair before you see the result.", 14, false, Kit.Muted, 18));
            c.Children.Add(Kit.Card(Kit.Column(Kit.Text("Look at an example first", 15, true, null, 4), Kit.Text("Twenty made-up lung patients, 3D-CRT against VMAT. A few things are wrong on purpose.", 12.5, false, null, 8), Lead(Kit.MainButton("Open the example", OpenDemo))), 0x257DE0));
            c.Children.Add(Kit.Card(Kit.Column(Kit.Text("Open a study", 15, true, null, 4), Kit.Text("The coded study file that the Collector made on the computer with Eclipse (its name ends with " + Files.StudyEnd + ").", 12.5, false, null, 8), Lead(Kit.Button("Open...", Open))), 0x257DE0));
            c.Children.Add(Kit.Card(Kit.Column(Kit.Text("Prepare a new study", 15, true, null, 4), Kit.Text("Write down the question and the endpoints first, save the file, and let the Collector fill it with patients.", 12.5, false, null, 8), Lead(Kit.Button("New study", () => { Take(StudyFile.New(Presets.Of("Lung")), null); Show(0); }))), 0x257DE0));
            c.Children.Add(Kit.Text("Not a medical device. For research only; never for a decision about the treatment of a patient.", 12, false, Kit.Muted));
            return c;
        }

        private static T Lead<T>(T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }

        private static UIElement Head(string title, string under) { return Kit.Column(Kit.Text(title, 20, true, null, 2), Kit.Text(under, 13, false, Kit.Muted, 12)); }

        private UIElement NotYet()
        {
            return Kit.Column(Head(Steps[page], "The results are still closed."), Kit.Card(Kit.Column(
                Kit.Text("First fix the question", 15, true, null, 4),
                Kit.Text("Who chooses the primary endpoint after seeing the results finds a \"significant\" one almost always. So the tool shows results only after you have fixed your endpoints. You can still change them later, but the change is written into the methods text.", 13, false, null, 10),
                Lead(Kit.MainButton("Go to the question", () => Show(0)))), 0xE8A317));
        }

        // ------------------------------------------------------------ 1 question

        private UIElement Question()
        {
            Design d = study.Design;
            bool open = !d.Locked || changing;
            var c = new StackPanel { MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };
            c.Children.Add(Head("Question", d.Locked ? "Fixed before the results were seen." : "Write this down before you look at any result."));
            var wrong = new StackPanel();
            c.Children.Add(wrong);

            Func<string, string, TextBox> field = (label, text) => { TextBox t = Kit.Input(text, 640); t.HorizontalAlignment = HorizontalAlignment.Left; t.IsEnabled = open; c.Children.Add(Kit.At(Kit.Text(label, 12.5, true), 0, 8, 0, 3)); c.Children.Add(t); return t; };
            TextBox title = field("Title of the study", d.Title), arms = field("Arms, separated by commas (2 or 3). Differences are always \"later arm minus earlier arm\".", string.Join(", ", d.Arms));
            string differs = d.Differs;
            Action touched = null;
            c.Children.Add(Kit.At(Kit.Text("What is meant to differ between the arms", 12.5, true), 0, 8, 0, 3));
            ComboBox box = Kit.Choice(new[] { "Technique", "Algorithm", "Planner", "Prescription", "Other" }, d.Differs, 220, x => { differs = x; touched(); });
            box.IsEnabled = open;
            c.Children.Add(Lead(box));

            c.Children.Add(Kit.At(Kit.Text("Endpoints, one in each line. The first line is the primary endpoint.", 12.5, true), 0, 14, 0, 2));
            c.Children.Add(Kit.Text("Structure, value, \"lower\" or \"higher\" if one is better, and the smallest difference that matters for a patient. Example:  Heart Mean[Gy] lower 1.5", 12, false, Kit.Muted, 4));
            TextBox ends = Kit.Lines(Presets.Write(d.Endpoints), 230);
            ends.IsEnabled = open;
            ends.FontFamily = new System.Windows.Media.FontFamily("Consolas");
            if (open)
            {
                var sites = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
                sites.Children.Add(Kit.At(Kit.Text("Start from a common set:", 12.5), 0, 5, 6, 0));
                foreach (string s in Presets.Sites) { string site = s; sites.Children.Add(Kit.Link(site, () => ends.Text = Presets.Write(Presets.Of(site).Endpoints))); }
                c.Children.Add(sites);
            }
            c.Children.Add(ends);

            c.Children.Add(Kit.At(Kit.Text("Limits of your protocol, one in each line (may stay empty)", 12.5, true), 0, 14, 0, 2));
            c.Children.Add(Kit.Text("Example:  SpinalCord D0.1cc[Gy] <= 45 major 50", 12, false, Kit.Muted, 4));
            TextBox limits = Kit.Lines(Presets.Write(d.Limits), 90);
            limits.IsEnabled = open;
            limits.FontFamily = ends.FontFamily;
            c.Children.Add(limits);

            // These may be filled in at any time: they do not change a result.
            Func<string, string, TextBox> always = (label, text) => { TextBox t = Kit.Lines(text, 48); t.Width = 640; t.HorizontalAlignment = HorizontalAlignment.Left; c.Children.Add(Kit.At(Kit.Text(label, 12.5, true), 0, 10, 0, 3)); c.Children.Add(t); return t; };
            TextBox ethics = always("Ethics approval (number, or why none is needed)", d.Ethics), criteria = always("Which patients: disease, stage, inclusion and exclusion", d.Criteria), machine = always("Machine and MLC", d.Machine), bias = always("Conditions of planning: who planned each arm, when, and did they know the other plan?", d.Bias);
            bool picked = d.HandPicked;
            CheckBox hand = Kit.Tick("The patients were chosen by hand to show something (then the tool describes, but makes no tests)", d.HandPicked, x => { picked = x; touched(); });
            hand.IsEnabled = open;
            c.Children.Add(Kit.At(hand, 0, 12, 0, 4));

            TextBox reason = null;
            if (d.Locked && changing) { c.Children.Add(Kit.At(Kit.Text("Why do you change this after seeing the results? It will stand in the methods text.", 12.5, true), 0, 12, 0, 3)); reason = Kit.Input("", 640); reason.HorizontalAlignment = HorizontalAlignment.Left; c.Children.Add(reason); }

            Func<bool> take = () =>
            {
                wrong.Children.Clear();
                var errors = new List<string>();
                List<string> a = arms.Text.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                if (a.Count < 2 || a.Count > 3 || a.Distinct(StringComparer.OrdinalIgnoreCase).Count() != a.Count) errors.Add("Give two or three arms with different names.");
                if (a.Count != d.Arms.Count && study.Cases.Count > 0) errors.Add("The number of arms cannot change any more, because patients are in the study.");
                if (a.Any(x => x.Length > 24)) errors.Add("The names of the arms are too long for the pictures (24 letters at most).");
                List<Endpoint> e = Presets.Endpoints(ends.Text, errors);
                List<Limit> l = Presets.Limits(limits.Text, errors);
                if (e.Count == 0) errors.Add("At least one endpoint is needed.");
                if (reason != null && reason.Text.Trim().Length < 5) errors.Add("Write the reason for the change.");
                if (errors.Count > 0) { wrong.Children.Add(Kit.Note(string.Join("\n", errors), 0xFBE3E3, 0x9B1C1C)); wrong.BringIntoView(); return false; }
                string before = Json.Write(new[] { Presets.Write(d.Endpoints), Presets.Write(d.Limits), d.HandPicked.ToString() });
                string after = Json.Write(new[] { Presets.Write(e), Presets.Write(l), picked.ToString() });
                if (reason != null && before != after) d.Changes.Add((e[0].Same(d.Primary) ? "endpoints or limits" : "primary endpoint from " + d.Primary.Label + " to " + e[0].Label) + ": " + reason.Text.Trim());
                d.Title = title.Text.Trim(); d.Arms = a; d.Differs = differs; d.Endpoints = e; d.Limits = l; d.HandPicked = picked; d.Ethics = ethics.Text.Trim(); d.Criteria = criteria.Text.Trim(); d.Machine = machine.Text.Trim(); d.Bias = bias.Text.Trim();
                dirty = true; typed = null; changing = false; endpoint = 0; pair = 0;
                Calculate();
                return true;
            };
            touched = () => typed = take;
            foreach (TextBox t in c.Children.OfType<TextBox>()) t.TextChanged += (s, e) => touched();
            var buttons = Kit.Row(Kit.Button(d.Locked && !changing ? "Take over the texts" : "Take over", () => { if (take()) Show(0); }));
            if (!d.Locked && study.Cases.Count > 0) buttons.Children.Add(Kit.MainButton("Fix the question and open the results", () => { if (!take()) return; d.Locked = true; Show(2); }));
            if (d.Locked && !changing) buttons.Children.Add(Kit.Link("Change the question after all...", () => { if (typed != null && !typed()) return; changing = true; Show(0); }));
            if (d.Locked && changing) buttons.Children.Add(Kit.Link("Leave it as it was", () => { typed = null; changing = false; Show(0); }));
            if (study.Cases.Count == 0) buttons.Children.Add(Kit.At(Kit.Text("Then save the study and open it in the Collector.", 12.5, false, Kit.Muted), 4, 6));
            c.Children.Add(Kit.At(buttons, 0, 14, 0, 6));
            foreach (string x in d.Changes) c.Children.Add(Kit.Note("Changed after the results had been seen: " + x, 0xFDF0D5, 0x7A4B00));
            return c;
        }

        // ------------------------------------------------------------ 2 patients

        private UIElement Patients()
        {
            var c = new StackPanel { MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
            c.Children.Add(Head("Patients", study.Included.Count() + " in the analysis, " + (study.Cases.Count - study.Included.Count()) + " left out. Each one that is left out needs a reason; it goes into the methods text."));
            if (study.Cases.Count == 0) { c.Children.Add(Kit.Note("There are no patients yet. Open this file in the Collector on the computer with Eclipse.", 0xE4EEF9, 0x1B5EA8)); return c; }
            foreach (Case x in study.Cases)
            {
                Case k = x;
                bool outside = k.LeftOut.Length > 0;
                var g = new Grid();
                foreach (double w in new[] { 70.0, 380, 0 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w > 0 ? new GridLength(w) : new GridLength(1, GridUnitType.Star) });
                g.Children.Add(Kit.At(Kit.Text(k.Code, 13, true), 0, 6));
                TextBlock t = Kit.Text(k.Plans.Count == 0 ? "no plan" : string.Join("\n", k.Plans.OrderBy(p => p.Arm).Select(p => study.Design.Arms[p.Arm] + ": " + p.Technique + ", " + (p.PrescribedGy.HasValue ? Txt.Num(p.PrescribedGy.Value) + " Gy in " + p.Fractions : "?") + ", " + p.Structures.Count + " structures")), 12.5, false, outside ? Kit.Muted : Kit.Ink);
                Grid.SetColumn(t, 1);
                g.Children.Add(Kit.At(t, 0, 6));
                TextBox why = Kit.Input(k.LeftOut, 220);
                StackPanel r = outside ? Kit.Row(Kit.At(Kit.Text("left out: " + k.LeftOut, 12.5, false, Kit.Muted), 0, 6, 8), Kit.Link("take in again", () => Exclude(k, ""))) : Kit.Row(why, Kit.At(Kit.Link("leave out, with this reason", () => { if (why.Text.Trim().Length >= 5) Exclude(k, why.Text.Trim()); else MessageBox.Show(this, "Write the reason into the field first.", Title); }), 6));
                Grid.SetColumn(r, 2);
                g.Children.Add(r);
                c.Children.Add(new Border { Background = Kit.White, BorderBrush = Kit.Soft, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(10, 5, 10, 8), Child = g });
            }
            return c;
        }

        private void Exclude(Case k, string why)
        {
            k.LeftOut = why;
            if (study.Design.Locked) study.Design.Changes.Add(k.Code + (why.Length > 0 ? " left out (" + why + ")" : " taken in again"));
            dirty = true;
            Calculate();
            Show(1);
        }

        // ------------------------------------------------------------ 3 fairness

        private UIElement Fair()
        {
            int look = fair.Count(x => x.Weight == Weight.Check);
            var c = new StackPanel { MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
            c.Children.Add(Head("Is it fair?", study.Cases.Count == 0 ? "There are no patients yet." : look == 0 ? "Nothing was found that makes the comparison unfair." : look + (look == 1 ? " point needs" : " points need") + " a look before you trust the results."));
            if (study.Cases.Count > 0) c.Children.Add(Pages.Fair(fair));
            return c;
        }

        // ------------------------------------------------------------ 4 results

        private UIElement ResultPage()
        {
            var c = new StackPanel();
            int look = fair.Count(x => x.Weight == Weight.Check);
            c.Children.Add(Head("Results", study.Included.Count() + " patients. Click an endpoint to see its patients."));
            if (look > 0) c.Children.Add(Kit.RowButton(Kit.Text(look + (look == 1 ? " point" : " points") + " of the fairness check may explain part of the differences. Look at them first.", 12.5, false, Kit.Of(0x7A4B00)), false, () => Show(2)));
            if (results.Endpoints.Count == 0) return c;
            endpoint = Math.Min(endpoint, results.Endpoints.Count - 1);
            EndpointResult e = results.Endpoints[endpoint];
            if (study.Design.Arms.Count > 2)
            {
                var w = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
                for (int i = 0; i < e.Pairs.Count || i < 3; i++) { int k = i; int[] ab = i == 0 ? new[] { 0, 1 } : i == 1 ? new[] { 0, 2 } : new[] { 1, 2 }; string t = study.Design.Arms[ab[1]] + " against " + study.Design.Arms[ab[0]]; w.Children.Add(i == pair ? Kit.MainButton(t, () => { }) : Kit.Button(t, () => { pair = k; Show(3); })); }
                c.Children.Add(w);
            }
            var list = new StackPanel();
            for (int i = 0; i < results.Endpoints.Count; i++)
            {
                int k = i;
                EndpointResult x = results.Endpoints[i];
                string small = x.Error ?? (x.Pairs[pair].N == 0 ? "no values" : Charts.Signed(x.Pairs[pair].Difference, x.Metric.Digits) + (x.Metric.Unit.Length > 0 ? " " + x.Metric.Unit : "") + (double.IsNaN(x.Pairs[pair].P) ? "" : ", p " + Results.Is(x.Pairs[pair].Adjusted)));
                list.Children.Add(Kit.RowButton(Kit.Column(Kit.Text(x.Endpoint.Label + (x.Primary ? "  (primary)" : ""), 12.5, x.Primary), Kit.Text(small, 11.5, false, Kit.Muted)), i == endpoint, () => { endpoint = k; Show(3); }));
            }
            var right = new StackPanel();
            if (e.Error != null) right.Children.Add(Kit.Note(e.Error, 0xFBE3E3, 0x9B1C1C));
            else
            {
                PairResult p = e.Pairs[pair];
                right.Children.Add(Kit.Card(Kit.Column(Kit.Text(e.Endpoint.Label, 15, true, null, 4), Kit.Text(Results.Say(study, e, p), 13.5)), Bar(p)));
                right.Children.Add(Pages.Framed(new FigureView(Charts.Patients(study, e, p))));
                if (p.Outliers.Count > 0) right.Children.Add(Kit.Note("Unlike the others: " + string.Join(", ", p.Outliers) + ". Look at them on the page \"One patient\". They stay in the analysis unless there is a reason that has nothing to do with the result.", 0xE4EEF9, 0x1B5EA8));
                if (e.Missing.Count > 0) right.Children.Add(Kit.Note("No value: " + string.Join("; ", e.Missing.Take(6)) + (e.Missing.Count > 6 ? "; and " + (e.Missing.Count - 6) + " more" : ""), 0xF0F1F3, 0x3A424E));
                if (!double.IsNaN(p.T.P)) right.Children.Add(Kit.Text("For comparison, the paired t-test: mean difference " + Charts.Signed(p.T.Mean, e.Metric.Digits) + " (" + Txt.Fix(p.T.Low, e.Metric.Digits) + " to " + Txt.Fix(p.T.High, e.Metric.Digits) + ") " + e.Metric.Unit + ", p " + Results.Is(p.T.P) + " without correction. The Wilcoxon test above is the one that counts, because it was chosen before.", 12, false, Kit.Muted, 10));
                right.Children.Add(Needed(e, p));
            }
            right.Children.Add(Pages.Framed(new FigureView(Charts.Overview(study, results, pair))));
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(Kit.At(list, 0, 0, 14));
            Grid.SetColumn(right, 1);
            g.Children.Add(right);
            c.Children.Add(g);
            return c;
        }

        private static int Bar(PairResult p) { return p.Relevance == Relevance.Relevant ? 0x257DE0 : p.Relevance == Relevance.Unclear ? 0xE8A317 : 0x9AA3AF; }

        private static UIElement Needed(EndpointResult e, PairResult p)
        {
            if (!e.Endpoint.Relevant.HasValue || p.N < Results.LeastPairs) return null;
            int n = Stats.PairsNeeded(Stats.Sd(p.Differences), e.Endpoint.Relevant.Value);
            return n == 0 ? null : Kit.Text("With this scatter, a study needs about " + n + " patients to find a difference of " + Txt.Num(e.Endpoint.Relevant.Value, 3) + " " + e.Metric.Unit + " with a chance of 80 %. Use this to plan the next study, not to judge this one.", 12, false, Kit.Muted, 10);
        }

        // ------------------------------------------------------------ 5 curves

        private UIElement Curves()
        {
            var c = new StackPanel();
            c.Children.Add(Head("Curves", "The middle curve of all patients in each arm. The band is the 95 % interval at each dose."));
            List<string> all = Gallery.Structures(study);
            if (all.Count == 0) return c;
            if (structure == null || !all.Contains(structure)) structure = all[0];
            var w = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            foreach (string s in all) { string n = s; Button b = n == structure ? Kit.MainButton(n, () => { }) : Kit.Button(n, () => { structure = n; Show(4); }); b.Margin = new Thickness(0, 0, 6, 6); w.Children.Add(b); }
            c.Children.Add(w);
            c.Children.Add(Kit.Tick("Show single patients instead of the band", single, x => { single = x; Show(4); }));
            c.Children.Add(Pages.Framed(new FigureView(Charts.Band(study, structure, single))));
            c.Children.Add(Kit.Text("Where the band of the difference does not touch 0, the arms differ at that dose. With hundreds of doses some such places appear by chance, so the endpoints decide, not this picture.", 12.5, false, Kit.Muted));
            return c;
        }

        // ------------------------------------------------------------ 6 one patient

        private UIElement One()
        {
            var c = new StackPanel { MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };
            List<Case> l = study.Included.Where(x => x.Plans.Count > 0).ToList();
            c.Children.Add(Head("One patient", "Curves and values of all arms."));
            if (l.Count == 0) return c;
            Case k = l.FirstOrDefault(x => x.Code == patient) ?? l[0];
            patient = k.Code;
            int at = l.IndexOf(k);
            c.Children.Add(Kit.At(Kit.Row(Kit.At(Kit.Choice(l.Select(x => x.Code), k.Code, 100, x => { patient = x; Show(5); }), 0, 0, 10), Kit.Button("Previous", () => { patient = l[(at + l.Count - 1) % l.Count].Code; Show(5); }), Kit.Button("Next", () => { patient = l[(at + 1) % l.Count].Code; Show(5); })), 0, 0, 0, 8));
            var strange = results.Endpoints.Where(e => e.Pairs.Any(p => p.Outliers.Contains(k.Code))).Select(e => e.Endpoint.Label).ToList();
            if (strange.Count > 0) c.Children.Add(Kit.Note(k.Code + " is unlike the other patients in: " + string.Join(", ", strange), 0xE4EEF9, 0x1B5EA8));
            List<string> all = Gallery.Structures(study);
            if (shown == null) shown = new HashSet<string>(all.Take(6));
            c.Children.Add(Pages.Patient(study, k, all, shown, () => Show(5)));
            return c;
        }

        // ------------------------------------------------------------ 7 limits

        private UIElement LimitPage()
        {
            var c = new StackPanel();
            c.Children.Add(Head("Limits", "How many patients meet the limits of your protocol in each arm."));
            if (results.Limits.Count == 0) { c.Children.Add(Kit.Note("There are no limits. Write them on the page \"Question\", for example:  SpinalCord D0.1cc[Gy] <= 45 major 50", 0xE4EEF9, 0x1B5EA8)); return c; }
            foreach (LimitResult l in results.Limits.Where(x => x.Error != null)) c.Children.Add(Kit.Note(l.Error, 0xFBE3E3, 0x9B1C1C));
            c.Children.Add(Pages.Framed(new FigureView(Charts.Limits(study, results))));
            return c;
        }

        // ------------------------------------------------------------ 8 paper

        private UIElement Export()
        {
            var c = new StackPanel { MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
            c.Children.Add(Head("For the paper", "Everything at once into one folder: pictures (PNG with 600 dpi and SVG), PDF, Word, Excel, and CSV for R, SPSS or Python. It takes about 20 seconds."));
            c.Children.Add(Kit.At(Kit.Row(Kit.MainButton("Export into a folder...", () =>
            {
                var d = new SaveFileDialog { Title = "Choose a folder; the files get their own names", FileName = "report.docx", Filter = "Word|*.docx" };
                if (d.ShowDialog(this) != true) return;
                string folder = Path.GetDirectoryName(d.FileName);
                Mouse.OverrideCursor = Cursors.Wait;
                try { int n = ExportTo(folder, d.FileName); message = n + " files were written into " + folder; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { message = "Not everything could be written: " + e.Message + " Is a file still open in Word or Excel?"; }
                finally { Mouse.OverrideCursor = null; }
                Show(7);
            })), 0, 0, 0, 10));
            if (message.Length > 0) { c.Children.Add(Kit.Note(message, 0xE4EEF9, 0x1B5EA8)); message = ""; }
            Sheet r = Paper.Rating(study, results, fair);
            int open = r.Rows.Skip(1).Count(x => (string)x[2] == "OPEN");
            c.Children.Add(Kit.Card(Kit.Column(Kit.Text("Checklist for planning studies (RATING): " + (r.Rows.Count - 1 - open) + " prepared, " + open + " open", 14, true, null, 6), Kit.Table(r.Rows.OrderBy(x => (string)x[2] == "State" ? 0 : (string)x[2] == "OPEN" ? 1 : 2).Select(x => x.Select(v => (string)v).ToArray()).ToList(), 0.7, 2.4, 0.9, 4), Kit.At(Kit.Text(r.Note, 11.5, false, Kit.Muted), 0, 8)), open > 0 ? 0xE8A317 : 0x2E8B57));
            c.Children.Add(Kit.Card(Kit.Column(Kit.Text("Methods text (draft; read it and change it)", 14, true, null, 6), Kit.Text(Paper.Methods(study, results), 12.5)), 0x257DE0));
            return c;
        }

        /// <summary>Writes all files and returns how many.</summary>
        public int ExportTo(string folder, string word)
        {
            int n = 0;
            Action<string, byte[]> write = (name, b) => { Files.Safely(Path.Combine(folder, name), b); n++; };
            Files.Safely(word, Paper.WordFile(study, results, fair)); n++;
            write("tables.xlsx", Office.Excel(Paper.Tables(study, results, fair)));
            write("values.csv", Office.Csv(Paper.Long(study, results)));
            write("plans.csv", Office.Csv(Paper.Plans(study)));
            write("columns.csv", Office.Csv(Paper.Columns()));
            List<Figure> figures = Gallery.All(study, results);
            Case one = study.Included.FirstOrDefault(x => x.Code == patient) ?? study.Included.FirstOrDefault(x => x.Plans.Count > 1);
            if (one != null) figures.Add(Charts.Patient(study, one, Gallery.Structures(study).Where(s => shown == null || shown.Contains(s)).ToList()));
            write("report.pdf", Paper.PdfFile(study, results, fair, figures));
            // Packing the pictures takes longest, so a few are packed at the same time. Never many: each one needs about 50 MB.
            var waiting = new Queue<KeyValuePair<Figure, Task<byte[]>>>();
            int most = Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1));
            Action finish = () => { KeyValuePair<Figure, Task<byte[]>> x = waiting.Dequeue(); write(Paper.FileName(x.Key.Name) + ".png", x.Value.GetAwaiter().GetResult()); };
            foreach (Figure g in figures)
            {
                if (waiting.Count >= most) finish();
                System.Windows.Media.Imaging.BitmapSource b = FigureView.Bitmap(g);
                waiting.Enqueue(new KeyValuePair<Figure, Task<byte[]>>(g, Task.Run(() => FigureView.Encode(b))));
                write(Paper.FileName(g.Name) + ".svg", new System.Text.UTF8Encoding(false).GetBytes(g.Svg()));
            }
            while (waiting.Count > 0) finish();
            write("captions.txt", new System.Text.UTF8Encoding(true).GetBytes(string.Join("\r\n\r\n", figures.Select(g => Paper.FileName(g.Name) + ": " + g.Caption))));
            return n;
        }
    }
}
