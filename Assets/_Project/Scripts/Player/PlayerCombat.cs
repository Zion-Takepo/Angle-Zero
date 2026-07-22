using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;

namespace AngleZero.Player
{
    /// <summary>
    /// Connects the player's WeaponController to the Fire input and to whatever's roughly in
    /// front of them, auto-targeting the nearest tracked target within
    /// <see cref="targetAcquisitionHalfAngleDegrees"/> of the player's aim direction. Which zone
    /// actually gets hit (if any) is then resolved randomly from the weapon's own accuracy cone
    /// spread (WeaponController.TryFireAtTarget / ShotResolver), not a fixed choice. Bot AI
    /// (step 11) fires unconditionally while engaging, letting the same cone resolve its outcome.
    ///
    /// Fix (プレイヤーのトレーサー不具合): this used to gate target acquisition on
    /// weapon.CurrentConeHalfAngleDegrees -- the weapon's live *accuracy* cone, which starts as
    /// small as 1-3 degrees at rest (spec 3.3's Sniper/AR). That conflated "is a target roughly
    /// in front of me" with "how precise is my shot", the latter already being ShotResolver's
    /// job. In practice a human's real (imprecise, touchscreen-driven) aim rarely lines up within
    /// a couple of degrees, so TryFireAtTarget was silently never called at all -- no cooldown,
    /// no cone growth, no ShotFired, hence no tracer -- while BotAI (no such pre-check) fired and
    /// showed tracers freely. The existing PlayMode coverage never caught this because it aims
    /// via an instantly-snapped simulated stick pointed exactly at the Bot, which trivially
    /// clears even a 1-degree cone. Decoupling acquisition from accuracy (a generous fixed angle
    /// here, real hit/miss still resolved by the narrow cone below) fixes both the missed-shot
    /// feel and the missing tracer.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private WeaponController weapon;
        [SerializeField] private LayerMask obstructionMask;
        [SerializeField] private GameObject[] potentialTargets;
        [SerializeField] private float targetAcquisitionHalfAngleDegrees = 45f;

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

            var (health, zones) = FindAcquirableTarget();
            if (health != null)
                weapon.TryFireAtTarget(health, zones, obstructionMask);
        }

        private (HealthComponent, CharacterHitZones) FindAcquirableTarget()
        {
            if (potentialTargets == null)
                return (null, null);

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

                if (Vector2.Angle(aimDir, toTarget) <= targetAcquisitionHalfAngleDegrees)
                    return (health, zones);
            }

            return (null, null);
        }
    }
}
