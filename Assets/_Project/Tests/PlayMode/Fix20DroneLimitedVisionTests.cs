using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Player;
using AngleZero.Recon;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 20: Drone operation uses a wall-occluded circular visual range equal to the Drone's
    /// actual detection radius, while the Screen Space HUD remains outside the world fog.
    /// </summary>
    public class Fix20DroneLimitedVisionTests : InputTestFixture
    {
        private static readonly BindingFlags InstanceFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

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

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
        }

        private static T Require<T>(string gameObjectName) where T : Component
        {
            GameObject go = GameObject.Find(gameObjectName);
            Assert.That(go, Is.Not.Null, $"{gameObjectName} must exist.");
            T component = go.GetComponent<T>();
            Assert.That(component, Is.Not.Null, $"{gameObjectName} must have {typeof(T).Name}.");
            return component;
        }

        private static T ReadProperty<T>(object target, string propertyName)
        {
            PropertyInfo property = target.GetType().GetProperty(propertyName, InstanceFlags);
            Assert.That(property, Is.Not.Null, $"{target.GetType().Name}.{propertyName} is required by Fix 20.");
            return (T)property.GetValue(target);
        }

        private static void AssertSameXY(Vector3 actual, Vector3 expected, string message)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(0.01f), message);
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(0.01f), message);
        }

        private static bool IsVisible(Color? color) => color.HasValue && color.Value.a < 0.1f;
        private static bool IsHidden(Color? color) => color.HasValue && color.Value.a > 0.5f;

        [UnityTest]
        public IEnumerator TestA_DroneOperationEnablesVisionCenteredOnDrone()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player");
            var droneOperator = player.GetComponent<DroneOperator>();
            var fog = Require<FogOfWarRenderer>("FogOfWar");

            Assert.That(ReadProperty<bool>(fog, "IsDroneVisionActive"), Is.False);
            Assert.That(droneOperator.TryActivate(), Is.True);
            fog.RefreshNow();

            Assert.That(ReadProperty<bool>(fog, "IsDroneVisionActive"), Is.True);
            // Fix 2 fixed the overlay itself over the whole map instead of recentering it on the
            // viewer (see FogOfWarRenderer's class remarks), so "centered on the Drone" is now
            // verified by sampling the actual bright region rather than the overlay's own
            // transform, which intentionally no longer moves.
            Assert.That(IsVisible(fog.SampleWorldPosition(droneOperator.ActiveDroneTransform.position)), Is.True,
                "The bright-region center must be the Drone world position.");
        }

        [UnityTest]
        public IEnumerator TestB_VisionFollowsDroneWithoutMovingWorldObjectsOrDoubleAddingCamera()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player");
            var droneOperator = player.GetComponent<DroneOperator>();
            var cameraFollow = Require<CameraFollow>("Main Camera");
            var fog = Require<FogOfWarRenderer>("FogOfWar");
            var fixedWorldObjects = new[]
            {
                player.transform,
                GameObject.Find("Bot").transform,
                GameObject.Find("Stage12_4_Generated").transform,
                GameObject.Find("Stage12_5_Interior_Generated").transform,
                GameObject.Find("Stage12_6_DestructibleWalls_Generated").transform,
                GameObject.Find("BombSite_A").transform,
                GameObject.Find("BombSite_B").transform,
            };
            var originalPositions = new Dictionary<Transform, Vector3>();
            foreach (Transform worldObject in fixedWorldObjects)
                originalPositions.Add(worldObject, worldObject.position);

            Assert.That(droneOperator.TryActivate(), Is.True);
            // Step 12-9's camera map-bounds clamp: the Drone launches from the Player's formal
            // south-lane spawn, so an offset further south would push the camera's exact-follow
            // assertion below into clamped territory. North instead keeps this comfortably inside
            // the unclamped zone while still moving the Drone clearly apart from other objects.
            droneOperator.ActiveDroneTransform.position += new Vector3(6f, 4f, 0f);
            cameraFollow.Tick();
            fog.RefreshNow();

            // Fix 2: the overlay's own transform is fixed over the map (see class remarks), so
            // "follows the Drone" is now verified via the actual bright region, not the overlay's
            // transform -- there's no offset left to double-add on the fog side at all anymore.
            Assert.That(IsVisible(fog.SampleWorldPosition(droneOperator.ActiveDroneTransform.position)), Is.True,
                "Fog follows the Drone in world space.");
            AssertSameXY(Camera.main.transform.position, droneOperator.ActiveDroneTransform.position,
                "Camera follows the same Drone world position.");
            foreach (KeyValuePair<Transform, Vector3> entry in originalPositions)
                Assert.That(entry.Key.position, Is.EqualTo(entry.Value),
                    $"{entry.Key.name} world position must not move with Drone vision.");
        }

        [UnityTest]
        public IEnumerator TestC_BrightWorldRadiusEqualsDetectionRadius_AndSurvivesCameraSizeChange()
        {
            yield return LoadScene();

            var droneOperator = GameObject.Find("Player").GetComponent<DroneOperator>();
            var fog = Require<FogOfWarRenderer>("FogOfWar");
            Assert.That(droneOperator.TryActivate(), Is.True);
            Drone drone = droneOperator.ActiveDroneTransform.GetComponent<Drone>();
            fog.RefreshNow();

            float visualRadius = ReadProperty<float>(fog, "ActiveVisionRadius");
            float detectionRadius = ReadProperty<float>(drone, "DetectionRadius");
            Assert.That(visualRadius, Is.EqualTo(5f).Within(0.001f));
            Assert.That(visualRadius, Is.EqualTo(detectionRadius).Within(0.001f));

            Vector2 center = drone.transform.position;
            // Step 12-8 moved the Player (and so the Drone's launch point) into the south
            // outdoor lane, a few metres from both the map boundary and the building's
            // exterior wall -- "down" no longer has 6m of clear space. East along the lane does.
            Vector2 clearDirection = Vector2.right;
            Assert.That(IsVisible(fog.SampleWorldPosition(center + clearDirection * 4f)), Is.True);
            Assert.That(IsHidden(fog.SampleWorldPosition(center + clearDirection * 6f)), Is.True);

            Camera.main.orthographicSize *= 1.5f;
            fog.RefreshNow();
            Assert.That(ReadProperty<float>(fog, "ActiveVisionRadius"), Is.EqualTo(visualRadius).Within(0.001f));
            Assert.That(IsVisible(fog.SampleWorldPosition(center + clearDirection * 4f)), Is.True);
            Assert.That(IsHidden(fog.SampleWorldPosition(center + clearDirection * 6f)), Is.True);
        }

        [UnityTest]
        public IEnumerator TestD_VisualRangeMatchesDetectionAndPreservesWallOcclusion()
        {
            yield return LoadScene();

            var droneOperator = GameObject.Find("Player").GetComponent<DroneOperator>();
            var fog = Require<FogOfWarRenderer>("FogOfWar");
            Assert.That(droneOperator.TryActivate(), Is.True);
            Drone drone = droneOperator.ActiveDroneTransform.GetComponent<Drone>();

            var insideGo = new GameObject("Fix20InsideTarget");
            // Same reasoning as TestC: the Drone launches from the Player's formal south-lane
            // spawn, which only has a few clear metres to the south before the map boundary.
            Vector3 clearDirection = Vector3.right;
            insideGo.transform.position = drone.transform.position + clearDirection * 3f;
            insideGo.AddComponent<CircleCollider2D>();
            var inside = insideGo.AddComponent<Detectable>();

            var outsideGo = new GameObject("Fix20OutsideTarget");
            outsideGo.transform.position = drone.transform.position + clearDirection * 6f;
            outsideGo.AddComponent<CircleCollider2D>();
            var outside = outsideGo.AddComponent<Detectable>();
            yield return null;

            drone.Tick(0.01f, Vector2.zero);
            fog.RefreshNow();
            Assert.That(drone.DetectedTargets, Has.Member(inside));
            Assert.That(drone.DetectedTargets, Has.No.Member(outside));
            Assert.That(IsVisible(fog.SampleWorldPosition(inside.transform.position)), Is.True);
            Assert.That(IsHidden(fog.SampleWorldPosition(outside.transform.position)), Is.True);

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            var wall = new GameObject("Fix20Occluder");
            wall.layer = wallLayer;
            wall.transform.position = drone.transform.position + clearDirection * 1.5f;
            wall.transform.localScale = new Vector3(3f, 0.3f, 1f);
            wall.AddComponent<BoxCollider2D>();
            yield return null;

            drone.Tick(0.01f, Vector2.zero);
            fog.RefreshNow();
            Assert.That(drone.DetectedTargets, Has.No.Member(inside));
            Assert.That(IsHidden(fog.SampleWorldPosition(inside.transform.position)), Is.True,
                "The visual range must use the same wall obstruction rule as detection.");
        }

        [UnityTest]
        public IEnumerator TestE_AllOperationEndConditionsRestorePlayerVisionAndCamera()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player");
            var droneOperator = player.GetComponent<DroneOperator>();
            var fog = Require<FogOfWarRenderer>("FogOfWar");
            var cameraFollow = Require<CameraFollow>("Main Camera");
            var droneButton = GameObject.Find("DroneButton").GetComponent<OnScreenButton>();
            Assert.That(typeof(DroneOperator).GetMethod("StopOperating", InstanceFlags), Is.Not.Null,
                "Fix 20 requires a manual operation-end path.");

            // This test's purpose is that the Camera exactly reverts to the Player once Drone
            // operation ends, not Step 12-9's map-bounds clamp -- pin the Player safely away from
            // the clamp's boundary zone, since the formal south-lane spawn sits close enough to
            // the edge that the clamp would otherwise legitimately break exact equality here.
            player.transform.position = Vector3.zero;

            Assert.That(droneOperator.TryActivate(), Is.True);
            droneButton.OnPointerDown(eventData: null);
            yield return null;
            droneButton.OnPointerUp(eventData: null);
            yield return null;
            yield return null;
            AssertRestored(player.transform, droneOperator, fog, cameraFollow, "manual end");

            droneOperator.ResetForNewRound();
            Assert.That(droneOperator.TryActivate(), Is.True);
            droneOperator.ActiveDroneTransform.GetComponent<Drone>().Tick(9f, Vector2.zero);
            AssertRestored(player.transform, droneOperator, fog, cameraFollow, "8-second timeout");

            droneOperator.ResetForNewRound();
            Assert.That(droneOperator.TryActivate(), Is.True);
            droneOperator.ActiveDroneTransform.GetComponent<Drone>().DestroyByHit();
            AssertRestored(player.transform, droneOperator, fog, cameraFollow, "Drone destruction");

            droneOperator.ResetForNewRound();
            Assert.That(droneOperator.TryActivate(), Is.True);
            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            yield return null;

            // Phase 3 Step 3-7: a Player death no longer "restores to the Player" the way the
            // other three end conditions do -- Phase3SpectatorController immediately takes over
            // Camera/Fog and re-centers them on the surviving attacker_bot_01 instead (spec
            // §20.18's "Cameraを生存味方Botへ切り替える"). The Drone/vision-mode assertions
            // AssertRestored still checks (operation stopped, drone vision off) remain valid; only
            // "which Transform Camera/Fog now center on" changes for this specific condition.
            fog.RefreshNow();
            cameraFollow.Tick();
            Assert.That(droneOperator.IsOperatingDrone, Is.False, "Player death");
            Assert.That(ReadProperty<bool>(fog, "IsDroneVisionActive"), Is.False, "Player death");
            var spectatedBot = GameObject.Find("AttackerBot01").transform;
            Assert.That(IsVisible(fog.SampleWorldPosition(spectatedBot.position)), Is.True, "Player death");
            AssertSameXY(cameraFollow.transform.position, spectatedBot.position, "Player death");
        }

        [UnityTest]
        public IEnumerator TestF_HudMinimapAndInputRemainOutsideFogAndInteractive()
        {
            yield return LoadScene();

            Canvas canvas = Require<Canvas>("Canvas");
            GameObject fogObject = GameObject.Find("FogOfWar");
            GameObject minimap = GameObject.Find("Canvas").transform.Find("Minimap").gameObject;
            var droneOperator = GameObject.Find("Player").GetComponent<DroneOperator>();
            Assert.That(droneOperator.TryActivate(), Is.True);

            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(fogObject.GetComponent<SpriteRenderer>(), Is.Not.Null);
            Assert.That(fogObject.GetComponent<Graphic>(), Is.Null);
            Assert.That(fogObject.transform.IsChildOf(canvas.transform), Is.False);
            Assert.That(minimap.activeInHierarchy, Is.True);
            Assert.That(GameObject.Find("DroneButton").GetComponent<Graphic>().raycastTarget, Is.True);
        }

        private static void AssertRestored(
            Transform player,
            DroneOperator droneOperator,
            FogOfWarRenderer fog,
            CameraFollow cameraFollow,
            string condition)
        {
            fog.RefreshNow();
            cameraFollow.Tick();
            Assert.That(droneOperator.IsOperatingDrone, Is.False, condition);
            Assert.That(ReadProperty<bool>(fog, "IsDroneVisionActive"), Is.False, condition);
            // Fix 2: the overlay's own transform no longer tracks the viewer (see class remarks);
            // "vision restored to the Player" is now verified via the actual bright region.
            Assert.That(IsVisible(fog.SampleWorldPosition(player.position)), Is.True, condition);
            AssertSameXY(cameraFollow.transform.position, player.position, condition);
        }
    }
}
