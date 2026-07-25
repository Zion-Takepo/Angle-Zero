using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Player
{
    /// <summary>
    /// Connects the player's WeaponController to the Fire input. A tracked target roughly in
    /// front of the player can participate in hit-zone resolution; otherwise the shot still
    /// travels along the player's current facing direction and can hit a wall. Target presence
    /// never decides whether the trigger itself fires.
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

        // Phase 3 Step 3-3: optional round gate, same null-permissive pattern as PlayerController.
        [SerializeField] private Phase3RoundController roundController;

        private TeamMember ownTeam;

        // Lazily fetched (not Awake/Start): a sibling component on the same GameObject, matching
        // the pattern used throughout Combat/AI/Player. Null (no TeamMember at all, e.g. existing
        // test rigs predating Phase 3 Step 3-1) means "no team to check" -- acquisition falls back
        // to its prior, team-agnostic behavior so none of those rigs need updating.
        private TeamMember OwnTeam => ownTeam ??= GetComponent<TeamMember>();

        private void Update()
        {
            Tick(Time.deltaTime, input != null && input.FireHeld);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime, bool fireHeld)
        {
            // Phase 3 §20.4: no firing at all outside Active/BombPlanted -- no trigger, no
            // cooldown, no tracer, no damage.
            if (roundController != null && !roundController.ActionsAllowed)
            {
                weapon.SetTriggerHeld(false);
                return;
            }

            weapon.SetTriggerHeld(fireHeld);

            if (!fireHeld)
                return;

            var (health, zones) = FindAcquirableTarget();
            if (health != null)
            {
                weapon.TryFireAtTarget(health, zones, obstructionMask);
                return;
            }

            weapon.TryFireInDirection(transform.right, obstructionMask);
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

                // Phase 3 §20.3: never acquire a teammate as a target. A candidate with no
                // TeamMember at all (pre-Phase-3 test rig) is treated as fair game, same as before.
                var candidateTeam = candidate.GetComponent<TeamMember>();
                if (OwnTeam != null && candidateTeam != null && candidateTeam.TeamId == OwnTeam.TeamId)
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
