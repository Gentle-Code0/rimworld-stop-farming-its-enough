using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace StopFarmingItsEnough
{
    public sealed partial class MapComponent_FarmingLimits
    {
        private readonly List<OverlayMarker> markers = new List<OverlayMarker>();
        private Dictionary<Zone_Growing, OverlayMarker> zoneMarkers = new Dictionary<Zone_Growing, OverlayMarker>();
        private Dictionary<Zone_Growing, OverlayMarker> spareZoneMarkers = new Dictionary<Zone_Growing, OverlayMarker>();
        private bool overlayDirty = true;
        private int overlayTick = -CheckInterval;
        private int zoneCount = -1, buildingCount = -1;

        /// <summary>Remember the zone anchor so rendering does not recalculate it from every cell.</summary>
        private sealed class OverlayMarker
        {
            internal Zone_Growing Zone;
            internal Building_PlantGrower Building;
            internal IntVec3 Anchor;
            internal int CellCount = -1;
        }

        /// <summary>Cell edits invalidate the anchor even if the zone's final size is unchanged.</summary>
        internal void InvalidateOverlay(Zone_Growing zone)
        {
            OverlayMarker marker;
            if (zoneMarkers.TryGetValue(zone, out marker)) marker.CellCount = -1;
            overlayDirty = true;
        }

        public override void MapComponentOnGUI()
        {
            if (map != Find.CurrentMap || !WorldRendererUtility.DrawingMap
                || (!FarmingGate.Enabled(true) && !FarmingGate.Enabled(false))) return;
            int tick = Find.TickManager.TicksGame;
            // The periodic refresh catches replacements that leave the building count unchanged.
            if (overlayDirty || zoneCount != map.zoneManager.AllZones.Count
                || buildingCount != map.listerBuildings.allBuildingsColonist.Count || tick - overlayTick >= CheckInterval)
                RefreshMarkers(tick);
            CellRect view = Find.CameraDriver.CurrentViewRect;
            for (int i = 0; i < markers.Count; i++)
            {
                OverlayMarker marker = markers[i];
                Building_PlantGrower building = marker.Building;
                if (building != null && (!building.Spawned || building.Map != map || !FarmingGate.Managed(building))) continue;
                IntVec3 anchor = building != null ? building.Position : marker.Anchor;
                if (!anchor.InBounds(map) || !view.Contains(anchor) || anchor.Fogged(map)) continue;
                ThingDef sowPlant = building != null ? building.GetPlantDefToGrow() : marker.Zone.GetPlantDefToGrow();
                ThingDef harvestPlant = building != null ? OptionalCompatibility.HarvestPlantFor(building) : sowPlant;
                bool pausedSow = !FarmingMod.Settings.HideSowingIcon && FarmingGate.Enabled(true) && IsPaused(sowPlant, true);
                bool pausedHarvest = !FarmingMod.Settings.HideHarvestIcon && FarmingGate.Enabled(false) && IsPaused(harvestPlant, false);
                if (!pausedSow && !pausedHarvest) continue;
                Vector2 position = building != null ? GenMapUI.LabelDrawPosFor(building, 0f) : GenMapUI.LabelDrawPosFor(anchor);
                int count = pausedSow && pausedHarvest ? 2 : 1;
                if (pausedSow) PauseIcons.Draw(PauseIcons.Slot(position, 0, count), true);
                if (pausedHarvest) PauseIcons.Draw(PauseIcons.Slot(position, pausedSow ? 1 : 0, count), false);
            }
        }

        private void RefreshMarkers(int tick)
        {
            markers.Clear();
            spareZoneMarkers.Clear();
            List<Zone> zones = map.zoneManager.AllZones;
            for (int i = 0; i < zones.Count; i++)
            {
                Zone_Growing zone = zones[i] as Zone_Growing;
                if (zone == null || zone.Cells.Count == 0) continue;
                OverlayMarker marker;
                if (!zoneMarkers.TryGetValue(zone, out marker)) marker = new OverlayMarker { Zone = zone };
                if (marker.CellCount != zone.Cells.Count) UpdateAnchor(marker);
                spareZoneMarkers.Add(zone, marker);
                markers.Add(marker);
            }
            var previous = zoneMarkers;
            zoneMarkers = spareZoneMarkers;
            spareZoneMarkers = previous;
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
                if (buildings[i] is Building_PlantGrower grower) markers.Add(new OverlayMarker { Building = grower });
            zoneCount = zones.Count;
            buildingCount = buildings.Count;
            overlayTick = tick;
            overlayDirty = false;
        }

        /// <summary>Choose an actual cell near the centroid so a concave zone's marker stays inside it.</summary>
        private static void UpdateAnchor(OverlayMarker marker)
        {
            List<IntVec3> cells = marker.Zone.Cells;
            double x = 0, z = 0;
            for (int i = 0; i < cells.Count; i++) { x += cells[i].x; z += cells[i].z; }
            x /= cells.Count;
            z /= cells.Count;
            double best = double.MaxValue;
            for (int i = 0; i < cells.Count; i++)
            {
                double dx = cells[i].x - x, dz = cells[i].z - z;
                double distance = dx * dx + dz * dz;
                if (distance < best) { best = distance; marker.Anchor = cells[i]; }
            }
            marker.CellCount = cells.Count;
        }
    }

    [HarmonyPatch]
    internal static class GrowingZoneShapePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Zone), nameof(Zone.AddCell));
            yield return AccessTools.Method(typeof(Zone), nameof(Zone.RemoveCell));
        }

        private static void Postfix(Zone __instance)
        {
            if (__instance is Zone_Growing zone) MapComponent_FarmingLimits.For(zone.Map)?.InvalidateOverlay(zone);
        }
    }
}



