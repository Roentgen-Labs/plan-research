using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using PlanResearch.Core;
using VMS.TPS.Common.Model.API;
using VMS.TPS.Common.Model.Types;

namespace PlanResearch.Esapi
{
    /// <summary>
    /// Copies one plan into a coded record. It only reads; ReadOnlyTests prove that on the finished programs. No text from Eclipse goes into the record:
    /// names become standard names, everything else a word from a fixed list. A value that Eclipse refuses stays empty, with a sentence of this tool.
    /// </summary>
    public sealed class Reader
    {
        private readonly Func<string, string, string> nameOf;
        private readonly Func<string, string> planner;
        private readonly Action<string> say;
        private PlanRecord r;

        /// <summary>Standard name for a structure (its name and DICOM type), or null when it is not wanted. Code for a planner. And a listener for what Eclipse said, for the screen only.</summary>
        public Reader(Func<string, string, string> nameOf, Func<string, string> planner, Action<string> say)
        {
            this.nameOf = nameOf;
            this.planner = planner ?? (u => "");
            this.say = say ?? (t => { });
        }

        /// <summary>The plans of one patient. The order is the order of the arms.</summary>
        public List<PlanRecord> Read(IList<PlanningItem> plans, IList<int> arms)
        {
            var l = new List<PlanRecord>();
            var cts = new List<string>();
            var sets = new List<string>();
            var made = new List<DateTime?>();
            for (int i = 0; i < plans.Count; i++)
            {
                r = new PlanRecord { Arm = arms[i] };
                l.Add(r);
                PlanningItem item = plans[i];
                StructureSet set = Get(Told.Structures, () => item.StructureSet);
                Image image = set == null ? null : Get(Told.Structures, () => set.Image);
                r.Ct = Letter(cts, image == null ? null : Get(Told.Other, () => image.UID));
                r.StructureSet = Letter(sets, set == null ? null : Get(Told.Other, () => set.UID));
                r.SliceMm = image == null ? null : Number(Told.Other, () => image.ZRes);
                made.Add(Maybe(Told.Other, () => item.CreationDateTime));
                if (item is PlanSum) ReadSum((PlanSum)item); else ReadPlan((PlanSetup)item);
                if (r.DoseValid) ReadDose(item, set);
            }
            DateTime? first = made.Where(m => m.HasValue).Min();
            for (int i = 0; i < l.Count; i++) if (made[i].HasValue) l[i].MonthsLater = (int)((made[i].Value - first.Value).TotalDays / 30.4375);
            return l;
        }

        private static string Letter(List<string> seen, string uid)
        {
            if (string.IsNullOrEmpty(uid)) return "";
            int i = seen.IndexOf(uid);
            if (i < 0) { seen.Add(uid); i = seen.Count - 1; }
            return ((char)('A' + Math.Min(i, 25))).ToString();
        }

        // ------------------------------------------------------------ plan

