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

        public Phase3RoundSettings(
            float countdownDuration,
            float activeRoundDuration,
            float plantDuration,
            float bombDuration,
            float defuseDuration,
            float resultDuration)
        {
            CountdownDuration = countdownDuration;
            ActiveRoundDuration = activeRoundDuration;
            PlantDuration = plantDuration;
            BombDuration = bombDuration;
            DefuseDuration = defuseDuration;
            ResultDuration = resultDuration;
        }
    }

    /// <summary>Code-backed catalog, matching the existing MapLayoutCatalog/Phase3RosterCatalog
    /// convention: Runtime owns the data, no Editor/asset dependency required to read it.</summary>
    public static class Phase3RoundSettingsCatalog
    {
        public static Phase3RoundSettings Default { get; } = new Phase3RoundSettings(
            countdownDuration: 3f,
            activeRoundDuration: 120f,
            plantDuration: 3f,
            bombDuration: 35f,
            defuseDuration: 5f,
            resultDuration: 3f);
    }
}
