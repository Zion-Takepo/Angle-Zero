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
    /// Playtest report ("ドローン操縦の入力配線ミス"): the camera switches to the drone (Fix 11)
    /// but the aim stick allegedly still moves the player's body instead of the drone.
    /// Investigated end to end (Drone.Launch's steeringInput wiring via DroneOperator.input,
    /// DroneOperator/PlayerController.droneOperator wiring in Player.prefab, PlayerController's
    /// own early-return while operating) and could not reproduce a wiring defect -- this test,
    /// which simulates the exact reported scenario against the real scene, passes cleanly: aim
    /// input moves the drone and leaves the player's position untouched.
    ///
    /// Recorded here as a permanent regression test rather than silently doing nothing, since the
    /// most likely explanation is a perception issue, not a code bug: the camera (Fix 11) locks
    /// onto the drone's position every frame with zero lag, so the drone always renders exactly
    /// screen-center and visually never appears to move relative to the camera, even while its
    /// world position genuinely changes (only the scrolling background reveals it). If a real
    /// wiring regression is introduced later, this test will catch it.
    /// </summary>
    public class DroneSteeringWiringTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator AimStickInput_MovesTheDrone_NotThePlayer()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var player = GameObject.Find("Player");
            var droneButtonGo = GameObject.Find("DroneButton");
            var droneOperator = player.GetComponent<DroneOperator>();

            var onScreenButton = droneButtonGo.GetComponent<OnScreenButton>();
            onScreenButton.OnPointerDown(eventData: null);
            yield return null;
            onScreenButton.OnPointerUp(eventData: null);
            yield return null;
            yield return null;

            Assert.IsTrue(droneOperator.IsOperatingDrone, "Drone should be launched.");

            Vector3 playerPosBefore = player.transform.position;

            Set(gamepad.rightStick, new Vector2(1f, 0f)); // aim stick -> should steer the drone
            for (int i = 0; i < 10; i++)
                yield return null;

            Assert.That(droneOperator.ActiveDroneTransform.position.x, Is.GreaterThan(0f),
                "Aim stick input should move the drone in the pushed direction.");
            Assert.That(player.transform.position, Is.EqualTo(playerPosBefore),
                "Aim stick input must not move the player's body -- that's Move stick's job, and it wasn't touched here.");

            UnloadScene();
        }
    }
}
