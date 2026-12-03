using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>Classify future automatic harvest eligibility from definitions so growth can progress without cache invalidation.</summary>
    internal static class HarvestEligibility
    {
        private static readonly Dictionary<ThingDef, bool> candidates = new Dictionary<ThingDef, bool>();
        private static bool checkedHooks;
        private static bool uncertainHooks;

        /// <summary>Treat custom plant classes and components as eligible because their harvest behavior is unknown.</summary>
        internal static bool MayAutoHarvest(ThingDef def)
        {
            if (def == null) return true;
            bool candidate;
            if (candidates.TryGetValue(def, out candidate)) return candidate;
            if (!checkedHooks)
            {
                // Delay compatibility detection until the first search so startup patches are already installed.
                uncertainHooks = HasForeignPatch(AccessTools.Method(typeof(WorkGiver_GrowerHarvest), "HasJobOnCell"))
                    || HasForeignPatch(AccessTools.PropertyGetter(typeof(Plant), "HarvestableNow"))
                    || HasForeignPatch(AccessTools.PropertyGetter(typeof(PlantProperties), "Harvestable"));
                checkedHooks = true;
            }
            // Vanilla derives Harvestable from yield. A plant without a primary product can still provide extra yields.
            candidate = uncertainHooks || def.plant == null || def.thingClass != typeof(Plant)
                || (def.comps != null && def.comps.Count != 0)
                || (def.plant.Harvestable && def.plant.autoHarvestable);
            candidates.Add(def, candidate);
            return candidate;
        }

        /// <summary>A foreign patch may add eligible targets. Fall back to including every plant when eligibility is uncertain.</summary>
        private static bool HasForeignPatch(MethodBase method)
        {
            if (method == null) return true;
            Patches patches = Harmony.GetPatchInfo(method);
            if (patches == null) return false;
            return ContainsForeign(patches.Prefixes) || ContainsForeign(patches.Postfixes)
                || ContainsForeign(patches.Transpilers) || ContainsForeign(patches.Finalizers);
        }

        /// <summary>This assembly's patches only narrow vanilla eligibility.</summary>
        private static bool ContainsForeign(IEnumerable<Patch> patches)
        {
            foreach (Patch patch in patches)
                if (patch.PatchMethod == null || patch.PatchMethod.Module.Assembly != typeof(FarmingMod).Assembly) return true;
            return false;
        }
    }
}