        private void ReadPlan(PlanSetup p)
        {
            r.DoseValid = Value(Told.Dose, () => p.IsDoseValid) == true && Get(Told.Dose, () => p.Dose) != null;
            PlanSetupApprovalStatus? status = Value(Told.Other, () => p.ApprovalStatus);
            r.Approved = status.HasValue && IsApproved(status.Value);
            DoseValue? rx = Value(Told.Prescription, () => p.TotalDose);
            r.PrescribedGy = rx.HasValue ? Gy(rx.Value) : null;
            r.Fractions = Maybe(Told.Prescription, () => p.NumberOfFractions);
            if (!r.PrescribedGy.HasValue) Tell(Told.Prescription, null);
            r.Normalization = Number(Told.Other, () => p.PlanNormalizationValue);
            r.Planner = planner(Get(Told.Other, () => p.CreationUserName) ?? "");
            string target = Get(Told.Other, () => p.TargetVolumeID);
            if (!string.IsNullOrEmpty(target)) r.Target = nameOf(target, "PTV") ?? "";

            List<Beam> beams = Get(Told.Fields, () => p.Beams.Where(b => !b.IsSetupField).ToList());
            if (beams == null) { r.Complexity = Complexity.No("the fields could not be read"); return; }
            r.Fields = beams.Count;
            r.Technique = Get(Told.Fields, () => TechniqueOf(beams)) ?? "Other";
            r.Arcs = Value(Told.Fields, () => beams.Count(b => b.GantryDirection != GantryDirection.None)) ?? 0;
            List<string> modes = Get(Told.Fields, () => beams.Select(b => b.EnergyModeDisplayName ?? "").ToList()) ?? new List<string>();
            r.Energies = modes.Select(EnergyOf).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            r.Mu = Maybe(Told.Fields, () => TotalMu(beams));

            bool electrons = r.Technique == "Electrons";
            string model = Get(Told.Calculation, () => electrons ? p.ElectronCalculationModel : p.PhotonCalculationModel);
            r.Algorithm = AlgorithmOf(model);
            r.AlgorithmVersion = VersionOf(model);
            Dictionary<string, string> options = Get(Told.Calculation, () => electrons ? p.ElectronCalculationOptions : p.PhotonCalculationOptions);
            if (options != null)
                foreach (var o in options)
                    if (Regex.Replace(o.Key ?? "", "[^A-Za-z]", "").ToLowerInvariant().Contains("heterogeneitycorrection"))
                    {
                        string v = (o.Value ?? "").Trim().ToLowerInvariant();
                        r.Heterogeneity = v == "on" || v == "yes" || v == "true" ? "on" : v == "off" || v == "no" || v == "false" ? "off" : "";
                    }
            r.Complexity = Get(Told.Fields, () => Shapes(beams)) ?? Complexity.No("the leaf positions could not be read");
        }

        private static double? TotalMu(List<Beam> beams)
        {
            double sum = 0;
            foreach (Beam b in beams)
            {
                MetersetValue m = b.Meterset;
                if (m.Unit != DosimeterUnit.MU || double.IsNaN(m.Value)) return null;
                sum += m.Value;
            }
            return beams.Count == 0 ? (double?)null : Math.Round(sum, 2);
        }

        private static Complexity Shapes(List<Beam> beams)
        {
            var l = new List<MlcField>();
            foreach (Beam b in beams)
            {
                MLC mlc = b.MLC;
                if (mlc == null) return Complexity.No("a field has no MLC");
                var f = new MlcField { Mu = b.Meterset.Value };
                MLCPlanType kind = b.MLCPlanType;
                f.Moving = kind == MLCPlanType.VMAT || kind == MLCPlanType.ArcDynamic || kind == MLCPlanType.DoseDynamic;
                foreach (ControlPoint p in b.ControlPoints)
                {
                    float[,] at = p.LeafPositions;                                      // row 0 is the bank at the X1 side, row 1 the one at the X2 side
                    if (at == null || at.GetLength(0) != 2 || at.GetLength(1) == 0) return Complexity.No("a field has no leaf positions");
                    int n = at.GetLength(1);
                    if (f.Points.Count == 0) f.Edges = Complexity.LeafEdges(n, mlc.Model);
                    VRect<double> j = p.JawPositions;
                    var q = new MlcPoint { Weight = p.MetersetWeight, X1 = j.X1, X2 = j.X2, Y1 = j.Y1, Y2 = j.Y2, Left = new double[n], Right = new double[n] };
                    for (int k = 0; k < n; k++) { q.Left[k] = at[0, k]; q.Right[k] = at[1, k]; }
                    f.Points.Add(q);
                }
                l.Add(f);
            }
            return Complexity.Of(l);
        }

