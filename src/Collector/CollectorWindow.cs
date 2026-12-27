using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using PlanResearch.Core;
using PlanResearch.Esapi;
using PlanResearch.Ui;

namespace PlanResearch.Collector
{
    /// <summary>The way from a list of patients to a coded study file, one page after the other.</summary>
    internal sealed partial class CollectorWindow : Window
    {
        public static readonly string[] Steps = { "Study", "Patients", "Plans", "Structures", "Collect" };
        private const string NoThanks = "(do not take)";

        private readonly VMS.TPS.Common.Model.API.Application eclipse;
        private readonly string namesFile;
        private readonly Grid root = new Grid();
        private readonly Dictionary<string, string> names;
        private readonly List<ArmRule> rules = new List<ArmRule>();
        private StudyFile study;
        private KeyFile key;
        private string studyPath, keyPath, ids = "", message = "", report = "";
        private Collection work;
        private int page;
        private ScrollViewer scroll;
        private bool stop, busy;

        public CollectorWindow(VMS.TPS.Common.Model.API.Application eclipse, string folder)
        {
            this.eclipse = eclipse;
            namesFile = folder == null ? null : Path.Combine(folder, "structure-names.json");
            names = new Dictionary<string, string>();
            try { if (namesFile != null && File.Exists(namesFile)) names = Json.Read<Dictionary<string, string>>(File.ReadAllText(namesFile)); }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException) { message = "The remembered structure names could not be read: " + e.Message; }
            Title = ToolInfo.Name + ", Collector";
            Width = 1120; Height = 820; MinWidth = 860; MinHeight = 560;
            Background = Kit.Page;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Content = root;
            Closing += (s, e) => { if (busy) { stop = true; e.Cancel = true; } };
            Take(StudyFile.New(new Design()), new KeyFile());
            Show(Open);
        }

        internal void Take(StudyFile f, KeyFile k)
        {
            study = f; key = k; work = null;
            rules.Clear();
            foreach (string a in f.Design.Arms) rules.Add(new ArmRule());
        }

        // ------------------------------------------------------------ frame

        public void Show(int to)
        {
            // A tick on a long page must not throw the person back to its top.
            double before = scroll != null && page == to ? scroll.VerticalOffset : 0;
            page = to;
            KeepPlace();
            root.Children.Clear();
            root.ColumnDefinitions.Clear();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel { Margin = new Thickness(10, 14, 8, 10) };
            left.Children.Add(Kit.RowButton(Kit.Text("Open patients", 13, page == Open), page == Open, () => Show(Open)));
            left.Children.Add(Kit.At(Kit.Text("Collect a study", 11.5, true, Kit.Muted), 8, 14, 0, 4));
            for (int i = 0; i < Steps.Length; i++)
            {
                int k = i;
                Button b = Kit.RowButton(Kit.Text((i + 1) + "   " + Steps[i], 13, i == page), i == page, () => Show(k));
                b.IsEnabled = i <= 1 && Ready() == null || i == 0 || i > 1 && work != null;
                left.Children.Add(b);
            }
            left.Children.Add(Kit.At(Kit.Text("This program only reads from Eclipse. It has no code for the internet.", 11.5, false, Kit.Muted), 8, 16, 4));
            root.Children.Add(new Border { Background = Kit.White, BorderBrush = Kit.Border, BorderThickness = new Thickness(0, 0, 1, 0), Child = left });
            var c = new StackPanel { MaxWidth = page == Open ? 1080 : 880, HorizontalAlignment = HorizontalAlignment.Left };
            c.Children.Add(Kit.Text(page == Open ? "Open patients" : Steps[page], 20, true, null, 2));
            if (message.Length > 0) { c.Children.Add(Kit.Note(message, 0xFDF0D5, 0x7A4B00)); message = ""; }
            if (page == Open) PatientsPage(c); else if (page == 0) StudyPage(c); else if (page == 1) PatientPage(c); else if (page == 2) PlanPage(c); else if (page == 3) StructurePage(c); else CollectPage(c);
            ScrollViewer s = Kit.Scroll(c);
            Grid.SetColumn(s, 1);
            root.Children.Add(s);
            scroll = s;
            if (before > 0) { s.UpdateLayout(); s.ScrollToVerticalOffset(before); }
            BackToPlace();
        }

        private static T Lead<T>(T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }

        private static void Label(Panel c, string text, string under = null)
        {
            c.Children.Add(Kit.At(Kit.Text(text, 12.5, true), 0, 12, 0, 3));
            if (under != null) c.Children.Add(Kit.Text(under, 12, false, Kit.Muted, 4));
        }

