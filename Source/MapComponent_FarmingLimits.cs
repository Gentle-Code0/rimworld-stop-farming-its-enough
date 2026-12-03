using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>Each map keeps its own hysteresis state because vanilla stock counts are map-local.</summary>
    public sealed partial class MapComponent_FarmingLimits : MapComponent
    {
        public const int CheckInterval = 600;
        private static readonly ConditionalWeakTable<Map, MapComponent_FarmingLimits> cache =
            new ConditionalWeakTable<Map, MapComponent_FarmingLimits>();
        private Dictionary<string, bool> savedPaused = new Dictionary<string, bool>();
        private List<string> saveKeys;
        private List<bool> saveValues;
        private readonly Dictionary<ThingDef, List<RuntimeRule>> byPlant = new Dictionary<ThingDef, List<RuntimeRule>>();
        private readonly List<RuntimeRule> active = new List<RuntimeRule>();
        private readonly List<ThingDef> products = new List<ThingDef>();
        private int[] stock = new int[0];
        private bool[] available = new bool[0];
        private int builtRevision = -1;
        private bool initialized;
        private int builtRulesRevision = -1;

        /// <summary>Rules for different crops can share one stock read through the product index.</summary>
        private sealed class RuntimeRule
        {
            public CropEntry Entry;
            public string Key;
            public int ProductIndex;
            public bool Paused;
            public bool CountAvailable = true;
        }

        /// <summary>The weak index allows job checks to find this component without keeping unloaded maps alive.</summary>
        public MapComponent_FarmingLimits(Map map) : base(map)
        {
            cache.Remove(map);
            cache.Add(map, this);
        }

        public static MapComponent_FarmingLimits For(Map map)
        {
            MapComponent_FarmingLimits component;
            return map != null && cache.TryGetValue(map, out component) ? component : null;
        }

        /// <summary>Persist the latch so reloading within the threshold band does not resume work prematurely.</summary>
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref savedPaused, "sfiePausedByPlant", LookMode.Value, LookMode.Value,
                ref saveKeys, ref saveValues);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (savedPaused == null) savedPaused = new Dictionary<string, bool>();
                initialized = false;
            }
        }

        /// <summary>Bind the saved latch before the first scheduled resource check.</summary>
        public override void FinalizeInit()
        {
            CropCatalog.EnsureCurrentGame();
            if (CropCatalog.Ready) Rebuild();
        }

        /// <summary>The interval is measured in game ticks. Dispatch reads the resulting cached state between checks.</summary>
        public override void MapComponentTick()
        {
            FarmingSettings settings = FarmingMod.Settings;
            if (!CropCatalog.Ready || settings == null) return;
            if (!initialized) Rebuild();
            if (!settings.Enabled || (!settings.ControlSowing && !settings.ControlHarvest)) return;
            if (Find.TickManager.TicksGame % CheckInterval != 0) return;
            if (builtRevision != settings.Revision || builtRulesRevision != CropCatalog.Settings.Revision) Rebuild();
            CheckStocks();
        }

        /// <summary>Allocate the product index only when rebuilding rules and deduplicate stock reads across crops.</summary>
        private void Rebuild()
        {
            byPlant.Clear();
            active.Clear();
            products.Clear();
            var productIndices = new Dictionary<ThingDef, int>();
            foreach (CropEntry entry in CropCatalog.Entries)
            {
                CropRule rule = entry.Rule;
                if (!entry.Supported || (rule.IgnoreSowing && rule.IgnoreHarvest) || !Hysteresis.Valid(rule.Lower, rule.Upper)) continue;
                int index;
                if (!productIndices.TryGetValue(entry.Product, out index))
                {
                    index = products.Count;
                    productIndices.Add(entry.Product, index);
                    products.Add(entry.Product);
                }
                bool paused;
                string key = rule.StateKey;
                if (!savedPaused.TryGetValue(key, out paused) &&
                    entry.Product == entry.Plant.plant.harvestedThingDef &&
                    savedPaused.TryGetValue(entry.Plant.defName, out paused))
                {
                    savedPaused[key] = paused;
                    savedPaused.Remove(entry.Plant.defName);
                }
                var runtime = new RuntimeRule { Entry = entry, Key = key, ProductIndex = index, Paused = paused };
                active.Add(runtime);
                List<RuntimeRule> plantRules;
                if (!byPlant.TryGetValue(entry.Plant, out plantRules))
                    byPlant.Add(entry.Plant, plantRules = new List<RuntimeRule>());
                plantRules.Add(runtime);
            }
            stock = new int[products.Count];
            available = new bool[products.Count];
            builtRevision = FarmingMod.Settings.Revision;
            builtRulesRevision = CropCatalog.Settings.Revision;
            initialized = true;
        }

        /// <summary>Read the vanilla resource cache. A missing key is unknown stock, not zero.</summary>
        private void CheckStocks()
        {
            if (active.Count == 0 || map.resourceCounter == null) return;
            Dictionary<ThingDef, int> counts = map.resourceCounter.AllCountedAmounts;
            for (int i = 0; i < products.Count; i++)
                available[i] = counts.TryGetValue(products[i], out stock[i]);
            for (int i = 0; i < active.Count; i++)
            {
                RuntimeRule runtime = active[i];
                runtime.CountAvailable = available[runtime.ProductIndex];
                if (!runtime.CountAvailable) continue; // Preserve the latch until vanilla has a count again.
                CropRule rule = runtime.Entry.Rule;
                runtime.Paused = Hysteresis.Next(runtime.Paused, stock[runtime.ProductIndex], rule.Lower, rule.Upper);
                savedPaused[runtime.Key] = runtime.Paused;
            }
        }

        /// <summary>A pause is active when any applicable product still holds its latch for that work type.</summary>
        public bool IsPaused(ThingDef plant, bool sowing)
        {
            List<RuntimeRule> rules;
            if (!FarmingMod.Settings.Enabled || plant == null || !byPlant.TryGetValue(plant, out rules)) return false;
            foreach (RuntimeRule rule in rules)
                if (!(sowing ? rule.Entry.Rule.IgnoreSowing : rule.Entry.Rule.IgnoreHarvest) && Hysteresis.Valid(rule.Entry.Rule.Lower, rule.Entry.Rule.Upper)
                    && rule.CountAvailable && rule.Paused) return true;
            return false;
        }
    }
}



