using System.Collections.Generic;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>Rows are keyed by crop and product so crops sharing a product can have different thresholds.</summary>
    public sealed class CropEntry
    {
        public ThingDef Plant;
        public ThingDef Product;
        public CropRule Rule;
        public bool Supported;
    }

    /// <summary>Other mods can declare extra yields before the first harvest by attaching this definition extension.</summary>
    public sealed class HarvestProductsExtension : DefModExtension
    {
        public List<ThingDef> products;
    }

    /// <summary>The catalog borrows rule objects from the active save and must be rebound when the game changes.</summary>
    public static class CropCatalog
    {
        public static readonly List<CropEntry> Entries = new List<CropEntry>();
        public static readonly List<ThingDef> Plants = new List<ThingDef>();
        private static readonly HashSet<ThingDef> knownPlants = new HashSet<ThingDef>();
        private static readonly HashSet<ThingDef> withProducts = new HashSet<ThingDef>();
        private static readonly Dictionary<string, CropEntry> pairs = new Dictionary<string, CropEntry>();
        private static Game owner;
        public static CropRuleSettings Settings { get; private set; }
        public static void EnsureCurrentGame(bool force = false)
        {
            if (Current.Game == null || (!force && owner == Current.Game && Ready)) return;
            owner = Current.Game;
            Settings = owner.GetComponent<GameComponent_CropRules>().Settings;
            Build();
        }
        public static bool Ready { get; private set; }
        public static int Revision { get; private set; }

        public static void Build()
        {
            Ready = false;
            if (Settings == null) return;
            Entries.Clear();
            Plants.Clear();
            knownPlants.Clear();
            withProducts.Clear();
            pairs.Clear();
            Settings.Reindex();
            // UFPC creates extra products inside PlantCollected, bypassing GetAdditionalHarvestYield.
            Dictionary<ThingDef, List<ThingDef>> ufpcProducts = UfpcHarvestProducts.Discover();
            foreach (ThingDef plant in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (plant.plant?.sowTags == null || plant.plant.sowTags.Count == 0) continue;
                Plants.Add(plant);
                knownPlants.Add(plant);
                AddPair(plant, plant.plant.harvestedThingDef);
                var extension = plant.GetModExtension<HarvestProductsExtension>();
                if (extension?.products != null)
                    foreach (ThingDef product in extension.products) AddPair(plant, product);
                List<ThingDef> additional;
                if (ufpcProducts.TryGetValue(plant, out additional))
                    foreach (ThingDef product in additional) AddPair(plant, product);
            }
            // Take a snapshot because adding a pair can change the rule list.
            foreach (CropRule rule in Settings.Rules.ToArray())
            {
                if (string.IsNullOrEmpty(rule.ProductDefName)) continue;
                ThingDef plant = DefDatabase<ThingDef>.GetNamedSilentFail(rule.PlantDefName);
                ThingDef product = DefDatabase<ThingDef>.GetNamedSilentFail(rule.ProductDefName);
                if (plant != null && knownPlants.Contains(plant)) AddPair(plant, product, rule.Source);
            }
            foreach (ThingDef plant in Plants)
                if (!withProducts.Contains(plant)) Entries.Add(new CropEntry { Plant = plant });
            Entries.Sort(CompareEntries);
            Ready = true;
            Revision++;
        }

        /// <summary>Duplicate discoveries are handled without rebuilding or sorting the catalog.</summary>
        public static void RegisterProduct(ThingDef plant, ThingDef product, bool manual = false)
        {
            if (!Ready || owner != Current.Game || plant == null || !knownPlants.Contains(plant) || !AddPair(plant, product, manual ? ProductLinkSource.Manual : ProductLinkSource.Automatic)) return;
            Entries.RemoveAll(entry => entry.Plant == plant && entry.Product == null);
            Entries.Sort(CompareEntries);
            Revision++;
        }

        /// <summary>Products outside the vanilla resource count remain visible but cannot drive thresholds.</summary>
        private static bool AddPair(ThingDef plant, ThingDef product, ProductLinkSource source = ProductLinkSource.Automatic)
        {
            if (product == null) return false;
            string key = FarmingSettings.Key(plant.defName, product.defName);
            CropEntry existing;
            if (pairs.TryGetValue(key, out existing))
            {
                // Automatic evidence can upgrade provenance. A manual request cannot make a discovered link deletable.
                if (source == ProductLinkSource.Automatic && existing.Rule.Source != source)
                {
                    existing.Rule.Source = source;
                    Settings.Changed();
                    Revision++;
                }
                return false;
            }
            withProducts.Add(plant);
            var rule = Settings.GetOrCreate(plant.defName, product.defName, product == plant.plant.harvestedThingDef);
            rule.Source = source;
            if (source == ProductLinkSource.Manual && string.IsNullOrEmpty(rule.StateId))
                rule.StateId = System.Guid.NewGuid().ToString("N");
            var entry = new CropEntry
            {
                Plant = plant, Product = product, Rule = rule,
                Supported = product.CountAsResource
            };
            pairs.Add(key, entry);
            Entries.Add(entry);
            return true;
        }

        /// <summary>Reject stale window entries and protect links without a verified manual origin.</summary>
        public static bool CanRemoveManual(CropEntry entry)
        {
            if (owner != Current.Game || entry?.Rule == null || entry.Product == null || entry.Rule.Source != ProductLinkSource.Manual) return false;
            CropEntry current;
            return pairs.TryGetValue(FarmingSettings.Key(entry.Plant.defName, entry.Product.defName), out current)
                && ReferenceEquals(current, entry);
        }

        /// <summary>Keep a placeholder after deleting the last product so the crop can still be relinked.</summary>
        public static bool RemoveManualProduct(CropEntry entry)
        {
            if (!CanRemoveManual(entry) || !Settings.RemoveManual(entry.Rule)) return false;
            pairs.Remove(FarmingSettings.Key(entry.Plant.defName, entry.Product.defName));
            Entries.Remove(entry);
            if (!Entries.Exists(other => other.Plant == entry.Plant))
            {
                withProducts.Remove(entry.Plant);
                Entries.Add(new CropEntry { Plant = entry.Plant });
            }
            Entries.Sort(CompareEntries);
            Revision++;
            return true;
        }
        private static int CompareEntries(CropEntry a, CropEntry b)
        {
            int result = string.Compare(a.Plant.label, b.Plant.label, System.StringComparison.CurrentCulture);
            if (result == 0) result = string.CompareOrdinal(a.Plant.defName, b.Plant.defName);
            if (result != 0) return result;
            bool primaryA = a.Product == a.Plant.plant.harvestedThingDef;
            bool primaryB = b.Product == b.Plant.plant.harvestedThingDef;
            if (primaryA != primaryB) return primaryA ? -1 : 1;
            result = string.Compare(a.Product?.label, b.Product?.label, System.StringComparison.CurrentCulture);
            return result != 0 ? result : string.CompareOrdinal(a.Product?.defName, b.Product?.defName);
        }
    }
}


