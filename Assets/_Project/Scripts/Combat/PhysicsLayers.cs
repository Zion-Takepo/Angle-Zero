namespace AngleZero.Combat
{
    /// <summary>Shared physics layer names, referenced by both runtime code and editor tooling
    /// that sets up the layers, so the two can't drift out of sync.</summary>
    public static class PhysicsLayers
    {
        public const string Wall = "Wall";
        public const string WallBlocking = "WallBlocking";
    }
}
