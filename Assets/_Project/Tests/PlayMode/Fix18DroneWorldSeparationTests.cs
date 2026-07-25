using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Player;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix18 follow-up: camera-relative scrolling must only change the Drone and Main Camera
    /// world coordinates. Representative world roots/objects and the Player remain fixed.
    /// </summary>
    public class Fix18DroneWorldSeparationTests : InputTestFixture
    {
        private const float PositionTolerance = 0.001f;

        public override void TearDown()
        {
            UnloadScene();
            base.TearDown();
        }

        private static void UnloadScene()
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator DroneMovement_ScrollsWorldOnScreen_ButWorldCoordinatesStayFixed()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            GameObject player = RequireGameObject("Player");
            GameObject bot = RequireGameObject("Bot");
            GameObject cameraObject = RequireGameObject("Main Camera");
            GameObject stageRoot = RequireGameObject("Stage12_4_Generated");
            GameObject destructibleWalls =
                RequireGameObject("Stage12_6_DestructibleWalls_Generated");
            GameObject bombSiteA = RequireGameObject("BombSite_A");
            GameObject bombSiteB = RequireGameObject("BombSite_B");
            GameObject droneButton = RequireGameObject("DroneButton");
            Transform fixedWall = stageRoot.GetComponentInChildren<BoxCollider2D>().transform;

            // This test's purpose is the exact 1:1 camera/Drone world-delta scrolling mechanic,
            // not Step 12-9's map-bounds clamp -- pin the Player (so the Drone launches from a
            // point) safely away from the clamp's boundary zone, since the formal south-lane
            // spawn sits close enough to the edge that the clamp would otherwise legitimately
            // break the exact-delta assertions below.
            player.transform.position = Vector3.zero;
            yield return null; // let CameraFollow's LateUpdate catch up to the reposition above

            // Bot movement is a separate, legitimate world-space system. Disable it here so this
            // test isolates whether drone steering or camera following drags the Bot transform.
            var botAI = bot.GetComponent<BotAI>();
            Assert.IsNotNull(botAI);
            botAI.enabled = false;

            var camera = cameraObject.GetComponent<Camera>();
            var droneOperator = player.GetComponent<DroneOperator>();
            Assert.IsNotNull(camera);
            Assert.IsNotNull(droneOperator);

            var worldSnapshots = new Dictionary<Transform, Vector3>
            {
                { stageRoot.transform, stageRoot.transform.position },
                { fixedWall, fixedWall.position },
                { destructibleWalls.transform, destructibleWalls.transform.position },
                { bombSiteA.transform, bombSiteA.transform.position },
                { bombSiteB.transform, bombSiteB.transform.position },
                { player.transform, player.transform.position },
                { bot.transform, bot.transform.position },
            };

            AssertVector2(cameraObject.transform.position, player.transform.position,
                "camera follows Player before launch");

            var onScreenButton = droneButton.GetComponent<OnScreenButton>();
            Assert.IsNotNull(onScreenButton);
            onScreenButton.OnPointerDown(eventData: null);
            yield return null;
            onScreenButton.OnPointerUp(eventData: null);
            yield return null;
            yield return null;

            Assert.IsTrue(droneOperator.IsOperatingDrone);
            Transform drone = droneOperator.ActiveDroneTransform;
            Assert.IsNotNull(drone);
            AssertWorldUnchanged(worldSnapshots, "drone launch");
            AssertVector2(cameraObject.transform.position, drone.position,
                "camera follows Drone after launch");

            Assert.IsNull(drone.parent, "The runtime Drone must be a scene root, not a world/camera child.");
            Assert.IsNull(cameraObject.transform.parent, "Main Camera must remain a scene root.");
            foreach (Transform worldTransform in worldSnapshots.Keys)
            {
                Assert.IsFalse(worldTransform.IsChildOf(drone),
                    $"{worldTransform.name} must not be parented under Drone.");
                Assert.IsFalse(worldTransform.IsChildOf(cameraObject.transform),
                    $"{worldTransform.name} must not be parented under Main Camera.");
                Assert.IsFalse(drone.IsChildOf(worldTransform),
                    $"Drone must not be parented under {worldTransform.name}.");
                Assert.IsFalse(cameraObject.transform.IsChildOf(worldTransform),
                    $"Main Camera must not be parented under {worldTransform.name}.");
            }

            Vector3 droneBefore = drone.position;
            Vector3 cameraBefore = cameraObject.transform.position;
            Vector3 followOffsetBefore = cameraBefore - droneBefore;
            Vector3 fixedWallWorldBefore = fixedWall.position;
            Vector3 fixedWallViewportBefore = camera.WorldToViewportPoint(fixedWallWorldBefore);

            Set(gamepad.leftStick, Vector2.right);
            for (int i = 0; i < 20; i++)
                yield return null;
            Set(gamepad.leftStick, Vector2.zero);
            yield return null;

            Vector3 droneDelta = drone.position - droneBefore;
            Vector3 cameraDelta = cameraObject.transform.position - cameraBefore;
            Assert.That(droneDelta.x, Is.GreaterThan(0.01f),
                "Move-stick steering must move the Drone in world space.");
            Assert.That(droneDelta.y, Is.EqualTo(0f).Within(PositionTolerance));
            Assert.That(cameraDelta.x, Is.EqualTo(droneDelta.x).Within(PositionTolerance));
            Assert.That(cameraDelta.y, Is.EqualTo(droneDelta.y).Within(PositionTolerance),
                "Main Camera must follow by the same world-space delta as the Drone.");
            AssertVector3(
                cameraObject.transform.position - drone.position,
                followOffsetBefore,
                "Drone/Camera follow offset");

            AssertWorldUnchanged(worldSnapshots, "drone steering");

            Vector3 fixedWallViewportAfter = camera.WorldToViewportPoint(fixedWall.position);
            Assert.That(fixedWall.position, Is.EqualTo(fixedWallWorldBefore),
                "The fixed wall world coordinate must remain unchanged.");
            Assert.That(
                Mathf.Abs(fixedWallViewportAfter.x - fixedWallViewportBefore.x),
                Is.GreaterThan(0.01f),
                "The fixed wall should move on screen as the camera scrolls; this is not world movement.");

            drone.GetComponent<Drone>().DestroyByHit();
            yield return null;

            Assert.IsFalse(droneOperator.IsOperatingDrone);
            AssertVector2(cameraObject.transform.position, player.transform.position,
                "camera returns to Player after Drone destruction");
            AssertWorldUnchanged(worldSnapshots, "camera return");

            UnloadScene();
        }

        private static GameObject RequireGameObject(string name)
        {
            GameObject result = GameObject.Find(name);
            Assert.IsNotNull(result, $"Real scene object '{name}' must exist.");
            return result;
        }

        private static void AssertWorldUnchanged(
            IReadOnlyDictionary<Transform, Vector3> snapshots,
            string phase)
        {
            foreach (KeyValuePair<Transform, Vector3> snapshot in snapshots)
            {
                AssertVector3(
                    snapshot.Key.position,
                    snapshot.Value,
                    $"{snapshot.Key.name} world position after {phase}");
            }
        }

        private static void AssertVector2(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(PositionTolerance), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(PositionTolerance), $"{context} Y");
        }

        private static void AssertVector3(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(PositionTolerance), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(PositionTolerance), $"{context} Y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(PositionTolerance), $"{context} Z");
        }
    }
}
