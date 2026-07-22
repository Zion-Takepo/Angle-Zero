using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Player;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 11 DoD: "ドローン操作中、画面にドローンの周囲が映り、操作終了と同時にカメラがプレイヤーに
    /// 戻る". Loads the real scene, launches the drone via the actual on-screen button (matching
    /// Fix3DroneButtonTests), and checks the camera follows the drone while operating and snaps
    /// back to the Player the instant the drone is destroyed.
    ///
    /// Inherits InputTestFixture like every other test here that loads the real scene, so the
    /// virtual Gamepad device the scene's on-screen controls create on OnEnable doesn't leak into
    /// later tests.
    /// </summary>
    public class Fix11DroneCameraTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator WhileOperatingDrone_CameraFollowsDrone_ThenSnapsBackToPlayerWhenDestroyed()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var player = GameObject.Find("Player");
            var cameraGo = GameObject.Find("Main Camera");
            var droneButtonGo = GameObject.Find("DroneButton");
            Assert.IsNotNull(player);
            Assert.IsNotNull(cameraGo);
            Assert.IsNotNull(droneButtonGo);

            var droneOperator = player.GetComponent<DroneOperator>();
            Assert.IsNotNull(droneOperator);

            var onScreenButton = droneButtonGo.GetComponent<OnScreenButton>();
            onScreenButton.OnPointerDown(eventData: null);
            yield return null;
            onScreenButton.OnPointerUp(eventData: null);
            yield return null;
            yield return null;

            Assert.IsTrue(droneOperator.IsOperatingDrone, "Tapping the Drone button should have launched a drone.");

            // Move the drone somewhere clearly apart from the player so tracking it is unambiguous.
            droneOperator.ActiveDroneTransform.position = player.transform.position + new Vector3(30f, 30f, 0f);
            yield return null; // let CameraFollow's LateUpdate catch up

            Assert.That(cameraGo.transform.position.x, Is.EqualTo(droneOperator.ActiveDroneTransform.position.x).Within(0.01f),
                "Camera should be centered on the drone (not the player) while operating.");
            Assert.That(cameraGo.transform.position.y, Is.EqualTo(droneOperator.ActiveDroneTransform.position.y).Within(0.01f));

            droneOperator.ActiveDroneTransform.GetComponent<Drone>().DestroyByHit();
            yield return null; // let CameraFollow's LateUpdate catch up

            Assert.IsFalse(droneOperator.IsOperatingDrone, "Drone should no longer be operating once destroyed.");
            Assert.That(cameraGo.transform.position.x, Is.EqualTo(player.transform.position.x).Within(0.01f),
                "Camera should snap back to the player the instant drone operation ends.");
            Assert.That(cameraGo.transform.position.y, Is.EqualTo(player.transform.position.y).Within(0.01f));

            UnloadScene();
        }
    }
}
