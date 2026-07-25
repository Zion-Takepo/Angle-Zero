using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12-2 real-scene movement verification. Uses the actual Player instance and the actual
    /// Step 12-1 Wall prefab instance saved in Phase1.unity, driven through the real Move action.
    /// </summary>
    public class PlayerWallFootprintTests : InputTestFixture
    {
        private const float ContactTolerance = 0.01f;
        // Above Input System's default stick deadzone while still slow enough to resolve contact
        // within the 0.01m physics tolerance.
        private const float SlowApproachMagnitude = 0.2f;
        private const int MaxApproachFrames = 300;

        public override void TearDown()
        {
            Time.captureDeltaTime = 0f;
            UnloadScene();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TestB_ActualPlayerPrefab_StopsVisuallyFlushOnBothSidesOfVerticalWall()
        {
            Time.captureDeltaTime = 1f / 120f;
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadPhase1();
            GameObject player = RequireGameObject("Player");
            GameObject wall = RequireActualWall();

            yield return AssertApproach(player, wall, gamepad, Vector2.right, new Vector3(0.3f, 3f, 1f));
            yield return AssertApproach(player, wall, gamepad, Vector2.left, new Vector3(0.3f, 3f, 1f));
        }

        [UnityTest]
        public IEnumerator TestC_ActualPlayerPrefab_StopsVisuallyFlushOnBothSidesOfHorizontalWall()
        {
            Time.captureDeltaTime = 1f / 120f;
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadPhase1();
            GameObject player = RequireGameObject("Player");
            GameObject wall = RequireActualWall();

            yield return AssertApproach(player, wall, gamepad, Vector2.up, new Vector3(3f, 0.3f, 1f));
            yield return AssertApproach(player, wall, gamepad, Vector2.down, new Vector3(3f, 0.3f, 1f));
        }

        [UnityTest]
        public IEnumerator TestE_Phase1PlayerWallContact_PreservesCombatAndBotTargetCoordinates()
        {
            Time.captureDeltaTime = 1f / 120f;
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadPhase1();

            GameObject player = RequireGameObject("Player");
            GameObject bot = RequireGameObject("Bot");
            GameObject wall = RequireActualWall();
            CharacterHitZones zones = player.GetComponent<CharacterHitZones>();
            BotAI botAI = bot.GetComponent<BotAI>();
            Assert.IsNotNull(zones);
            Assert.IsNotNull(botAI);
            Assert.AreSame(zones, GetField<CharacterHitZones>(botAI, "targetZones"),
                "Bot must retain the actual Player CharacterHitZones target.");

            yield return AssertApproach(player, wall, gamepad, Vector2.up, new Vector3(3f, 0.3f, 1f));

            AssertVector2(zones.BodyCenter, player.transform.position, "Body shot/Bot target center");
            AssertVector2(zones.HeadCenter, player.transform.position, "Head shot center");
            Assert.AreSame(zones, GetField<CharacterHitZones>(botAI, "targetZones"));
            AssertVector2(
                GetField<CharacterHitZones>(botAI, "targetZones").BodyCenter,
                player.transform.position,
                "Bot target position");

            WeaponController weapon = player.GetComponent<WeaponController>();
            PlayerCombat combat = player.GetComponent<PlayerCombat>();
            PeekController peek = player.GetComponent<PeekController>();
            Assert.IsNotNull(weapon);
            Assert.IsNotNull(combat);
            Assert.IsNotNull(peek);
            Assert.AreSame(player.transform, weapon.transform, "Weapon firing origin remains Player root.");
            Assert.AreSame(player.transform, combat.transform, "PlayerCombat firing origin remains Player root.");

            peek.Apply(peeking: true);
            AssertVector2(zones.BodyCenter, (Vector2)player.transform.position + Vector2.right * 0.5f,
                "Scene peeking body center");
            AssertVector2(zones.HeadCenter, (Vector2)player.transform.position + Vector2.right * 0.8f,
                "Scene peeking head center");
            peek.Apply(peeking: false);
            AssertVector2(zones.BodyCenter, player.transform.position, "Scene restored body center");
            AssertVector2(zones.HeadCenter, player.transform.position, "Scene restored head center");
        }

        private IEnumerator AssertApproach(
            GameObject player,
            GameObject wall,
            Gamepad gamepad,
            Vector2 approachDirection,
            Vector3 wallScale)
        {
            wall.transform.SetParent(null);
            wall.transform.SetPositionAndRotation(new Vector3(100f, 100f, 0f), Quaternion.identity);
            wall.transform.localScale = wallScale;
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Physics2D.SyncTransforms();
            yield return null;

            SpriteRenderer wallRenderer = wall.GetComponent<SpriteRenderer>();
            BoxCollider2D wallCollider = wall.GetComponent<BoxCollider2D>();
            PlayerController controller = player.GetComponent<PlayerController>();
            Assert.IsNotNull(wallRenderer);
            Assert.IsNotNull(wallCollider);
            Assert.IsNotNull(controller);
            AssertBounds2D(wallRenderer.bounds, wallCollider.bounds, "Step 12-1 wall");

            float movementRadius = GetField<float>(controller, "collisionRadius");
            float wallHalfThickness = Mathf.Abs(approachDirection.x) > 0f
                ? wallCollider.bounds.extents.x
                : wallCollider.bounds.extents.y;
            Vector2 wallCenter = wallCollider.bounds.center;
            Vector2 start = wallCenter
                - approachDirection * (wallHalfThickness + movementRadius + 0.2f);
            player.transform.position = start;
            Physics2D.SyncTransforms();

            Set(gamepad.leftStick, approachDirection * SlowApproachMagnitude);
            int stationaryFrames = 0;
            bool hasMoved = false;
            Vector3 previous = player.transform.position;
            for (int i = 0; i < MaxApproachFrames && stationaryFrames < 3; i++)
            {
                yield return null;
                float delta = Vector2.Distance(player.transform.position, previous);
                if (delta >= 0.0000001f)
                {
                    hasMoved = true;
                    stationaryFrames = 0;
                }
                else if (hasMoved)
                {
                    stationaryFrames++;
                }
                previous = player.transform.position;
            }
            Set(gamepad.leftStick, Vector2.zero);
            yield return null;

            Assert.IsTrue(hasMoved, $"Player never began moving toward {approachDirection}.");
            Assert.That(stationaryFrames, Is.GreaterThanOrEqualTo(3),
                $"Player did not stop against wall while approaching {approachDirection}.");

            Bounds visualBounds = CombinedVisibleBounds(player);
            float visibleGap = VisibleGap(visualBounds, wallRenderer.bounds, approachDirection);
            Assert.That(Mathf.Abs(visibleGap), Is.LessThanOrEqualTo(ContactTolerance),
                $"Visible Player/wall gap for approach {approachDirection} was {visibleGap:F4}m.");

            LayerMask blockingMask = GetField<LayerMask>(controller, "blockingMask");
            Assert.IsNull(
                Physics2D.OverlapCircle(player.transform.position, movementRadius, blockingMask),
                "The accepted Player position must not penetrate the wall collider.");
            Assert.IsNotNull(
                Physics2D.OverlapCircle(
                    (Vector2)player.transform.position + approachDirection * 0.02f,
                    movementRadius,
                    blockingMask),
                "A small additional movement toward the wall must be rejected by collision.");
        }

        private static float VisibleGap(Bounds player, Bounds wall, Vector2 approachDirection)
        {
            if (approachDirection == Vector2.right)
                return wall.min.x - player.max.x;
            if (approachDirection == Vector2.left)
                return player.min.x - wall.max.x;
            if (approachDirection == Vector2.up)
                return wall.min.y - player.max.y;
            return player.min.y - wall.max.y;
        }

        private static Bounds CombinedVisibleBounds(GameObject player)
        {
            SpriteRenderer[] renderers = player
                .GetComponentsInChildren<SpriteRenderer>(includeInactive: true)
                .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy)
                .ToArray();
            Assert.That(renderers.Length, Is.GreaterThan(0));
            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);
            return combined;
        }

        private static IEnumerator LoadPhase1()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
        }

        private static GameObject RequireActualWall()
        {
            GameObject root = RequireGameObject("Stage12_4_Generated")
                .transform.Find("OuterWalls").gameObject;
            BoxCollider2D collider = root.GetComponentInChildren<BoxCollider2D>();
            Assert.IsNotNull(collider, "Phase1 must contain an instance of the actual Wall.prefab.");
            return collider.gameObject;
        }

        private static GameObject RequireGameObject(string name)
        {
            GameObject result = GameObject.Find(name);
            Assert.IsNotNull(result, $"Real scene object '{name}' must exist.");
            return result;
        }

        private static T GetField<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Missing field {target.GetType().Name}.{name}");
            return (T)field.GetValue(target);
        }

        private static void AssertBounds2D(Bounds actual, Bounds expected, string context)
        {
            Assert.That(actual.center.x, Is.EqualTo(expected.center.x).Within(0.0001f), $"{context} center X");
            Assert.That(actual.center.y, Is.EqualTo(expected.center.y).Within(0.0001f), $"{context} center Y");
            Assert.That(actual.size.x, Is.EqualTo(expected.size.x).Within(0.0001f), $"{context} size X");
            Assert.That(actual.size.y, Is.EqualTo(expected.size.y).Within(0.0001f), $"{context} size Y");
        }

        private static void AssertVector2(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(0.0001f), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(0.0001f), $"{context} Y");
        }

        private static void UnloadScene()
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }
    }
}
