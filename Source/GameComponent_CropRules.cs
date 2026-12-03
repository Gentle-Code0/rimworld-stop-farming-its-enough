using Verse;

namespace StopFarmingItsEnough
{
    /// <summary>Maps in a save share rules but keep separate inventory pause latches.</summary>
    public sealed class GameComponent_CropRules : GameComponent
    {
        public CropRuleSettings Settings = new CropRuleSettings();
        private bool hasSavedRules;

        public GameComponent_CropRules(Game game) { }

        /// <summary>A missing cropRules node identifies a save that still needs legacy migration.</summary>
        public override void ExposeData()
        {
            Scribe_Deep.Look(ref Settings, "cropRules");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                hasSavedRules = Settings != null;
                if (Settings == null) Settings = new CropRuleSettings();
            }
        }

        /// <summary>Copy legacy values so editing the loaded save cannot mutate the migration source.</summary>
        public override void LoadedGame()
        {
            if (!hasSavedRules)
            {
                Settings = new CropRuleSettings();
                if (FarmingMod.Settings?.LegacyRules != null)
                    foreach (CropRule old in FarmingMod.Settings.LegacyRules)
                    {
                        if (old == null) continue;
                        Settings.Rules.Add(new CropRule {
                            PlantDefName = old.PlantDefName, ProductDefName = old.ProductDefName,
                            Source = old.Source, StateId = old.StateId, Lower = old.Lower, Upper = old.Upper,
                            IgnoreSowing = old.IgnoreSowing, IgnoreHarvest = old.IgnoreHarvest
                        });
                    }
            }
            BindRules();
        }

        /// <summary>Apply the global defaults only when starting a new game.</summary>
        public override void StartedNewGame()
        {
            if (!hasSavedRules) Settings = FarmingMod.Settings.NewGameDefaults.CopyForNewGame();
            BindRules();
        }

        /// <summary>Rebind maps after the final rules are available while retaining their saved pause latches.</summary>
        private void BindRules()
        {
            hasSavedRules = true;
            Settings.Reindex();
            CropCatalog.EnsureCurrentGame(true);
            foreach (Map map in Current.Game.Maps) MapComponent_FarmingLimits.For(map)?.FinalizeInit();
        }
    }
}
