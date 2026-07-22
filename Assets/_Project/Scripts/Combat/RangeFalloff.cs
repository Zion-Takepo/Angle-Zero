using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>
    /// Fix 2: WeaponDefinition.effectiveRangeStaticMeters (spec §3.3's table) previously wasn't
    /// referenced anywhere -- range had no mechanical effect. Modeled as accuracy falloff rather
    /// than a separate damage-scaling system, since the spec already treats the cone as the
    /// primary distance/precision mechanic (§3.2: "命中精度は...コーンで視覚的に表現する"): beyond
    /// effective range, the cone used to resolve a shot (see ShotResolver) widens in proportion
    /// to how far past range the target is. At exactly 2x the effective range the cone is
    /// doubled; within range it's untouched. This is a chosen model, not a spec value -- the
    /// spec only says accuracy should degrade past range, not by how much.
    /// </summary>
    public static class RangeFalloff
    {
        public static float ApplyToConeHalfAngle(float coneHalfAngleDegrees, float distance, float effectiveRangeMeters)
        {
            if (effectiveRangeMeters <= 0f || distance <= effectiveRangeMeters)
                return coneHalfAngleDegrees;

            float overageFraction = (distance - effectiveRangeMeters) / effectiveRangeMeters;
            return coneHalfAngleDegrees * (1f + overageFraction);
        }
    }
}
