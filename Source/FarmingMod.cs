using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace StopFarmingItsEnough
{
    public sealed class FarmingMod : Mod
    {
        public const string ModTitle = "Stop farming, it's enough!";
        public const string HarmonyId = "GentleCode.StopFarmingItsEnough";
        public static FarmingSettings Settings;
        private readonly NewGameDefaultsEditor defaultsEditor = new NewGameDefaultsEditor();
        /// <summary>Defer patch installation until mod definitions and optional assemblies are available.</summary>
        public FarmingMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<FarmingSettings>();
            LongEventHandler.ExecuteWhenFinished(Initialize);
        }

        private static void Initialize()
        {
            CompGrowerPolicies.InstallDefinitions();
            var harmony = new Harmony(HarmonyId);
            harmony.PatchAll(typeof(FarmingMod).Assembly);
            OptionalCompatibility.Install(harmony);
            Log.Message("[Stop farming, it's enough!] Initialized; crop/product rules will be bound to each game save.");
        }

        public override string SettingsCategory()
        {
            return ModTitle;
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            GameFont oldFont = Text.Font;
            Text.Font = GameFont.Small;
            float y = inRect.y;
            DrawToggle(inRect, ref y, "SFIE_Enabled", ref Settings.Enabled);
            DrawToggle(inRect, ref y, "SFIE_ControlSowing", ref Settings.ControlSowing);
            DrawToggle(inRect, ref y, "SFIE_ControlHarvest", ref Settings.ControlHarvest);
            float toggleY = y;
            DrawToggle(new Rect(inRect.x, y, inRect.width * .49f, 28f), ref toggleY,
                "SFIE_HideSowingIcon", ref Settings.HideSowingIcon);
            DrawToggle(new Rect(inRect.x + inRect.width * .51f, y, inRect.width * .49f, 28f), ref y,
                "SFIE_HideHarvestIcon", ref Settings.HideHarvestIcon);
            string explanation = "SFIE_Explanation".Translate();
            float explanationHeight = Mathf.Max(54f, Text.CalcHeight(explanation, inRect.width));
            Widgets.Label(new Rect(inRect.x, y, inRect.width, explanationHeight), explanation);
            y += explanationHeight + 4f;
            defaultsEditor.Draw(new Rect(inRect.x, y, inRect.width, Mathf.Max(40f, inRect.yMax - y)));
            Text.Font = oldFont;
        }

        private static void DrawToggle(Rect area, ref float y, string key, ref bool value)
        {
            bool before = value;
            Rect row = new Rect(area.x, y, area.width, 28f);
            Widgets.CheckboxLabeled(row, key.Translate(), ref value);
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            if (before != value) Settings.Changed();
            y += 30f;
        }

    }
}
