# plan-research

**Compare radiotherapy plans for research, from the question to the tables of the paper.** Reads plans from Eclipse 16.1 through its
scripting interface (ESAPI), for one patient or many. It only reads, and it sends nothing.

> **Not a medical device.** For research only, never for a decision about the treatment of a patient.
>
> **Early version.** Tested with made-up patients and a stand-in for Eclipse. It has **not yet run in a real Eclipse**. Test it with a
> phantom first; the steps are in `START HERE.txt`. Feedback is very welcome.

![Results of a made-up study: each line is one patient](docs/images/results.png)

*All pictures here show made-up patients.*

## What it can do

**Open patients without the Eclipse window**
* Paste one patient ID or many. All courses and plans appear in one tree.
* Tick plans and put them into groups: IMRT, 3D-CRT, VMAT, or groups of your own. The technique is proposed from the fields of the plan.
* Compare all of them in one run, with up to three groups, and save a PDF in which patients are only codes.
* Compare the open plan with another one by a script inside Eclipse.

**Values**
* Any DVH value of any structure, in the spelling of AAPM TG-263: `D95%[Gy]`, `D0.1cc[Gy]`, `V20Gy[%]`, `CV15Gy[cc]`, `Mean[Gy]`, `Max[Gy]`.
* Target: homogeneity, Paddick conformity, gradient index.
* Plan: MU, MU/Gy, fields, and complexity (MCS, leaf travel, small aperture score, edge metric). Complexity does not yet work for
  MLCs with two layers, such as Halcyon.
* Ready sets for head and neck, breast, lung, prostate and cervix, as a starting point to check.

**Is the comparison fair?** Before any result, 15 checks look for what spoils plan comparisons: another CT, another prescription, uneven
target coverage, another algorithm or dose grid, a changed structure, missing plans, plans made under other conditions.

**A study, done properly**
* The primary endpoint is fixed before results open. Later changes are written into the methods text.
* Paired by patient: Hodges-Lehmann difference with 95 % interval, exact Wilcoxon, Holm, Friedman, McNemar.
* Says whether a difference is relevant, not only whether p is small, and which difference your number of patients could have shown.
* Plans chosen by hand are only described, without p-values.

**For the paper**
* Pictures as PNG (600 dpi) and SVG, tables for Word and Excel, CSV for R, SPSS or Python, a PDF report, and a draft of the methods text.
* A checklist after the RATING guideline: which of 27 points are prepared, and which are open.

**Data protection**
* The study file holds codes, doses and volumes, and no names, IDs or dates. The key is a separate file that stays in the hospital.
* It is *coded*, not anonymous. Your ethics approval decides who may have it.
* No program has code for the internet or for e-mail.

| | |
|---|---|
| ![Fairness check](docs/images/fairness.png) | ![Opening patients by ID](docs/images/open-patients.png) |
| ![One patient](docs/images/one-patient.png) | ![Limits](docs/images/limits.png) |

## Get it

Download the ZIP from [Releases](https://github.com/Roentgen-Labs/plan-research/releases), unpack it, and read `START HERE.txt`.

**User manual:** [read it here](docs/MANUAL.md) or [download the PDF](https://github.com/Roentgen-Labs/plan-research/releases/download/v0.4.1/PlanResearch-Manual.pdf). It explains every page, all values you can type, how to read the results, and what to do about messages.

| Program | Where | What |
|---|---|---|
| `PlanResearch.Study.exe` | Any Windows PC | The question, the fairness check, results, files for the paper. **"Open the example" works without Eclipse** |
| `PlanResearch.Collector.exe` | PC with Eclipse 16.1 | Opens patients by ID, compares plans, collects a study |
| `PlanResearch.esapi.dll` | Inside Eclipse 16.1 | Compares the open plan with another one |

The programs are not signed, so Windows may warn. You need your own Eclipse with the licences that Varian asks for, and the approval of your hospital.

## How far it was checked

About 9,180 random data sets agree with SciPy; 40,000 made-up studies without a difference gave 4.6-4.8 % false alarms (expected 4.84 %).
What was checked and **what was not** is in [VALIDATION.md](docs/VALIDATION.md); formulas and sources are in [METHODS.md](docs/METHODS.md).

## Build

```powershell
tools\test.ps1 -EsapiDir "C:\Program Files (x86)\Varian\RTM\16.1\esapi\API"
```

Without Eclipse files, the Study program and the calculations are still built and tested. The files of Varian are not part of this project,
nor is the stand-in for its scripting interface that some of our tests use.

Please put **no patient data** into issues: no IDs, no screenshots of real patients, no study files.

## Rights

[MIT](LICENSE), see also [NOTICE](NOTICE.md). An independent project, not connected with, checked or approved by Varian. Eclipse, ARIA,
Halcyon and Varian are trademarks of their owner and are named only to say what the tool works with.
