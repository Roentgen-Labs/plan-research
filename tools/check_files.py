"""Opens the exported Excel and Word files with two other programs' libraries. Needs Python with openpyxl and python-docx."""
import sys, os, csv, openpyxl, docx
d = sys.argv[1]
b = openpyxl.load_workbook(os.path.join(d, "tables.xlsx"))
print("sheets:", [(s.title, s.max_row, s.max_column) for s in b])
w = docx.Document(os.path.join(d, "report.docx"))
print("word:", len(w.paragraphs), "paragraphs,", len(w.tables), "tables")
rows = list(csv.reader(open(os.path.join(d, "values.csv"), encoding="utf-8-sig")))
print("csv:", len(rows) - 1, "rows,", rows[0]); print(rows[1])
assert len({len(r) for r in rows}) == 1 and b.worksheets and w.tables
print("ok")
