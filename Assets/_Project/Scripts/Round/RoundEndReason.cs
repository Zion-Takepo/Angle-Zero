namespace AngleZero.Round
{
    /// <summary>Phase 3 §20.10: the single, type-safe source of truth for why a round ended.
    /// Never infer the reason from ad-hoc log text or by re-deriving it after the fact --
    /// <see cref="Phase3RoundController.EndReason"/> is the only place this is decided.</summary>
    public enum RoundEndReason
    {
        BombExploded,
        BombDefused,
        AttackersEliminated,
        DefendersEliminated,
        TimeExpired,
    }
}
