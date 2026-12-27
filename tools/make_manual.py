"""Makes the PDF of docs/MANUAL.md with Microsoft Edge.   python tools/make_manual.py <file.pdf>"""
import os, pathlib, re, subprocess, sys, tempfile
import markdown

root = pathlib.Path(__file__).resolve().parent.parent
out = pathlib.Path(sys.argv[1]).resolve()
text = (root / "docs/MANUAL.md").read_text(encoding="utf8")
# Python's markdown wants an empty line before a list.
text = re.sub(r"(?m)^(?!\s*[*|>#]|\s*\d+\.\s)(.+)\n(?=\* )", r"\1\n\n", text)
body = markdown.markdown(text, extensions=["tables", "fenced_code", "toc", "sane_lists"])
body = body.replace('src="images/', 'src="' + (root / "docs/images").as_uri() + "/")
heads = re.findall(r'<h2 id="([^"]+)">(.*?)</h2>', body)
toc = "<div class=toc><h3>Contents</h3>" + "".join(f'<p><a href="#{i}">{t}</a></p>' for i, t in heads) + "</div>"
body = body.replace("<h2", toc + "<h2", 1)
css = """@page{size:A4;margin:17mm 16mm 17mm 16mm;@bottom-right{content:counter(page) " / " counter(pages);font:9px Arial;color:#666}
@bottom-left{content:"Plan Research, user manual. For research only, not a medical device.";font:9px Arial;color:#666}}
body{font:10.3pt/1.42 Arial,sans-serif;color:#1e2228}h1{font-size:24pt;margin:0 0 6px}h2{font-size:15.5pt;color:#1b5ea8;margin:22px 0 8px;break-after:avoid}
h3{font-size:12pt;margin:16px 0 6px;break-after:avoid}a{color:#1b5ea8;text-decoration:none}
table{border-collapse:collapse;width:100%;margin:8px 0 12px;font-size:9.2pt}th{text-align:left;background:#eef2f7}td,th{border-bottom:1px solid #d0d4da;padding:4px 7px;vertical-align:top}tr{break-inside:avoid}
code{font:8.9pt Consolas,monospace;background:#f1f3f6;padding:1px 3px}td code{white-space:nowrap}pre{background:#f1f3f6;padding:8px 11px;break-inside:avoid}pre code{padding:0}
img{max-width:100%;max-height:112mm;display:block;margin:8px auto;border:1px solid #d0d4da}p:has(img){break-inside:avoid;break-before:avoid}
blockquote{margin:10px 0;padding:6px 14px;border-left:4px solid #e8a317;background:#fdf6e6}.toc{margin:14px 0;padding:6px 16px;background:#f5f6f8;break-after:page}.toc p{margin:4px 0}"""
page = f"<!doctype html><html lang=en><meta charset=utf-8><title>Plan Research: user manual</title><style>{css}</style><body>{body}</body></html>"
edge = next(p for p in (pathlib.Path(os.environ[v]) / "Microsoft/Edge/Application/msedge.exe" for v in ("ProgramFiles(x86)", "ProgramFiles")) if p.exists())
with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as t:
    h = pathlib.Path(t) / "manual.html"
    h.write_text(page, encoding="utf8")
    subprocess.run([str(edge), "--headless", "--disable-gpu", "--no-first-run", f"--user-data-dir={t}/profile", "--no-pdf-header-footer", f"--print-to-pdf={out}", h.as_uri()], check=True, timeout=60, capture_output=True)
print(out, out.stat().st_size)
