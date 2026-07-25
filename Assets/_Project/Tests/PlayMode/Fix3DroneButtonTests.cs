using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 3 DoD: touch input activates the drone. The Drone InputAction itself was already
    /// covered by step 8's tests via simulated gamepad presses -- what's new here is that an
    /// actual on-screen button exists and that tapping it (not a raw gamepad button) is what
    /// drives DroneOperator to launch a drone in the real, loaded scene.
    ///
    /// Inherits InputTestFixture (matching FullMatchIntegrationTests, the other scene-loading
    /// test here) specifically so the Input System's device list gets reset between tests --
    /// without it, the virtual Gamepad device the scene's on-screen controls create on OnEnable
    /// was observed leaking into later tests and corrupting their aim/fire input.
    /// </summary>
    public class Fix3DroneButtonTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator TappingDroneButton_ActivatesTheDrone()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var player = GameObject.Find("Player");
            var droneButtonGo = GameObject.Find("DroneButton");
            Assert.IsNotNull(player);
            Assert.IsNotNull(droneButtonGo, "DroneButton should exist in the scene.");

            var droneOperator = player.GetComponent<DroneOperator>();
            Assert.IsNotNull(droneOperator);
            Assert.IsFalse(droneOperator.IsOperatingDrone);

            var onScreenButton = droneButtonGo.GetComponent<OnScreenButton>();
            Assert.IsNotNull(onScreenButton);

            // Simulate an actual tap on the button (not a raw gamepad press): OnScreenButton
            // implements IPointerDownHandler/IPointerUpHandler directly, so these are the same
            // calls Unity's EventSystem would make on a real touch/click.
            onScreenButton.OnPointerDown(eventData: null);
            yield return null;
            onScreenButton.OnPointerUp(eventData: null);
            yield return null;
            yield return null; // let DroneOperator's Update() observe the resulting input frame

            Assert.IsTrue(droneOperator.IsOperatingDrone, "Tapping the on-screen Drone button should have launched a drone.");

            UnloadScene();
        }
    }
}
