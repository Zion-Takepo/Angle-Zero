using UnityEngine;
using AngleZero.Combat;
using AngleZero.Environment;
using AngleZero.Input;
using AngleZero.Round;

namespace AngleZero.Player
{
    /// <summary>
    /// Fix 4: DestructibleWall.ApplyBreachItem() (spec §4.3: "破壊アイテム使用：ダメージ量に関わらず
    /// 即座に次の段階へ強制遷移") existed with no player-facing way to trigger it. Pressing the
    /// breach item button forces the nearest destructible wall within range one stage forward,
    /// instantly, regardless of its accumulated gunfire damage.
    /// </summary>
    public class BreachItemUser : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private DestructibleWall[] trackedWalls;
        [SerializeField] private float interactRadius = 1.5f;

        // Phase 3 Step 3-3: optional round gate, same null-permissive pattern as PlayerController.
        [SerializeField] private Phase3RoundController roundController;

        private HealthComponent health;

        // Lazily fetched (not Awake/Start), matching PlayerController/DroneOperator's own pattern.
        // Null (no HealthComponent, e.g. existing test rigs) means "no death state to check".
        private HealthComponent Health => health ??= GetComponent<HealthComponent>();

        private void Update()
        {
            if (input != null && input.BreachItemPressed)
                TryUseBreachItem();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public bool TryUseBreachItem()
        {
            // Phase 3 Step 3-3: gated here (not just in Update) so a direct call is blocked too,
            // matching DroneOperator.TryActivate's own pattern.
            if (roundController != null && !roundController.ActionsAllowed)
                return false;

            // Phase 3 Step 3-7: a dead Player can no longer trigger a breach charge (this
            // component previously had no death check at all, unlike DroneOperator.TryActivate).
            if (Health != null && Health.IsDead)
                return false;

            DestructibleWall nearest = FindNearestWallInRange();
            if (nearest == null)
                return false;

            nearest.ApplyBreachItem();
            return true;
        }

        private DestructibleWall FindNearestWallInRange()
        {
            if (trackedWalls == null)
                return null;

            DestructibleWall nearest = null;
            float nearestDistance = float.MaxValue;

            foreach (var wall in trackedWalls)
            {
                if (wall == null)
                    continue;

                float distance = Vector2.Distance(transform.position, wall.transform.position);
                if (distance <= interactRadius && distance < nearestDistance)
                {
                    nearest = wall;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }
    }
}
