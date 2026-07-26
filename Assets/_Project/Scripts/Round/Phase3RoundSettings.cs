namespace AngleZero.Round
{
    /// <summary>
    /// Phase 3 §20.5's single source of truth for every round-related duration. Step 3-3 only
    /// drives <see cref="CountdownDuration"/> and <see cref="ActiveRoundDuration"/> for real
    /// (Countdown and the normal round timer); the remaining four are recorded here now so a
    /// single definition already exists for Step 3-4/3-5/3-9 to consume later, but nothing in
    /// this step reads or acts on them.
    /// </summary>
    public sealed class Phase3RoundSettings
    {
        public float CountdownDuration { get; }
        public float ActiveRoundDuration { get; }
        public float PlantDuration { get; }
        public float BombDuration { get; }
        public float DefuseDuration { get; }
        public float ResultDuration { get; }

        /// <summary>Phase 3 Step 3-5 (spec §20.9's initial value, 1.5m): the single source for how
        /// close a defuser must be to the Bomb. Recorded here -- not re-hardcoded on
        /// BombDefuser/Phase3DefuseCoordinator -- for the same single-settings-source reason
        /// BombDuration/DefuseDuration already live here instead of on Bomb/BombDefuser.</summary>
        public float DefuseRange { get; }

        public Phase3RoundSettings(
            float countdownDuration,
            float activeRoundDuration,
            float plantDuration,
            float bombDuration,
            float defuseDuration,
            float resultDuration,
            float defuseRange)
        {
            CountdownDuration = countdownDuration;
            ActiveRoundDuration = activeRoundDuration;
            PlantDuration = plantDuration;
            BombDuration = bombDuration;
            DefuseDuration = defuseDuration;
            ResultDuration = resultDuration;
            DefuseRange = defuseRange;
        }
    }

    /// <summary>Code-backed catalog, matching the existing MapLayoutCatalog/Phase3RosterCatalog
    /// convention: Runtime owns the data, no Editor/asset dependency required to read it.</summary>
    public static class Phase3RoundSettingsCatalog
    {
        public static Phase3RoundSettings Default { get; } = new Phase3RoundSettings(
            countdownDuration: 3f,
            activeRoundDuration: 150f,
            plantDuration: 3f,
            bombDuration: 35f,
            defuseDuration: 5f,
            resultDuration: 3f,
            defuseRange: 1.5f);
    }
}
