using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;

namespace AngleZero.UI
{
    /// <summary>Fix 6: minimum HUD -- a gauge showing the weapon's current accuracy cone spread
    /// as a fraction of its widest possible (full-move) value, updated in real time.</summary>
    public class ConeGaugeUI : MonoBehaviour
    {
        [SerializeField] private WeaponController weapon;
        [SerializeField] private Image fillImage;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (weapon == null || fillImage == null)
                return;

            float max = weapon.MaxConeHalfAngleDegrees;
            fillImage.fillAmount = max > 0f ? Mathf.Clamp01(weapon.CurrentConeHalfAngleDegrees / max) : 0f;
        }
    }
}
