using System;
using UnityEngine;
using AngleZero.Input;
using AngleZero.Environment;
using AngleZero.Player;
using AngleZero.Recon;
using AngleZero.Team;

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
        private int? roundsRemainingBacking;
        private float reloadRemaining;
        private HealthComponent ownerHealth;
        private TeamMember ownerTeam;

        /// <summary>Raised whenever a shot actually fires (cooldown/cone consumed), regardless of
        /// hit/miss/wall-block outcome, so a purely visual listener (e.g. a tracer) can draw the
        /// path from origin to wherever the shot stopped. Not raised when <see cref="CanFire"/>
        /// is false (still on cooldown, or unarmed while operating the drone).</summary>
        public event Action<Vector2, Vector2> ShotFired;

        // Lazily fetched (not Awake/Start): same reasoning as Cone below -- a sibling component
        // on the same GameObject, so GetComponent works whenever first asked regardless of Unity
        // lifecycle timing. Null (no HealthComponent on this GameObject at all, e.g. many test
        // rigs) simply means "this shooter has no death state to check".
        private HealthComponent OwnerHealth => ownerHealth ??= GetComponent<HealthComponent>();

        // Same lazy pattern. Null (no TeamMember, e.g. existing test rigs predating Phase 3
        // Step 3-1) means "no team to check" -- IsSameTeam then always reports false, so damage
        // resolution is unaffected for every rig that doesn't opt into the team system.
        private TeamMember OwnerTeam => ownerTeam ??= GetComponent<TeamMember>();

        /// <summary>Phase 3 §20.3: no friendly fire. The shot still fires (cooldown/cone/tracer
        /// unaffected) and still geometrically "hits" a teammate exactly as it would hit anyone
        /// else -- characters were never colliders in <see cref="LineOfSight"/>'s obstruction
        /// mask to begin with (only Wall-layer geometry is), so a shot already passes through a
        /// teammate's position by construction. This check only decides whether that hit deals
        /// damage.</summary>
        private bool IsSameTeam(HealthComponent target)
        {
            if (OwnerTeam == null || target == null)
                return false;

            var targetTeam = target.GetComponent<TeamMember>();
            return targetTeam != null && targetTeam.TeamId == OwnerTeam.TeamId;
        }

        /// <summary>Unarmed while operating the recon drone (spec §6.2), on cooldown,
        /// reloading/out of ammo (magazine/reload system added post-Phase-1; see
        /// <see cref="ReloadSystemEnabled"/>), or dead (fix: a character at 0 HP could otherwise
        /// keep firing).</summary>
        private bool CanFire => cooldownRemaining <= 0f
            && !IsReloading
            && (!ReloadSystemEnabled || RoundsRemaining > 0)
            && (droneOperator == null || !droneOperator.IsOperatingDrone)
            && (OwnerHealth == null || !OwnerHealth.IsDead);

        // Lazily built on first use rather than in Awake: Awake's timing relative to when
        // `weapon` gets assigned isn't guaranteed (e.g. edit-mode tests never enter Play Mode).
        private AccuracyCone Cone => cone ??= new AccuracyCone(weapon.staticConeHalfAngleDegrees, weapon.fullMoveConeHalfAngleDegrees);

        public float CurrentConeHalfAngleDegrees => Cone.CurrentHalfAngleDegrees;
        public float MaxConeHalfAngleDegrees => weapon.fullMoveConeHalfAngleDegrees;

        /// <summary>0 (any WeaponDefinition that predates or doesn't set magazineSize) means
        /// unlimited ammo -- the reload system is opt-in per weapon asset, not global.</summary>
        private bool ReloadSystemEnabled => weapon.magazineSize > 0;

        private int RoundsRemaining
        {
            get => roundsRemainingBacking ??= weapon.magazineSize;
            set => roundsRemainingBacking = value;
        }

        public bool IsReloading => reloadRemaining > 0f;

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Advances cooldown, cone, and reload state. Exposed separately from Update so
        /// tests can drive time deterministically instead of depending on the player loop.</summary>
        public void Tick(float deltaTime)
        {
            float moveFraction = input != null ? input.MoveInput.magnitude : 0f;
            Cone.Tick(moveFraction, triggerHeld, deltaTime);
            cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);

            if (reloadRemaining > 0f)
            {
                reloadRemaining = Mathf.Max(0f, reloadRemaining - deltaTime);
                if (reloadRemaining <= 0f)
                    RoundsRemaining = weapon.magazineSize;
            }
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
            ShotFired?.Invoke(transform.position, target.transform.position);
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

            Vector2 origin = transform.position;
            Vector2 zoneCenter = targetZones.CenterFor(zone);
            RaycastHit2D hit = LineOfSight.Raycast(origin, zoneCenter, obstructionMask);
            if (hit.collider == null)
            {
                if (!IsSameTeam(target))
                    target.ApplyDamage(weapon.bodyDamage, zone);
            }
            else
            {
                var wall = hit.collider.GetComponentInParent<DestructibleWall>();
                if (wall != null)
                    wall.ApplyGunfireDamage(weapon.bodyDamage);
            }

            ShotFired?.Invoke(origin, hit.collider == null ? zoneCenter : hit.point);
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

            Vector2 origin = transform.position;
            Vector2 aimDirection = transform.right;
            float distance = Vector2.Distance(origin, targetZones.BodyCenter);
            float rangeAdjustedConeHalfAngle = RangeFalloff.ApplyToConeHalfAngle(
                coneHalfAngleAtTimeOfShot, distance, weapon.effectiveRangeStaticMeters);

            HitZone? resolvedZone = ShotResolver.Resolve(origin, aimDirection, rangeAdjustedConeHalfAngle, targetZones);
            if (resolvedZone == null)
            {
                // Missed both zones: draw the tracer out to the weapon's effective range rather
                // than leaving it undrawn, so a miss is still visibly "a shot that went out".
                ShotFired?.Invoke(origin, origin + aimDirection.normalized * weapon.effectiveRangeStaticMeters);
                return true; // fired, missed both zones
            }

            Vector2 zoneCenter = targetZones.CenterFor(resolvedZone.Value);
            RaycastHit2D hit = LineOfSight.Raycast(origin, zoneCenter, obstructionMask);
            if (hit.collider == null)
            {
                if (!IsSameTeam(target))
                    target.ApplyDamage(weapon.bodyDamage, resolvedZone.Value);
            }
            else
            {
                var wall = hit.collider.GetComponentInParent<DestructibleWall>();
                if (wall != null)
                    wall.ApplyGunfireDamage(weapon.bodyDamage);
            }

            ShotFired?.Invoke(origin, hit.collider == null ? zoneCenter : hit.point);
            return true;
        }

        /// <summary>
        /// Fires without requiring a target. This is the normal player path when no tracked
        /// target intersects the current aim: the trigger/cooldown/ammo still advance, walls
        /// still stop and receive the shot, and visual listeners receive the actual wall hit or
        /// effective-range endpoint. Enemy presence is deliberately irrelevant to this path.
        /// </summary>
        public bool TryFireInDirection(Vector2 aimDirection, LayerMask obstructionMask)
        {
            if (!CanFire)
                return false;

            if (aimDirection.sqrMagnitude < 0.0001f)
                aimDirection = transform.right;
            aimDirection.Normalize();

            RegisterShotFired();

            Vector2 origin = transform.position;
            Vector2 rangeEnd = origin + aimDirection * weapon.effectiveRangeStaticMeters;
            RaycastHit2D hit = LineOfSight.Raycast(origin, rangeEnd, obstructionMask);
            if (hit.collider != null)
            {
                var wall = hit.collider.GetComponentInParent<DestructibleWall>();
                if (wall != null)
                    wall.ApplyGunfireDamage(weapon.bodyDamage);
            }

            ShotFired?.Invoke(origin, hit.collider == null ? rangeEnd : hit.point);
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
            ShotFired?.Invoke(transform.position, wall.transform.position);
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
            ShotFired?.Invoke(transform.position, drone.transform.position);
            return true;
        }

        /// <summary>
        /// Auto-reload on empty (rather than a dedicated reload input) -- the Bot has no concept
        /// of pressing a "reload" button, and giving it one just to satisfy a shared system would
        /// mean teaching the AI a second, unrelated decision ("should I reload now?"). Automatic
        /// reload keeps Player and Bot on the exact same rule with no extra input surface, and
        /// matches the DoD's own wording ("発射すると自動的にリロード状態に入り").
        /// </summary>
        private void RegisterShotFired()
        {
            cooldownRemaining = weapon.fireInterval;
            Cone.RegisterShot();

            if (ReloadSystemEnabled)
            {
                RoundsRemaining--;
                if (RoundsRemaining <= 0)
                    reloadRemaining = weapon.reloadSeconds;
            }
        }
    }
}
