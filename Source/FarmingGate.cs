using RimWorld;
using Verse;
using Verse.AI;

namespace StopFarmingItsEnough
{
    public static class FarmingGate
    {
        public static bool Enabled(bool sowing)
        {
            FarmingSettings settings = FarmingMod.Settings;
            return settings != null && settings.Enabled && (sowing ? settings.ControlSowing : settings.ControlHarvest);
        }

        /// <summary>Scope covers growing zones and player-owned buildings that implement the planting interface.</summary>
        public static bool Managed(IPlantToGrowSettable grower)
        {
            if (grower is Zone_Growing) return true;
            Building building = grower as Building;
            return building != null && building.Faction == Faction.OfPlayer;
        }

        /// <summary>Callers must establish target ownership before checking the map's stock state.</summary>
        public static bool Paused(Map map, ThingDef plant, bool sowing)
        {
            // Let vanilla construct the option in preview mode. The menu patch disables it before display.
            if (!Enabled(sowing) || FarmingMenuPreview.Active) return false;
            MapComponent_FarmingLimits component = MapComponent_FarmingLimits.For(map);
            return component != null && component.IsPaused(plant, sowing);
        }

        /// <summary>Evaluate the facility's selected crop without changing its native sowing settings.</summary>
        public static bool BlockSowing(Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map)) return false;
            if (MapComponent_ZonePolicies.At(map, cell)?.NoSow == true) return true;
            if (!Enabled(true)) return false;
            IPlantToGrowSettable grower = cell.GetPlantToGrowSettable(map);
            return Managed(grower) && Paused(map, grower.GetPlantDefToGrow(), true);
        }

        /// <summary>A crop left behind after replanting still uses its own product thresholds.</summary>
        public static bool BlockHarvest(Plant plant)
        {
            if (plant == null || !plant.Spawned) return false;
            if (MapComponent_ZonePolicies.At(plant.Map, plant.Position)?.NoHarvest == true) return true;
            if (!Enabled(false)) return false;
            return Paused(plant.Map, plant.def, false) && Managed(plant.Position.GetPlantToGrowSettable(plant.Map));
        }

        /// <summary>Harvest jobs are distinct from cutting jobs used for blight cleanup.</summary>
        public static bool IsHarvestJob(Job job)
        {
            return job != null && (job.def == JobDefOf.Harvest || job.def == JobDefOf.HarvestDesignated);
        }

        /// <summary>Canceling an active sow uses vanilla cleanup for the unfinished seedling.</summary>
        public static JobCondition SowEndCondition(JobDriver driver)
        {
            if (driver.pawn.Map == null || driver.job == null) return JobCondition.Ongoing;
            IntVec3 cell = driver.job.targetA.Cell;
            if (!cell.InBounds(driver.pawn.Map)) return JobCondition.Ongoing;
            if (MapComponent_ZonePolicies.At(driver.pawn.Map, cell)?.NoSow == true) return JobCondition.Incompletable;
            IPlantToGrowSettable grower = cell.GetPlantToGrowSettable(driver.pawn.Map);
            // Use the job crop because the facility may have been replanted while the pawn was walking.
            return Managed(grower) && Paused(driver.pawn.Map, driver.job.plantDefToSow, true)
                ? JobCondition.Incompletable : JobCondition.Ongoing;
        }

        /// <summary>Queued harvest targets are rechecked as each becomes active.</summary>
        public static JobCondition HarvestEndCondition(JobDriver driver)
        {
            return IsHarvestJob(driver.job) && BlockHarvest(driver.job.targetA.Thing as Plant)
                ? JobCondition.Incompletable : JobCondition.Ongoing;
        }

        public static string InspectStatus(Map map, ThingDef plant)
        {
            MapComponent_FarmingLimits component = MapComponent_FarmingLimits.For(map);
            if (component == null) return null;
            bool sow = Enabled(true) && component.IsPaused(plant, true),
                harvest = Enabled(false) && component.IsPaused(plant, false);
            if (!sow && !harvest) return null;
            return (sow && harvest ? "SFIE_PausedBoth" : sow ? "SFIE_PausedSowing" : "SFIE_PausedHarvest").Translate(plant.LabelCap);
        }
    }
}