        private void ReadSum(PlanSum p)
        {
            r.IsSum = true;
            r.Technique = "Plan sum";
            r.Complexity = Complexity.No("complexity has no meaning for a plan sum");
            List<PlanSetup> parts = Get(Told.Prescription, () => p.PlanSetups.ToList());
            if (parts == null || parts.Count == 0) { Tell(Told.Prescription, null); return; }
            r.DoseValid = parts.All(x => Value(Told.Dose, () => x.IsDoseValid) == true) && Get(Told.Dose, () => p.Dose) != null;
            r.Approved = parts.All(x => { PlanSetupApprovalStatus? s = Value(Told.Other, () => x.ApprovalStatus); return s.HasValue && IsApproved(s.Value); });
            bool? simple = Value(Told.SumParts, () => p.PlanSumComponents.All(c => c.PlanSumOperation == PlanSumOperation.Addition && Math.Abs(c.PlanWeight - 1) < 1e-6));
            var rx = parts.Select(x => { DoseValue? d = Value(Told.Prescription, () => x.TotalDose); return d.HasValue ? Gy(d.Value) : null; }).ToList();
            if (simple == false) Tell(Told.SumParts, null);
            else if (rx.All(x => x.HasValue)) r.PrescribedGy = Math.Round(rx.Sum().Value, 4);
            else Tell(Told.Prescription, null);
            var n = parts.Select(x => Maybe(Told.Prescription, () => x.NumberOfFractions)).ToList();
            if (n.All(x => x.HasValue)) r.Fractions = n.Sum();
            r.Fields = parts.Sum(x => Value(Told.Fields, () => x.Beams.Count(b => !b.IsSetupField)) ?? 0);
            var models = parts.Select(x => Get(Told.Calculation, () => x.PhotonCalculationModel)).Distinct().ToList();
            r.Algorithm = models.Select(AlgorithmOf).Distinct().Count() == 1 ? AlgorithmOf(models[0]) : "Other";
            r.AlgorithmVersion = models.Count == 1 ? VersionOf(models[0]) : "";
            r.Planner = planner(Get(Told.Other, () => parts[0].CreationUserName) ?? "");
            string target = Get(Told.Other, () => parts[0].TargetVolumeID);
            if (!string.IsNullOrEmpty(target)) r.Target = nameOf(target, "PTV") ?? "";
        }

        // ------------------------------------------------------------ dose

        private void ReadDose(PlanningItem item, StructureSet set)
        {
            PlanningItemDose dose = Get(Told.Dose, () => item.Dose);
            if (dose == null) return;
            r.GridMm = Number(Told.Dose, () => dose.XRes);
            List<Structure> all = set == null ? null : Get(Told.Structures, () => set.Structures.Where(x => !x.IsEmpty).ToList());
            if (all == null) { Tell(Told.Structures, null); return; }

            double bin = 0;
            bool inCGy = false;
            foreach (Structure x in all)
            {
                string name = Get(Told.Structures, () => nameOf(x.Id, x.DicomType ?? ""));
                if (string.IsNullOrEmpty(name)) continue;
                if (r.Structure(name) != null) { Tell(Told.Twice, null); continue; }
                StructureRecord s = Get(Told.NoCurve, () =>
                {
                    if (bin <= 0)
                    {
                        // Eclipse wants the width of a step in its own unit, which a first coarse curve tells.
                        DVHData coarse = item.GetDVHCumulativeData(x, DoseValuePresentation.Absolute, VolumePresentation.AbsoluteCm3, 1);
                        if (coarse == null) return null;
                        DoseValue.DoseUnit u = coarse.MaxDose.Unit;
                        if (u != DoseValue.DoseUnit.Gy && u != DoseValue.DoseUnit.cGy) { Tell(Told.Unit, null); return null; }
                        inCGy = u == DoseValue.DoseUnit.cGy;
                        bin = inCGy ? 1 : 0.01;
                    }
                    return Curve(item.GetDVHCumulativeData(x, DoseValuePresentation.Absolute, VolumePresentation.AbsoluteCm3, bin));
                });
                if (s == null) { Tell(Told.NoCurve, null); continue; }
                s.Name = name;
                s.VolumeCc = Number(Told.Other, () => x.Volume) ?? s.VolumeCc;
                s.HighResolution = Value(Told.Other, () => x.IsHighResolution) ?? false;
                r.Structures.Add(s);
                if (name != Names.Body && Dvh.Usable(s)) Compare(item, x, s, inCGy);
            }
            ReadGrid(dose);
        }

