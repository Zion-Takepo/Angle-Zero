using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>Wall-occlusion primitive from spec §2.4: a straight Physics2D.Linecast per zone center.</summary>
    public static class LineOfSight
    {
        public static bool IsClear(Vector2 from, Vector2 to, LayerMask obstructionMask)
        {
            return !Physics2D.Linecast(from, to, obstructionMask);
        }
    }
}
