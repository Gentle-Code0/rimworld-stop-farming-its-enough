using System.Collections.Generic;
using RimWorld;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>The building owns its policy so it travels with the building when moved between maps.</summary>
    public sealed class CompGrowerPolicies : ThingComp
    {
        public ZonePolicy Policy = new ZonePolicy();

        /// <summary>Install after definitions load and before buildings instantiate their components.</summary>
        internal static void InstallDefinitions()
        {
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.thingClass == null || !typeof(Building).IsAssignableFrom(def.thingClass)
                    || !typeof(IPlantToGrowSettable).IsAssignableFrom(def.thingClass)) continue;
                if (def.comps == null) def.comps = new List<CompProperties>();
                if (!def.comps.Exists(c => c.compClass == typeof(CompGrowerPolicies)))
                    def.comps.Add(new CompProperties { compClass = typeof(CompGrowerPolicies) });
            }
        }

        public override void PostExposeData()
        {
            Scribe_Deep.Look(ref Policy, "sfieGrowerManualPolicy");
            if (Policy == null) Policy = new ZonePolicy();
        }

    }
}
