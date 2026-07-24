namespace AngleZero.Team
{
    /// <summary>Phase 3 §20.2: the single, type-safe source of truth for side/friend-or-foe
    /// checks. Never infer team from GameObject name, Tag, Layer, or Hierarchy position --
    /// those remain free for other uses (physics layers stay collision/Raycast-only).</summary>
    public enum TeamId
    {
        Attackers,
        Defenders,
        Neutral,
    }
}
