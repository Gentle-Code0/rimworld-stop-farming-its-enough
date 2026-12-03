using UnityEngine;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>Use vanilla textures at runtime so the mod does not need copies of the game's assets.</summary>
    [StaticConstructorOnStartup]
    internal static class PauseIcons
    {
        private static readonly Texture2D sow = ContentFinder<Texture2D>.Get("UI/Designators/ZoneCreate_Growing");
        private static readonly Texture2D harvest = ContentFinder<Texture2D>.Get("UI/Designators/Harvest");
        private static readonly Texture2D cross = ContentFinder<Texture2D>.Get("UI/Designators/Cancel");
        internal const float Size = 28f;
        internal const float Gap = 4f;

        /// <summary>Slot sizes are in UI pixels so map zoom does not change the gap.</summary>
        internal static Rect Slot(Vector2 center, int slot, int count)
        {
            float total = count * Size + (count - 1) * Gap;
            return new Rect(center.x - total / 2f + slot * (Size + Gap), center.y - Size / 2f, Size, Size);
        }

        internal static void Draw(Rect rect, bool sowing)
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.70f);
            GUI.DrawTexture(rect.ContractedBy(2f), sowing ? sow : harvest, ScaleMode.ScaleToFit);
            GUI.DrawTexture(new Rect(rect.xMax - 15f, rect.yMax - 15f, 15f, 15f), cross, ScaleMode.ScaleToFit);
            GUI.color = oldColor;
            // Translate the tooltip only on hover to avoid allocating text for every visible marker.
            if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect,
                (sowing ? "SFIE_MenuPausedSowing" : "SFIE_MenuPausedHarvest").Translate());
        }
    }
}



