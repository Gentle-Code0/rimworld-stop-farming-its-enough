using System;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace StopFarmingItsEnough
{
    /// <summary>Preview state is thread-local and scoped to synchronous menu construction. It never changes the saved pause state.</summary>
    internal static class FarmingMenuPreview
    {
        internal enum PauseKind { None, Sowing, Harvest }
        [ThreadStatic] internal static PauseKind Current;
        internal static bool Active => Current != PauseKind.None;

        internal static PauseKind Classify(Pawn pawn, WorkGiverDef giver, LocalTargetInfo target)
        {
            if (!FarmingGate.Enabled(true) && !FarmingGate.Enabled(false)) return PauseKind.None;
            if (pawn == null || pawn.Map == null || giver == null || !target.IsValid || !target.Cell.InBounds(pawn.Map))
                return PauseKind.None;
            WorkGiver worker = giver.Worker;
            if (worker is WorkGiver_GrowerSow)
                return FarmingGate.BlockSowing(pawn.Map, target.Cell) ? PauseKind.Sowing : PauseKind.None;
            if (!(worker is WorkGiver_GrowerHarvest) && !(worker is WorkGiver_PlantsCut)) return PauseKind.None;
            Plant plant = target.HasThing ? target.Thing as Plant : target.Cell.GetPlant(pawn.Map);
            return FarmingGate.BlockHarvest(plant) ? PauseKind.Harvest : PauseKind.None;
        }

        /// <summary>PlantsCut also creates ordinary cutting jobs, so inspect the actual job before disabling the option.</summary>
        internal static void ObserveDesignatedJob(Job job)
        {
            if (Current == PauseKind.Harvest && job != null && !FarmingGate.IsHarvestJob(job)) Current = PauseKind.None;
        }

        /// <summary>Disable before vanilla groups equivalent options so it cannot retain a clickable copy.</summary>
        internal static void DisableOption(FloatMenuOption option)
        {
            if (option == null || !Active) return;
            option.Label += " (" + (Current == PauseKind.Sowing ? "SFIE_MenuPausedSowing" : "SFIE_MenuPausedHarvest").Translate() + ")";
            option.Disabled = true; // Vanilla clears the main action when Disabled is set.
            option.autoTakeable = false;
            // The interrupt button has its own callback and must be removed separately.
            option.extraPartOnGUI = null;
            option.extraPartWidth = 0f;
        }
    }

    /// <summary>Scope starts before work-cell enumeration because the area filter can otherwise hide the option.</summary>
    [HarmonyPatch(typeof(FloatMenuOptionProvider_WorkGivers), "GetWorkGiverOption")]
    internal static class FarmingMenuScopePatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Pawn pawn, WorkGiverDef workGiver, LocalTargetInfo target,
            out FarmingMenuPreview.PauseKind __state)
        {
            __state = FarmingMenuPreview.Current;
            FarmingMenuPreview.Current = FarmingMenuPreview.PauseKind.None;
            FarmingMenuPreview.Current = FarmingMenuPreview.Classify(pawn, workGiver, target);
        }

        /// <summary>Restore nested state even on exceptions so the preview cannot leak into normal dispatch.</summary>
        private static void Finalizer(FarmingMenuPreview.PauseKind __state)
        {
            FarmingMenuPreview.Current = __state;
        }
    }

    [HarmonyPatch(typeof(FloatMenuUtility), nameof(FloatMenuUtility.DecoratePrioritizedTask))]
    internal static class FarmingMenuOptionPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(FloatMenuOption __result)
        {
            FarmingMenuPreview.DisableOption(__result);
        }
    }
}

