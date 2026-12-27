"""Compares every statistical function of the tool with SciPy (or with a direct count) on random data. Needs Python with numpy and scipy."""
import itertools, math, os, subprocess, sys, tempfile
import numpy as np
from scipy import stats

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
exe = os.path.join(root, "tests", "Probe", "bin", "Release", "net9.0", "Probe.dll")
seed = int(sys.argv[1]) if len(sys.argv) > 1 else 20261227
rng = np.random.default_rng(seed)
lines, want = [], []
row = lambda v: ",".join(repr(float(x)) for x in v)
def ask(name, v, answer, text=None):
    lines.append(name + "|" + (text or row(v))); want.append((name, np.atleast_1d(np.array(answer, float))))

def counted(d):
    """Wilcoxon p by listing every sign, also with equal ranks. For few pairs."""
    d = d[d != 0]
    if len(d) == 0: return 1.0
    r = stats.rankdata(np.abs(d)); plus = r[d > 0].sum(); low = min(plus, r.sum() - plus)
    signs = np.array(list(itertools.product([0, 1], repeat=len(d))))
    return min(1.0, 2 * np.mean(signs @ r <= low + 1e-9))

def hl(d):
    n = len(d); i, j = np.triu_indices(n); w = np.sort((d[i] + d[j]) / 2); ways = np.zeros(n * (n + 1) // 2 + 1); ways[0] = 1
    for k in range(1, n + 1): ways[k:] += ways[:-k].copy()
    c = np.cumsum(ways) / 2.0 ** n; k = int(np.sum(c <= 0.025))
    return [np.median(w)] + ([w[k - 1], w[len(w) - k]] if k else [np.nan, np.nan])

for i in range(1000):
    n = int(rng.integers(3, 61)); d = rng.normal(rng.normal(0, 1), rng.uniform(.3, 4), n)
    ask("wilcoxon", d, stats.wilcoxon(d, method="exact").pvalue)
    if n <= 50: ask("hl", d, hl(d))
    t = stats.ttest_1samp(d, 0); ci = t.confidence_interval()
    ask("t", d, [d.mean(), ci.low, ci.high, t.pvalue])
    ask("describe", d, [*np.quantile(d, [.25, .5, .75]), d.mean(), d.std(ddof=1)])
    m = np.sort(d); k = 0
    while k < n // 2 and stats.binom.cdf(k, n, .5) <= .025: k += 1
    ask("median", d, [np.median(d)] + ([m[k - 1], m[n - k]] if k else [np.nan] * 2))
    k = int(rng.integers(3, 6)); x = rng.normal(0, 1, (n, k)) + rng.normal(0, .5, k)
    if i % 2: x = np.round(x, 0)                                                  # equal values
    if not all(len(set(q)) == 1 for q in x): ask("friedman", None, stats.friedmanchisquare(*x.T).pvalue, ";".join(row(q) for q in x))
    p = rng.uniform(0, 1, int(rng.integers(1, 15))) ** 3
    o = np.argsort(p); h = np.empty(len(p)); h[o] = np.minimum(1, np.maximum.accumulate((len(p) - np.arange(len(p))) * p[o])); ask("holm", p, h)
    b, c = int(rng.integers(0, 30)), int(rng.integers(0, 30)); ask("mcnemar", [b, c], stats.binomtest(b, b + c).pvalue if b + c else 1)
    z, df, q = rng.normal(0, 2.5), int(rng.integers(1, 120)), rng.uniform(.0005, .5)
    ask("tails", [z, df, q], [stats.norm.sf(z), stats.t.sf(z, df), stats.chi2.sf(abs(z) * 5, df), stats.t.isf(q, df)])
for i in range(300):                                                              # equal ranks and zeros
    d = np.round(rng.normal(.3, 1.2, int(rng.integers(3, 13))), 0); ask("wilcoxon", d, counted(d))
for i in range(50):                                                               # more than 200 pairs: approximation, also with equal ranks
    d = rng.normal(.05, 1, int(rng.integers(201, 400)));
    if i % 2: d = np.round(d, 1)
    d = d[d != 0]
    if len(d) > 200: ask("wilcoxon", d, stats.wilcoxon(d, method="asymptotic", correction=False).pvalue)

with tempfile.TemporaryDirectory() as t:
    a, b = os.path.join(t, "a"), os.path.join(t, "b")
    open(a, "w").write("\n".join(lines))
    subprocess.run(["dotnet", exe, a, b], check=True)
    got = [np.array([float(x) for x in l.split(",")]) for l in open(b).read().split("\n") if l]
assert len(got) == len(want)
worst, count, bad = {}, {}, 0
for (name, w), g, l in zip(want, got, lines):
    count[name] = count.get(name, 0) + 1
    same = w.shape == g.shape and np.array_equal(np.isnan(w), np.isnan(g))
    e = np.nanmax(np.abs(w - g) / np.maximum(1e-3, np.abs(w))) if same and not np.all(np.isnan(w)) else (0 if same else math.inf)
    worst[name] = max(worst.get(name, 0), e)
    if e > 1e-6:
        bad += 1
        if bad < 6: print("DIFFERENT", name, l[:120], w, g)
print("seed", seed)
for k in count: print(f"{k:10s} {count[k]:5d} data sets, largest relative difference {worst[k]:.1e}")
print("ok" if not bad else f"{bad} differ"); sys.exit(1 if bad else 0)