        /// <summary>What is still missing before patients may be opened, or null.</summary>
        private string Ready()
        {
            if (study.Design.Ethics.Trim().Length < 3) return "Write the ethics approval first: its number, or why none is needed.";
            if (studyPath == null || keyPath == null) return "Choose the two files first.";
            return null;
        }

        // ------------------------------------------------------------ 1 study

        private void StudyPage(Panel c)
        {
            c.Children.Add(Kit.Text("Begin a new study, or open one that was prepared or begun before.", 13, false, Kit.Muted, 8));
            c.Children.Add(Lead(Kit.Button("Open a study file...", OpenStudy)));
            Design d = study.Design;
            Label(c, "Title");
            TextBox title = Lead(Kit.Input(d.Title, 600));
            c.Children.Add(title);
            Label(c, "Arms, separated by commas (2 or 3)");
            TextBox arms = Lead(Kit.Input(string.Join(", ", d.Arms), 600));
            arms.IsEnabled = study.Cases.Count == 0;
            c.Children.Add(arms);
            Label(c, "Ethics approval (number, or why none is needed)", "Without it no patient is taken into a study.");
            TextBox ethics = Lead(Kit.Input(d.Ethics, 600));
            c.Children.Add(ethics);
            Label(c, "Two files", "The study file holds codes instead of names and may go to your own computer. The key file says which patient is behind a code; it must stay inside the hospital, in another folder.");
            Action<string, string, Action> file = (label, path, choose) => c.Children.Add(Kit.At(Kit.Row(Kit.Button(label, choose), Kit.At(Kit.Text(path ?? "not chosen yet", 12.5, false, path == null ? Kit.Bad : Kit.Ink), 4, 6)), 0, 0, 0, 6));
            Action keep = () => { d.Title = title.Text.Trim(); d.Ethics = ethics.Text.Trim(); List<string> a = arms.Text.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); if (study.Cases.Count == 0 && !a.SequenceEqual(d.Arms) && a.Count >= 2 && a.Count <= 3 && a.All(x => x.Length <= 24) && a.Distinct(StringComparer.OrdinalIgnoreCase).Count() == a.Count) { d.Arms = a; Take(study, key); } };
            file("Study file...", studyPath, () => { keep(); studyPath = Ask("Study|*" + Files.StudyEnd, "study" + Files.StudyEnd, studyPath); Show(0); });
            file("Key file...", keyPath, () => { keep(); keyPath = Ask("Key|*" + Files.KeyEnd, "study" + Files.KeyEnd, keyPath); Show(0); });
            if (studyPath != null && keyPath != null && Files.SameFolder(studyPath, keyPath)) c.Children.Add(Kit.Note("Both files are in the same folder. Who copies that folder takes the names of the patients along. Choose another folder for the key.", 0xFDF0D5, 0x7A4B00));
            c.Children.Add(Kit.At(Lead(Kit.MainButton("Next: patients", () =>
            {
                keep();
                List<string> a = arms.Text.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                message = !a.SequenceEqual(d.Arms) ? "Give two or three arms with different names of at most 24 letters." : Ready() ?? "";
                Show(message.Length > 0 ? 0 : 1);
            })), 0, 14));
        }

        private string Ask(string filter, string name, string before)
        {
            var d = new SaveFileDialog { Filter = filter, FileName = before == null ? name : Path.GetFileName(before), InitialDirectory = before == null ? "" : Path.GetDirectoryName(before) };
            // An existing file is opened with "Open a study file", never overwritten here.
            d.FileOk += (s, e) => { if (File.Exists(d.FileName) && d.FileName != before) { MessageBox.Show(this, "This file exists already. Choose a new name, or use \"Open a study file\" to continue it.", Title); e.Cancel = true; } };
            d.OverwritePrompt = false;
            return d.ShowDialog(this) == true ? d.FileName : before;
        }

        private void OpenStudy()
        {
            var d = new OpenFileDialog { Filter = "Study|*" + Files.StudyEnd, Title = "Study file" };
            if (d.ShowDialog(this) != true) return;
            try
            {
                StudyFile f = Files.Study(d.FileName);
                if (f.MadeUp) { message = "This study holds made-up patients. Real ones cannot be added to it."; Show(0); return; }
                KeyFile k = new KeyFile();
                string kp = null;
                if (f.Cases.Count > 0)
                {
                    var q = new OpenFileDialog { Filter = "Key|*" + Files.KeyEnd, Title = "The key file of this study (without it a patient could be taken twice)" };
                    if (q.ShowDialog(this) != true) return;
                    k = Files.Key(q.FileName);
                    kp = q.FileName;
                    if (f.Cases.Any(x => k.Patients.All(y => y.Code != x.Code))) { message = "This key does not belong to this study: some codes are missing in it."; Show(0); return; }
                }
                Take(f, k);
                studyPath = d.FileName;
                keyPath = kp;
                if (f.Design.Locked) message = "The question of this study is already fixed and its results may have been seen. If you add patients now, say so in the paper.";
            }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException) { message = "This file could not be opened: " + e.Message; }
            Show(0);
        }

        // ------------------------------------------------------------ 2 patients

        private void PatientPage(Panel c)
        {
            c.Children.Add(Kit.Text("Paste the IDs of the patients. Take all patients who fit your criteria, not only those who show what you expect.", 13, false, Kit.Muted, 4));
            Label(c, "Patient IDs, one in each line");
            TextBox list = Lead(Kit.Lines(ids, 170));
            list.Width = 420;
            c.Children.Add(list);
            Label(c, "How are the plans of each arm recognised?", "Words in the name of the course or plan, separated by commas; one is enough. A minus in front means: must not be there, for example  VMAT, RA, -QA. If no plan or several plans fit, you choose on the next page.");
            for (int i = 0; i < rules.Count; i++)
            {
                ArmRule r = rules[i];
                TextBox t = Kit.Input(r.Contains, 260);
                t.TextChanged += (s, e) => r.Contains = t.Text;
                TextBlock name = Kit.At(Kit.Text(study.Design.Arms[i], 13, true), 0, 6);
                name.Width = 130;
                CheckBox only = Kit.At(Kit.Tick("only approved", r.OnlyApproved, x => r.OnlyApproved = x), 12);
                c.Children.Add(Kit.At(Kit.Row(name, t, Kit.At(Kit.Text("Technique", 12.5), 14, 6, 6), Kit.Choice(new[] { "any" }.Concat(Guard.Techniques.Where(x => x.Length > 0)), r.Technique.Length == 0 ? "any" : r.Technique, 130, x => r.Technique = x == "any" ? "" : x), only), 0, 0, 0, 6));
            }
            c.Children.Add(Kit.At(Lead(Kit.MainButton("Look for the plans", () =>
            {
                ids = list.Text;
                List<string> l = ArmRule.Ids(ids);
                if (l.Count == 0) { message = "There is no patient ID yet."; Show(1); return; }
                Look(l);
                Show(work.Entries.Count > 0 ? 2 : 1);
            })), 0, 12));
        }

        internal void Look(List<string> l)
        {
            report = "";
            work = new Collection(eclipse, study, key, names, Step) { AfterPatient = Save };
            Busy(() => work.Look(l, rules));
            Carry();
        }

        // ------------------------------------------------------------ 3 plans

        private void PlanPage(Panel c)
        {
            int open = work.Entries.Count(e => e.Problem.Length == 0 && e.LeftOut.Length == 0 && !e.Complete);
            c.Children.Add(Kit.Text(work.Entries.Count + " patients. " + (open == 0 ? "All plans are chosen." : open + " still need your choice.") + " Look at the proposals too.", 13, false, Kit.Muted, 8));
            foreach (PatientEntry x in work.Entries.OrderBy(e => e.Problem.Length > 0 ? 0 : e.LeftOut.Length == 0 && !e.Complete ? 1 : e.LeftOut.Length > 0 ? 3 : 2))
            {
                PatientEntry e = x;
                var s = new StackPanel();
                s.Children.Add(Kit.Text(e.Id, 13.5, true, null, 4));
                if (e.Problem.Length > 0) { s.Children.Add(Kit.Text("This patient " + e.Problem + ".", 12.5, false, Kit.Bad)); c.Children.Add(Kit.Card(s, 0xB3261E)); continue; }
                if (e.LeftOut.Length > 0) { s.Children.Add(Kit.Row(Kit.At(Kit.Text("Left out: " + e.LeftOut, 12.5), 0, 5, 8), Kit.Link("take in again", () => { e.LeftOut = ""; Show(2); }))); c.Children.Add(Kit.Card(s, 0x9AA3AF)); continue; }
                List<string> labels = e.Candidates.Select(p => p.Label + "   (" + p.Words + ")").ToList();
                for (int a = 0; a < study.Design.Arms.Count; a++)
                {
                    int arm = a;
                    TextBlock t = Kit.At(Kit.Text(study.Design.Arms[a], 12.5), 0, 5);
                    t.Width = 110;
                    s.Children.Add(Kit.At(Kit.Row(t, Kit.Choice(new[] { "please choose" }.Concat(labels), e.Chosen[a] < 0 ? "please choose" : labels[e.Chosen[a]], 600, w =>
                    {
                        int k = labels.IndexOf(w);
                        if (k >= 0 && (!e.Candidates[k].DoseValid || e.Chosen.Where((q, i) => i != arm).Contains(k))) message = !e.Candidates[k].DoseValid ? "This plan has no valid dose." : "One plan cannot stand for two arms.";
                        else e.Chosen[arm] = k;
                        Show(2);
                    })), 0, 0, 0, 4));
                }
                TextBox why = Kit.Input("", 260);
                s.Children.Add(Kit.At(Kit.Row(why, Kit.At(Kit.Link("leave out, with this reason", () => { if (why.Text.Trim().Length >= 5) e.LeftOut = why.Text.Trim(); else message = "Write the reason into the field first. It goes into the paper."; Show(2); }), 6)), 110, 2));
                c.Children.Add(Kit.Card(s, e.Complete ? 0x2E8B57 : 0xE8A317));
            }
            c.Children.Add(Kit.At(Lead(Kit.MainButton("Next: structures", () => Show(3))), 0, 8));
        }

        // ------------------------------------------------------------ 4 structures

        private void StructurePage(Panel c)
        {
            List<KeyValuePair<string, int>> open = work.OpenNames();
            c.Children.Add(Kit.Text("The same organ must have the same name in all patients. Known names are matched; the others are a question for you. Your answer is remembered on this computer.", 13, false, Kit.Muted, 8));
            c.Children.Add(Kit.Note("A wall is not the whole organ, and a planning risk volume is not the organ either: give them their own names, such as Rectum_Wall or SpinalCord_PRV. Give the target that the study looks at the name PTV_High.", 0xE4EEF9, 0x1B5EA8));
            var choices = new[] { NoThanks }.Concat(Names.Standard).ToList();
            Action<string, int, string> row = (id, n, now) =>
            {
                var box = new ComboBox { Width = 220, IsEditable = true, FontSize = 12.5, Text = now ?? "", VerticalAlignment = VerticalAlignment.Center };
                foreach (string s in choices) box.Items.Add(s);
                if (now != null) box.Text = now;
                Action take = () =>
                {
                    string t = (box.Text ?? "").Trim(), k = Names.Key(id);
                    if (t.Length == 0) { names.Remove(k); return; }
                    if (t == NoThanks) { names[k] = ""; return; }
                    if (Names.Allowed(t)) names[k] = Names.Standard.FirstOrDefault(s => string.Equals(s, t, StringComparison.OrdinalIgnoreCase)) ?? t;
                    else { box.Text = ""; MessageBox.Show(this, "Only letters, digits, _ + and - can be used, at most 30.", Title); }
                };
                box.LostKeyboardFocus += (s, e) => take();
                box.DropDownClosed += (s, e) => take();
                TextBlock a = Kit.At(Kit.Text(id, 13), 0, 5), b = Kit.At(Kit.Text(n + (n == 1 ? " patient" : " patients"), 12, false, Kit.Muted), 0, 6);
                a.Width = 240; b.Width = 90;
                c.Children.Add(Kit.At(Kit.Row(a, b, box), 0, 0, 0, 5));
            };
            if (open.Count > 0)
            {
                c.Children.Add(Kit.At(Kit.Row(Kit.At(Kit.Text(open.Count + (open.Count == 1 ? " name is not known" : " names are not known"), 14, true), 0, 6, 12), Kit.Link("take none of the names that are left", () => { foreach (var o in work.OpenNames()) names[Names.Key(o.Key)] = ""; Show(3); })), 0, 6, 0, 6));
                foreach (var o in open) row(o.Key, o.Value, null);
            }
            var openNames = new HashSet<string>(open.Select(o => o.Key), StringComparer.OrdinalIgnoreCase);
            List<KeyValuePair<string, int>> known = work.AllNames().Where(o => !openNames.Contains(o.Key)).ToList();
            c.Children.Add(Kit.At(Kit.Text("Matched: please look through them", 14, true), 0, 12, 0, 6));
            foreach (var o in known) { string n = Names.Propose(o.Key, "", names); row(o.Key, o.Value, n == "" ? NoThanks : n); }
            c.Children.Add(Kit.At(Lead(Kit.MainButton("Next: collect", () => { Remember(); Show(4); })), 0, 12));
        }

        private void Remember()
        {
            if (namesFile == null) return;
            try { Files.Safely(namesFile, System.Text.Encoding.UTF8.GetBytes(Json.Write(names))); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { message = "Your answers are used now, but they could not be remembered for the next time: " + e.Message; }
        }

        // ------------------------------------------------------------ 5 collect

        private void CollectPage(Panel c)
        {
            int ready = work.Entries.Count(e => e.Problem.Length == 0 && e.LeftOut.Length == 0 && e.Chosen.Any(x => x >= 0)), part = work.Entries.Count(e => e.Problem.Length == 0 && e.LeftOut.Length == 0 && !e.Complete), open = work.OpenNames().Count;
            c.Children.Add(Kit.Text(report.Length > 0 ? "Finished." : ready + " patients will be read. After each one the files are saved, so you can stop at any time.", 13, false, Kit.Muted, 8));
            if (report.Length == 0)
            {
                if (part > 0) c.Children.Add(Kit.Note(part + " patients have no plan for some arm. They are taken with the plans they have, and the fairness check will name them. Patients without any plan are not taken.", 0xFDF0D5, 0x7A4B00));
                if (open > 0) c.Children.Add(Kit.Note(open + " structure names are not matched. These structures will be missing.", 0xFDF0D5, 0x7A4B00));
                Button go = Kit.MainButton("Collect", () => { Collect(new Random()); Show(4); });
                go.IsEnabled = ready > 0;
                c.Children.Add(Lead(go));
                return;
            }
            c.Children.Add(Kit.Card(Kit.Column(Kit.Text(study.Cases.Count + " patients are in the study", 15, true, null, 4), Kit.Text("Study file: " + studyPath + "\nKey file: " + keyPath, 12.5, false, null, 6), Kit.Text("Now open the study file with PlanResearch.Study.exe. That works on any computer with Windows, without Eclipse.", 12.5)), 0x2E8B57));
            List<PatientEntry> bad = work.Entries.Where(e => e.Problem.Length > 0).ToList();
            if (bad.Count > 0) c.Children.Add(Kit.Note("Not taken:\n" + string.Join("\n", bad.Select(e => e.Id + ": " + e.Problem)), 0xFDF0D5, 0x7A4B00));
            if (work.Said.Count > 0) c.Children.Add(Kit.Note("What Eclipse said (only here on the screen):\n" + string.Join("\n", work.Said.Distinct().Take(8)), 0xF0F1F3, 0x3A424E));
            TextBox t = Kit.Lines(report, 300);
            t.IsReadOnly = true;
            t.FontFamily = new System.Windows.Media.FontFamily("Consolas");
            c.Children.Add(Kit.Card(Kit.Column(Kit.Text("Test report", 14, true, null, 4), Kit.Text("If something says NO, this text helps to find the reason. It holds only these fixed sentences: no patients, no numbers, nothing about your hospital. It is not saved anywhere.", 12.5, false, Kit.Muted, 6), t), 0x9AA3AF));
        }

        internal void Collect(Random random)
        {
            Busy(() => work.Collect(random));
            string before = message;
            message = "";
            Busy(Save);
            if (message.Length == 0) message = before;
            report = work.TestReport();
        }

        /// <summary>The key goes first: a study without its key could never be continued.</summary>
        private void Save()
        {
            if (studyPath == null || keyPath == null) return;
            Files.Save(keyPath, key);
            Files.Save(studyPath, study, work.Secrets);
        }

        // ------------------------------------------------------------ long work

        private readonly TextBlock doing = Kit.Text("", 14, true, null, 10);
        private readonly ProgressBar bar = new ProgressBar { Width = 420, Height = 14, Maximum = 1 };

        private void Step(string text, double share)
        {
            doing.Text = text;
            bar.Value = share;
            // Eclipse allows only one thread, so the window gets its moment here.
            Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
            if (stop) throw new OperationCanceledException();
        }

        private void Busy(Action what)
        {
            stop = false;
            busy = true;
            if (doing.Parent != null) ((Panel)doing.Parent).Children.Clear();
            KeepPlace();
            root.Children.Clear();
            root.ColumnDefinitions.Clear();
            var c = Kit.Column(doing, bar, Kit.At(Lead(Kit.Button("Stop", () => stop = true)), 0, 14));
            c.HorizontalAlignment = HorizontalAlignment.Center;
            c.VerticalAlignment = VerticalAlignment.Center;
            root.Children.Add(c);
            try { what(); }
            catch (OperationCanceledException) { message = "Stopped. What was read before is kept."; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException) { message = "Stopped: " + e.Message; }
            finally { busy = false; }
        }
    }
}
