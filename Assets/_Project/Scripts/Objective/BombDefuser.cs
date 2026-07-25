using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Round;

namespace AngleZero.Objective
{
    /// <summary>
    /// Hold-to-defuse an armed bomb (spec §7.5: 7-10s; 8s as the concrete initial value).
    /// The target bomb is assigned externally via <see cref="SetTargetBomb"/> rather than
    /// self-discovered -- step 10's round loop is the natural place to wire "the bomb that
    /// just got planted" to whichever defenders are nearby, since that requires the team/round
    /// bookkeeping this step doesn't have yet.
    /// </summary>
    public class BombDefuser : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private float interactRadius = 1.5f;
        [SerializeField] private float defuseDuration = 8f;

        // Phase 3 Step 3-3: optional round gate, same always-false-until-Step-3-5 pattern as
        // BombPlanter's own roundController field.
        [SerializeField] private Phase3RoundController roundController;

        private Bomb targetBomb;
        private float progress;
        private HealthComponent health;

        public float Progress01 => Mathf.Clamp01(progress / defuseDuration);

        // Lazily fetched (not Awake/Start), matching the pattern already used throughout
        // Combat/AI/Player. Null (no HealthComponent, e.g. existing test rigs) means "no death
        // state to check".
        private HealthComponent Health => health ??= GetComponent<HealthComponent>();

        public void SetTargetBomb(Bomb bomb)
        {
            targetBomb = bomb;
            progress = 0f;
        }

        private void Update()
        {
            bool interactHeld = input != null && input.InteractHeld;
            if (roundController != null && !roundController.BombDefuseAllowed)
                interactHeld = false;
            Tick(Time.deltaTime, interactHeld);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime, bool interactHeld)
        {
            if (targetBomb == null || targetBomb.IsResolved)
            {
                progress = 0f;
                return;
            }

            // Phase 3 Step 3-1: a dead Actor cannot defuse (previously nothing checked this).
            if (Health != null && Health.IsDead)
            {
                progress = 0f;
                return;
            }

            bool inRange = Vector2.Distance(transform.position, targetBomb.transform.position) <= interactRadius;
            if (interactHeld && inRange)
            {
                progress += deltaTime;
                if (progress >= defuseDuration)
                {
                    targetBomb.TryDefuse();
                    progress = 0f;
                }
            }
            else
            {
                progress = 0f;
            }
        }
    }
}
