using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 7 DoD: "射撃時に弾のトレーサーが画面に表示される". Loads the real Phase1 scene (like
    /// FullMatchIntegrationTests) and fires at the Bot via simulated gamepad input -- the same
    /// live input -> PlayerCombat -> WeaponController chain a real playthrough uses -- then checks
    /// the Player's TracerEffect actually became visible.
    /// </summary>
    public class Fix7TracerTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator FiringAtTheBot_MakesThePlayerTracerVisible()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var playerGo = GameObject.Find("Player");
            Assert.IsNotNull(playerGo);

            var tracer = playerGo.GetComponent<TracerEffect>();
            Assert.IsNotNull(tracer, "Player should have a TracerEffect (Fix 7 bootstrap).");
            Assert.IsFalse(tracer.IsTracerVisible, "No shot fired yet.");

            Set(gamepad.rightStick, new Vector2(0f, 1f)); // Bot sits at (0, 8): aim/face toward it
            Set(gamepad.rightTrigger, 1f); // hold fire
            yield return null;
            yield return null;

            Assert.IsTrue(tracer.IsTracerVisible, "Firing at the Bot should make the tracer visible.");

            Set(gamepad.rightTrigger, 0f);
            UnloadScene();
        }
    }
}
