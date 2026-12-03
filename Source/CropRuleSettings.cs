using System.Collections.Generic;
using Verse;
namespace StopFarmingItsEnough
{
    /// <summary>Each save or template owns its mutable rules and index.</summary>
    public sealed class CropRuleSettings : IExposable
    {
        public List<CropRule> Rules = new List<CropRule>();
        private readonly Dictionary<string, CropRule> byName = new Dictionary<string, CropRule>();
        public int Revision { get; private set; }
        public void ExposeData()
        {
            Scribe_Collections.Look(ref Rules, "rules", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { if (Rules == null) Rules = new List<CropRule>(); Reindex(); }
        }
        /// <summary>New saves need independent rule objects and fresh identities for manual links.</summary>
        public CropRuleSettings CopyForNewGame()
        {
            var copy = new CropRuleSettings();
            foreach (CropRule rule in Rules)
            {
                if (rule == null) continue;
                copy.Rules.Add(new CropRule {
                    PlantDefName = rule.PlantDefName, ProductDefName = rule.ProductDefName,
                    Source = rule.Source, Lower = rule.Lower, Upper = rule.Upper,
                    IgnoreSowing = rule.IgnoreSowing, IgnoreHarvest = rule.IgnoreHarvest,
                    StateId = rule.Source == ProductLinkSource.Manual ? System.Guid.NewGuid().ToString("N") : null
                });
            }
            copy.Reindex();
            return copy;
        }

        /// <summary>If duplicate keys exist, the last saved rule wins.</summary>
        public void Reindex()
        {
            byName.Clear();
            for (int i = Rules.Count - 1; i >= 0; i--)
            {
                CropRule rule = Rules[i];
                if (rule == null || string.IsNullOrEmpty(rule.PlantDefName) || byName.ContainsKey(Key(rule.PlantDefName, rule.ProductDefName)))
                {
                    Rules.RemoveAt(i);
                    continue;
                }
                byName.Add(Key(rule.PlantDefName, rule.ProductDefName), rule);
            }
            Changed();
        }

        /// <summary>Newly discovered pairs start ignored so discovery alone cannot pause farm work.</summary>
        public CropRule GetOrCreate(string plantDefName, string productDefName, bool primary = false)
        {
            string key = Key(plantDefName, productDefName);
            CropRule rule;
            if (byName.TryGetValue(key, out rule)) return rule;
            string legacyKey = Key(plantDefName, null);
            if (primary && byName.TryGetValue(legacyKey, out rule))
            {
                // A legacy crop-only rule belongs to the primary yield so extra yields get independent defaults.
                byName.Remove(legacyKey);
                rule.ProductDefName = productDefName;
            }
            else
            {
                rule = new CropRule { PlantDefName = plantDefName, ProductDefName = productDefName };
                Rules.Add(rule);
            }
            byName.Add(key, rule);
            Changed();
            return rule;
        }

        /// <summary>Set both ignores before removing the rule because a map may still hold it in its runtime cache.</summary>
        internal bool RemoveManual(CropRule rule)
        {
            if (rule == null || rule.Source != ProductLinkSource.Manual) return false;
            string key = Key(rule.PlantDefName, rule.ProductDefName);
            CropRule current;
            if (!byName.TryGetValue(key, out current) || !ReferenceEquals(current, rule)) return false;
            rule.IgnoreSowing = true;
            rule.IgnoreHarvest = true;
            byName.Remove(key);
            Rules.Remove(rule);
            Changed();
            return true;
        }
        /// <summary>The length prefix prevents ambiguous crop/product pairs and is part of the save format.</summary>
        public static string Key(string plant, string product)
        {
            return plant.Length + ":" + plant + (product ?? "");
        }
        /// <summary>Maps consume this revision at the next stock check.</summary>
        public void Changed()
        {
            unchecked { Revision++; }
        }
    }
}
