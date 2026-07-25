using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AngleZero.Tests
{
    /// <summary>Fix 5 DoD: the character stays within the camera view as the player moves,
    /// verified on the real scene using Camera.WorldToViewportPoint (0..1 on both axes means
    /// on screen) rather than just checking the camera's raw position.
    ///
    /// Inherits InputTestFixture (matching every other test here that loads the real scene) to
    /// reset the Input System's device list between tests -- without it, the virtual Gamepad
    /// device the scene's on-screen controls create on OnEnable leaks into later tests and
    /// corrupts their aim/fire input.</summary>
    public class Fix5CameraFollowTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator PlayerStaysOnScreen_AfterMovingFarFromTheOrigin()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var player = GameObject.Find("Player");
            var cameraGo = GameObject.Find("Main Camera");
            Assert.IsNotNull(player);
            Assert.IsNotNull(cameraGo);
            var camera = cameraGo.GetComponent<Camera>();

            // Step 12-9 clamps the real Main Camera to the formal 44x44 LaunchMap (X/Y in
            // [-22, 22]), so this now uses the furthest a Player can actually stand -- right
            // at the map's south-west corner -- rather than a pre-map-definition arbitrary point.
            player.transform.position = new Vector3(21.9f, -21.9f, 0f);

            yield return null; // let CameraFollow's LateUpdate catch up

            Vector3 viewportPoint = camera.WorldToViewportPoint(player.transform.position);
            Assert.That(viewportPoint.x, Is.InRange(0f, 1f), "Player should be horizontally within the camera view.");
            Assert.That(viewportPoint.y, Is.InRange(0f, 1f), "Player should be vertically within the camera view.");

            UnloadScene();
        }
    }
}
