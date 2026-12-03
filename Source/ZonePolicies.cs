using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace StopFarmingItsEnough
{
    /// <summary>Each facility or zone owns its manual policy, independent of the inventory switches.</summary>
    public sealed class ZonePolicy : IExposable
    {
        public bool NoSow, NoHarvest, MatureOnly;
        /// <summary>Old saves omit these values and default to all switches off.</summary>
        public void ExposeData()
        {
            Scribe_Values.Look(ref NoSow, "noSow");
            Scribe_Values.Look(ref NoHarvest, "noHarvest");
            Scribe_Values.Look(ref MatureOnly, "matureOnly");
        }
    }
    /// <summary>Only zones use the map's reference dictionary. Buildings carry their policy in their own component.</summary>
    public sealed class MapComponent_ZonePolicies : MapComponent
    {
        private static readonly ConditionalWeakTable<Map, MapComponent_ZonePolicies> cache = new ConditionalWeakTable<Map, MapComponent_ZonePolicies>();
        private Dictionary<Zone_Growing, ZonePolicy> policies = new Dictionary<Zone_Growing, ZonePolicy>();
        private List<Zone_Growing> keys;
        private List<ZonePolicy> values;
        public MapComponent_ZonePolicies(Map map) : base(map) { cache.Remove(map); cache.Add(map, this); }
        /// <summary>Ordinary work checks leave absent policies unallocated. The gizmo path can create one.</summary>
        public static ZonePolicy For(Zone_Growing zone, bool create = false)
        {
            MapComponent_ZonePolicies component;
            if (zone?.Map == null || !cache.TryGetValue(zone.Map, out component)) return null;
            ZonePolicy policy;
            if (!component.policies.TryGetValue(zone, out policy) && create)
                component.policies.Add(zone, policy = new ZonePolicy());
            return policy;
        }
        /// <summary>A building's settings travel with it across maps.</summary>
        public static ZonePolicy For(IPlantToGrowSettable grower, bool create = false)
        {
            if (grower is Zone_Growing zone) return For(zone, create);
            var thing = grower as ThingWithComps;
            return FarmingGate.Managed(grower) ? thing?.GetComp<CompGrowerPolicies>()?.Policy : null;
        }
        public static ZonePolicy At(Map map, IntVec3 cell) => For(GrowerAt(map, cell));

        /// <summary>Some mod buildings are absent from the edifice grid. Inspect only the target cell before falling back to its zone.</summary>
        internal static IPlantToGrowSettable GrowerAt(Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map)) return null;
            var grower = cell.GetPlantToGrowSettable(map);
            if (grower is Building) return grower;
            foreach (Thing thing in cell.GetThingList(map))
                if (thing is Building && thing is IPlantToGrowSettable building) return building;
            return grower;
        }
        /// <summary>Key saved policies by zone reference so renaming or replanting keeps the policy.</summary>
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref policies, "sfieZonePolicies", LookMode.Reference, LookMode.Deep, ref keys, ref values);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && policies == null) policies = new Dictionary<Zone_Growing, ZonePolicy>();
        }
        public static void Forget(Zone_Growing zone)
        {
            MapComponent_ZonePolicies component;
            if (zone?.Map != null && cache.TryGetValue(zone.Map, out component)) component.policies.Remove(zone);
        }
        /// <summary>Use the first zone cell as an anchor so optional marker drawing does not need a centroid scan.</summary>
        public override void MapComponentOnGUI()
        {
            if (map != Find.CurrentMap || !RimWorld.Planet.WorldRendererUtility.DrawingMap || !ZonePolicyIcons.HasOverlays) return;
            foreach (var pair in policies)
            {
                Zone_Growing zone = pair.Key;
                if (zone == null || zone.Map != map || zone.Cells.Count == 0) continue;
                IntVec3 cell = zone.Cells[0];
                if (!Find.CameraDriver.CurrentViewRect.Contains(cell) || cell.Fogged(map)) continue;
                DrawPolicy(cell, pair.Value);
            }
            foreach (Building building in map.listerBuildings.allBuildingsColonist)
            {
                if (!building.Spawned || !(building is IPlantToGrowSettable grower)) continue;
                var policy = For(grower);
                IntVec3 cell = building.Position;
                if (policy != null && Find.CameraDriver.CurrentViewRect.Contains(cell) && !cell.Fogged(map)) DrawPolicy(cell, policy);
            }
        }
        private static void DrawPolicy(IntVec3 cell, ZonePolicy policy)
        {
            Vector2 position = GenMapUI.LabelDrawPosFor(cell);
            position.y += 34f;
            int slot = 0;
            for (int i = 0; i < 3; i++)
                if (ZonePolicyIcons.Active(policy, i) && ZonePolicyIcons.Overlays[i] != null)
                    GUI.DrawTexture(new Rect(position.x + slot++ * 32f, position.y, 28f, 28f), ZonePolicyIcons.Overlays[i]);
        }
    }
    /// <summary>Missing custom button textures fall back to the vanilla check and cross. Missing overlays are hidden.</summary>
    [StaticConstructorOnStartup]
    internal static class ZonePolicyIcons
    {
        internal static readonly string[] Names = { "NoSow", "NoHarvest", "MatureOnly" };
        internal static readonly Texture2D[] Buttons = new Texture2D[3], Overlays = new Texture2D[3];
        internal static bool HasOverlays;
        static ZonePolicyIcons()
        {
            for (int i = 0; i < 3; i++)
            {
                Buttons[i] = ContentFinder<Texture2D>.Get("UI/ZonePolicies/Buttons/" + Names[i], false);
                Overlays[i] = ContentFinder<Texture2D>.Get("UI/ZonePolicies/Overlays/" + Names[i], false);
                HasOverlays |= Overlays[i] != null;
            }
        }
        internal static bool Active(ZonePolicy p, int index) => index == 0 ? p.NoSow : index == 1 ? p.NoHarvest : p.MatureOnly;
        internal static IEnumerable<Gizmo> Commands(IPlantToGrowSettable zone)
        {
            var p = MapComponent_ZonePolicies.For(zone, true);
            if (p == null) yield break;
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                yield return new Command_Toggle {
                    defaultLabel = ("SFIE_Zone" + Names[i]).Translate(),
                    defaultDesc = ("SFIE_Zone" + Names[i] + "Tip").Translate(),
                    icon = Buttons[i] ?? (Active(p, i) ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex),
                    isActive = () => Active(p, index),
                    toggleAction = () => { if (index == 0) p.NoSow = !p.NoSow; else if (index == 1) p.NoHarvest = !p.NoHarvest; else p.MatureOnly = !p.MatureOnly; }
                };
            }
        }
    }
    /// <summary>Sowability is the weed proxy. Exotic grasses that can be sown are treated as crops.</summary>
    public static class ZonePolicyGate
    {
        /// <summary>Allow blight cleanup regardless of growth. Full maturity is represented by a growth fraction of 1.</summary>
        public static bool BlockCut(Plant plant)
        {
            if (plant == null || !plant.Spawned) return false;
            var policy = MapComponent_ZonePolicies.At(plant.Map, plant.Position);
            return policy != null && policy.MatureOnly && !plant.Blighted && plant.def.plant.Sowable && plant.Growth < 1f;
        }
        /// <summary>Recognize the standard CutPlant job by its definition name.</summary>
        public static bool IsCut(Job job) => job != null && job.def != null && job.def.defName == "CutPlant";
        public static JobCondition End(JobDriver driver)
        {
            Plant plant = driver.job?.targetA.Thing as Plant;
            return IsCut(driver.job) && BlockCut(plant) ? JobCondition.Incompletable : JobCondition.Ongoing;
        }
    }
    [HarmonyPatch(typeof(Zone), "Deregister")]
    internal static class ZonePolicyDeletePatch
    {
        // Remove the saved reference while the zone still has a map.
        private static void Prefix(Zone __instance) { if (__instance is Zone_Growing zone) MapComponent_ZonePolicies.Forget(zone); }
    }
}
