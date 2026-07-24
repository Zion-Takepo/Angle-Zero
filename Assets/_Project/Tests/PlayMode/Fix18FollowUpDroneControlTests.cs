using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Player;
using AngleZero.Recon;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix18 follow-up regressions for the actual play report. These tests deliberately keep
    /// BotAI enabled and drive the real Phase1 scene through the same left-stick action used by
    /// MoveStick. Camera-relative scrolling is checked separately from world-coordinate changes.
    /// </summary>
    public class Fix18FollowUpDroneControlTests : InputTestFixture
    {
        private const float PositionTolerance = 0.001f;

        public override void TearDown()
        {
            UnloadScene();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TestA_MoveStickMovesDroneInSameWorldAndScreenDirection()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadPhase1();

            OnScreenStick moveStick = RequireGameObject("MoveStick").GetComponentInChildren<OnScreenStick>();
            OnScreenStick aimStick = RequireGameObject("AimStick").GetComponentInChildren<OnScreenStick>();
            Assert.IsNotNull(moveStick);
            Assert.IsNotNull(aimStick);
            Assert.That(moveStick.controlPath, Is.EqualTo("<Gamepad>/leftStick"));
            Assert.That(aimStick.controlPath, Is.EqualTo("<Gamepad>/rightStick"));

            yield return LaunchDrone();
            DroneOperator droneOperator = RequireGameObject("Player").GetComponent<DroneOperator>();

            Camera camera = RequireGameObject("Main Camera").GetComponent<Camera>();
            CameraFollow cameraFollow = camera.GetComponent<CameraFollow>();
            Assert.IsNotNull(cameraFollow);
            cameraFollow.enabled = false;

            Vector2[] directions =
            {
                Vector2.up,
                Vector2.down,
                Vector2.left,
                Vector2.right,
            };

            foreach (Vector2 direction in directions)
            {
                Transform drone = droneOperator.ActiveDroneTransform;
                Vector3 worldBefore = drone.position;
                Vector3 screenBefore = camera.WorldToScreenPoint(worldBefore);

                Set(gamepad.leftStick, direction);
                for (int i = 0; i < 5; i++)
                    yield return null;
                Set(gamepad.leftStick, Vector2.zero);
                yield return null;

                Vector2 worldDelta = drone.position - worldBefore;
                Vector2 screenDelta = camera.WorldToScreenPoint(drone.position) - screenBefore;
                Assert.That(Vector2.Dot(worldDelta, direction), Is.GreaterThan(0.01f),
                    $"MoveStick {direction} must move the Drone in the same world direction.");
                Assert.That(Vector2.Dot(screenDelta, direction), Is.GreaterThan(0.01f),
                    $"MoveStick {direction} must project to the same screen direction with a fixed camera.");
                Assert.That(Mathf.Abs(Vector2.Dot(worldDelta, new Vector2(-direction.y, direction.x))),
                    Is.LessThan(PositionTolerance), $"MoveStick {direction} must not introduce a perpendicular world delta.");
            }

            UnloadScene();
        }

        [UnityTest]
        public IEnumerator TestB_PlayerBodyAndAllTargetGeometryRemainStaticDuringDroneOperation()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadPhase1();

            GameObject player = RequireGameObject("Player");
            GameObject bot = RequireGameObject("Bot");
            ConfigureBotOutsideVision(bot, player, new Vector2(0f, 8f));

            yield return LaunchDrone();
            DroneOperator droneOperator = player.GetComponent<DroneOperator>();
            Assert.IsTrue(bot.GetComponent<BotAI>().enabled, "BotAI must remain enabled in the reproduction.");

            var transforms = new Dictionary<Transform, TransformSnapshot>();
            foreach (Transform item in player.GetComponentsInChildren<Transform>(includeInactive: true))
                transforms.Add(item, new TransformSnapshot(item));

            CharacterHitZones hitZones = player.GetComponent<CharacterHitZones>();
            WeaponController weapon = player.GetComponent<WeaponController>();
            Vector2 bodyBefore = hitZones.BodyCenter;
            Vector2 headBefore = hitZones.HeadCenter;
            Vector3 weaponBefore = weapon.transform.position;
            int colliderCount = player.GetComponentsInChildren<Collider2D>(includeInactive: true).Length;

            Vector2[] inputs = { Vector2.down, Vector2.right, Vector2.up, Vector2.left };
            foreach (Vector2 input in inputs)
            {
                Set(gamepad.leftStick, input);
                for (int i = 0; i < 5; i++)
                    yield return null;
            }
            Set(gamepad.leftStick, Vector2.zero);
            yield return null;

            Assert.IsTrue(droneOperator.IsOperatingDrone);
            Assert.That(player.GetComponentsInChildren<Collider2D>(includeInactive: true).Length, Is.EqualTo(colliderCount),
                "Player collider structure must not change during Drone operation.");
            foreach (KeyValuePair<Transform, TransformSnapshot> item in transforms)
                item.Value.AssertUnchanged(item.Key);
            AssertVector2(hitZones.BodyCenter, bodyBefore, "Player body target");
            AssertVector2(hitZones.HeadCenter, headBefore, "Player head target");
            AssertVector3(weapon.transform.position, weaponBefore, "Player weapon");

            UnloadScene();
        }

        [UnityTest]
        public IEnumerator TestC_BotRangeVisionLinecastAndTargetReferenceIgnoreDroneMovement()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadPhase1();

            GameObject player = RequireGameObject("Player");
            GameObject bot = RequireGameObject("Bot");
            BotAI botAI = bot.GetComponent<BotAI>();
            ConfigureBotOutsideVision(bot, player, new Vector2(0f, 8f));

            CharacterHitZones playerZones = player.GetComponent<CharacterHitZones>();
            HealthComponent playerHealth = player.GetComponent<HealthComponent>();
            LayerMask obstructionMask = GetField<LayerMask>(botAI, "obstructionMask");
            float rootDistanceBefore = Vector2.Distance(bot.transform.position, player.transform.position);
            float targetDistanceBefore = Vector2.Distance(bot.transform.position, playerZones.BodyCenter);
            bool clearBefore = LineOfSight.IsClear(bot.transform.position, playerZones.BodyCenter, obstructionMask);
            bool visibleBefore = IsVisible(botAI, playerZones.BodyCenter);
            bool withinVisionRangeBefore =
                targetDistanceBefore <= GetField<float>(botAI, "visionFarRange");

            yield return LaunchDrone();
            DroneOperator droneOperator = player.GetComponent<DroneOperator>();
            Assert.AreSame(playerZones, GetField<CharacterHitZones>(botAI, "targetZones"));
            Assert.AreSame(playerHealth, GetField<HealthComponent>(botAI, "targetHealth"));

            Vector2[] directions = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };
            foreach (Vector2 direction in directions)
            {
                Vector3 droneBefore = droneOperator.ActiveDroneTransform.position;
                Set(gamepad.leftStick, direction);
                for (int i = 0; i < 5; i++)
                    yield return null;
                Set(gamepad.leftStick, Vector2.zero);
                yield return null;

                Assert.That(Vector2.Dot(droneOperator.ActiveDroneTransform.position - droneBefore, direction),
                    Is.GreaterThan(0.01f), $"Drone must move {direction} independently.");
                Assert.That(Vector2.Distance(bot.transform.position, player.transform.position),
                    Is.EqualTo(rootDistanceBefore).Within(PositionTolerance), "Bot-to-Player root distance");
                float targetDistance = Vector2.Distance(bot.transform.position, playerZones.BodyCenter);
                Assert.That(targetDistance, Is.EqualTo(targetDistanceBefore).Within(PositionTolerance),
                    "Bot-to-Player target distance");
                Assert.That(targetDistance <= GetField<float>(botAI, "visionFarRange"),
                    Is.EqualTo(withinVisionRangeBefore), "Bot target range classification");
                Assert.That(LineOfSight.IsClear(bot.transform.position, playerZones.BodyCenter, obstructionMask),
                    Is.EqualTo(clearBefore), "Bot-to-Player Linecast result");
                Assert.That(IsVisible(botAI, playerZones.BodyCenter), Is.EqualTo(visibleBefore),
                    "Bot vision result must be based on the real Player target.");
                Assert.AreSame(playerZones, GetField<CharacterHitZones>(botAI, "targetZones"));
                Assert.AreSame(playerHealth, GetField<HealthComponent>(botAI, "targetHealth"));
                Assert.That(botAI.State, Is.EqualTo(BotState.Searching));
            }

            UnloadScene();
        }

        [UnityTest]
        public IEnumerator TestD_DroneEnteringBotDetectionDoesNotExposeOrDamageStationaryPlayer()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadPhase1();

            GameObject player = RequireGameObject("Player");
            GameObject bot = RequireGameObject("Bot");
            BotAI botAI = bot.GetComponent<BotAI>();
            ConfigureBotOutsideVision(bot, player, new Vector2(0f, 4.2f));

            // This test's purpose is the Bot-detection state machine (does the Drone's mere
            // presence in range wrongly trigger Engaging), not Step 12-11's new Drone wall
            // collision -- (0, 4.2) sits right beside Step 12-5's fixed_central_cover at (0, 4),
            // so the Drone's downward move toward the Bot would otherwise be blocked immediately
            // at launch by real map geometry this test was never written against.
            GameObject.Find("Stage12_5_Interior_Generated").SetActive(false);

            CharacterHitZones playerZones = player.GetComponent<CharacterHitZones>();
            HealthComponent playerHealth = player.GetComponent<HealthComponent>();
            WeaponController botWeapon = bot.GetComponent<WeaponController>();
            int shotCount = 0;
            botWeapon.ShotFired += (_, __) => shotCount++;

            Assert.IsFalse(IsVisible(botAI, playerZones.BodyCenter), "Precondition: Bot must not initially see Player.");
            float healthBefore = playerHealth.CurrentHealth;
            Vector3 playerBefore = player.transform.position;
            yield return LaunchDrone();
            DroneOperator droneOperator = player.GetComponent<DroneOperator>();

            Set(gamepad.leftStick, Vector2.down);
            for (int i = 0; i < 30; i++)
                yield return null;
            Set(gamepad.leftStick, Vector2.zero);
            yield return null;

            Assert.That(droneOperator.ActiveDroneTransform.position.y, Is.LessThan(playerBefore.y - 0.1f),
                "Drone must move down into the Bot's detection area.");
            AssertVector3(player.transform.position, playerBefore, "Player root while Drone approaches Bot");
            Assert.That(botAI.State, Is.EqualTo(BotState.Searching),
                "Bot must not engage merely because the Drone entered its detection area.");
            Assert.That(shotCount, Is.Zero, "Bot must not fire at the Drone as though it were Player.");
            Assert.That(playerHealth.CurrentHealth, Is.EqualTo(healthBefore),
                "Stationary Player outside vision must not take damage.");
            Assert.AreSame(playerZones, GetField<CharacterHitZones>(botAI, "targetZones"),
                "Bot target reference must remain the actual Player.");

            UnloadScene();
        }

        [UnityTest]
        public IEnumerator TestE_CameraFollowsDroneWithoutMovingPlayerBotOrWorldObjects()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadPhase1();

            GameObject player = RequireGameObject("Player");
            GameObject bot = RequireGameObject("Bot");
            // This test's purpose is the exact 1:1 camera/Drone world-delta scrolling mechanic,
            // not Step 12-9's map-bounds clamp -- (20,20) (this helper's third argument repositions
            // the Player, not an offset from Bot) sat close enough to the clamp's boundary zone to
            // legitimately break the exact-delta assertions below, so move it just far enough
            // from the origin-placed Bot to keep the "outside vision" precondition (>15m) while
            // staying safely inside the clamp's unclamped zone.
            ConfigureBotOutsideVision(bot, player, new Vector2(8f, 15f));
            Assert.IsTrue(bot.GetComponent<BotAI>().enabled, "BotAI must remain enabled.");

            GameObject cameraObject = RequireGameObject("Main Camera");
            Camera camera = cameraObject.GetComponent<Camera>();
            var fixedObjects = new Dictionary<Transform, Vector3>();
            foreach (Transform playerTransform in player.GetComponentsInChildren<Transform>(includeInactive: true))
                fixedObjects[playerTransform] = playerTransform.position;
            fixedObjects[bot.transform] = bot.transform.position;
            AddWorldSnapshot(fixedObjects, "Stage12_4_Generated");
            AddWorldSnapshot(fixedObjects, "Stage12_5_Interior_Generated");
            AddWorldSnapshot(fixedObjects, "Stage12_6_DestructibleWalls_Generated");
            AddWorldSnapshot(fixedObjects, "BombSite_A");
            AddWorldSnapshot(fixedObjects, "BombSite_B");

            yield return LaunchDrone();
            DroneOperator droneOperator = player.GetComponent<DroneOperator>();
            Transform drone = droneOperator.ActiveDroneTransform;
            Vector3 droneBefore = drone.position;
            Vector3 cameraBefore = cameraObject.transform.position;
            Vector3 viewportBefore = camera.WorldToViewportPoint(drone.position);

            Set(gamepad.leftStick, new Vector2(1f, -1f).normalized);
            for (int i = 0; i < 10; i++)
                yield return null;
            Set(gamepad.leftStick, Vector2.zero);
            yield return null;

            Vector3 droneDelta = drone.position - droneBefore;
            Vector3 cameraDelta = cameraObject.transform.position - cameraBefore;
            Assert.That(droneDelta.magnitude, Is.GreaterThan(0.01f));
            AssertVector2(cameraDelta, droneDelta, "Camera/Drone world delta");
            AssertVector2(camera.WorldToViewportPoint(drone.position), viewportBefore,
                "Drone screen position while Camera follows");
            foreach (KeyValuePair<Transform, Vector3> item in fixedObjects)
                AssertVector3(item.Key.position, item.Value, $"{item.Key.name} world position");

            UnloadScene();
        }

        private static IEnumerator LoadPhase1()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator LaunchDrone()
        {
            GameObject player = RequireGameObject("Player");
            OnScreenButton button = RequireGameObject("DroneButton").GetComponent<OnScreenButton>();
            Assert.IsNotNull(button);
            button.OnPointerDown(eventData: null);
            yield return null;
            button.OnPointerUp(eventData: null);
            yield return null;
            yield return null;
            DroneOperator result = player.GetComponent<DroneOperator>();
            Assert.IsNotNull(result);
            Assert.IsTrue(result.IsOperatingDrone, "DroneButton must launch the real Drone prefab.");
        }

        private static void ConfigureBotOutsideVision(GameObject bot, GameObject player, Vector2 playerPosition)
        {
            bot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            player.transform.position = playerPosition;
            BotAI botAI = bot.GetComponent<BotAI>();
            SetField(botAI, "facingDirection", Vector2.right);
            botAI.Tick(0f);
            Assert.IsTrue(botAI.enabled);
            Assert.That(botAI.State, Is.EqualTo(BotState.Searching),
                "Precondition: Player must be outside the Bot's current detection shape.");
        }

        private static bool IsVisible(BotAI botAI, Vector2 point)
        {
            return VisionShape.IsPointVisible(
                botAI.transform.position,
                botAI.FacingDirection,
                point,
                GetField<float>(botAI, "visionNearRadius"),
                GetField<float>(botAI, "visionFarConeHalfAngleDegrees"),
                GetField<float>(botAI, "visionFarRange"),
                GetField<LayerMask>(botAI, "obstructionMask"));
        }

        private static T GetField<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Missing field {target.GetType().Name}.{name}");
            return (T)field.GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Missing field {target.GetType().Name}.{name}");
            field.SetValue(target, value);
        }

        private static GameObject RequireGameObject(string name)
        {
            GameObject result = GameObject.Find(name);
            Assert.IsNotNull(result, $"Real scene object '{name}' must exist.");
            return result;
        }

        private static void AddWorldSnapshot(IDictionary<Transform, Vector3> snapshots, string name)
        {
            Transform item = RequireGameObject(name).transform;
            snapshots[item] = item.position;
        }

        private static void UnloadScene()
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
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

        private readonly struct TransformSnapshot
        {
            private readonly Vector3 position;
            private readonly Quaternion rotation;
            private readonly Vector3 localScale;

            public TransformSnapshot(Transform transform)
            {
                position = transform.position;
                rotation = transform.rotation;
                localScale = transform.localScale;
            }

            public void AssertUnchanged(Transform transform)
            {
                AssertVector3(transform.position, position, $"{transform.name} position");
                Assert.That(Quaternion.Angle(transform.rotation, rotation), Is.LessThan(PositionTolerance),
                    $"{transform.name} rotation");
                AssertVector3(transform.localScale, localScale, $"{transform.name} scale");
            }
        }
    }
}
