using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;

namespace AngleZero.Player
{
    /// <summary>
    /// Connects the player's WeaponController to the Fire input and to whatever's in front of
    /// them, auto-targeting the nearest tracked target whose direction from the player currently
    /// falls within the weapon's live accuracy cone. Which zone actually gets hit is then
    /// resolved randomly from the cone's spread (WeaponController.TryFireAtTarget / ShotResolver),
    /// not a fixed choice. Bot AI (step 11) uses the same targeting method for its own shots.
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
                weapon.TryFireAtTarget(health, zones, obstructionMask);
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
