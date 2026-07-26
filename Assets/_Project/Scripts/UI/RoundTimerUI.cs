using UnityEngine;
using UnityEngine.UI;
using AngleZero.Round;

namespace AngleZero.UI
{
    /// <summary>
    /// §18 HUD: shows the current round phase's remaining time as M:SS.
    ///
    /// Fix (Round State同期バグ): previously read <c>AngleZero.Match.MatchManager.PhaseTimeRemaining</c>
    /// -- a completely separate Phase 1/2 Prep(10s)/Main(150s) timer that ticks every frame
    /// independently of <see cref="Phase3RoundController"/>, the actual Phase 3 state machine that
    /// gates Player/Bot movement/firing (<c>ActionsAllowed</c>) and owns the real Countdown(3s)/
    /// Active(120s) clock. The two timers were never synchronized -- the HUD could show a Prep/Main
    /// value with no relationship to whether the round was actually in Countdown or Active, which is
    /// exactly what read as "a stray countdown starting before the real one" and "time draining
    /// before Active begins". This now reads <see cref="Phase3RoundController"/> directly -- the
    /// same single source of truth every other Phase 3 gate already uses -- so the HUD can never
    /// show a number unrelated to the round's real state.
    /// </summary>
    public class RoundTimerUI : MonoBehaviour
    {
        [SerializeField] private Phase3RoundController roundController;
        [SerializeField] private Text timerText;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (roundController == null || timerText == null)
                return;

            float remaining = roundController.CurrentState == RoundState.Countdown
                ? roundController.CountdownRemaining
                : roundController.ActiveRoundRemaining;

            int totalSeconds = Mathf.CeilToInt(remaining);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerText.text = $"{minutes}:{seconds:00}";
        }
    }
}