        private static StructureRecord Curve(DVHData d)
        {
            if (d == null) return null;
            DVHPoint[] c = d.CurveData;
            if (c == null || c.Length < 2) return null;
            var s = new StructureRecord { VolumeCc = Math.Round(d.Volume, 5), Coverage = Finite(d.Coverage), Sampling = Finite(d.SamplingCoverage), MaxGy = Gy(d.MaxDose), MeanGy = Gy(d.MeanDose), MinGy = Gy(d.MinDose) };
            var gy = new double[c.Length];
            var cc = new double[c.Length];
            for (int k = 0; k < c.Length; k++)
            {
                double? g = Gy(c[k].DoseValue);
                if (!g.HasValue || double.IsNaN(c[k].Volume)) return null;
                gy[k] = g.Value;
                cc[k] = c[k].Volume;
            }
            if (!(cc[0] > 0)) return null;
            double[] a, b;
            Dvh.Thin(gy, cc, out a, out b);
            s.Gy = a;
            s.Cc = b;
            return s;
        }

        /// <summary>The same questions once more to Eclipse itself: does the saved curve answer in the same way?</summary>
        private void Compare(PlanningItem item, Structure x, StructureRecord s, bool inCGy)
        {
            if (s.VolumeCc < 0.5) return;                                              // for tiny volumes the two ways differ by their nature
            Get(Told.Other, () =>
            {
                foreach (double at in new[] { 98.0, 95, 50, 2 })
                {
                    double? e = Gy(item.GetDoseAtVolume(x, at, VolumePresentation.Relative, DoseValuePresentation.Absolute));
                    if (e.HasValue) r.OffGy = Math.Round(Math.Max(r.OffGy ?? 0, Math.Abs(e.Value - Dvh.DoseAt(s, s.Cc[0] * at / 100))), 4);
                }
                double half = Dvh.DoseAt(s, s.Cc[0] * 0.5);
                double v = item.GetVolumeAtDose(x, new DoseValue(inCGy ? half * 100 : half, inCGy ? DoseValue.DoseUnit.cGy : DoseValue.DoseUnit.Gy), VolumePresentation.Relative);
                // On a steep curve a step of 0.01 Gy is already some volume; that much is no disagreement.
                double step = 100 * (Dvh.VolumeAt(s, half - 0.011) - Dvh.VolumeAt(s, half + 0.011)) / s.Cc[0];
                if (!double.IsNaN(v)) r.OffPercent = Math.Round(Math.Max(r.OffPercent ?? 0, Math.Max(0, Math.Abs(v - 50) - step)), 4);
                return "";
            });
        }

        /// <summary>Highest dose at all, and the highest one on the six faces of the dose grid.</summary>
        private void ReadGrid(PlanningItemDose dose)
        {
            Get(Told.Dose, () =>
            {
                DoseValue top = dose.DoseMax3D;
                int nx = dose.XSize, ny = dose.YSize, nz = dose.ZSize, face = int.MinValue;
                var v = new int[nx, ny];
                for (int z = 0; z < nz; z++)
                {
                    dose.GetVoxels(z, v);
                    if (z == 0 || z == nz - 1) { foreach (int q in v) face = Math.Max(face, q); continue; }
                    for (int x = 0; x < nx; x++) face = Math.Max(face, Math.Max(v[x, 0], v[x, ny - 1]));
                    for (int y = 0; y < ny; y++) face = Math.Max(face, Math.Max(v[0, y], v[nx - 1, y]));
                }
                DoseValue edge = dose.VoxelToDoseValue(face);
                StructureRecord body = r.Structure(Names.Body);
                double? topGy = Gy(top), edgeGy = Gy(edge);
                // A plan that is shown in percent: the body's highest dose in Gy tells what one percent is.
                if (!topGy.HasValue && body != null && body.MaxGy > 0 && top.Unit == DoseValue.DoseUnit.Percent && top.Dose > 0) topGy = body.MaxGy;
                if (!edgeGy.HasValue && topGy.HasValue && edge.Unit == DoseValue.DoseUnit.Percent && top.Unit == DoseValue.DoseUnit.Percent) edgeGy = edge.Dose * topGy.Value / top.Dose;
                r.MaxGy = topGy.HasValue ? Math.Round(topGy.Value, 4) : (double?)null;
                r.EdgeGy = edgeGy.HasValue ? Math.Round(edgeGy.Value, 4) : (double?)null;
                return "";
            });
        }

