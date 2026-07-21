using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;

namespace AngleZero.Player
{
    /// <summary>
    /// Connects the player's WeaponController to the Fire input and to whatever's in front of
    /// them, auto-targeting the nearest tracked target whose direction from the player currently
    /// falls within the weapon's live accuracy cone. Always aims at HitZone.Body -- resolving
    /// exactly which zone a shot lands on from the cone's random spread is a finer-grained
    /// targeting model than Phase 1 needs; TryFireAtZone's occlusion handling is what actually
    /// matters here and applies the same either way. Bot AI (step 11) makes the identical
    /// simplification for its own shots.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private WeaponController weapon;
        [SerializeField] private LayerMask obstructionMask;
        [SerializeField] private GameObject[] potentialTargets;

        private void Update()
        {
            Tick(Time.deltaTime, input != null && input.FireHeld);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime, bool fireHeld)
        {
            weapon.SetTriggerHeld(fireHeld);

            if (!fireHeld)
                return;

            var (health, zones) = FindTargetWithinCone();
            if (health != null)
                weapon.TryFireAtZone(health, zones, HitZone.Body, obstructionMask);
        }

        private (HealthComponent, CharacterHitZones) FindTargetWithinCone()
        {
            if (potentialTargets == null)
                return (null, null);

            float coneHalfAngle = weapon.CurrentConeHalfAngleDegrees;
            Vector2 aimDir = transform.right;

            foreach (var candidate in potentialTargets)
            {
                if (candidate == null)
                    continue;

                var health = candidate.GetComponent<HealthComponent>();
                var zones = candidate.GetComponent<CharacterHitZones>();
                if (health == null || zones == null || health.IsDead)
                    continue;

                Vector2 toTarget = zones.BodyCenter - (Vector2)transform.position;
                if (toTarget.sqrMagnitude < 0.0001f)
                    continue;

                if (Vector2.Angle(aimDir, toTarget) <= coneHalfAngle)
                    return (health, zones);
            }

            return (null, null);
        }
    }
}
