using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace StopFarmingItsEnough
{
    internal sealed class Command_CropRules : Command_Action
    {
        /// <summary>The action is shared by all selected growers because the rule window applies to the entire save.</summary>
        public Command_CropRules()
        {
            defaultLabel = "SFIE_RulesTitle".Translate();
            defaultDesc = "SFIE_RulesLocation".Translate();
            icon = ContentFinder<Texture2D>.Get("UI/Designators/Harvest");
            action = Open;
        }

        private static void Open()
        {
            if (Current.Game != null && !Find.WindowStack.IsOpen<Window_CropRules>())
                Find.WindowStack.Add(new Window_CropRules());
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            GizmoResult result = base.GizmoOnGUI(topLeft, maxWidth, parms);
            GameFont font = Text.Font;
            TextAnchor anchor = Text.Anchor;
            Color color = GUI.color;
            Text.Font = GameFont.Medium; Text.Anchor = TextAnchor.MiddleCenter;
            float width = parms.shrunk ? 36f : GetWidth(maxWidth);
            Rect question = new Rect(topLeft.x + width - 27f, topLeft.y + 3f, 24f, 28f);
            GUI.color = Color.black;
            Widgets.Label(new Rect(question.x + 1f, question.y + 1f, question.width, question.height), "?");
            GUI.color = Color.white; Widgets.Label(question, "?");
            Text.Font = font; Text.Anchor = anchor; GUI.color = color;
            return result;
        }
    }

    [HarmonyPatch]
    internal static class CropRulesGizmoPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            var methods = new HashSet<System.Reflection.MethodBase> { AccessTools.Method(typeof(Zone_Growing), "GetGizmos"), AccessTools.Method(typeof(Building_PlantGrower), "GetGizmos") };
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
                if (def.thingClass != null && typeof(Building).IsAssignableFrom(def.thingClass)
                    && typeof(IPlantToGrowSettable).IsAssignableFrom(def.thingClass))
                {
                    var method = AccessTools.Method(def.thingClass, "GetGizmos");
                    if (method != null && !method.IsAbstract) methods.Add(method);
                }
            foreach (var method in methods) yield return method;
        }
        private static void Postfix(object __instance, ref IEnumerable<Gizmo> __result)
        {
            var grower = __instance as IPlantToGrowSettable;
            if (FarmingGate.Managed(grower)) __result = Append(__result, grower);
        }
        private static IEnumerable<Gizmo> Append(IEnumerable<Gizmo> original, IPlantToGrowSettable zone)
        {
            // A derived GetGizmos implementation can also enumerate the patched base method.
            bool alreadyAdded = false;
            foreach (Gizmo gizmo in original) { if (gizmo is Command_CropRules) alreadyAdded = true; yield return gizmo; }
            if (alreadyAdded) yield break;
            yield return new Command_CropRules();
            if (zone != null) foreach (Gizmo command in ZonePolicyIcons.Commands(zone)) yield return command;
        }
    }
}
