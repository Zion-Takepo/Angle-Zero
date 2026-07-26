using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Round;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 12 DoD (game_spec.md §18): HUD elements sit in their spec'd zones and the newly added
    /// placeholders (minimap, survivor count, round timer, settings/volume icons, player name)
    /// exist and update live in the real scene.
    ///
    /// Inherits InputTestFixture like every other test here that loads the real scene, so the
    /// virtual Gamepad device the scene's on-screen controls create on OnEnable doesn't leak into
    /// later tests.
    /// </summary>
    public class Fix12HudLayoutTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator HudElements_SitInSpecdZones_AndUpdateLive()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var canvas = GameObject.Find("Canvas");
            var player = GameObject.Find("Player");
            var bot = GameObject.Find("Bot");
            var roundControllerGo = GameObject.Find("Phase3RoundController");
            Assert.IsNotNull(canvas);
            Assert.IsNotNull(player);
            Assert.IsNotNull(bot);
            Assert.IsNotNull(roundControllerGo);

            // §18.1 zone anchors: bottom-left (HealthBar/PlayerName), bottom-center
            // (ConeGauge/ObjectiveProgress), top-left (icons), top-right (minimap/timer/survivors).
            AssertAnchor(canvas, "HealthBar", new Vector2(0f, 0f));
            AssertAnchor(canvas, "PlayerNameLabel", new Vector2(0f, 0f));
            AssertAnchor(canvas, "ConeGauge", new Vector2(0.5f, 0f));
            AssertAnchor(canvas, "ObjectiveProgress", new Vector2(0.5f, 0f));
            AssertAnchor(canvas, "SettingsIcon", new Vector2(0f, 1f));
            AssertAnchor(canvas, "VolumeIcon", new Vector2(0f, 1f));
            AssertAnchor(canvas, "Minimap", new Vector2(1f, 1f));
            AssertAnchor(canvas, "RoundTimer", new Vector2(1f, 1f));
            AssertAnchor(canvas, "SurvivorCount", new Vector2(1f, 1f));

            // Fix 19: the minimap keeps only the local Player marker.
            var minimapTransform = canvas.transform.Find("Minimap");
            var playerMarker = (RectTransform)minimapTransform.Find("PlayerMarker");
            Assert.That(minimapTransform.Find("BotMarker"), Is.Null);
            float markerXBefore = playerMarker.anchoredPosition.x;
            player.transform.position += new Vector3(5f, 0f, 0f);
            yield return null;
            Assert.That(playerMarker.anchoredPosition.x, Is.GreaterThan(markerXBefore),
                "The local Player marker should move right when the Player moves east.");

            // Round timer reflects Phase3RoundController's live Active-round time.
            var roundController = roundControllerGo.GetComponent<Phase3RoundController>();
            float remainingBefore = roundController.ActiveRoundRemaining;
            roundController.Tick(11f);
            yield return null;
            var timerText = canvas.transform.Find("RoundTimer").GetComponent<Text>();
            Assert.That(timerText.text, Does.Match(@"^\d+:\d{2}$"), "Round timer should show a M:SS-formatted time.");
            Assert.That(roundController.ActiveRoundRemaining, Is.LessThan(remainingBefore),
                "The timer must actually be live, not a static placeholder.");

            // Survivor count reflects the real TeamRoster (Phase 3 Step 3-7: no longer the old
            // Phase 1 1v1 HealthComponent-array format).
            var survivorText = canvas.transform.Find("SurvivorCount").GetComponent<Text>();
            Assert.That(survivorText.text, Is.EqualTo("3 vs 3"), "The formal 3v3 roster should start fully alive.");

            bot.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            yield return null;
            Assert.That(survivorText.text, Is.EqualTo("3 vs 2"), "Survivor count should reflect defender_bot_01's death.");

            UnloadScene();
        }

        private static void AssertAnchor(GameObject canvas, string name, Vector2 expectedAnchor)
        {
            var found = canvas.transform.Find(name);
            Assert.IsNotNull(found, $"{name} should exist in the scene.");

            var rect = (RectTransform)found;
            Assert.That(rect.anchorMin, Is.EqualTo(expectedAnchor), $"{name} anchorMin should match its §18 zone.");
            Assert.That(rect.anchorMax, Is.EqualTo(expectedAnchor), $"{name} anchorMax should match its §18 zone.");
        }
    }
}
