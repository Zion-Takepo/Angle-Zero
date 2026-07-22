using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;

namespace AngleZero.UI
{
    /// <summary>Fix 6: minimum HUD -- a health bar that tracks HealthComponent in real time.</summary>
    public class HealthBarUI : MonoBehaviour
    {
        [SerializeField] private HealthComponent health;
        [SerializeField] private Image fillImage;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (health == null || fillImage == null)
                return;

            fillImage.fillAmount = health.MaxHealth > 0f ? Mathf.Clamp01(health.CurrentHealth / health.MaxHealth) : 0f;
        }
    }
}
