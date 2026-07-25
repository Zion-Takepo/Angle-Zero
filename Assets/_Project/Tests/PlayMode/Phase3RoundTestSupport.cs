using UnityEngine;
using AngleZero.Round;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-3 introduced a real 3-second Countdown that genuinely blocks Player/Bot
    /// action in the committed scene (spec §20.4) -- a behavior no pre-Phase-3 PlayMode test
    /// anticipated, since every one of them loads the real scene and starts exercising gameplay
    /// (movement, firing, Drone, Peek, Breach) within a handful of frames. Rather than adding a
    /// bespoke skip to each of those ~30 files individually, this shared one-liner fast-forwards
    /// the round straight to Active immediately after a scene load, restoring each test's
    /// original "immediately playable" assumption. Step 3-3's own dedicated Countdown-gating
    /// tests (Step3_3SceneIntegrationTests) deliberately do NOT call this, so real Countdown
    /// gating is still genuinely exercised somewhere.
    /// </summary>
    internal static class Phase3RoundTestSupport
    {
        public static void SkipCountdownIfPresent()
        {
            GameObject controllerGo = GameObject.Find("Phase3RoundController");
            Phase3RoundController controller = controllerGo != null
                ? controllerGo.GetComponent<Phase3RoundController>()
                : null;
            controller?.Tick(3f);
        }
    }
}