        // ------------------------------------------------------------ from Eclipse's words to the fixed ones

        internal static bool IsApproved(PlanSetupApprovalStatus s)
        {
            return s == PlanSetupApprovalStatus.PlanningApproved || s == PlanSetupApprovalStatus.TreatmentApproved || s == PlanSetupApprovalStatus.Completed || s == PlanSetupApprovalStatus.CompletedEarly || s == PlanSetupApprovalStatus.ExternallyApproved || s == PlanSetupApprovalStatus.Retired;
        }

        internal static string TechniqueOf(List<Beam> beams)
        {
            var kinds = new List<string>();
            foreach (Beam b in beams)
            {
                string e = EnergyOf(b.EnergyModeDisplayName);
                MLCPlanType t = b.MLCPlanType;
                kinds.Add(e.Contains("E") ? "Electrons" : t == MLCPlanType.VMAT ? "VMAT" : t == MLCPlanType.DoseDynamic ? "IMRT" : t == MLCPlanType.ArcDynamic || b.GantryDirection != GantryDirection.None ? "Conformal arc" : t == MLCPlanType.ProtonLayerStacking ? "Other" : "3D-CRT");
            }
            List<string> d = kinds.Distinct().ToList();
            return d.Count == 0 ? "Other" : d.Count == 1 ? d[0] : "Mixed";
        }

        internal static string EnergyOf(string mode)
        {
            Match m = Regex.Match((mode ?? "").Trim().ToUpperInvariant(), "^([0-9]{1,3})(X|E)(-FFF)?$");
            return m.Success ? m.Value : "other";
        }

        internal static string AlgorithmOf(string model)
        {
            string m = (model ?? "").ToUpperInvariant();
            return m.Trim().Length == 0 ? "" : m.Contains("ACUROS") ? "AcurosXB" : m.Contains("AAA") || m.Contains("ANISOTROPIC") ? "AAA" : m.Contains("EMC") || m.Contains("MONTE CARLO") ? "eMC" : m.Contains("PBC") || m.Contains("PENCIL") ? "PBC" : "Other";
        }

        /// <summary>Only a version in the form of Varian, such as 16.1.0 or 15.6.06. Other digits could be anything.</summary>
        internal static string VersionOf(string model)
        {
            Match m = Regex.Match(model ?? "", "(?<![0-9.])1[0-9]\\.[0-9]{1,2}(\\.[0-9]{1,3})?(?![0-9])");
            return m.Success ? m.Value : "";
        }

        internal static double? Gy(DoseValue d)
        {
            if (double.IsNaN(d.Dose) || double.IsInfinity(d.Dose)) return null;
            return d.Unit == DoseValue.DoseUnit.Gy ? Math.Round(d.Dose, 6) : d.Unit == DoseValue.DoseUnit.cGy ? Math.Round(d.Dose / 100, 6) : (double?)null;
        }

        // ------------------------------------------------------------ careful reading

        private void Tell(string problem, Exception e)
        {
            if (!r.Problems.Contains(problem)) r.Problems.Add(problem);
            if (e != null) say(e.Message);
        }

        private T Get<T>(string problem, Func<T> read) where T : class
        {
            try { return read(); }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) { Tell(problem, e); return null; }
        }

        private T? Value<T>(string problem, Func<T> read) where T : struct
        {
            try { return read(); }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) { Tell(problem, e); return null; }
        }

        private T? Maybe<T>(string problem, Func<T?> read) where T : struct
        {
            try { return read(); }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) { Tell(problem, e); return null; }
        }

        private double? Number(string problem, Func<double> read) { double? v = Value(problem, read); return v.HasValue ? Finite(v.Value) : null; }

        private static double? Finite(double v) { return double.IsNaN(v) || double.IsInfinity(v) ? (double?)null : v; }
    }
}
