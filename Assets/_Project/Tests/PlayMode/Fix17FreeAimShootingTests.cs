using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix17 regression coverage for the real input -> facing -> PlayerCombat -> WeaponController
    /// -> TracerEffect path, plus the target-free directional shot's real Physics2D wall stop.
    /// </summary>
    public class Fix17FreeAimShootingTests : InputTestFixture
    {
        private const float PositionTolerance = 0.001f;

        private static readonly FieldInfo WeaponDefinitionField =
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo TracerRendererField =
            typeof(TracerEffect).GetField("tracerRenderer", BindingFlags.NonPublic | BindingFlags.Instance);

        private static void UnloadScene()
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator RealScene_FiresAndDisplaysTracerAwayFromTheBot()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            GameObject player = GameObject.Find("Player");
            GameObject bot = GameObject.Find("Bot");
            Assert.IsNotNull(player);
            Assert.IsNotNull(bot);

            var weapon = player.GetComponent<WeaponController>();
            var tracer = player.GetComponent<TracerEffect>();
            var botHealth = bot.GetComponent<HealthComponent>();
            Assert.IsNotNull(weapon);
            Assert.IsNotNull(tracer);
            Assert.IsNotNull(botHealth);
            tracer.Tick(0f);

            Set(gamepad.rightStick, Vector2.left);
            yield return null;
            yield return null;
            Assert.That(Vector2.Dot(player.transform.right, Vector2.left), Is.GreaterThan(0.999f),
                "The real aim input must rotate the player to face left before firing.");

            float botHealthBefore = botHealth.CurrentHealth;
            int shotCount = 0;
            Vector2 shotOrigin = default;
            Vector2 shotEnd = default;
            weapon.ShotFired += (origin, end) =>
            {
                shotCount++;
                shotOrigin = origin;
                shotEnd = end;
            };

            Set(gamepad.rightTrigger, 1f);
            yield return null;
            yield return null;
            Set(gamepad.rightTrigger, 0f);

            Assert.That(shotCount, Is.EqualTo(1),
                "One fire-input frame must produce one shot even though the Bot is not in the aim direction.");
            AssertVector2(shotOrigin, player.transform.position, "shot origin / muzzle");
            Assert.That(Vector2.Dot((shotEnd - shotOrigin).normalized, Vector2.left), Is.GreaterThan(0.999f),
                "The shot must follow the player's facing rather than redirect toward the Bot.");
            Assert.That(botHealth.CurrentHealth, Is.EqualTo(botHealthBefore),
                "The off-aim Bot must not take damage.");

            var weaponDefinition = (WeaponDefinition)WeaponDefinitionField.GetValue(weapon);
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;
            Vector2 rangeEnd = shotOrigin + Vector2.left * weaponDefinition.effectiveRangeStaticMeters;
            RaycastHit2D wallHit = Physics2D.Linecast(shotOrigin, rangeEnd, wallMask);
            Vector2 expectedEnd = wallHit.collider == null ? rangeEnd : wallHit.point;
            AssertVector2(shotEnd, expectedEnd, "shot endpoint");

            Assert.IsTrue(tracer.IsTracerVisible,
                "The existing tracer must be visible for an empty-direction shot.");
            var tracerRenderer = (SpriteRenderer)TracerRendererField.GetValue(tracer);
            Assert.IsNotNull(tracerRenderer);
            Assert.IsTrue(tracerRenderer.enabled);
            Assert.That(tracerRenderer.sortingOrder, Is.EqualTo(10));

            float tracerLength = tracerRenderer.transform.localScale.x;
            Vector2 renderedStart =
                (Vector2)tracerRenderer.transform.position
                - (Vector2)tracerRenderer.transform.right * (tracerLength * 0.5f);
            Vector2 renderedEnd =
                (Vector2)tracerRenderer.transform.position
                + (Vector2)tracerRenderer.transform.right * (tracerLength * 0.5f);
            AssertVector2(renderedStart, shotOrigin, "rendered tracer start");
            AssertVector2(renderedEnd, shotEnd, "rendered tracer end");

            Camera mainCamera = Camera.main;
            Assert.IsNotNull(mainCamera);
            Vector3 originViewport = mainCamera.WorldToViewportPoint(shotOrigin);
            Assert.That(originViewport.x, Is.InRange(0f, 1f));
            Assert.That(originViewport.y, Is.InRange(0f, 1f),
                "The tracer begins at the on-screen player and is on a camera-visible layer.");
            Assert.That(mainCamera.cullingMask & (1 << tracerRenderer.gameObject.layer), Is.Not.EqualTo(0));

            UnloadScene();
        }

        [UnityTest]
        public IEnumerator TargetFreeDirectionalShot_StopsAtFixedWall()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            Assert.That(wallLayer, Is.Not.EqualTo(-1));
            LayerMask wallMask = 1 << wallLayer;

            var shooter = new GameObject("Shooter");
            shooter.transform.position = new Vector3(100f, 100f, 0f);
            var weapon = shooter.AddComponent<WeaponController>();
            var weaponDefinition = ScriptableObject.CreateInstance<WeaponDefinition>();
            weaponDefinition.weaponName = "Fix17 Test";
            weaponDefinition.bodyDamage = 28f;
            weaponDefinition.fireInterval = 0.1f;
            weaponDefinition.staticConeHalfAngleDegrees = 3f;
            weaponDefinition.fullMoveConeHalfAngleDegrees = 18f;
            weaponDefinition.effectiveRangeStaticMeters = 12f;
            WeaponDefinitionField.SetValue(weapon, weaponDefinition);

            var wall = new GameObject("FixedWall");
            wall.layer = wallLayer;
            wall.transform.position = new Vector3(103f, 100f, 0f);
            wall.AddComponent<BoxCollider2D>();
            Physics2D.SyncTransforms();
            yield return null;

            Vector2? shotEnd = null;
            weapon.ShotFired += (origin, end) => shotEnd = end;

            bool fired = weapon.TryFireInDirection(Vector2.right, wallMask);

            Assert.IsTrue(fired);
            Assert.That(shotEnd, Is.Not.Null);
            Assert.That(shotEnd.Value.x, Is.EqualTo(102.5f).Within(PositionTolerance),
                "The tracer must end at the near face of the fixed wall.");
            Assert.That(shotEnd.Value.y, Is.EqualTo(100f).Within(PositionTolerance));

            Object.DestroyImmediate(shooter);
            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(weaponDefinition);
        }

        private static void AssertVector2(Vector2 actual, Vector2 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(PositionTolerance), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(PositionTolerance), $"{context} Y");
        }
    }
}
