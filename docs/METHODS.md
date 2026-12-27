# Methods and sources

What was checked is in [VALIDATION.md](VALIDATION.md). A value that cannot be calculated is *missing* with a reason, never 0.

## Values

| Value | Definition | Source |
|---|---|---|
| D, V, CV, DC, Mean, Max, Min | From the cumulative DVH of Eclipse (absolute dose; a straight line between two points). Minimum, maximum and mean come from Eclipse itself. A dose in percent refers to the prescription of the plan | Spelling: AAPM TG-263 |
| HI | (D2% - D98%) / D50% | ICRU Report 83, 2010 |
| CI | (target volume in the prescription isodose)² / (target volume x volume of the prescription isodose) | Paddick, *J Neurosurg* 2000 |
| GI | volume of the 50 % isodose / volume of the 100 % isodose | Paddick and Lippitz, *J Neurosurg* 2006 |
| MCS, for arcs MCSv | Variation of leaf positions and of the opening, weighted with MU | McNiven et al., *Med Phys* 2010; Masi et al., *Med Phys* 2013 |
| LT | Leaf travel | Masi et al. 2013 |
| SAS10 | Share of open leaf pairs with less than 10 mm | Crowe et al. 2014 |
| EM | Edge metric with C1 = 0, C2 = 1 | Younge et al., *Med Phys* 2012 |

CI and GI are given only when the isodose lies inside the dose grid.

## Statistics

| Situation | Method |
|---|---|
| Two arms, same patients | Hodges-Lehmann median of the differences with 95 % interval; Wilcoxon signed-rank test, exact for small numbers. No test below 6 pairs |
| Three arms | Friedman, then pairs with Holm correction |
| Limits met or not | Counts for each arm; McNemar, exact |
| Several endpoints | The primary one without correction, all others after Holm |
| Relevance | The interval against the difference that you called relevant |
| Plans chosen by hand | Described only, no tests |

Pairs are formed by patient, never by the order of rows.

## Fairness check

It compares CT, structure volumes (mark at 1 %), prescription, target coverage (mark at 1 % of the prescription), algorithm, grid and density correction,
and looks for invalid dose, small structures (below 0.5 cc), missing plans, plan sums, and plans made at other times or by other people. **The marks are
proposals of this project, not limits from a guideline.**

## Guideline

Hansen et al., RATING, *Radiother Oncol* 2020;153:67-78, [doi 10.1016/j.radonc.2020.09.033](https://doi.org/10.1016/j.radonc.2020.09.033). The tool helps
with 27 of its numbered questions. Read the original before you give yourself points.
