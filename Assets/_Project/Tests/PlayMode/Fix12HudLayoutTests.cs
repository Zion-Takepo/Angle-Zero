using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Match;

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

            var canvas = GameObject.Find("Canvas");
            var player = GameObject.Find("Player");
            var bot = GameObject.Find("Bot");
            var matchManagerGo = GameObject.Find("MatchManager");
            Assert.IsNotNull(canvas);
            Assert.IsNotNull(player);
            Assert.IsNotNull(bot);
            Assert.IsNotNull(matchManagerGo);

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

            // Minimap markers track live world positions.
            var minimapTransform = canvas.transform.Find("Minimap");
            var botMarker = (RectTransform)minimapTransform.Find("BotMarker");
            bot.transform.position = player.transform.position + new Vector3(25f, 0f, 0f); // clamps to the panel's right edge
            yield return null;
            Assert.That(botMarker.anchoredPosition.x, Is.GreaterThan(0f), "Bot marker should move right on the minimap when the Bot moves east of the Player.");

            // Round timer reflects MatchManager's live phase time.
            var matchManager = matchManagerGo.GetComponent<MatchManager>();
            matchManager.Tick(11f); // Prep (10s) -> Main (150s)
            yield return null;
            var timerText = canvas.transform.Find("RoundTimer").GetComponent<Text>();
            Assert.That(timerText.text, Does.Match(@"^\d+:\d{2}$"), "Round timer should show a M:SS-formatted time.");

            // Survivor count reflects live deaths.
            var survivorText = canvas.transform.Find("SurvivorCount").GetComponent<Text>();
            Assert.That(survivorText.text, Does.Contain("1/1"), "Both sides should start at 1/1 (Phase 1's single Player vs single Bot).");

            bot.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            yield return null;
            Assert.That(survivorText.text, Does.Contain("0/1"), "Survivor count should reflect the Bot's death.");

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
