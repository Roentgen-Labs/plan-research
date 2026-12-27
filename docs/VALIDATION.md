# Validation of Plan Research 0.4.1

Not a medical device. State: 2026-12-27. Every line marked "repeated" is run again by `tools\test.ps1`, and nothing is packed when one of them fails.
The lines about reading patients, the windows, "reading only" and "no network" use a stand-in for the Eclipse scripting interface. It is not published here, because that interface belongs to Varian. So these lines cannot be repeated from this repository alone; the others can.

## What was checked

| What | How | Result |
|---|---|---|
| Values from the DVH (repeated) | Made-up patients whose dose falls in a straight line from the centre, so that every answer is known on paper. Input in Gy, cGy and percent | D, V, mean, highest and lowest dose, CI, GI, MU within 0.1 %; HI within 0.3 % |
| Own check against Eclipse | While reading, dose and volume values are compared with Eclipse's own functions, and a difference is shown in the fairness check | Works with the stand-in; **not yet seen with a real Eclipse** |
| Statistics (repeated) | About 9,180 random data sets, with ties and zeros, against SciPy 1.17.1 or direct counting | Largest relative difference 4e-9 |
| False alarms | 40,000 made-up studies without a difference, 20 patients each (4 x 10,000, first seeds 100000 to 400000) | Primary endpoint 4.6-4.8 % in the four parts (exact value for 20 patients: 4.84 %). Any of 8 other endpoints after Holm 4.2-4.6 %. Three arms 4.0-4.4 % |
| 95 % interval | The same studies | Holds the true difference in 94.9-95.5 % |
| Number of patients | The difference that the tool calls detectable with 80 % | Found in 79.4-79.8 % |
| Pairing (repeated) | Patients and plans in another order; arms swapped; patients missing | Same result; the sign turns with the arms |
| Complexity | 12 cases against a separate program by Roentgen Labs | Same, one differs in the last digit by rounding |
| Pictures (repeated) | Two and three arms with long names, and two patients only: no word leaves the picture or covers another one; every picture has its own file name | Passed |
| Word, Excel, CSV | Opened with python-docx, openpyxl and the csv reader. **Not opened in Word or Excel itself** | Passed |
| Windows (repeated) | Every page opened; a whole study clicked through: closed results, fixing the question, a change afterwards, leaving a patient out, collecting twice | Passed |
| Opening patients by ID (repeated) | Three known IDs and an unknown one; ticks and groups; two plans in one group; a plan without dose; one plan alone; different patients in the groups; the ticks carried into a study | One patient is open at a time, every one is closed again, nothing is saved unasked |
| Own values (repeated) | A line that cannot be read, other spellings of a name, the same value twice, a missing structure, a volume larger than the organ, a helper structure | Shown first and once; every problem is named; no second reading of the plans |
| PDF (repeated) | Written by the tool itself; its text is read back from the file. Opened with MuPDF. **Not opened in Adobe Reader** | All values and pictures are there |
| Start (repeated) | The finished programs are started: Study with the example; Collector without Eclipse files, and with the files of 16.1 but no Eclipse behind them | A window or a clear message appears each time |
| Reading only (repeated) | The finished programs are scanned for every call into Eclipse | No call that changes anything |
| No network (repeated) | The finished programs are scanned | No code for a network; files are written at one place only. The scan forbids all of Windows Forms except its plain message window |
| Data protection (repeated) | Planted names, IDs, users, machine and dates; two made-up hospitals | None of them in the study file or the test report; both hospitals give the same study file |

A smaller simulation run first showed 5.9 % false alarms (2,000 studies). The simulation used a random generator that is weak for seeds that follow each other. With another generator the result agrees with the exact value. The statistics of the tool were not changed.

## What was not checked

* **It has not run in a real Eclipse.** Everything above used a stand-in, and the reader was built against the files of Eclipse 16.1.
* The formulas for conformity (Paddick) and homogeneity (ICRU 83) agree with secondary sources; the original texts were not read. The gradient index was confirmed in the abstract of its paper.
* The ready sets of endpoints and limits are starting points, not a protocol. Compare them with yours.
* No comparison with R.
* Small volumes: the mark at 0.5 cc is a proposal. The free test files of Stanley et al. have not been run.
* No study has been worked out by hand in Excel beside the tool.
* Eclipse versions after 16.1 need their own build and test.
