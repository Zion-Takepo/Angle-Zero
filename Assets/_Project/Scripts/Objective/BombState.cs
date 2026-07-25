namespace AngleZero.Objective
{
    /// <summary>Phase 3 §20.8: the single, type-safe source of truth for bomb progress. Step 3-4
    /// only drives Carried/Planting/Planted; Defusing/Defused/Exploded are defined now so Step
    /// 3-5/3-6 have a stable type to target, but nothing in this step transitions into them.</summary>
    public enum BombState
    {
        Carried,
        Planting,
        Planted,
        Defusing,
        Defused,
        Exploded,
    }
}
