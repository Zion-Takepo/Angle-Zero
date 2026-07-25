namespace AngleZero.Round
{
    /// <summary>Phase 3 §20.4: the single, type-safe source of truth for round progress. Never
    /// infer round state from a GameObject name, Tag, timer value comparison, or Scene structure
    /// -- <see cref="Phase3RoundController.CurrentState"/> is the only place this is decided.</summary>
    public enum RoundState
    {
        Initializing,
        Countdown,
        Active,
        BombPlanted,
        Ended,
    }
}
