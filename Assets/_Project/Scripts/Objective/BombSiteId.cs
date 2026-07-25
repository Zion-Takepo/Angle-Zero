namespace AngleZero.Objective
{
    /// <summary>Phase 3 §7.5/§20.7: type-safe identity for the map's two plantable sites. Never
    /// infer which site a Player is at from a GameObject name or string comparison.</summary>
    public enum BombSiteId
    {
        A,
        B,
    }
}
