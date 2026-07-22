using UnityEngine;
using UnityEngine.UI;
using AngleZero.Objective;

namespace AngleZero.UI
{
    /// <summary>Fix 6: minimum HUD -- a progress bar for bomb plant/defuse. Planting and
    /// defusing are mutually exclusive in practice (spec §7.5 gates plant on no bomb existing
    /// yet, and defuse on one existing), so showing whichever of the two is currently active
    /// is enough without needing extra state to track "which action is in progress."</summary>
    public class ObjectiveProgressUI : MonoBehaviour
    {
        [SerializeField] private BombPlanter planter;
        [SerializeField] private BombDefuser defuser;
        [SerializeField] private Image fillImage;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (fillImage == null)
                return;

            float planterProgress = planter != null ? planter.Progress01 : 0f;
            float defuserProgress = defuser != null ? defuser.Progress01 : 0f;
            fillImage.fillAmount = Mathf.Max(planterProgress, defuserProgress);
        }
    }
}
