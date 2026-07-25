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
    /// Fix18 follow-up regression: the real scene's MoveStick must steer the Drone while the
    /// Player body remains fixed. This covers the runtime input and prefab wiring together.
    /// </summary>
    public class DroneSteeringWiringTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator MoveStickInput_MovesTheDrone_NotThePlayer()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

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
            float droneStartX = droneOperator.ActiveDroneTransform.position.x;

            Set(gamepad.leftStick, new Vector2(1f, 0f));
            for (int i = 0; i < 10; i++)
                yield return null;

            Assert.That(droneOperator.ActiveDroneTransform.position.x, Is.GreaterThan(droneStartX),
                "Move stick input should move the drone in the pushed direction.");
            Assert.That(player.transform.position, Is.EqualTo(playerPosBefore),
                "Move stick input belongs exclusively to the Drone during operation.");

            UnloadScene();
        }
    }
}
