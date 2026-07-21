using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>
    /// Resolves which zone (if any) a shot actually lands on, given the weapon's current cone
    /// spread (spec §3.2: the cone is a visual/statistical representation of accuracy, not just
    /// flavor). A shot's direction deviates from the shooter's aim by a random angle within
    /// +/-coneHalfAngle; whether that deviated direction falls within the head zone's or body
    /// zone's angular footprint (as seen from the shooter, using each zone's own radius and
    /// distance) determines the outcome. Head and body are checked against their own offsets
    /// from the aim direction independently -- not a shared reference angle -- so this stays
    /// correct even when they diverge during peek (step 7).
    /// </summary>
    public static class ShotResolver
    {
        public static HitZone? Resolve(Vector2 shooterPosition, Vector2 aimDirection, float coneHalfAngleDegrees, CharacterHitZones targetZones)
        {
            if (aimDirection.sqrMagnitude < 0.0001f)
                aimDirection = Vector2.right;
            aimDirection.Normalize();

            float deviationDegrees = Random.Range(-coneHalfAngleDegrees, coneHalfAngleDegrees);

            if (IsWithinZone(shooterPosition, aimDirection, deviationDegrees, targetZones.HeadCenter, targetZones.HeadRadius))
                return HitZone.Head;

            if (IsWithinZone(shooterPosition, aimDirection, deviationDegrees, targetZones.BodyCenter, targetZones.BodyRadius))
                return HitZone.Body;

            return null; // shot fired, but the random deviation missed both zones
        }

        private static bool IsWithinZone(Vector2 shooterPosition, Vector2 aimDirection, float deviationDegrees, Vector2 zoneCenter, float zoneRadius)
        {
            Vector2 toZone = zoneCenter - shooterPosition;
            float distance = toZone.magnitude;
            if (distance < 0.0001f)
                return true;

            float offsetFromAimDegrees = Vector2.SignedAngle(aimDirection, toZone);
            float angularHalfWidthDegrees = Mathf.Atan2(zoneRadius, distance) * Mathf.Rad2Deg;

            return Mathf.Abs(deviationDegrees - offsetFromAimDegrees) <= angularHalfWidthDegrees;
        }
    }
}
