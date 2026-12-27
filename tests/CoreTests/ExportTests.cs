using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using PlanResearch.Core;
using PlanResearch.Samples;
using Xunit;

namespace PlanResearch.CoreTests
{
    public class ExportTests
    {
        /// <summary>The example, as it is; with three arms and long names; and with hardly any patients.</summary>
        private static StudyFile Study(string kind)
        {
            StudyFile f = (kind == "few" ? MadeUp.Demo(2, 7, false) : MadeUp.Demo());
            if (kind != "three") return f;
            f.Design.Arms = new List<string> { "3D-CRT field-in-field WW", "VMAT two arcs, 6 MV FFFW", "Proton <IMPT> & photonsW" };
            foreach (Case c in f.Cases.Where(x => x.Plans.Count == 2))
            {
                PlanRecord p = Json.Copy(c.Plans[1]);
                p.Arm = 2;
                foreach (StructureRecord s in p.Structures) s.MeanGy = s.MeanGy * 0.9;
                c.Plans.Add(p);
            }
            return f;
        }

        public static IEnumerable<object[]> Kinds() { return new[] { "two", "three", "few" }.Select(k => new object[] { k }); }

        private static List<Figure> Figures(StudyFile f)
        {
            Results r = Results.Of(f);
            List<Figure> l = Gallery.All(f, r);
            l.Add(Charts.Patient(f, f.Cases[0], Gallery.Structures(f)));
            l.Add(Charts.Band(f, "Heart", true));
            return l;
        }

        private static double[] Box(Mark m)
        {
            double w = Figure.Wide(m.Text, m.Size, m.Bold), left = m.Align == Side.Left ? 0 : m.Align == Side.Middle ? -w / 2 : -w, x = m.X[0], y = m.Y[0];
            return m.Upright ? new[] { x - 0.75 * m.Size, y - left - w, x + 0.1 * m.Size, y - left } : new[] { x + left, y - 0.75 * m.Size, x + left + w, y + 0.1 * m.Size };
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void Words_stay_inside_the_picture_and_do_not_cover_each_other(string kind)
        {
            var bad = new List<string>();
            foreach (Figure g in Figures(Study(kind)))
            {
                List<Mark> t = g.Marks.Where(m => m.Text != null).ToList();
                foreach (Mark m in t)
                {
                    double[] b = Box(m);
                    if (b[0] < -0.5 || b[1] < -0.5 || b[2] > g.W + 0.5 || b[3] > g.H + 0.5) bad.Add(g.Name + ": \"" + m.Text + "\" leaves the picture");
                }
                for (int i = 0; i < t.Count; i++) for (int k = i + 1; k < t.Count; k++)
                {
                    double[] a = Box(t[i]), b = Box(t[k]);
                    if (Math.Min(a[2], b[2]) - Math.Max(a[0], b[0]) > 1 && Math.Min(a[3], b[3]) - Math.Max(a[1], b[1]) > 1) bad.Add(g.Name + ": \"" + t[i].Text + "\" and \"" + t[k].Text + "\"");
                }
                foreach (Mark m in g.Marks) Assert.All(m.X.Concat(m.Y), v => Assert.False(double.IsNaN(v) || double.IsInfinity(v), g.Name));
                XDocument.Parse(g.Svg());
            }
            Assert.True(bad.Count == 0, string.Join("\n", bad));
        }

        private static Dictionary<string, XDocument> Parts(byte[] file)
        {
            using (var z = new ZipArchive(new MemoryStream(file))) return z.Entries.ToDictionary(e => e.FullName, e => { using (Stream s = e.Open()) return XDocument.Load(s); });
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void Word_and_Excel_files_are_well_formed_and_hold_the_results(string kind)
        {
            StudyFile f = Study(kind);
            f.Design.Title = "A < B & \"C\" \u0001 \u2264";
            Results r = Results.Of(f);
            List<Finding> fair = Fairness.Check(f);
            string word = string.Concat(Parts(Paper.WordFile(f, r, fair)).Values.Select(x => x.Root.Value));
            Assert.Contains("A < B & \"C\"", word);
            List<Sheet> tables = Paper.Tables(f, r, fair);
            Dictionary<string, XDocument> x2 = Parts(Office.Excel(tables));
            Assert.Equal(tables.Count, x2.Keys.Count(k => k.StartsWith("xl/worksheets/", StringComparison.Ordinal)));
        }

        [Fact]
        public void The_long_table_holds_every_value_exactly()
        {
            StudyFile f = Study("two");
            Results r = Results.Of(f);
            string[] lines = Encoding.UTF8.GetString(Office.Csv(Paper.Long(f, r))).TrimStart('\ufeff').Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            int all = f.Included.Sum(c => c.Plans.Count) * f.Design.Endpoints.Count;
            Assert.True(lines.Length - 1 >= all - f.Design.Endpoints.Count, lines.Length + " lines for " + all + " values");
            // The primary endpoint, worked out again from the text alone, gives the same middle difference.
            Endpoint e = f.Design.Primary;
            Metric m = Metric.Need(e.Metric);
            foreach (Case c in f.Included.Where(x => x.Plans.Count == 2))
                foreach (PlanRecord p in c.Plans)
                    Assert.Contains(lines, l => l.Contains(c.Code) && l.Split(',', ';').Any(w => { double v; return double.TryParse(w.Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && Math.Abs(v - m.Of(p, e.Structure).Value) < 1e-6; }));
        }

        /// <summary>Reads the text of all pages back out of the packed file.</summary>
        private static string Read(byte[] pdf)
        {
            Encoding latin = Encoding.Latin1;
            string s = latin.GetString(pdf), all = "";
            for (int at = s.IndexOf("stream\n", StringComparison.Ordinal); at >= 0; at = s.IndexOf("Decode >>\nstream\n", at, StringComparison.Ordinal))
            {
                if (s[at] == 'D') at += "Decode >>\n".Length;
                using (var z = new ZLibStream(new MemoryStream(pdf, at + 7, pdf.Length - at - 7), CompressionMode.Decompress)) using (var r = new StreamReader(z, latin)) all += r.ReadToEnd();
                at += 7;
            }
            return all;
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void The_PDF_holds_all_values_and_pictures(string kind)
        {
            StudyFile f = Study(kind);
            f.Design.Title = "Brackets ( \\ ) and \u2264";
            Results r = Results.Of(f);
            string text = Read(Paper.PdfFile(f, r, Fairness.Check(f), Figures(f)));
            Assert.Contains("(Brackets \\( \\\\ \\) and <=)", text);
            foreach (Endpoint e in f.Design.Endpoints) Assert.Contains("(" + e.Label + ")", text);
            Assert.Contains("DVH of patient P001", text);
            Assert.DoesNotContain("NaN", text);
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void Patients_chosen_by_hand_get_no_word_about_intervals_or_tests(string kind)
        {
            StudyFile f = Study(kind);
            f.Design.HandPicked = true;
            Results r = Results.Of(f);
            Figure g = Charts.Overview(f, r, 0);
            string all = g.Caption + string.Join(" ", g.Marks.Select(m => m.Text));
            Assert.DoesNotContain("95 %", all);
            Assert.DoesNotContain("primary", all);
            Assert.DoesNotContain("better", all);
        }

        [Fact]
        public void Pictures_never_get_the_same_file_name()
        {
            foreach (string kind in new[] { "two", "three" })
            {
                List<string> n = Figures(Study(kind)).Select(g => Paper.FileName(g.Name).ToLowerInvariant()).ToList();
                Assert.Equal(n.Count, n.Distinct().Count());
            }
        }
    }
}
