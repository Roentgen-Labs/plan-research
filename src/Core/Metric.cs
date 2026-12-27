using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PlanResearch.Core
{
    public static class Txt
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>A number as short as it is exact enough to read.</summary>
        public static string Num(double v, int digits = 2)
        {
            if (double.IsNaN(v)) return "-";
            if (double.IsInfinity(v)) return v > 0 ? "inf" : "-inf";
            double r = Math.Round(v, digits);
            return (r == 0 ? 0 : r).ToString("0." + new string('#', digits), Inv);
        }

        /// <summary>A number with a fixed count of digits, for tables.</summary>
        public static string Fix(double v, int digits)
        {
            if (double.IsNaN(v)) return "-";
            if (double.IsInfinity(v)) return v > 0 ? "inf" : "-inf";
            double r = Math.Round(v, digits);
            return (r == 0 ? 0 : r).ToString("F" + digits, Inv);
        }

        /// <summary>RATING: give the number, also above 0.05; below 0.001 as such.</summary>
        public static string P(double p)
        {
            if (double.IsNaN(p)) return "-";
            if (p < 0.001) return "<0.001";
            string s = p.ToString(p < 0.1 ? "0.000" : "0.00", Inv);
            // Beside 0.05 one more digit, so that the reader sees on which side the value lies.
            return s == "0.050" && p != 0.05 ? p.ToString("0.0000", Inv) : s;
        }

        public static bool Try(string s, out double v)
        {
            return double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
        }
    }

    /// <summary>A number, or the reason why there is none. A missing value is never 0.</summary>
    public struct Reading
    {
        public readonly double Value;
        public readonly string Missing;
        private Reading(double v, string missing) { Value = v; Missing = missing; }
        public bool Ok { get { return Missing == null; } }
        public static Reading Of(double v) { return double.IsNaN(v) || double.IsInfinity(v) ? No("could not be calculated") : new Reading(v, null); }
        public static Reading No(string why) { return new Reading(double.NaN, why); }
    }

    public enum MetricKind { DoseAtVolume, DoseCold, VolumeAtDose, VolumeCold, Mean, Max, Min, Volume, Homogeneity, Conformity, Gradient, Mu, MuPerGy, Fields, Mcs, LeafTravel, SmallAperture, Edge }

    /// <summary>
    /// A value in the spelling of AAPM TG-263, section 9.2: D95%[Gy], D0.1cc[%], V20Gy[%], V95%[cc], CV15Gy[cc], DC700cc[Gy], Mean[Gy].
    /// A dose in percent refers to the prescribed dose of the plan, a volume in percent to the structure.
    /// Values that TG-263 does not name: HI, CI, GI, MU, MU/Gy, Fields, MCS, LT[mm], SAS10, EM[1/mm].
    /// </summary>
    public sealed class Metric
    {
        public MetricKind Kind { get; private set; }
        public double At { get; private set; }
        public bool AtPercent { get; private set; }
        /// <summary>Gy, %, cc, mm, 1/mm or empty.</summary>
        public string Unit { get; private set; }
        public string Text { get; private set; }

        /// <summary>The value belongs to the plan and not to a structure.</summary>
        public bool OfPlan { get { return Kind >= MetricKind.Mu; } }

        private static readonly Regex Points = new Regex(@"^(DC|D|CV|V)([0-9]+(?:\.[0-9]+)?)(%|cc|Gy|cGy)\[(Gy|%|cc)\]$", RegexOptions.CultureInvariant);
        private static readonly Regex Plain = new Regex(@"^(Mean|Max|Min|Volume)\[(Gy|%|cc)\]$", RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, KeyValuePair<MetricKind, string>> Named = new Dictionary<string, KeyValuePair<MetricKind, string>>(StringComparer.OrdinalIgnoreCase)
        {
            { "HI", Pair(MetricKind.Homogeneity, "") }, { "CI", Pair(MetricKind.Conformity, "") }, { "GI", Pair(MetricKind.Gradient, "") },
            { "MU", Pair(MetricKind.Mu, "") }, { "MU/Gy", Pair(MetricKind.MuPerGy, "") }, { "Fields", Pair(MetricKind.Fields, "") },
            { "MCS", Pair(MetricKind.Mcs, "") }, { "LT[mm]", Pair(MetricKind.LeafTravel, "mm") }, { "SAS10", Pair(MetricKind.SmallAperture, "") }, { "EM[1/mm]", Pair(MetricKind.Edge, "1/mm") }
        };

        private static KeyValuePair<MetricKind, string> Pair(MetricKind k, string u) { return new KeyValuePair<MetricKind, string>(k, u); }

        private Metric() { }

        /// <summary>Null when the text cannot be read; then the error says why, with an example.</summary>
        public static Metric Parse(string text, out string error)
        {
            error = null;
            string s = (text ?? "").Replace(" ", "");
            KeyValuePair<MetricKind, string> named;
            if (Named.TryGetValue(s, out named))
            {
                foreach (string k in Named.Keys) if (string.Equals(k, s, StringComparison.OrdinalIgnoreCase)) s = k;
                return new Metric { Kind = named.Key, Unit = named.Value, Text = s };
            }
            Match m = Plain.Match(s);
            if (m.Success)
            {
                string what = m.Groups[1].Value, unit = m.Groups[2].Value;
                if ((what == "Volume") != (unit == "cc")) { error = "\"" + text + "\": write Volume[cc], and Mean, Max or Min with [Gy] or [%]."; return null; }
                return new Metric { Kind = (MetricKind)Enum.Parse(typeof(MetricKind), what), Unit = unit, Text = s };
            }
            m = Points.Match(s);
            if (!m.Success) { error = "\"" + text + "\" cannot be read. Examples: D95%[Gy], D0.1cc[Gy], V20Gy[%], V95%[cc], Mean[Gy], Max[Gy], HI, CI, MU."; return null; }
            string kind = m.Groups[1].Value, inUnit = m.Groups[3].Value, outUnit = m.Groups[4].Value;
            bool dose = kind[0] == 'D';
            double at = double.Parse(m.Groups[2].Value, Txt.Inv);
            if (dose && inUnit.EndsWith("Gy", StringComparison.Ordinal) || !dose && inUnit == "cc") { error = "\"" + text + "\": after " + kind + " comes a " + (dose ? "volume (% or cc)" : "dose (Gy or %)") + "."; return null; }
            if (dose ? outUnit == "cc" : outUnit == "Gy") { error = "\"" + text + "\": the result of " + kind + " is a " + (dose ? "dose, [Gy] or [%]" : "volume, [%] or [cc]") + "."; return null; }
            if (inUnit == "cGy") { at /= 100; s = kind + at.ToString("R", Txt.Inv) + "Gy[" + outUnit + "]"; }
            if (dose && at <= 0) { error = "\"" + text + "\": the volume must be above 0. For the highest dose write Max[Gy]."; return null; }
            if (dose && inUnit == "%" && at > 100) { error = "\"" + text + "\": a structure has no more than 100 %."; return null; }
            return new Metric
            {
                Kind = kind == "D" ? MetricKind.DoseAtVolume : kind == "DC" ? MetricKind.DoseCold : kind == "V" ? MetricKind.VolumeAtDose : MetricKind.VolumeCold,
                At = at, AtPercent = inUnit == "%", Unit = outUnit, Text = s
            };
        }

        public static Metric Need(string text)
        {
            string e;
            Metric m = Parse(text, out e);
            if (m == null) throw new FormatException(e);
            return m;
        }

        /// <summary>How many digits a table shows.</summary>
        public int Digits
        {
            get
            {
                switch (Kind)
                {
                    case MetricKind.Homogeneity: case MetricKind.Conformity: case MetricKind.Mcs: case MetricKind.SmallAperture: case MetricKind.Edge: return 3;
                    case MetricKind.Mu: case MetricKind.LeafTravel: case MetricKind.MuPerGy: return 1;
                    case MetricKind.Fields: return 0;
                    default: return Unit == "%" && Kind != MetricKind.Mean ? 1 : 2;
                }
            }
        }

        // ------------------------------------------------------------ evaluation

        public Reading Of(PlanRecord plan, string structure)
        {
            if (plan == null) return Reading.No("there is no plan");
            switch (Kind)
            {
                case MetricKind.Mu: return plan.Mu.HasValue ? Reading.Of(plan.Mu.Value) : Reading.No("MU are not known");
                case MetricKind.MuPerGy:
                    if (plan.IsSum) return Reading.No("MU/Gy has no meaning for a plan sum");
                    if (!plan.Mu.HasValue || !(plan.PrescribedGy > 0) || !(plan.Fractions > 0)) return Reading.No("MU or prescription are not known");
                    return Reading.Of(plan.Mu.Value / (plan.PrescribedGy.Value / plan.Fractions.Value));
                case MetricKind.Fields: return Reading.Of(plan.Fields);
                case MetricKind.Mcs: case MetricKind.LeafTravel: case MetricKind.SmallAperture: case MetricKind.Edge:
                    Complexity c = plan.Complexity;
                    if (c == null || c.Missing != null) return Reading.No(c == null ? "no leaf positions" : c.Missing);
                    return Reading.Of(Kind == MetricKind.Mcs ? c.Mcs : Kind == MetricKind.LeafTravel ? c.LeafTravelMm : Kind == MetricKind.SmallAperture ? c.Sas10 : c.EdgeMetric);
            }
            if (!plan.DoseValid) return Reading.No("the dose is not valid");
            StructureRecord s = plan.Structure(structure);
            if (s == null) return Reading.No(structure + " is not in the plan");
            if (Kind == MetricKind.Volume) return Reading.Of(s.VolumeCc);
            if (Kind == MetricKind.Conformity || Kind == MetricKind.Gradient) return Isodose(plan, s);

            double rx = plan.PrescribedGy ?? double.NaN;
            bool needsRx = Unit == "%" && Kind != MetricKind.VolumeAtDose && Kind != MetricKind.VolumeCold || AtPercent && (Kind == MetricKind.VolumeAtDose || Kind == MetricKind.VolumeCold);
            if (needsRx && !(rx > 0)) return Reading.No("the prescribed dose is not known");
            double toUnit = Unit == "%" ? 100 / rx : 1;
            switch (Kind)
            {
                case MetricKind.Mean: return s.MeanGy.HasValue ? Reading.Of(s.MeanGy.Value * toUnit) : Reading.No("Eclipse gave no mean dose");
                case MetricKind.Max: return s.MaxGy.HasValue ? Reading.Of(s.MaxGy.Value * toUnit) : Reading.No("Eclipse gave no maximum dose");
                case MetricKind.Min: return s.MinGy.HasValue ? Reading.Of(s.MinGy.Value * toUnit) : Reading.No("Eclipse gave no minimum dose");
            }
            if (!Dvh.Usable(s)) return Reading.No("there is no dose curve");
            double total = s.Cc[0];
            switch (Kind)
            {
                case MetricKind.DoseAtVolume: case MetricKind.DoseCold:
                    double cc = AtPercent ? total * At / 100 : At;
                    if (cc > total * (1 + 1e-9)) return Reading.No("the structure is smaller than " + Txt.Num(At) + " cc");
                    // The coolest x cc end where the hottest (all - x) begin.
                    return Reading.Of(Dvh.DoseAt(s, Kind == MetricKind.DoseAtVolume ? cc : total - cc) * toUnit);
                case MetricKind.VolumeAtDose: case MetricKind.VolumeCold:
                    double v = Dvh.VolumeAt(s, AtPercent ? At * rx / 100 : At);
                    if (Kind == MetricKind.VolumeCold) v = total - v;
                    return Reading.Of(Unit == "%" ? 100 * v / total : v);
                default:                                                                    // homogeneity, ICRU 83
                    double d50 = Dvh.DoseAt(s, total * 0.5);
                    return d50 > 0 ? Reading.Of((Dvh.DoseAt(s, total * 0.02) - Dvh.DoseAt(s, total * 0.98)) / d50) : Reading.No("the median dose is 0");
            }
        }

        /// <summary>Paddick 2000 (conformity) and Paddick and Lippitz 2006 (gradient), with the prescribed dose as isodose.</summary>
        private Reading Isodose(PlanRecord plan, StructureRecord target)
        {
            if (!(plan.PrescribedGy > 0)) return Reading.No("the prescribed dose is not known");
            StructureRecord body = plan.Structure(Names.Body);
            if (!Dvh.Usable(body) || !Dvh.Usable(target)) return Reading.No("there is no dose curve of the body or of the target");
            double rx = plan.PrescribedGy.Value, lowest = Kind == MetricKind.Gradient ? rx / 2 : rx;
            if (!plan.EdgeGy.HasValue) return Reading.No("it is not known whether the isodose lies inside the dose grid");
            if (plan.EdgeGy.Value >= lowest) return Reading.No("the isodose of " + Txt.Num(lowest) + " Gy reaches the edge of the dose grid");
            double piv = Dvh.VolumeAt(body, rx);
            if (!(piv > 0)) return Reading.No("no volume gets the prescribed dose");
            if (Kind == MetricKind.Gradient) return Reading.Of(Dvh.VolumeAt(body, rx / 2) / piv);
            double both = Dvh.VolumeAt(target, rx);
            return Reading.Of(both * both / (target.Cc[0] * piv));
        }
    }

    /// <summary>Reading a cumulative curve. Between two points it is a straight line.</summary>
    public static class Dvh
    {
        public static bool Usable(StructureRecord s) { return s != null && s.Gy != null && s.Cc != null && s.Gy.Length >= 2 && s.Gy.Length == s.Cc.Length && s.Cc[0] > 0; }

        public static double VolumeAt(StructureRecord s, double gy)
        {
            double[] d = s.Gy, v = s.Cc;
            int n = d.Length;
            if (gy <= d[0]) return v[0];
            if (gy > d[n - 1]) return 0;
            int a = 0, b = n - 1;
            while (b - a > 1) { int m = (a + b) / 2; if (d[m] <= gy) a = m; else b = m; }
            return v[a] + (v[b] - v[a]) * (gy - d[a]) / (d[b] - d[a]);
        }

        /// <summary>The highest dose that at least this volume gets.</summary>
        public static double DoseAt(StructureRecord s, double cc)
        {
            double[] d = s.Gy, v = s.Cc;
            int n = d.Length;
            double tiny = v[0] * 1e-9;
            if (cc >= v[0] - tiny)
            {
                // Everything: the end of the flat part at the left.
                int k = 0;
                while (k + 1 < n && v[k + 1] >= v[0] - tiny) k++;
                return d[k];
            }
            if (cc <= v[n - 1]) return d[n - 1];
            int a = 0, b = n - 1;                                                  // v[a] >= cc > v[b]
            while (b - a > 1) { int m = (a + b) / 2; if (v[m] >= cc) a = m; else b = m; }
            return v[a] == v[b] ? d[a] : d[a] + (d[b] - d[a]) * (v[a] - cc) / (v[a] - v[b]);
        }

        /// <summary>
        /// Leaves out points that lie on a straight line between their neighbours. The error in volume stays below 0.02 % of the smaller
        /// part that the point cuts off, so it is smallest at both ends, where D98% and D0.1cc are read.
        /// </summary>
        public static void Thin(double[] gy, double[] cc, out double[] outGy, out double[] outCc)
        {
            int n = gy.Length;
            var keep = new List<int> { 0 };
            int anchor = 0;
            double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
            for (int i = 1; i < n; i++)
            {
                double w = gy[i] - gy[anchor], slope = (cc[i] - cc[anchor]) / w;
                if (i - anchor > 1 && (slope < lo || slope > hi))
                {
                    anchor = i - 1;
                    keep.Add(anchor);
                    lo = double.NegativeInfinity;
                    hi = double.PositiveInfinity;
                    w = gy[i] - gy[anchor];
                }
                double tol = 2e-4 * Math.Min(cc[i], cc[0] - cc[i]) + 1e-12 * cc[0];
                lo = Math.Max(lo, (cc[i] - tol - cc[anchor]) / w);
                hi = Math.Min(hi, (cc[i] + tol - cc[anchor]) / w);
            }
            if (keep[keep.Count - 1] != n - 1) keep.Add(n - 1);
            outGy = new double[keep.Count];
            outCc = new double[keep.Count];
            for (int k = 0; k < keep.Count; k++) { outGy[k] = Math.Round(gy[keep[k]], 5); outCc[k] = Round(cc[keep[k]]); }
        }

        private static double Round(double v) { return v == 0 ? 0 : double.Parse(v.ToString("G9", Txt.Inv), Txt.Inv); }
    }
}
