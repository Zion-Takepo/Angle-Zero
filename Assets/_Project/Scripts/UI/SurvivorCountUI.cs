using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;

namespace AngleZero.UI
{
    /// <summary>
    /// §18 HUD: shows how many allies/enemies are still alive. Phase 1 only ever has one
    /// combatant per side, but this takes arrays so the same component scales to the eventual
    /// 3v3 without changing shape.
    /// </summary>
    public class SurvivorCountUI : MonoBehaviour
    {
        [SerializeField] private HealthComponent[] allies;
        [SerializeField] private HealthComponent[] enemies;
        [SerializeField] private Text countText;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (countText == null)
                return;

            countText.text = $"味方 {CountAlive(allies)}/{Length(allies)}　敵 {CountAlive(enemies)}/{Length(enemies)}";
        }

        private static int Length(HealthComponent[] group) => group?.Length ?? 0;

        private static int CountAlive(HealthComponent[] group)
        {
            if (group == null)
                return 0;

            int alive = 0;
            foreach (var health in group)
            {
                if (health != null && !health.IsDead)
                    alive++;
            }
            return alive;
        }
    }
}
