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

        /// <summary>Raw query for callers that need to know *what* blocked the line (e.g. a
        /// destructible wall taking gunfire damage from the shot that hit it).</summary>
        public static RaycastHit2D Raycast(Vector2 from, Vector2 to, LayerMask obstructionMask)
        {
            return Physics2D.Linecast(from, to, obstructionMask);
        }
    }
}
