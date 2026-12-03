using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
namespace StopFarmingItsEnough
{
    /// <summary>Render only visible rows so large crop catalogs do not draw every field per frame.</summary>
    public sealed class Window_CropRules : Window
    {
        private readonly List<CropEntry> filtered = new List<CropEntry>();
        private Vector2 scroll;
        private string search = "";
        private string previousSearch;
        private const float RowHeight = 80f;
        private int catalogRevision = -1;

        private readonly Game owner;
        public override Vector2 InitialSize => new Vector2(1120f, 760f);
        /// <summary>Bind the window to the game that opened it so a save switch cannot redirect edits.</summary>
        public Window_CropRules()
        {
            owner = Current.Game; CropCatalog.EnsureCurrentGame();
            doCloseX = true; doCloseButton = true; absorbInputAroundWindow = true; forcePause = true;
        }
        public override void DoWindowContents(Rect inRect)
        {
            if (owner != Current.Game) { Close(); return; }
            GameFont oldFont = Text.Font; Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 40f, 34f), "SFIE_RulesTitle".Translate());
            Text.Font = GameFont.Small;
            float y = inRect.y + 40f;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 54f), "SFIE_SaveRulesHint".Translate());
            y += 60f; inRect.height -= 48f;
            Widgets.Label(new Rect(inRect.x, y, 85f, 28f), "SFIE_Search".Translate());
            search = Widgets.TextField(new Rect(inRect.x + 85f, y, inRect.width - 85f, 28f), search);
            y += 34f;
            if (!CropCatalog.Ready)
            {
                Widgets.Label(new Rect(inRect.x, y, inRect.width, 48f), "SFIE_Loading".Translate());
                Text.Font = oldFont;
                return;
            }
            if (previousSearch != search || catalogRevision != CropCatalog.Revision) Refilter();
            float width = inRect.width - 20f;
            DrawHeader(new Rect(inRect.x, y, width, 28f));
            y += 30f;
            Rect outer = new Rect(inRect.x, y, inRect.width, Mathf.Max(40f, inRect.yMax - y));
            Rect view = new Rect(0f, 0f, width, filtered.Count * RowHeight);
            Widgets.BeginScrollView(outer, ref scroll, view);
            int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / RowHeight));
            int last = Mathf.Min(filtered.Count, Mathf.CeilToInt((scroll.y + outer.height) / RowHeight) + 1);
            for (int i = first; i < last; i++) DrawRow(new Rect(0f, i * RowHeight, width, RowHeight), filtered[i], i);
            Widgets.EndScrollView();
            Text.Font = oldFont;
        }

        /// <summary>Keep the filtered list until either the search text or the catalog changes.</summary>
        private void Refilter()
        {
            filtered.Clear();
            foreach (CropEntry entry in CropCatalog.Entries)
            {
                if (Matches(entry.Plant.label) || Matches(entry.Plant.defName)
                    || (entry.Product != null && (Matches(entry.Product.label) || Matches(entry.Product.defName))))
                    filtered.Add(entry);
            }
            previousSearch = search;
            catalogRevision = CropCatalog.Revision;
            scroll = Vector2.zero;
        }

        private bool Matches(string text)
        {
            return string.IsNullOrEmpty(search) || (text != null && text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        /// <summary>Thresholds count individual items, not stacks or nutrition.</summary>
        internal static void DrawHeader(Rect rect)
        {
            Widgets.Label(new Rect(rect.x, rect.y, rect.width * .26f, rect.height), "SFIE_Crop".Translate());
            Widgets.Label(new Rect(rect.x + rect.width * .27f, rect.y, rect.width * .27f, rect.height), "SFIE_Products".Translate());
            Widgets.Label(new Rect(rect.x + rect.width * .55f, rect.y, rect.width * .12f, rect.height), "SFIE_Ignore".Translate());
            Widgets.Label(new Rect(rect.x + rect.width * .77f, rect.y, rect.width * .105f, rect.height), "SFIE_Lower".Translate());
            Widgets.Label(new Rect(rect.x + rect.width * .885f, rect.y, rect.width * .105f, rect.height), "SFIE_Upper".Translate());
        }

        /// <summary>A template row reports edits to its owner. Only live rows can add or remove product links.</summary>
        internal static void DrawRow(Rect rect, CropEntry entry, int index, CropRuleSettings target = null)
        {
            if (index % 2 == 0) Widgets.DrawLightHighlight(rect);
            DrawDefRow(new Rect(rect.x + 4f, rect.y + 3f, rect.width * .27f - 34f, 36f), entry.Plant);
            Rect add = new Rect(rect.x + rect.width * .27f - 27f, rect.y + 7f, 23f, 24f);
            if (target == null && Widgets.ButtonText(add, "+")) Find.WindowStack.Add(new Window_AddHarvestProduct(entry.Plant));
            TooltipHandler.TipRegion(add, "SFIE_AddProduct".Translate());
            bool removable = target == null && CropCatalog.CanRemoveManual(entry);
            if (removable)
            {
                Rect remove = new Rect(rect.x + rect.width * .55f - 27f, rect.y + 7f, 23f, 24f);
                TooltipHandler.TipRegion(remove, "SFIE_RemoveManualProduct".Translate());
                if (Widgets.ButtonText(remove, "−") && CropCatalog.RemoveManualProduct(entry)) return;
            }
            if (entry.Product != null)
                DrawDefRow(new Rect(rect.x + rect.width * .27f, rect.y + 3f, rect.width * .28f - (removable ? 34f : 8f), 36f), entry.Product);
            if (!entry.Supported)
            {
                Widgets.Label(new Rect(rect.x + rect.width * .55f, rect.y + 3f, rect.width * .45f, 50f),
                    (entry.Product == null ? "SFIE_NoProduct" : "SFIE_Uncounted").Translate());
                return;
            }
            CropRule rule = entry.Rule;
            bool ignoredSowing = rule.IgnoreSowing, ignoredHarvest = rule.IgnoreHarvest;
            int lower = rule.Lower, upper = rule.Upper;
            DrawIgnoreToggle(new Rect(rect.x + rect.width * .55f, rect.y + 3f, rect.width * .21f, 28f),
                "SFIE_IgnoreSowing", ref rule.IgnoreSowing);
            DrawIgnoreToggle(new Rect(rect.x + rect.width * .55f, rect.y + 31f, rect.width * .21f, 28f),
                "SFIE_IgnoreHarvest", ref rule.IgnoreHarvest);
            Widgets.TextFieldNumeric(new Rect(rect.x + rect.width * .77f, rect.y + 3f, rect.width * .105f, 28f),
                ref rule.Lower, ref rule.LowerBuffer, 0f, int.MaxValue);
            Widgets.TextFieldNumeric(new Rect(rect.x + rect.width * .885f, rect.y + 3f, rect.width * .105f, 28f),
                ref rule.Upper, ref rule.UpperBuffer, 0f, int.MaxValue);
            if (ignoredSowing != rule.IgnoreSowing || ignoredHarvest != rule.IgnoreHarvest || lower != rule.Lower || upper != rule.Upper) (target ?? CropCatalog.Settings).Changed();
            if (!Hysteresis.Valid(rule.Lower, rule.Upper) || rule.Lower == 0)
            {
                GameFont old = Text.Font;
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(rect.x + rect.width * .55f, rect.y + 58f, rect.width * .45f, 22f),
                    (Hysteresis.Valid(rule.Lower, rule.Upper) ? "SFIE_ZeroLower" : "SFIE_InvalidThreshold").Translate());
                Text.Font = old;
            }
        }
        private static void DrawIgnoreToggle(Rect rect, string key, ref bool value)
        {
            string label = key.Translate();
            rect.width = Text.CalcSize(label).x + 6f + 24f;
            Widgets.CheckboxLabeled(rect, label, ref value);
            TooltipHandler.TipRegion(rect, (key + "Tip").Translate());
        }
        private static void DrawDefRow(Rect rect, ThingDef def)
        {
            Widgets.DefIcon(new Rect(rect.x, rect.y + 2f, 32f, 32f), def, drawPlaceholder: true);
            string label = def.LabelCap.ToString();
            Widgets.Label(new Rect(rect.x + 40f, rect.y + 6f, rect.width - 40f, 26f), label.Truncate(rect.width - 40f));
            TooltipHandler.TipRegion(rect, label + "\n" + def.defName + "\n" + "SFIE_IndependentRule".Translate());
        }
    }
}
