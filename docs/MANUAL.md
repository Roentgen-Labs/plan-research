# Plan Research: user manual

For version 0.4.1. All pictures show made-up patients.

> **Not a medical device.** For research only, never for a decision about the treatment of a patient.
>
> **Before you rely on a value,** do the test in chapter 9 with a phantom. What was checked, and how, is in
> [VALIDATION.md](https://github.com/Roentgen-Labs/plan-research/blob/main/docs/VALIDATION.md).

## 1. Which program do I need?

| I want to | Program | Where | Chapter |
|---|---|---|---|
| See what the tool does | `PlanResearch.Study.exe` | Any Windows PC | 3 |
| Compare plans of one or many patients quickly | `PlanResearch.Collector.exe`, page "Open patients" | PC with Eclipse 16.1 | 4 |
| Compare the open plan with another one | `PlanResearch.esapi.dll` | Inside Eclipse 16.1 | 5 |
| Do a study for a paper | Study, then Collector, then Study again | Both | 6 to 8 |

**The quick comparison and the study are different on purpose.** On "Open patients" you choose the plans by hand, so the tool only describes them. In a
study the question is fixed before the results are seen, so the tool may calculate p-values.

## 2. Installation

1. Download `PlanResearch-0.4.1.zip` from [Releases](https://github.com/Roentgen-Labs/plan-research/releases).
2. Right-click the ZIP file, **Properties**, tick **Unblock**, **OK**. Then unpack it.
3. The folder `2 At your desk` holds the Study program. It runs on any 64-bit Windows PC with .NET Framework 4.6.1 or later, which Windows 10 and 11 have.
4. Copy the folder `1 On the PC with Eclipse` to a PC with Eclipse 16.1. **Do not copy any file whose name begins with "VMS." into it.** The programs use the
   files of your own Eclipse.

Nothing is installed, and no administrator rights are needed for the Study program. To remove the tool, delete its folder.

**Windows may warn** that the publisher is unknown, because the programs are not signed. To check that your download is the original, compare its SHA-256 with
the one on the release page. In PowerShell:

```powershell
Get-FileHash PlanResearch-0.4.1.zip
```

**In the hospital** you need the approval of your IT department, the licences that Varian asks for, and, on a clinical system, often the approval of the script
in Eclipse. The person who manages Eclipse can give it.

## 3. First look: the example

Start `PlanResearch.Study.exe` and press **Open the example**. No Eclipse is needed.

![The start page of the Study program](images/start.png)

The example holds twenty made-up lung patients, planned with 3D-CRT and with VMAT. A few things are wrong on purpose. Try to find them:

1. **Is it fair?** One patient has no VMAT plan, one esophagus was drawn again, one plan has another dose grid, and nobody wrote down how the plans were made.
2. **Results.** Click the values at the left. Each line in the picture is one patient.
3. **One patient.** Look at P016, who is unlike the others in the primary endpoint.
4. **For the paper.** Press **Export into a folder...** and open the files.

## 4. Compare plans by patient ID ("Open patients")

This is the first page of `PlanResearch.Collector.exe`. The Eclipse window need not be open, but your Windows user must be allowed to use Eclipse.

![Load the plans and tick them](images/open-tree.png)

### Step by step

1. **Patient IDs.** Type one ID or paste many, one in each line or separated by commas. Press **Load courses and plans**.
2. **Tick the plans.** All patients, courses and plans stand in one tree. Click a course to close or open it. Courses whose name says QA begin closed. A plan
   marked **NO VALID DOSE** cannot be ticked.
3. **Check the group** at the right of each plan. It is proposed from the fields of the plan: 3D-CRT, Conformal arc, IMRT, VMAT, Electrons, Mixed, Other or
   Plan sum. Change it where it is wrong.
4. **Values for.** Choose the site. It decides which values are shown.
5. Press **Compare the ticked plans**.

**Tick all that are clear** ticks each plan that is the only one of its group in its patient. Where a patient has several plans of one group, you choose. Plan
sums and closed courses are not ticked.

**Two plans of the same technique,** for example two VMAT plans: give one the group **Group A** and the other **Group B**.

**Rules:** at most three groups, and one plan of a patient in each group. A difference is always the later group minus the earlier one, in this order: 3D-CRT,
Conformal arc, IMRT, VMAT, Electrons, Mixed, Other, Plan sum, Group A, Group B, Group C.

### Your own values

Under **My own values** write one value in each line. Chapter 10 has the full list.

```text
Heart V30Gy[%]
PTV D95%[Gy]
Cord D0.1cc[Gy]
MU/Gy
```

* Choose a name from the list **Structure**, and it is put into the box. Then add the value.
* After a comparison press **Use these values**. The plans need not be read again.
* **Show only my own values** hides the set of the site.
* **Also V5 to V60 Gy of every organ** adds these twelve values, in steps of 5 Gy.
* Helper structures (type CONTROL in Eclipse) are read only when you typed them before the comparison.

### The result

![After the comparison](images/open-patients.png)

| Button | Shows |
|---|---|
| **All patients** | Median, interquartile range and number for each group; the median difference; curves; an overview of all values |
| **Is it fair?** | What may spoil the comparison, see chapter 7 |
| A patient ID | Curves, values and plan data of this patient |
| **Save as PDF...** | A report. Patients stand in it as P001, P002 and so on. The list of who is who stands only on the screen |

* **"No patient has plans in two groups"** means that you compare different patients. The difference may then come from the patients, not from the technique.
* If you change a tick or a group afterwards, a note says that the result is old. Press **Compare the ticked plans** again.
* Structures that the program does not know keep the names of your hospital, also in the PDF. **Treat the PDF as a document of the hospital.**
* Nothing is saved except the PDF, and only when you ask for it.
* **Use them for a study...** takes the IDs, plans and groups to the pages of chapter 6. Your own values are not taken along; write them into the study as endpoints.

## 5. The script inside Eclipse

1. In Eclipse open a patient and a plan.
2. **Tools > Scripts**, choose the folder with `PlanResearch.esapi.dll`, and run it.
3. Choose the **Other plan** and, at **Values for**, the site.

![The script compares two plans](images/script.png)

You see the curves of both plans, the values with their differences, the data of the plans, and the fairness check. The difference is always the other plan
minus the open plan. The script saves nothing.

## 6. A study, step by step

| Step | Program | Where |
|---|---|---|
| A. Write the question | Study | Your desk |
| B. Collect the plans | Collector | PC with Eclipse |
| C. Fix the question, check, read the results | Study | Your desk |

### A. Write the question

In the Study program press **New study**. Fill in the page **Question**.

![The page Question](images/question.png)

| Field | What to write |
|---|---|
| Title of the study | Free text. No names of patients |
| Arms | Two or three names, for example `3D-CRT, VMAT`. Differences are always the later arm minus the earlier one |
| What is meant to differ | Technique, algorithm, planner, prescription or other. The fairness check then does not complain about what you want to compare |
| Endpoints | One in each line. **The first line is the primary endpoint**, the one value that answers your question |
| Limits of your protocol | One in each line, may stay empty |
| Ethics, patients, machine, conditions of planning | They go into the methods text and may be filled in later |
| The patients were chosen by hand | Tick it when you picked patients to show something. Then there are no tests |

**An endpoint** is: structure, value, `lower` or `higher` if one is better, and the smallest difference that matters for a patient.

```text
Heart Mean[Gy] lower 1.5
```

This means: a lower mean heart dose is better, and less than 1.5 Gy does not matter to you. **Think about this number before you see results.** It decides
whether the tool calls a difference relevant.

**A limit** is: structure, value, `<=` or `>=`, the goal, and if you like `major` with the border of a major deviation.

```text
SpinalCord D0.1cc[Gy] <= 45 major 50
PTV_High D95%[%] >= 95 major 90
```

Under **Start from a common set** there are endpoints for five sites. They are a starting point, not a protocol. **The number in the example lines above is only
an example too: take your limits from your own protocol.**

Press **Take over**, then **Save**. The name of the file ends with `.study.json`. Take it to the PC with Eclipse.

### B. Collect the plans

Start the Collector and go through the five pages at the left.

**1 Study.** Press **Open a study file...**, or begin a new one here. Fill in the ethics approval; without it no patient is taken into a study. Choose the two files:

![The page Study of the Collector](images/collect-study.png)

| File | Holds | Where it may go |
|---|---|---|
| Study file, `.study.json` | Codes, doses, volumes, technical data | Your desk, as your ethics approval allows |
| Key file, `.key.json` | Which patient is behind each code | **Stays in the hospital, in another folder** |

**2 Patients.** Paste the IDs. Take all patients who fit your criteria, not only those who show what you expect. Then say how the plans of each arm are recognised:
words in the name of the course or plan, separated by commas, where one is enough. A minus means "must not be there", for example `VMAT, RA, -QA`. You can also
ask for a technique, or for approved plans only. Press **Look for the plans**.

**3 Plans.** Look at every proposal. An orange bar means that you must choose, green is complete, red could not be found or read.

![Choosing the plans](images/collect-plans.png)

To leave a patient out, write the reason and click **leave out, with this reason**.

**4 Structures.** The same organ must have the same name in all patients. Known names are matched already. For the others choose a standard name, type your own,
or choose **(do not take)**.

![Matching the structures](images/collect-structures.png)

* A wall is not the whole organ, and a planning risk volume is not the organ. Give them their own names, such as `Rectum_Wall` or `SpinalCord_PRV`.
* Give the target of the study the name `PTV_High`.
* Your answers are remembered in `structure-names.json` beside the program.

**5 Collect.** Press **Collect**. After each patient the files are saved, so you can stop at any time. To continue later, or to add patients, open the study file
again; the program then also asks for the key file.

### C. Look at the study

Open the study file in the Study program. The results are still closed.

![Results are closed until the question is fixed](images/closed.png)

On the page **Question** press **Fix the question and open the results**. This protects you from choosing, without noticing, the endpoint that looks best. You can
still change the question with **Change the question after all...**, but you must give a reason, and it is written into the methods text.

| Page | What it is for |
|---|---|
| 1 Question | See above |
| 2 Patients | Who is in. Leave somebody out only for a reason that has nothing to do with the result |
| 3 Is it fair? | **Read this before the results**, see chapter 7 |
| 4 Results | Each endpoint: a sentence, each patient, the difference. See chapter 8 |
| 5 Curves | The middle DVH of each arm. Tick **Show single patients instead of the band** to see everybody |
| 6 One patient | Curves and values of one patient; **Previous** and **Next** |
| 7 Limits | How many patients meet your limits in each arm |
| 8 For the paper | Checklist, methods text, export |

### The files for the paper

On page 8 press **Export into a folder...**. It takes about 20 seconds.

![For the paper](images/paper.png)

| File | Holds |
|---|---|
| `report.docx` | Tables, methods text and checklist for Word (you choose the name) |
| `report.pdf` | Fairness check, values and pictures |
| `tables.xlsx` | All tables |
| `values.csv`, `plans.csv`, `columns.csv` | One value in each row for R, SPSS or Python; the data of the plans; what the columns mean |
| `.png`, `.svg` | Each picture with 600 dpi, and as a drawing that can be made larger without loss |
| `captions.txt` | Text under each picture |

**The methods text is a draft.** Read every sentence and correct it. The checklist follows the RATING guideline in our own short words. "Prepared" means that text or
numbers are there, not that they are good enough. Read the original guideline before you give yourself points.

## 7. Is it fair?

![The fairness check](images/fairness.png)

**Look at this** marks what can explain a difference that has nothing to do with your question. Each point says why it matters, what to do, and which patients.

| Check | Why it matters | What to do |
|---|---|---|
| A plan in every arm | Patients without it leave the paired tests | Add the plan, or explain it |
| Same CT | Otherwise part of the difference is anatomy | Use plans on the same CT |
| Same volume of each structure (mark at 1 %) | It was drawn again, or it is another structure | Look at the contours |
| Same dose and fractions | Doses in Gy differ already for that reason | Compare in percent, or leave these patients out |
| Same target coverage (mark at 1 % of the prescription) | A plan that covers less spares organs without being better | Bring the plans to the same coverage |
| Same algorithm, dose grid, density correction | Values change without another plan | Calculate all plans in the same way |
| All doses valid | No dose, no values | Calculate the dose and collect again |
| Agrees with Eclipse's own answers | More than 0.1 Gy or 0.5 % should not happen | Compare by hand before you use the value |
| Everything could be read | Some values are missing | Look at these plans in Eclipse |
| Dose grid covers all structures | Mean dose and percent volumes are wrong | Make the grid larger |
| Very small structures (below 0.5 cc) | Programs disagree about them | Use Max or Mean, and say so |
| Same conditions of planning | A new plan made with the old one in view is often better for that reason alone | Write down who planned, when, and what was known |
| Plan sums | The physical doses are added, whatever the fractions | Say so in the paper |

The marks are proposals of this project, not limits from a guideline.

## 8. How to read the results

![Results](images/results.png)

**The left picture:** each line is one patient. If nearly all lines go the same way, the effect is not made by a few patients.

**The right picture:** each dot is the difference of one patient. The black dot is the typical difference with its 95 % interval. The grey band holds differences
that you called too small to matter.

| Term | Meaning in plain words |
|---|---|
| Median (IQR) | The middle patient, and the range of the middle half |
| Typical difference (Hodges-Lehmann) | The middle of the differences **within** patients. It need not be the difference of the two medians |
| 95 % interval | The differences that fit your data. A wide one means: too few patients or much scatter |
| p | How surprising the data would be if there were no difference. It says **nothing about the size** of the difference |
| Correction (Holm) | With many endpoints, some look "significant" by chance. The p-values of all but the primary endpoint are corrected for it |

**Relevant or not?** The colour of the bar beside the sentence shows it:

| Bar | Interval | Meaning |
|---|---|---|
| Blue | Wholly beyond your relevant difference | The difference matters |
| Orange | On both sides of it | Open; more patients are needed |
| Grey | Wholly within it, or no relevant difference was given | A relevant difference is unlikely, or it cannot be said |

* **p is large:** this is **not** proof that the plans are equal. The sentence says which difference your number of patients could have shown.
* **"Unlike the others"** names unusual patients. Look at them, but leave them in unless there is a reason outside the result.
* **Fewer than 6 pairs:** no test, because it could not reach p < 0.05.
* **One patient** shows no general difference between techniques, whatever the numbers are.

![Limits met in each arm](images/limits.png)

**Limits:** green is met, orange a minor deviation, red a major one, grey not known.

## 9. Test it in your hospital first

Use a phantom or a test patient with two plans.

1. **Script.** Compare with Eclipse by eye: D95% of the target, one mean dose, one maximum dose, one volume above a dose, and the MU. They should agree within
   0.1 Gy or 0.1 %.
2. **Collector.** Close Eclipse and open the same patient by its ID. The values must be the same as in the script.
3. **Collect** two or three patients. At the end a **Test report** stands on the screen, with yes or NO in each line.
4. Before a paper, work out one small study by hand in Excel and compare.

![The test report holds only fixed sentences](images/test-report.png)

If something says NO, please report that line at [GitHub issues](https://github.com/Roentgen-Labs/plan-research/issues). **Never put patient IDs, pictures of real
patients or study files there.**

## 10. All values you can type

A value has the form *structure, space, value*. The unit of the answer stands in square brackets and is needed. Any number can stand in place of the examples.

| Write | Meaning |
|---|---|
| `Heart Mean[Gy]`, `Heart Mean[%]` | Mean dose. Also `Max` and `Min`. Percent means percent of the prescription |
| `PTV_High D95%[Gy]` | Dose that at least 95 % of the volume gets. Answer in `[Gy]` or `[%]` |
| `SpinalCord D0.1cc[Gy]` | Dose that the hottest 0.1 cc gets at least |
| `Liver DC700cc[Gy]` | Highest dose in the coolest 700 cc |
| `Lung_L V20Gy[%]`, `Lung_L V20Gy[cc]` | Volume that gets at least 20 Gy. `V2000cGy[%]` is the same |
| `PTV_High V95%[%]` | Volume that gets at least 95 % of the prescription |
| `Liver CV15Gy[cc]` | Volume that gets less than 15 Gy |
| `Heart Volume[cc]` | Volume of the structure |
| `PTV_High HI` | Homogeneity: (D2% - D98%) / D50%. 0 is perfect |
| `PTV_High CI` | Conformity after Paddick. 1 is perfect |
| `PTV_High GI` | Volume of the 50 % isodose divided by that of the 100 % isodose. Lower is steeper |
| `MU`, `MU/Gy`, `Fields` | Of the whole plan, so without a structure |
| `MCS` | Modulation complexity score. 1 is a simple opening, lower is more complex |
| `LT[mm]`, `SAS10`, `EM[1/mm]` | Leaf travel, share of leaf gaps below 10 mm, edge metric. Higher is more complex |

* **Names:** common spellings are understood on "Open patients": `Cord` means SpinalCord, `PTV` means PTV_High. In a study use the standard names from the
  page Structures.
* **The most common mistake** is a missing unit. `Heart V30` cannot be read; write `Heart V30Gy[%]`.
* **Not included:** EUD, TCP, NTCP, BED, EQD2, gamma results and beam-on time.
* Complexity does not yet work for MLCs with two layers, such as Halcyon.

Formulas and sources: [METHODS.md](https://github.com/Roentgen-Labs/plan-research/blob/main/docs/METHODS.md).

## 11. Messages and what to do

| Message | What to do |
|---|---|
| The Eclipse scripting files were not found | The program must run on a PC with Eclipse. If Eclipse is in an unusual place, start the program with its folder, as the message shows |
| Eclipse could not be reached | Check that your Windows user may use Eclipse. On a clinical system the program may have to be approved first |
| This patient was not found in Eclipse | Check the ID, also for spaces and zeros at the beginning |
| This patient is in the study already | Nothing to do; nobody is taken twice |
| ... cannot be read. Examples: ... | A value is not written correctly, see chapter 10 |
| Not in the plans that were read | No plan has this structure. Choose the name from the list **Structure**. For a helper structure, press **Compare the ticked plans** again |
| ... could not be calculated | The reason stands behind it, see the next table |
| Two plans of one patient are in the same group | Untick one, or use Group A and Group B |
| The ticked plans are in 4 groups | At most three can be compared at once |
| This plan has no valid dose | Calculate the dose in Eclipse first |
| Write the ethics approval first | Without it no patient is taken into a study. "Open patients" works without it |
| Both files are in the same folder | Put the key file into another folder |
| This key does not belong to this study | Choose the key file that was made together with this study file |
| Not everything could be written | A file is still open in Word or Excel. Close it and export again |

**Why is a value missing?** The tool never writes 0 for something it does not know.

| Reason | Meaning |
|---|---|
| the structure is smaller than ... cc | For example D5cc of a structure of 2 cc |
| the isodose of ... Gy reaches the edge of the dose grid | CI or GI would be wrong. Make the dose grid larger |
| there is no dose curve of the body or of the target | CI and GI need both |
| the prescribed dose is not known | Values in percent need it |
| this MLC is not known to the tool | No complexity for this machine yet |
| complexity has no meaning for a plan sum | Choose the single plans |

## 12. Patient data

* The programs only read from Eclipse and have no code for the internet or for e-mail.
* The study file holds no names, IDs, dates, users or machine names from Eclipse. **What you type yourself is in it.** So write no patient data into title or reasons.
* It is coded, **not anonymous**. A rare case could still be recognised. Your ethics approval decides who may have it.
* Never copy the key file and the study file together.
* `structure-names.json` may hold names that your hospital uses. Do not pass it on.

## 13. Help and rights

Questions, faults and wishes: [GitHub issues](https://github.com/Roentgen-Labs/plan-research/issues), without any patient data.

MIT licence, no warranty. An independent project, not connected with, checked or approved by Varian. Eclipse, Halcyon and Varian are trademarks of their owner.
