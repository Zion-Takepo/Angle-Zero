using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;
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
            Phase3RoundTestSupport.SkipCountdownIfPresent();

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
            // Step 12-9's map-bounds clamp means "reverted to the player" is checked by the
            // player being back on screen, not by exact camera/player position equality: the
            // Player's formal spawn sits close enough to the map edge that a literal centering
            // would show past the boundary, which is exactly what the clamp exists to prevent.
            Vector3 viewport = cameraGo.GetComponent<Camera>().WorldToViewportPoint(player.transform.position);
            Assert.That(viewport.x, Is.InRange(0f, 1f),
                "Camera should snap back to showing the player the instant drone operation ends.");
            Assert.That(viewport.y, Is.InRange(0f, 1f));

            UnloadScene();
        }

        /// <summary>
        /// Fix (ドローン使用時間切れで自動終了しない) DoD: once the drone's usable time (spec §6.1,
        /// 8s) runs out, operation should end automatically -- camera and input both revert to the
        /// player -- the same as destruction-by-hit above. Drone.IsActive already goes false on
        /// its own once remainingTime reaches 0, and DroneOperator.IsOperatingDrone/CameraFollow/
        /// WeaponController.CanFire all read that live rather than caching a separate flag, so
        /// this should already work without any explicit "operation ended" notification -- this
        /// test's job is to actually drive real time forward (via the drone's own Update(), not a
        /// direct method call) and confirm that holds up end to end in the real scene, rather than
        /// only in the synthetic CameraFollowTests (EditMode) rig.
        /// </summary>
        [UnityTest]
        public IEnumerator DroneDurationTimeout_EndsOperation_RevertingBothCameraAndInput()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var player = GameObject.Find("Player");
            var cameraGo = GameObject.Find("Main Camera");
            var droneButtonGo = GameObject.Find("DroneButton");

            var droneOperator = player.GetComponent<DroneOperator>();
            var weapon = player.GetComponent<WeaponController>();

            var onScreenButton = droneButtonGo.GetComponent<OnScreenButton>();
            onScreenButton.OnPointerDown(eventData: null);
            yield return null;
            onScreenButton.OnPointerUp(eventData: null);
            yield return null;
            yield return null;

            Assert.IsTrue(droneOperator.IsOperatingDrone, "Tapping the Drone button should have launched a drone.");

            var target = new GameObject("Target").AddComponent<HealthComponent>();
            Assert.IsFalse(weapon.TryFireAt(target, HitZone.Body), "Should be unarmed while operating the drone (spec 6.2).");

            // Force the real, already-launched drone's own countdown to be moments from expiring,
            // instead of waiting out the full 8s -- its own Update() (not a direct method call)
            // is what then has to tick it past zero for this to be a meaningful end-to-end check.
            var drone = droneOperator.ActiveDroneTransform.GetComponent<Drone>();
            typeof(Drone).GetField("remainingTime", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(drone, 0.01f);

            // Loop rather than a fixed frame count -- real per-frame deltaTime in a headless test
            // run can be much smaller than 0.01s, so how many frames it actually takes to exhaust
            // the countdown isn't fixed.
            float elapsed = 0f;
            const float timeout = 5f;
            while (droneOperator.IsOperatingDrone && elapsed < timeout)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }

            Assert.IsFalse(droneOperator.IsOperatingDrone, "Drone operation should end automatically once its usable time runs out.");

            yield return null; // let CameraFollow's LateUpdate catch up

            // Same reasoning as the destruction-by-hit test above: the map-bounds clamp can keep
            // the camera from literally centering on the Player's formal spawn near the map edge,
            // so check the Player is back on screen rather than requiring exact position equality.
            Vector3 viewport = cameraGo.GetComponent<Camera>().WorldToViewportPoint(player.transform.position);
            Assert.That(viewport.x, Is.InRange(0f, 1f),
                "Camera should revert to showing the player once the drone's time runs out.");
            Assert.That(viewport.y, Is.InRange(0f, 1f));

            Quaternion rotationBefore = player.transform.rotation;
            Set(gamepad.rightStick, new Vector2(0f, 1f));
            yield return null;
            yield return null;

            Assert.That(player.transform.rotation, Is.Not.EqualTo(rotationBefore),
                "Aim stick should control the player's own facing again once drone operation ends.");
            Assert.IsTrue(weapon.TryFireAt(target, HitZone.Body), "Should be armed again once drone operation ends.");

            Object.DestroyImmediate(target.gameObject);
            UnloadScene();
        }
    }
}
