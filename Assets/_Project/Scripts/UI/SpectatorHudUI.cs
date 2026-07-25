using UnityEngine;
using UnityEngine.UI;
using AngleZero.Spectator;

namespace AngleZero.UI
{
    /// <summary>
    /// Phase 3 Step 3-7's own minimal allowance (the full Phase 3 HUD is Step 3-8's job): a single
    /// hidden-until-death text block showing "YOU ARE ELIMINATED" / "SPECTATING" / the current
    /// target (or "NO ALLY ALIVE" once fixed-spectating). Never shows a winner/reason -- that's
    /// Step 3-8/3-9's job once Phase3RoundController.Winner/EndReason exist to read.
    /// </summary>
    public class SpectatorHudUI : MonoBehaviour
    {
        [SerializeField] private Phase3SpectatorController spectatorController;
        [SerializeField] private Text statusText;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (statusText == null || spectatorController == null)
                return;

            bool dead = spectatorController.IsPlayerDead;
            statusText.gameObject.SetActive(dead);
            if (!dead)
                return;

            string targetLine = spectatorController.IsFixedSpectating
                ? "NO ALLY ALIVE"
                : spectatorController.SpectatedActorId ?? string.Empty;
            statusText.text = $"YOU ARE ELIMINATED\nSPECTATING\n{targetLine}";
        }
    }
}
