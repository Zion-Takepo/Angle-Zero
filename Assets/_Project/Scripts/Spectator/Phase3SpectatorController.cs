using System;
using System.Linq;
using UnityEngine;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Round;
using AngleZero.Team;
using AngleZero.Vision;

namespace AngleZero.Spectator
{
    /// <summary>
    /// Phase 3 Step 3-7: the single, scene-local owner of "is the Player dead, are we spectating,
    /// and who" (spec §20.14/§20.18). Plain scene MonoBehaviour, no DontDestroyOnLoad/static
    /// state, matching every other Phase 3 controller's own reasoning (Step 3-9's Scene reload
    /// discards it for free).
    ///
    /// Candidates are two explicit, pre-wired TeamMember references (attacker_bot_01/02) rather
    /// than a live TeamRoster scan every frame -- spec's own priority list only ever has these two
    /// entries, and this avoids "毎フレームGameObject名検索"/scanning the whole roster just to find
    /// them. IsValidCandidate still re-checks TeamId/roster-registration/alive state defensively
    /// (not just trusting the wiring), matching the spirit of spec's stated conditions.
    /// </summary>
    public class Phase3SpectatorController : MonoBehaviour
    {
        [SerializeField] private Phase3RoundController roundController;
        [SerializeField] private TeamRoster roster;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private TeamMember attackerBot01;
        [SerializeField] private TeamMember attackerBot02;
        [SerializeField] private CameraFollow cameraFollow;
        [SerializeField] private FogOfWarRenderer fogOfWarRenderer;

        private bool subscribed;
        private bool spectatingStarted;
        private TeamMember spectatedMember;
        private Transform fixedAnchor;

        public bool IsPlayerDead { get; private set; }
        public bool IsSpectating => spectatingStarted;
        public bool IsFixedSpectating { get; private set; }
        public Transform SpectatedTransform { get; private set; }
        public string SpectatedActorId => spectatedMember != null ? spectatedMember.ActorId : null;

        public event Action OnSpectatingStarted;
        public event Action OnSpectatedActorChanged;
        public event Action OnNoAllyAvailable;

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (subscribed || playerHealth == null)
                return;

            playerHealth.Died += HandlePlayerDied;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed)
                return;

            playerHealth.Died -= HandlePlayerDied;
            subscribed = false;
        }

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically,
        /// matching every other Phase 3 controller's own Tick()/Evaluate() convention.</summary>
        public void Tick()
        {
            if (!spectatingStarted)
                return;

            // Spec's own "Ended: 新しい観戦対象探索を停止" -- freeze wherever we currently are
            // rather than reacting to a target dying after the round is already decided.
            bool ended = roundController != null && roundController.CurrentState == RoundState.Ended;
            if (!ended && !IsFixedSpectating && (spectatedMember == null || !spectatedMember.IsAlive))
                SelectNextTarget();

            ApplyCameraAndFog();
        }

        /// <summary>Spec's own death-detection conditions: exactly one spectating session per
        /// Player death (HealthComponent.Died itself only ever fires once per component, but this
        /// is still an explicit defensive guard), and only for a "formal" death while the round is
        /// actually live -- a death arriving during Initializing/Countdown/Ended must never start
        /// spectating at all (spec's own "Countdown中のテスト死亡で不正観戦しない").</summary>
        private void HandlePlayerDied()
        {
            if (IsPlayerDead)
                return;

            if (roundController != null &&
                roundController.CurrentState != RoundState.Active &&
                roundController.CurrentState != RoundState.BombPlanted)
                return;

            IsPlayerDead = true;
            StartSpectating();
        }

        private void StartSpectating()
        {
            spectatingStarted = true;
            OnSpectatingStarted?.Invoke();
            SelectNextTarget();
        }

        /// <summary>Spec's priority: attacker_bot_01 first, then attacker_bot_02, then fixed
        /// spectating. Called both for the initial selection and for switching away from a
        /// just-died current target.</summary>
        private void SelectNextTarget()
        {
            TeamMember next =
                IsValidCandidate(attackerBot01) ? attackerBot01 :
                IsValidCandidate(attackerBot02) ? attackerBot02 :
                null;

            if (next == null)
            {
                EnterFixedSpectating();
                return;
            }

            if (spectatedMember == next)
                return;

            spectatedMember = next;
            SpectatedTransform = next.transform;
            OnSpectatedActorChanged?.Invoke();
        }

        private bool IsValidCandidate(TeamMember member)
        {
            if (member == null)
                return false;
            if (member.TeamId != TeamId.Attackers)
                return false;
            if (roster != null && !roster.Survivors.Contains(member))
                return false;

            return member.IsAlive;
        }

        /// <summary>Spec's own preference order for the fixed-spectate anchor: the last spectated
        /// ally's own death position first (still held in <see cref="spectatedMember"/> at the
        /// moment this runs, since Tick() only calls SelectNextTarget when it's just died), the
        /// Player's own death position if no ally was ever spectated (independent judgment: the
        /// spec offers this as one of three acceptable options and doesn't mandate a strict order
        /// among them), never a made-up arbitrary map point.</summary>
        private void EnterFixedSpectating()
        {
            if (IsFixedSpectating)
                return;

            Vector3 anchorPosition = spectatedMember != null
                ? spectatedMember.transform.position
                : (playerHealth != null ? playerHealth.transform.position : transform.position);

            IsFixedSpectating = true;
            spectatedMember = null;
            SpectatedTransform = GetOrCreateFixedAnchor(anchorPosition);
            OnNoAllyAvailable?.Invoke();
        }

        private Transform GetOrCreateFixedAnchor(Vector3 position)
        {
            if (fixedAnchor == null)
            {
                var anchorObject = new GameObject("Phase3FixedSpectateAnchor");
                anchorObject.transform.SetParent(transform, worldPositionStays: false);
                fixedAnchor = anchorObject.transform;
            }

            fixedAnchor.position = position;
            return fixedAnchor;
        }

        private void ApplyCameraAndFog()
        {
            if (cameraFollow != null)
                cameraFollow.SetSpectateTarget(SpectatedTransform);
            if (fogOfWarRenderer != null)
                fogOfWarRenderer.SetSpectateViewer(SpectatedTransform);
        }
    }
}
