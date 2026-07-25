using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Environment;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 4 DoD: a button press forces a wall's stage forward by one. Loads the real scene
    /// (like Fix 3's drone-button test) and taps the actual on-screen button rather than
    /// simulating the underlying input action, to prove the UI element itself is wired correctly.
    /// </summary>
    public class Fix4BreachItemButtonTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator TappingBreachItemButton_AdvancesNearbyWallByOneStage()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var player = GameObject.Find("Player");
            var wallRoot = GameObject.Find("Stage12_6_DestructibleWalls_Generated");
            var buttonGo = GameObject.Find("BreachItemButton");
            Assert.IsNotNull(player);
            Assert.IsNotNull(wallRoot, "The formal Step 12-6 wall root should exist.");
            Assert.IsNotNull(buttonGo, "BreachItemButton should exist in the scene.");

            var wall = wallRoot.GetComponentInChildren<DestructibleWall>();
            Assert.IsNotNull(wall, "A formal destructible wall should exist in the scene.");
            Assert.That(wall.State, Is.EqualTo(WallState.Intact));

            player.transform.position = wall.transform.position; // move into interact range

            var onScreenButton = buttonGo.GetComponent<OnScreenButton>();
            onScreenButton.OnPointerDown(eventData: null);
            yield return null;
            onScreenButton.OnPointerUp(eventData: null);
            yield return null;
            yield return null;

            Assert.That(wall.State, Is.EqualTo(WallState.SmallHole), "Tapping the breach item button should force the wall one stage forward.");

            UnloadScene();
        }
    }
}
