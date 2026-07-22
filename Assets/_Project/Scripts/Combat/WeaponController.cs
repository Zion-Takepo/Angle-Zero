using UnityEngine;
using AngleZero.Input;
using AngleZero.Environment;
using AngleZero.Player;
using AngleZero.Recon;

namespace AngleZero.Combat
{
    /// <summary>Fire-rate gating, damage application, and cone tracking for one weapon instance.</summary>
    public class WeaponController : MonoBehaviour
    {
        [SerializeField] private WeaponDefinition weapon;
        [SerializeField] private InputReader input;
        [SerializeField] private DroneOperator droneOperator;

        private AccuracyCone cone;
        private float cooldownRemaining;
        private bool triggerHeld;

        /// <summary>Unarmed while operating the recon drone (spec §6.2).</summary>
        private bool CanFire => cooldownRemaining <= 0f && (droneOperator == null || !droneOperator.IsOperatingDrone);

        // Lazily built on first use rather than in Awake: Awake's timing relative to when
        // `weapon` gets assigned isn't guaranteed (e.g. edit-mode tests never enter Play Mode).
        private AccuracyCone Cone => cone ??= new AccuracyCone(weapon.staticConeHalfAngleDegrees, weapon.fullMoveConeHalfAngleDegrees);

        public float CurrentConeHalfAngleDegrees => Cone.CurrentHalfAngleDegrees;
        public float MaxConeHalfAngleDegrees => weapon.fullMoveConeHalfAngleDegrees;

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
            if (!CanFire)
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
            if (!CanFire)
                return false;

            RegisterShotFired();

            RaycastHit2D hit = LineOfSight.Raycast(transform.position, targetZones.CenterFor(zone), obstructionMask);
            if (hit.collider == null)
            {
                target.ApplyDamage(weapon.bodyDamage, zone);
            }
            else
            {
                var wall = hit.collider.GetComponentInParent<DestructibleWall>();
                if (wall != null)
                    wall.ApplyGunfireDamage(weapon.bodyDamage);
            }

            return true;
        }

        /// <summary>
        /// Auto-targeting fire (spec §3.2: the cone is accuracy, not flavor): which zone the shot
        /// actually lands on -- if any -- is resolved randomly from the cone's spread at the
        /// moment the trigger is pulled, via <see cref="ShotResolver"/>, rather than always
        /// aiming at a fixed zone. Beyond the weapon's effective range that cone is widened first
        /// (see <see cref="RangeFalloff"/>), so effectiveRangeStaticMeters actually does something.
        /// The shot still fires (cooldown/cone still advance) even on a clean miss. Whichever
        /// zone gets resolved still goes through the same occlusion check as
        /// <see cref="TryFireAtZone"/> (a wall can still block it, or take the damage itself).
        /// </summary>
        public bool TryFireAtTarget(HealthComponent target, CharacterHitZones targetZones, LayerMask obstructionMask)
        {
            if (!CanFire)
                return false;

            float coneHalfAngleAtTimeOfShot = Cone.CurrentHalfAngleDegrees;
            RegisterShotFired();

            float distance = Vector2.Distance(transform.position, targetZones.BodyCenter);
            float rangeAdjustedConeHalfAngle = RangeFalloff.ApplyToConeHalfAngle(
                coneHalfAngleAtTimeOfShot, distance, weapon.effectiveRangeStaticMeters);

            HitZone? resolvedZone = ShotResolver.Resolve(transform.position, transform.right, rangeAdjustedConeHalfAngle, targetZones);
            if (resolvedZone == null)
                return true; // fired, missed both zones

            RaycastHit2D hit = LineOfSight.Raycast(transform.position, targetZones.CenterFor(resolvedZone.Value), obstructionMask);
            if (hit.collider == null)
            {
                target.ApplyDamage(weapon.bodyDamage, resolvedZone.Value);
            }
            else
            {
                var wall = hit.collider.GetComponentInParent<DestructibleWall>();
                if (wall != null)
                    wall.ApplyGunfireDamage(weapon.bodyDamage);
            }

            return true;
        }

        /// <summary>
        /// Direct "shoot the wall itself" action (spec §4.3's normal-gunfire-accumulates-damage
        /// path), independent of any target. Needed because once a wall reaches SmallHole its
        /// occlusion collider stops appearing in <see cref="TryFireAtZone"/>'s raycast at all --
        /// shots fired *through* the gap at someone don't touch the wall -- so this is how
        /// continued gunfire aimed at the wall itself pushes it on toward LargeHole.
        /// </summary>
        public bool TryFireAtWall(DestructibleWall wall)
        {
            if (!CanFire)
                return false;

            RegisterShotFired();
            wall.ApplyGunfireDamage(weapon.bodyDamage);
            return true;
        }

        /// <summary>Direct "shoot the drone" action (spec §6.2: destroyed by a single hit,
        /// regardless of the weapon's damage value -- mirrors head shots always being lethal).</summary>
        public bool TryFireAtDrone(Drone drone)
        {
            if (!CanFire)
                return false;

            RegisterShotFired();
            drone.DestroyByHit();
            return true;
        }

        private void RegisterShotFired()
        {
            cooldownRemaining = weapon.fireInterval;
            Cone.RegisterShot();
        }
    }
}
