using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PlanResearch.Core
{
    /// <summary>
    /// From the names of a clinic to standard names in the manner of AAPM TG-263. Only names that are the same or are known to mean the same are
    /// matched. Everything else is a question for the user: a wall is not the organ, and a planning risk volume is not the cord.
    /// </summary>
    public static class Names
    {
        public const string Body = "Body", Target = "PTV_High";

        /// <summary>Standard name, then other spellings. For organs with two sides {S} stands for the side.</summary>
        private static readonly string[] Known =
        {
            "PTV_High|PTV|PTV High|PTV1|PTV_HR", "PTV_Mid|PTV_Int|PTV2|PTV_IR", "PTV_Low|PTV3|PTV_LR", "CTV_High|CTV|CTV1", "CTV_Low|CTV2", "GTV|GTVp|GTV1", "ITV|IGTV",
            "Brainstem|Brain Stem|BS|BSTEM|BrStem", "Brain", "SpinalCord|Spinal Cord|Cord|Spine Cord|SC", "OpticChiasm|Chiasm|Optic Chiasm|Chiasma", "Pituitary|Pituitary Gland",
            "Bone_Mandible|Mandible|Mandib", "Larynx|Glottis_Larynx", "Cavity_Oral|Oral Cavity|OralCavity|Oral_Cavity", "Musc_Constrict|Pharynx Constrictor|PCM|Constrictors|Pharyngeal Constrictor", "Lips|Lip", "Glnd_Thyroid|Thyroid|Thyroid Gland",
            "Esophagus|Oesophagus|Esoph|Oesoph|Eso", "Lungs|Lung_Total|Total Lung|Both Lungs|Lungs Total|Lung Both|Bilateral Lung", "Lungs-GTV|Lungs - GTV|Lung-GTV", "Lungs-PTV|Lung-PTV|Lungs - PTV|Lung - PTV", "Heart", "A_LAD|LAD", "GreatVes|Great Vessels", "Trachea", "BronchialTree|PBT|Bronchial Tree|Proximal Bronchial Tree|Prox Bronch Tree",
            "Liver", "Liver-GTV|Liver - GTV", "Stomach", "Duodenum", "Bowel_Small|Small Bowel|SmallBowel", "Bowel_Large|Large Bowel|LargeBowel", "Bag_Bowel|Bowel Bag|BowelBag|Bowel_Bag", "Bowel", "Colon_Sigmoid|Sigmoid", "Pancreas", "Spleen", "Kidneys|Both Kidneys|Kidney_Total",
            "Rectum", "Bladder|Urinary Bladder|UB", "PenileBulb|Penile Bulb|Bulb_Penile", "BoneMarrow|Bone Marrow|Marrow", "Uterus|Uterus_Cervix", "Femurs|Femoral Heads", "Genitals|Ext Genitalia", "Chestwall|Chest Wall|CW", "Skin",
            "Parotids|Both Parotids", "Rectum_Wall|Rectal Wall|Rectum Wall", "Bladder_Wall|Bladder Wall", "Stomach_Wall|Stomach Wall", "SpinalCord_PRV|Cord PRV|PRV Cord|PRV_SpinalCord|Spinal Cord PRV|PRV Spinal Cord|SC PRV|PRV SC", "Brainstem_PRV|PRV Brainstem|Brain Stem PRV|BS PRV|PRV BS",
            "Parotid_{S}|{S} Parotid", "Glnd_Submand_{S}|Submandibular_{S}|{S} Submandibular|SMG_{S}|{S} SMG", "Cochlea_{S}|{S} Cochlea", "Eye_{S}|{S} Eye", "Lens_{S}|{S} Lens", "OpticNrv_{S}|OpticNerve_{S}|Optic Nerve {S}|{S} Optic Nerve|ON_{S}|{S} ON",
            "Lung_{S}|{S} Lung", "Breast_{S}|{S} Breast", "Kidney_{S}|{S} Kidney", "Femur_Head_{S}|FemoralHead_{S}|Femoral Head {S}|{S} Femoral Head|{S} FemHead|FemHead_{S}|{S} Femur Head|FH_{S}|{S} FH", "TemporalLobe_{S}|Lobe_Temporal_{S}|{S} Temporal Lobe", "Hippocampus_{S}|{S} Hippocampus", "Humerus_Head_{S}|{S} Humeral Head|HumeralHead_{S}", "BrachialPlex_{S}|{S} Brachial Plexus|BrachialPlexus_{S}|Brachial Plexus {S}"
        };

        private static readonly Dictionary<string, string> ByKey = Fill();

        /// <summary>All standard names, for the lists of the window.</summary>
        public static readonly List<string> Standard = ByKey.Values.Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

        private static Dictionary<string, string> Fill()
        {
            var d = new Dictionary<string, string>();
            foreach (string line in Known)
            {
                string[] p = line.Split('|');
                bool sided = p[0].Contains("{S}");
                foreach (string side in sided ? new[] { "L", "R" } : new[] { "" })
                    foreach (string a in p)
                        foreach (string s in !sided ? new[] { "" } : side == "L" ? new[] { "L", "Lt", "Left" } : new[] { "R", "Rt", "Right" })
                        {
                            string key = Key(a.Replace("{S}", s)), to = p[0].Replace("{S}", side), had;
                            // The same spelling for two organs must not be guessed.
                            if (d.TryGetValue(key, out had) && had != to) throw new InvalidOperationException(a + " means " + had + " and " + to);
                            d[key] = to;
                        }
            }
            return d;
        }

        /// <summary>Small letters without spaces and signs. A minus stays, because "Lungs-GTV" is another volume than "LungsGTV".</summary>
        public static string Key(string s)
        {
            var b = new StringBuilder();
            foreach (char c in (s ?? "").Trim().ToLowerInvariant()) if (char.IsLetterOrDigit(c) || c == '+') b.Append(c); else if (c == '-') b.Append('-');
            // "PAROTID-L" is only another way to write "Parotid_L".
            return Regex.Replace(b.ToString(), "-(l|r|lt|rt|left|right)$", "$1").Trim('-');
        }

        /// <summary>The standard name, or null when it has to be asked. DICOM type EXTERNAL is the body whatever its name.</summary>
        public static string Propose(string id, string dicomType, IDictionary<string, string> remembered)
        {
            if (dicomType == "EXTERNAL") return Body;
            string r, key = Key(id);
            if (remembered != null && remembered.TryGetValue(key, out r)) return r;
            return ByKey.TryGetValue(key, out r) ? r : null;
        }

        /// <summary>A name that the user types: letters, digits, _ + and -, so that nothing else gets into the study file.</summary>
        public static bool Allowed(string name) { return Regex.IsMatch(name ?? "", "^[A-Za-z][A-Za-z0-9_+-]{0,29}$"); }

        public static bool IsTarget(string standard) { return Regex.IsMatch(standard ?? "", "^(PTV|CTV|GTV|ITV)", RegexOptions.IgnoreCase); }
    }
}
