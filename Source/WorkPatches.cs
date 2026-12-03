using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace StopFarmingItsEnough
{
    /// <summary>Reject paused facilities before the vanilla sowing scan enumerates their cells.</summary>
    [HarmonyPatch(typeof(WorkGiver_GrowerSow), "ExtraRequirements")]
    internal static class SowRequirementsPatch
    {
        private static void Postfix(IPlantToGrowSettable settable, Pawn pawn, ref bool __result)
        {
            if (__result && MapComponent_ZonePolicies.For(settable)?.NoSow == true) { __result = false; return; }
            if (__result && FarmingGate.Enabled(true) && FarmingGate.Managed(settable)
                && FarmingGate.Paused(pawn.Map, settable.GetPlantDefToGrow(), true)) __result = false;
        }
    }

    [HarmonyPatch(typeof(WorkGiver_GrowerSow), "JobOnCell")]
    internal static class SowJobPatch
    {
        /// <summary>Run after HDH can establish its temperature-check context. Let vanilla identify cutting work in manually blocked facilities.</summary>
        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter("owlchemist.smartfarming", "MapleApple.HighDensityHydroponics.Fixed.ZouHb.zades")]
        private static bool Prefix(Pawn pawn, IntVec3 c, ref Job __result)
        {
            if (MapComponent_ZonePolicies.At(pawn.Map, c)?.NoSow == true) return true;
            if (!FarmingGate.BlockSowing(pawn.Map, c)) return true;
            __result = null;
            return false;
        }

        /// <summary>Check the returned job because another mod can replace the original result.</summary>
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Pawn pawn, IntVec3 c, ref Job __result)
        {
            if (__result != null && ((__result.def == JobDefOf.Sow && FarmingGate.BlockSowing(pawn.Map, c))
                || (ZonePolicyGate.IsCut(__result) && ZonePolicyGate.BlockCut(c.GetPlant(pawn.Map))))) __result = null;
        }
    }

    [HarmonyPatch(typeof(WorkGiver_GrowerHarvest), "HasJobOnCell")]
    internal static class HarvestCellPatch
    {
        /// <summary>The cell check covers direct jobs and mixed crops that cannot use the area filter.</summary>
        private static bool Prefix(Pawn pawn, IntVec3 c, ref bool __result)
        {
            if (!c.InBounds(pawn.Map) || !FarmingGate.BlockHarvest(c.GetPlant(pawn.Map))) return true;
            __result = false;
            return false;
        }

        /// <summary>Preserve rejections from vanilla and other patches, including Smart Farming.</summary>
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Pawn pawn, IntVec3 c, ref bool __result)
        {
            if (__result && c.InBounds(pawn.Map) && FarmingGate.BlockHarvest(c.GetPlant(pawn.Map))) __result = false;
        }
    }

    /// <summary>Designated harvest shares a work giver with plant cutting, including Smart Farming's immediate harvest orders.</summary>
    [HarmonyPatch(typeof(WorkGiver_PlantsCut), "JobOnThing")]
    internal static class DesignatedHarvestPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Thing t, ref Job __result)
        {
            FarmingMenuPreview.ObserveDesignatedJob(__result);
            if (ZonePolicyGate.IsCut(__result) && ZonePolicyGate.BlockCut(t as Plant)) __result = null;
            if (FarmingGate.IsHarvestJob(__result) && FarmingGate.BlockHarvest(t as Plant)) __result = null;
        }
    }

    /// <summary>A pawn may already have accepted a sowing job by the time a stock check pauses it.</summary>
    [HarmonyPatch(typeof(JobDriver_PlantSow), "MakeNewToils")]
    internal static class SowDriverPatch
    {
        private static void Postfix(JobDriver_PlantSow __instance)
        {
            __instance.AddEndCondition(() => FarmingGate.SowEndCondition(__instance));
        }
    }

    /// <summary>Queued harvest work can outlive the stock state that originally allowed it.</summary>
    [HarmonyPatch(typeof(JobDriver_PlantWork), "MakeNewToils")]
    internal static class HarvestDriverPatch
    {
        /// <summary>Cutting uses the maturity policy. Stock limits apply only to harvest jobs.</summary>
        private static void Postfix(JobDriver_PlantWork __instance)
        {
            __instance.AddEndCondition(() => ZonePolicyGate.End(__instance));
            if (FarmingGate.IsHarvestJob(__instance.job))
                __instance.AddEndCondition(() => FarmingGate.HarvestEndCondition(__instance));
        }
    }

}


