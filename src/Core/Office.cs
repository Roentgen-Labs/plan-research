using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace PlanResearch.Core
{
    /// <summary>A table with a heading row. Cells are texts or numbers.</summary>
    public sealed class Sheet
    {
        public string Title, Note = "";
        public List<object[]> Rows = new List<object[]>();
        public Sheet(string title, params object[] head) { Title = title; if (head.Length > 0) Rows.Add(head); }
        public void Add(params object[] row) { Rows.Add(row); }
    }

    /// <summary>Writes simple Word and Excel files without Word and Excel. They hold tables and paragraphs, nothing that runs.</summary>
    public static class Office
    {
        private const string Head = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n", Types = "http://schemas.openxmlformats.org/package/2006/content-types", Rel = "http://schemas.openxmlformats.org/package/2006/relationships", Doc = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

        private static byte[] Zip(List<KeyValuePair<string, string>> parts)
        {
            using (var m = new MemoryStream())
            {
                using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
                    foreach (var p in parts)
                    {
                        ZipArchiveEntry e = z.CreateEntry(p.Key, CompressionLevel.Optimal);
                        e.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
                        byte[] b = new UTF8Encoding(false).GetBytes(Head + p.Value);
                        using (Stream s = e.Open()) s.Write(b, 0, b.Length);
                    }
                return m.ToArray();
            }
        }

        private static KeyValuePair<string, string> Part(string name, string text) { return new KeyValuePair<string, string>(name, text); }

        // ------------------------------------------------------------ Excel

        public static byte[] Excel(List<Sheet> sheets)
        {
            var parts = new List<KeyValuePair<string, string>>();
            var names = new List<string>();
            foreach (Sheet s in sheets)
            {
                string n = new string(s.Title.Where(c => "[]:*?/\\'".IndexOf(c) < 0).ToArray());
                if (n.Length > 28) n = n.Substring(0, 28);
                string t = n;
                for (int k = 2; names.Contains(t, StringComparer.OrdinalIgnoreCase); k++) t = n + " " + k;
                names.Add(t);
            }
            parts.Add(Part("[Content_Types].xml", "<Types xmlns=\"" + Types + "\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>"
                + string.Concat(names.Select((n, i) => "<Override PartName=\"/xl/worksheets/sheet" + (i + 1) + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>")) + "</Types>"));
            parts.Add(Part("_rels/.rels", "<Relationships xmlns=\"" + Rel + "\"><Relationship Id=\"rId1\" Type=\"" + Doc + "/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>"));
            parts.Add(Part("xl/workbook.xml", "<workbook xmlns=\"" + Main + "\" xmlns:r=\"" + Doc + "\"><sheets>" + string.Concat(names.Select((n, i) => "<sheet name=\"" + Figure.Safe(n) + "\" sheetId=\"" + (i + 1) + "\" r:id=\"rId" + (i + 1) + "\"/>")) + "</sheets></workbook>"));
            parts.Add(Part("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"" + Rel + "\">" + string.Concat(names.Select((n, i) => "<Relationship Id=\"rId" + (i + 1) + "\" Type=\"" + Doc + "/worksheet\" Target=\"worksheets/sheet" + (i + 1) + ".xml\"/>")) + "<Relationship Id=\"rId" + (names.Count + 1) + "\" Type=\"" + Doc + "/styles\" Target=\"styles.xml\"/></Relationships>"));
            parts.Add(Part("xl/styles.xml", "<styleSheet xmlns=\"" + Main + "\"><fonts count=\"2\"><font><sz val=\"10\"/><name val=\"Arial\"/></font><font><b/><sz val=\"10\"/><name val=\"Arial\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"2\"><xf fontId=\"0\"/><xf fontId=\"1\" applyFont=\"1\"/></cellXfs></styleSheet>"));
            for (int i = 0; i < sheets.Count; i++)
            {
                Sheet s = sheets[i];
                var b = new StringBuilder("<worksheet xmlns=\"" + Main + "\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
                int wide = s.Rows.Max(r => r.Length);
                for (int c = 0; c < wide; c++) b.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + Math.Max(9, Math.Min(60, s.Rows.Where(r => c < r.Length && r[c] != null).Select(r => Convert.ToString(r[c], Txt.Inv).Length).DefaultIfEmpty(8).Max() + 2)) + "\" customWidth=\"1\"/>");
                b.Append("</cols><sheetData>");
                for (int r = 0; r < s.Rows.Count; r++)
                {
                    b.Append("<row r=\"" + (r + 1) + "\">");
                    for (int c = 0; c < s.Rows[r].Length; c++)
                    {
                        object v = s.Rows[r][c];
                        string at = Column(c) + (r + 1), style = r == 0 ? " s=\"1\"" : "";
                        if (v is int) v = (double)(int)v;
                        if (v == null || v is double && (double.IsNaN((double)v) || double.IsInfinity((double)v))) continue;
                        if (v is double) b.Append("<c r=\"" + at + "\"" + style + "><v>" + ((double)v).ToString("R", Txt.Inv) + "</v></c>");
                        else b.Append("<c r=\"" + at + "\"" + style + " t=\"inlineStr\"><is><t xml:space=\"preserve\">" + Figure.Safe(v.ToString()) + "</t></is></c>");
                    }
                    b.Append("</row>");
                }
                parts.Add(Part("xl/worksheets/sheet" + (i + 1) + ".xml", b.Append("</sheetData></worksheet>").ToString()));
            }
            return Zip(parts);
        }

        private static string Column(int c) { return c < 26 ? ((char)('A' + c)).ToString() : Column(c / 26 - 1) + (char)('A' + c % 26); }

        // ------------------------------------------------------------ Word

        /// <summary>Texts and tables in the order given. A text that begins with "# " is a heading.</summary>
        public static byte[] WordFile(List<object> content)
        {
            var b = new StringBuilder("<w:document xmlns:w=\"" + Word + "\"><w:body>");
            foreach (object o in content)
            {
                var s = o as Sheet;
                if (s == null) { string t = (string)o; if (t.StartsWith("# ", StringComparison.Ordinal)) Paragraph(b, t.Substring(2), true, 26, 240); else foreach (string p in t.Split('\n')) Paragraph(b, p.TrimEnd('\r'), false, 20, 80); continue; }
                Paragraph(b, s.Title, true, 20, 160);
                int wide = s.Rows.Max(r => r.Length);
                // Lines above, below the heading and at the end, as papers have them.
                b.Append("<w:tbl><w:tblPr><w:tblW w:w=\"5000\" w:type=\"pct\"/><w:tblBorders><w:top w:val=\"single\" w:sz=\"8\" w:color=\"000000\"/><w:bottom w:val=\"single\" w:sz=\"8\" w:color=\"000000\"/></w:tblBorders><w:tblCellMar><w:left w:w=\"60\" w:type=\"dxa\"/><w:right w:w=\"60\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr><w:tblGrid>" + string.Concat(Enumerable.Repeat("<w:gridCol w:w=\"" + 9600 / wide + "\"/>", wide)) + "</w:tblGrid>");
                for (int r = 0; r < s.Rows.Count; r++)
                {
                    b.Append("<w:tr><w:trPr><w:cantSplit/>" + (r == 0 ? "<w:tblHeader/>" : "") + "</w:trPr>");
                    for (int c = 0; c < wide; c++)
                    {
                        object v = c < s.Rows[r].Length ? s.Rows[r][c] : "";
                        b.Append("<w:tc><w:tcPr><w:tcW w:w=\"0\" w:type=\"auto\"/>" + (r == 0 ? "<w:tcBorders><w:bottom w:val=\"single\" w:sz=\"6\" w:color=\"000000\"/></w:tcBorders>" : "") + "</w:tcPr>");
                        Paragraph(b, v is double ? Txt.Num((double)v, 4) : Convert.ToString(v, Txt.Inv), r == 0, 17, 20);
                        b.Append("</w:tc>");
                    }
                    b.Append("</w:tr>");
                }
                b.Append("</w:tbl>");
                Paragraph(b, s.Note, false, 17, 40);
            }
            b.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1134\" w:right=\"1134\" w:bottom=\"1134\" w:left=\"1134\" w:header=\"567\" w:footer=\"567\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>");
            return Zip(new List<KeyValuePair<string, string>>
            {
                Part("[Content_Types].xml", "<Types xmlns=\"" + Types + "\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>"),
                Part("_rels/.rels", "<Relationships xmlns=\"" + Rel + "\"><Relationship Id=\"rId1\" Type=\"" + Doc + "/officeDocument\" Target=\"word/document.xml\"/></Relationships>"),
                Part("word/document.xml", b.ToString())
            });
        }

        private static void Paragraph(StringBuilder b, string text, bool bold, int size, int before)
        {
            string look = "<w:rPr><w:rFonts w:ascii=\"Arial\" w:hAnsi=\"Arial\" w:cs=\"Arial\"/>" + (bold ? "<w:b/>" : "") + "<w:sz w:val=\"" + size + "\"/></w:rPr>";
            b.Append("<w:p><w:pPr><w:spacing w:before=\"" + before + "\" w:after=\"20\"/></w:pPr>");
            if (!string.IsNullOrEmpty(text)) b.Append("<w:r>" + look + "<w:t xml:space=\"preserve\">" + Figure.Safe(text) + "</w:t></w:r>");
            b.Append("</w:p>");
        }

        public static byte[] Csv(Sheet s)
        {
            Func<object, string> cell = v => { if (v is double && double.IsNaN((double)v)) return ""; string t = v is double ? ((double)v).ToString("R", Txt.Inv) : Convert.ToString(v, Txt.Inv) ?? ""; return t.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + t.Replace("\"", "\"\"") + "\"" : t; };
            return new UTF8Encoding(true).GetBytes(string.Concat(s.Rows.Select(r => string.Join(",", r.Select(cell)) + "\r\n")));
        }
    }
}
