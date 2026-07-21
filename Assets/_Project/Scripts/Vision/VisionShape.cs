using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Vision
{
    /// <summary>
    /// Hybrid near-circle + far-cone visibility test from spec §5.2: vision is fixed to aim
    /// direction (not movement), reuses the same Linecast occlusion as gunfire (§5.1).
    /// </summary>
    public static class VisionShape
    {
        public static bool IsPointVisible(
            Vector2 viewerPos,
            Vector2 aimDirection,
            Vector2 point,
            float nearRadius,
            float farConeHalfAngleDegrees,
            float farRange,
            LayerMask obstructionMask)
        {
            Vector2 toPoint = point - viewerPos;
            float distance = toPoint.magnitude;

            bool withinNearCircle = distance <= nearRadius;

            bool withinFarCone = false;
            if (!withinNearCircle && distance <= farRange && aimDirection.sqrMagnitude > 0.0001f)
            {
                float angle = Vector2.Angle(aimDirection, toPoint);
                withinFarCone = angle <= farConeHalfAngleDegrees;
            }

            if (!withinNearCircle && !withinFarCone)
                return false;

            return distance < 0.0001f || LineOfSight.IsClear(viewerPos, point, obstructionMask);
        }
    }
}
