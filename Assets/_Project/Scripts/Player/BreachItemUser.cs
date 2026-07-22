using UnityEngine;
using AngleZero.Environment;
using AngleZero.Input;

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

        private void Update()
        {
            if (input != null && input.BreachItemPressed)
                TryUseBreachItem();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public bool TryUseBreachItem()
        {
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
