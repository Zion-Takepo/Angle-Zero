using UnityEngine;
using AngleZero.Input;

namespace AngleZero.Combat
{
    /// <summary>Fire-rate gating, damage application, and cone tracking for one weapon instance.</summary>
    public class WeaponController : MonoBehaviour
    {
        [SerializeField] private WeaponDefinition weapon;
        [SerializeField] private InputReader input;

        private AccuracyCone cone;
        private float cooldownRemaining;
        private bool triggerHeld;

        // Lazily built on first use rather than in Awake: Awake's timing relative to when
        // `weapon` gets assigned isn't guaranteed (e.g. edit-mode tests never enter Play Mode).
        private AccuracyCone Cone => cone ??= new AccuracyCone(weapon.staticConeHalfAngleDegrees, weapon.fullMoveConeHalfAngleDegrees);

        public float CurrentConeHalfAngleDegrees => Cone.CurrentHalfAngleDegrees;

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Advances cooldown and cone state. Exposed separately from Update so tests can
        /// drive time deterministically instead of depending on the player loop.</summary>
        public void Tick(float deltaTime)
        {
            float moveFraction = input != null ? input.MoveInput.magnitude : 0f;
            Cone.Tick(moveFraction, triggerHeld, deltaTime);
            cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);
        }

        public void SetTriggerHeld(bool held)
        {
            triggerHeld = held;
        }

        public bool TryFireAt(HealthComponent target, HitZone zone)
        {
            if (cooldownRemaining > 0f)
                return false;

            RegisterShotFired();
            target.ApplyDamage(weapon.bodyDamage, zone);
            return true;
        }

        /// <summary>
        /// As <see cref="TryFireAt"/>, but the shot only deals damage if the specific zone's
        /// center has an unobstructed line back to this weapon (spec §2.4). The shot still fires
        /// -- consuming cooldown and widening the cone -- even when it hits a wall instead.
        /// </summary>
        public bool TryFireAtZone(HealthComponent target, CharacterHitZones targetZones, HitZone zone, LayerMask obstructionMask)
        {
            if (cooldownRemaining > 0f)
                return false;

            RegisterShotFired();

            if (LineOfSight.IsClear(transform.position, targetZones.CenterFor(zone), obstructionMask))
                target.ApplyDamage(weapon.bodyDamage, zone);

            return true;
        }

        private void RegisterShotFired()
        {
            cooldownRemaining = weapon.fireInterval;
            Cone.RegisterShot();
        }
    }
}
