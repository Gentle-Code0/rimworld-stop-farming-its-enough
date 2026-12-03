using System;
using System.Reflection;
using System.Linq.Expressions;
using HarmonyLib;
using RimWorld;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>Optional integrations are bound at runtime so the mod can load without their assemblies.</summary>
    internal static class OptionalCompatibility
    {
        public static bool SmartFarmingActive { get; private set; }
        public static bool HighDensityReady { get; private set; }
        private static Type hydroType;
        private static Func<Building_PlantGrower, ThingDef> currentHarvestPlant;

        /// <summary>Smart Farming keeps its original mode handling. HDH needs separate hooks for its internal batch processing.</summary>
        public static void Install(Harmony harmony)
        {
            SmartFarmingActive = AccessTools.TypeByName("SmartFarming.Mod_SmartFarming") != null;
            Type hydro = AccessTools.TypeByName("HighDensityHydro.Building_HighDensityHydro");
            if (hydro == null) return;
            MethodInfo sow = AccessTools.DeclaredMethod(hydro, "CanAcceptSowNowInternal");
            MethodInfo harvest = AccessTools.DeclaredMethod(hydro, "HandleHarvest");
            FieldInfo currentPlant = AccessTools.Field(hydro, "_currentPlantDefToGrow");
            if (sow == null || sow.ReturnType != typeof(bool) || sow.GetParameters().Length != 0
                || harvest == null || harvest.ReturnType != typeof(void) || harvest.GetParameters().Length != 0
                || currentPlant == null || currentPlant.FieldType != typeof(ThingDef))
            {
                Log.Error("[Stop farming, it's enough!] HDH API differs from the supported 1.6 version; dedicated compatibility was not installed.");
                return;
            }
            harmony.Patch(sow, postfix: new HarmonyMethod(typeof(OptionalCompatibility), nameof(HydroSowPostfix)) { priority = Priority.Last });
            harmony.Patch(harvest, prefix: new HarmonyMethod(typeof(OptionalCompatibility), nameof(HydroHarvestPrefix)));
            // Compile the accessor once to keep field reflection out of overlay drawing.
            var parameter = Expression.Parameter(typeof(Building_PlantGrower), "grower");
            currentHarvestPlant = Expression.Lambda<Func<Building_PlantGrower, ThingDef>>(
                Expression.Field(Expression.Convert(parameter, hydro), currentPlant), parameter).Compile();
            hydroType = hydro;
            HighDensityReady = true;
        }

        /// <summary>Use the active batch crop for the overlay because the selected crop can already belong to the next batch.</summary>
        public static ThingDef HarvestPlantFor(Building_PlantGrower grower)
        {
            if (hydroType != null && hydroType.IsInstanceOfType(grower))
                return currentHarvestPlant(grower) ?? grower.GetPlantDefToGrow();
            return grower.GetPlantDefToGrow();
        }

        /// <summary>Gate new seed intake while allowing HDH to finish absorbing seedlings that were already planted.</summary>
        private static void HydroSowPostfix(Building_PlantGrower __instance, ref bool __result)
        {
            if (__result && FarmingGate.Managed(__instance)
                && (MapComponent_ZonePolicies.For(__instance)?.NoSow == true
                    || FarmingGate.Paused(__instance.Map, __instance.GetPlantDefToGrow(), true))) __result = false;
        }

        /// <summary>Gate only the batch output phase so the normal update loop can still process power, aging, and damage.</summary>
        private static bool HydroHarvestPrefix(Building_PlantGrower __instance, ThingDef ____currentPlantDefToGrow)
        {
            // Harmony prepends three underscores to a field name that already starts with one.
            return !FarmingGate.Managed(__instance)
                || (MapComponent_ZonePolicies.For(__instance)?.NoHarvest != true
                    && !FarmingGate.Paused(__instance.Map, ____currentPlantDefToGrow, false));
        }
    }
}


