using System;
using System.Collections.Generic;
using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>Unknown provenance is retained for legacy links and does not grant deletion rights.</summary>
    public enum ProductLinkSource { Unknown, Automatic, Manual }

    /// <summary>Thresholds count individual resource units for one crop/product pair.</summary>
    public sealed class CropRule : IExposable
    {
        public string PlantDefName;
        public string ProductDefName;
        public ProductLinkSource Source;
        public string StateId;

        /// <summary>A recreated manual link gets a new key so it cannot inherit the deleted link's pause latch.</summary>
        public string StateKey => FarmingSettings.Key(PlantDefName, ProductDefName)
            + (string.IsNullOrEmpty(StateId) ? "" : ":" + StateId);
        public bool IgnoreSowing = true;
        public bool IgnoreHarvest = true;
        public int Lower = 500;
        public int Upper = 1500;
        // Keep incomplete numeric input in the UI so only parsed thresholds enter the save.
        [NonSerialized] public string LowerBuffer;
        [NonSerialized] public string UpperBuffer;

        public void ExposeData()
        {
            Scribe_Values.Look(ref PlantDefName, "plantDefName");
            Scribe_Values.Look(ref ProductDefName, "productDefName");
            Scribe_Values.Look(ref Source, "source", ProductLinkSource.Unknown);
            Scribe_Values.Look(ref StateId, "stateId");
            // Read the legacy shared ignore flag as the default for each direction.
            bool legacyIgnore = true;
            if (Scribe.mode == LoadSaveMode.LoadingVars)
                Scribe_Values.Look(ref legacyIgnore, "ignore", true);
            Scribe_Values.Look(ref IgnoreSowing, "ignoreSowing", legacyIgnore, forceSave: true);
            Scribe_Values.Look(ref IgnoreHarvest, "ignoreHarvest", legacyIgnore, forceSave: true);
            Scribe_Values.Look(ref Lower, "lower", 500);
            Scribe_Values.Look(ref Upper, "upper", 1500);
        }
    }

    /// <summary>Global switches apply across saves. Rule thresholds live in the save or the new-game template.</summary>
    public sealed class FarmingSettings : ModSettings
    {
        public bool Enabled = true;
        public bool ControlSowing = true;
        public bool ControlHarvest;
        public bool HideSowingIcon;
        public bool HideHarvestIcon;
        // Keep the legacy migration source separate from both live rules and new-game defaults.
        public List<CropRule> LegacyRules = new List<CropRule>();
        public CropRuleSettings NewGameDefaults = new CropRuleSettings();
        public int Revision { get; private set; }
        public override void ExposeData()
        {
            Scribe_Values.Look(ref Enabled, "enabled", true);
            Scribe_Values.Look(ref ControlSowing, "controlSowing", true);
            Scribe_Values.Look(ref ControlHarvest, "controlHarvest", false);
            Scribe_Values.Look(ref HideSowingIcon, "hideSowingIcon", false);
            Scribe_Values.Look(ref HideHarvestIcon, "hideHarvestIcon", false);
            Scribe_Collections.Look(ref LegacyRules, "rules", LookMode.Deep);
            Scribe_Deep.Look(ref NewGameDefaults, "newGameDefaults");
            if (NewGameDefaults == null) NewGameDefaults = new CropRuleSettings();
            if (LegacyRules == null) LegacyRules = new List<CropRule>();
        }
        public static string Key(string plant, string product) => CropRuleSettings.Key(plant, product);
        public void Changed() { unchecked { Revision++; } }
    }
}
