using UnityEngine;
using UnityEngine.UI;
using AngleZero.Match;

namespace AngleZero.UI
{
    /// <summary>§18 HUD: shows the current round phase's remaining time as M:SS.</summary>
    public class RoundTimerUI : MonoBehaviour
    {
        [SerializeField] private MatchManager matchManager;
        [SerializeField] private Text timerText;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (matchManager == null || timerText == null)
                return;

            int totalSeconds = Mathf.CeilToInt(matchManager.PhaseTimeRemaining);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerText.text = $"{minutes}:{seconds:00}";
        }
    }
}
