using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>The cache lets the vanilla work giver skip a whole facility without repeating candidate scans for each pawn.</summary>
    public sealed partial class MapComponent_FarmingLimits
    {
        private readonly Dictionary<IPlantToGrowSettable, HarvestArea> harvestAreas =
            new Dictionary<IPlantToGrowSettable, HarvestArea>();
        private readonly Dictionary<IntVec3, HarvestCell> harvestCells = new Dictionary<IntVec3, HarvestCell>();

        /// <summary>Keep plant counts here and read live pause state so rule edits do not leave stale restrictions.</summary>
        private sealed class HarvestArea
        {
            internal IPlantToGrowSettable Grower;
            internal readonly List<HarvestCell> Cells = new List<HarvestCell>();
            internal readonly Dictionary<ThingDef, int> Plants = new Dictionary<ThingDef, int>();
            internal int UncertainCells;
        }

        /// <summary>Overlapping areas share cell snapshots. Ambiguous ownership forces per-plant checks.</summary>
        private sealed class HarvestCell
        {
            internal IntVec3 Position;
            internal readonly List<HarvestArea> Areas = new List<HarvestArea>(1);
            internal readonly List<ThingDef> Plants = new List<ThingDef>(1);
            internal readonly List<Building_PlantGrower> Growers = new List<Building_PlantGrower>(1);
        }

        /// <summary>Only a nonempty, unambiguous area with one paused plant type can skip candidate enumeration.</summary>
        public bool SkipHarvestArea(IPlantToGrowSettable grower)
        {
            if (!FarmingGate.Enabled(false) || FarmingMenuPreview.Active || !FarmingGate.Managed(grower)) return false;
            Zone_Growing zone = grower as Zone_Growing;
            Building_PlantGrower building = grower as Building_PlantGrower;
            if (zone != null ? zone.Map != map : building == null || !building.Spawned || building.Map != map) return false;
            HarvestArea area;
            if (!harvestAreas.TryGetValue(grower, out area))
            {
                area = new HarvestArea { Grower = grower };
                harvestAreas.Add(grower, area);
                if (zone != null)
                {
                    List<IntVec3> cells = zone.Cells;
                    for (int i = 0; i < cells.Count; i++) SubscribeHarvestCell(area, cells[i]);
                }
                else
                {
                    foreach (IntVec3 cell in building.OccupiedRect()) SubscribeHarvestCell(area, cell);
                }
            }
            if (area.UncertainCells != 0 || area.Plants.Count != 1) return false;
            // A recently replanted area can still contain the previous crop.
            foreach (KeyValuePair<ThingDef, int> pair in area.Plants) return IsPaused(pair.Key, false);
            return false;
        }

        private void SubscribeHarvestCell(HarvestArea area, IntVec3 position)
        {
            if (!position.InBounds(map))
            {
                area.UncertainCells++;
                return;
            }
            HarvestCell cell;
            if (!harvestCells.TryGetValue(position, out cell))
            {
                cell = new HarvestCell { Position = position };
                ReadHarvestCell(cell);
                harvestCells.Add(position, cell);
            }
            cell.Areas.Add(area);
            area.Cells.Add(cell);
            ApplyHarvestCell(area, cell, 1);
        }

        private void ReadHarvestCell(HarvestCell cell)
        {
            cell.Plants.Clear();
            cell.Growers.Clear();
            List<Thing> things = map.thingGrid.ThingsListAtFast(cell.Position);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Plant plant)
                {
                    if (HarvestEligibility.MayAutoHarvest(plant.def)) cell.Plants.Add(plant.def);
                }
                else if (things[i] is Building_PlantGrower grower) cell.Growers.Add(grower);
            }
        }

        /// <summary>Counts reaching zero must leave the dictionary because its size represents distinct present plant types.</summary>
        private static void ApplyHarvestCell(HarvestArea area, HarvestCell cell, int delta)
        {
            for (int i = 0; i < cell.Plants.Count; i++)
            {
                ThingDef plant = cell.Plants[i];
                int count;
                area.Plants.TryGetValue(plant, out count);
                count += delta;
                if (count == 0) area.Plants.Remove(plant);
                else area.Plants[plant] = count;
            }
            for (int i = 0; i < cell.Growers.Count; i++)
            {
                if (!ReferenceEquals(cell.Growers[i], area.Grower))
                {
                    area.UncertainCells += delta;
                    break;
                }
            }
        }

        internal void HarvestCellChanged(IntVec3 position)
        {
            HarvestCell cell;
            if (!harvestCells.TryGetValue(position, out cell)) return;
            for (int i = 0; i < cell.Areas.Count; i++) ApplyHarvestCell(cell.Areas[i], cell, -1);
            ReadHarvestCell(cell);
            for (int i = 0; i < cell.Areas.Count; i++) ApplyHarvestCell(cell.Areas[i], cell, 1);
        }

        /// <summary>Defer rebuilding until the next job search so dragging a zone edge does not rescan it per edit.</summary>
        internal void ForgetHarvestArea(IPlantToGrowSettable grower)
        {
            HarvestArea area;
            if (!harvestAreas.TryGetValue(grower, out area)) return;
            harvestAreas.Remove(grower);
            for (int i = 0; i < area.Cells.Count; i++)
            {
                HarvestCell cell = area.Cells[i];
                cell.Areas.Remove(area);
                if (cell.Areas.Count == 0) harvestCells.Remove(cell.Position);
            }
        }
    }

    /// <summary>Vanilla harvesting inherits this hook and calls it before yielding candidate cells.</summary>
    [HarmonyPatch(typeof(WorkGiver_Grower), "ExtraRequirements")]
    internal static class HarvestAreaRequirementsPatch
    {
        /// <summary>Derived work givers may define different harvest eligibility, so leave them on the per-plant path.</summary>
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(WorkGiver_Grower __instance, IPlantToGrowSettable settable, Pawn pawn, ref bool __result)
        {
            if (__result && __instance.GetType() == typeof(WorkGiver_GrowerHarvest) && MapComponent_ZonePolicies.For(settable)?.NoHarvest == true) { __result = false; return; }
            if (!__result || __instance.GetType() != typeof(WorkGiver_GrowerHarvest) || !FarmingGate.Enabled(false)
                || FarmingMenuPreview.Active) return;
            MapComponent_FarmingLimits component = MapComponent_FarmingLimits.For(pawn.Map);
            if (component != null && component.SkipHarvestArea(settable)) __result = false;
        }
    }

    /// <summary>Cell registration covers growth-area contents regardless of which job or mod spawned them.</summary>
    [HarmonyPatch]
    internal static class HarvestCellRegistrationPatch
    {
        /// <summary>Use the inner cell hooks so failed outer deregistration calls cannot invalidate unrelated cells.</summary>
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ThingGrid), "RegisterInCell");
            yield return AccessTools.Method(typeof(ThingGrid), "DeregisterInCell");
        }

        private static void Postfix(Thing t, IntVec3 c, Map ___map)
        {
            if (!(t is Plant) && !(t is Building_PlantGrower)) return;
            MapComponent_FarmingLimits component = MapComponent_FarmingLimits.For(___map);
            if (component == null) return;
            if (t is Building_PlantGrower grower) component.ForgetHarvestArea(grower);
            component.HarvestCellChanged(c);
        }
    }

    [HarmonyPatch]
    internal static class HarvestZoneShapePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Zone), nameof(Zone.AddCell));
            yield return AccessTools.Method(typeof(Zone), nameof(Zone.RemoveCell));
            yield return AccessTools.Method(typeof(Zone), nameof(Zone.Deregister));
        }

        private static void Postfix(Zone __instance)
        {
            if (__instance is Zone_Growing zone) MapComponent_FarmingLimits.For(zone.Map)?.ForgetHarvestArea(zone);
        }
    }
}



