using RimWorld;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>Observe yields during the game's normal harvest enumeration so custom generators run at their original time.</summary>
    [HarmonyPatch]
    internal static class AdditionalHarvestDiscovery
    {
        /// <summary>Patch installation precedes save loading, so discover overrides from loaded plant definitions.</summary>
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var methods = new HashSet<MethodBase>();
            methods.Add(AccessTools.Method(typeof(ThingComp), nameof(ThingComp.GetAdditionalHarvestYield)));
            foreach (ThingDef plant in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (plant.plant?.sowTags == null || plant.plant.sowTags.Count == 0) continue;
                if (plant.comps == null) continue;
                foreach (CompProperties comp in plant.comps)
                {
                    if (comp.compClass == null) continue;
                    MethodInfo method = AccessTools.Method(comp.compClass, nameof(ThingComp.GetAdditionalHarvestYield));
                    if (method != null && !method.IsAbstract &&
                        method.ReturnType == typeof(IEnumerable<ThingDefCountClass>)) methods.Add(method);
                }
            }
            return methods;
        }

        private static void Postfix(ThingComp __instance, ref IEnumerable<ThingDefCountClass> __result)
        {
            if (__result != null && __instance.parent is Plant)
                __result = Observe(__result, __instance.parent.def);
        }

        private static IEnumerable<ThingDefCountClass> Observe(IEnumerable<ThingDefCountClass> source, ThingDef plant)
        {
            foreach (ThingDefCountClass item in source)
            {
                if (item != null && item.thingDef != null && item.count > 0)
                    CropCatalog.RegisterProduct(plant, item.thingDef);
                yield return item;
            }
        }
    }
}


