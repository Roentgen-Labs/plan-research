using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanResearch.Core
{
    public static class ToolInfo
    {
        public const string Name = "Plan Research", Version = "0.4.1";
    }

    /// <summary>
    /// The coded study: everything the analysis needs and nothing that names a patient, a user, a machine or a date.
    /// The key (code to patient) is another file, see KeyFile.
    /// </summary>
    public sealed class StudyFile
    {
        public string Tool { get; set; }
        public string Version { get; set; }
        public string EclipseVersion { get; set; }
        /// <summary>True for the made-up patients of the demo.</summary>
        public bool MadeUp { get; set; }
        public Design Design { get; set; }
        public List<Case> Cases { get; set; }

        public static StudyFile New(Design d)
        {
            return new StudyFile { Tool = ToolInfo.Name, Version = ToolInfo.Version, EclipseVersion = "", Design = d, Cases = new List<Case>() };
        }

        public IEnumerable<Case> Included { get { return Cases.Where(c => string.IsNullOrEmpty(c.LeftOut)); } }
    }

    /// <summary>What the researcher decides before the results are seen.</summary>
    public sealed class Design
    {
        public string Title { get; set; } = "";
        public List<string> Arms { get; set; } = new List<string> { "A", "B" };
        /// <summary>What is meant to differ between the arms: Technique, Algorithm, Planner, Prescription, Other.</summary>
        public string Differs { get; set; } = "Technique";
        /// <summary>Number of the ethics approval, or why none is needed.</summary>
        public string Ethics { get; set; } = "";
        public string Criteria { get; set; } = "";
        public string Machine { get; set; } = "";
        /// <summary>Who planned the arms, when, and whether the other plan was known.</summary>
        public string Bias { get; set; } = "";
        /// <summary>Patients were chosen by hand to show something. Then there are no p-values.</summary>
        public bool HandPicked { get; set; }
        /// <summary>The first endpoint is the primary one.</summary>
        public List<Endpoint> Endpoints { get; set; } = new List<Endpoint>();
        public List<Limit> Limits { get; set; } = new List<Limit>();
        public bool Locked { get; set; }
        /// <summary>What was changed after the results had been seen.</summary>
        public List<string> Changes { get; set; } = new List<string>();
        public Settings Settings { get; set; } = new Settings();

        public Endpoint Primary { get { return Endpoints.Count == 0 ? null : Endpoints[0]; } }
    }

    /// <summary>The limits of the fairness check. All of them are proposals of this tool.</summary>
    public sealed class Settings
    {
        public double VolumeDifferencePercent { get; set; } = 1;
        public double CoverageDifferencePercent { get; set; } = 1;
        public double LeastCoverage { get; set; } = 0.99;
        public double SmallVolumeCc { get; set; } = 0.5;
        public double MonthsApart { get; set; } = 6;
    }

    public sealed class Endpoint
    {
        /// <summary>Standard name of the structure; empty for a value of the whole plan, such as MU.</summary>
        public string Structure { get; set; } = "";
        public string Metric { get; set; } = "";
        /// <summary>The smallest difference that matters for a patient, in the unit of the metric.</summary>
        public double? Relevant { get; set; }
        /// <summary>"lower", "higher" or empty when neither is better.</summary>
        public string Better { get; set; } = "";

        public string Label { get { return string.IsNullOrEmpty(Structure) ? Metric : Structure + " " + Metric; } }
        public bool Same(Endpoint o) { return o != null && string.Equals(Structure, o.Structure, StringComparison.OrdinalIgnoreCase) && Metric == o.Metric; }
    }

    /// <summary>A dose limit with the border of a minor and of a major deviation.</summary>
    public sealed class Limit
    {
        public string Structure { get; set; } = "";
        public string Metric { get; set; } = "";
        /// <summary>True: the value must not be above. False: it must not be below.</summary>
        public bool Upper { get; set; } = true;
        public double Goal { get; set; }
        /// <summary>Beyond this it is a major deviation. Empty: every miss is major.</summary>
        public double? Major { get; set; }
        public string Label { get { return Structure + " " + Metric + (Upper ? " <= " : " >= ") + Txt.Num(Goal); } }

        /// <summary>0 met, 1 minor deviation, 2 major deviation.</summary>
        public int Judge(double v)
        {
            const double tiny = 1e-9;
            if (Upper ? v <= Goal + tiny : v >= Goal - tiny) return 0;
            if (!Major.HasValue) return 2;
            return (Upper ? v <= Major.Value + tiny : v >= Major.Value - tiny) ? 1 : 2;
        }
    }

    public sealed class Case
    {
        public string Code { get; set; }
        /// <summary>Why this patient is not in the analysis. Empty when he is.</summary>
        public string LeftOut { get; set; } = "";
        public List<PlanRecord> Plans { get; set; } = new List<PlanRecord>();

        public PlanRecord Plan(int arm) { return Plans.FirstOrDefault(p => p.Arm == arm); }
    }

    /// <summary>One plan. Every text in it comes from a fixed list of words, never from Eclipse directly.</summary>
    public sealed class PlanRecord
    {
        public int Arm { get; set; }
        public bool IsSum { get; set; }
        public bool DoseValid { get; set; }
        public bool Approved { get; set; }
        public double? PrescribedGy { get; set; }
        public int? Fractions { get; set; }
        /// <summary>The standard name of the target of the plan.</summary>
        public string Target { get; set; } = "";
        public string Technique { get; set; } = "";
        public List<string> Energies { get; set; } = new List<string>();
        public string Algorithm { get; set; } = "";
        public string AlgorithmVersion { get; set; } = "";
        public string Heterogeneity { get; set; } = "";
        public double? GridMm { get; set; }
        public double? SliceMm { get; set; }
        public double? Normalization { get; set; }
        public double? Mu { get; set; }
        public int Fields { get; set; }
        public int Arcs { get; set; }
        /// <summary>Which CT and which structure set, as a letter within this patient.</summary>
        public string Ct { get; set; } = "";
        public string StructureSet { get; set; } = "";
        /// <summary>Months between this plan and the oldest one of the patient in the study.</summary>
        public int? MonthsLater { get; set; }
        /// <summary>A code for the planner that is the same in the whole study.</summary>
        public string Planner { get; set; } = "";
        /// <summary>Highest dose on the outer faces of the dose grid: an isodose above it lies completely inside.</summary>
        public double? EdgeGy { get; set; }
        public double? MaxGy { get; set; }
        /// <summary>Largest difference between the values read from the saved curves and Eclipse's own answers for the same question.</summary>
        public double? OffGy { get; set; }
        public double? OffPercent { get; set; }
        public Complexity Complexity { get; set; }
        public List<StructureRecord> Structures { get; set; } = new List<StructureRecord>();
        /// <summary>What could not be read, in words of this tool.</summary>
        public List<string> Problems { get; set; } = new List<string>();

        public StructureRecord Structure(string name) { return Structures.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)); }
    }

    public sealed class StructureRecord
    {
        /// <summary>Standard name, see Names.</summary>
        public string Name { get; set; }
        public double VolumeCc { get; set; }
        public bool HighResolution { get; set; }
        public double? MinGy { get; set; }
        public double? MeanGy { get; set; }
        public double? MaxGy { get; set; }
        /// <summary>Share of the structure that lies in the dose grid, 0 to 1.</summary>
        public double? Coverage { get; set; }
        public double? Sampling { get; set; }
        /// <summary>Cumulative curve: dose in Gy, and the volume in cc that gets at least this dose.</summary>
        public double[] Gy { get; set; }
        public double[] Cc { get; set; }
    }

    /// <summary>Which patient is behind a code. It stays in the hospital, in another folder than the study.</summary>
    public sealed class KeyFile
    {
        public string Warning { get; set; } = "This file names patients. Keep it inside the hospital and never beside the study file.";
        public string Study { get; set; }
        public List<KeyEntry> Patients { get; set; } = new List<KeyEntry>();
        public List<KeyPerson> Planners { get; set; } = new List<KeyPerson>();
    }

    public sealed class KeyEntry
    {
        public string Code { get; set; }
        public string PatientId { get; set; }
        /// <summary>Course and plan for each arm.</summary>
        public List<string> Plans { get; set; } = new List<string>();
    }

    public sealed class KeyPerson
    {
        public string Code { get; set; }
        public string User { get; set; }
    }
}
