using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12-2 static verification against the real Player prefab. Visual footprint means the
    /// combined world bounds of every enabled SpriteRenderer that represents the Player body.
    /// Combat HitZones remain an independent geometry contract from movement collision.
    /// </summary>
    public class PlayerPrefabFootprintGeometryTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private const float StaticTolerance = 0.0001f;
        private const float ExpectedNativeSpriteSize = 0.2f;
        private const float ExpectedPlayerScale = 1.6f;
        private const float ExpectedVisualDiameter = ExpectedNativeSpriteSize * ExpectedPlayerScale;

        [Test]
        public void TestA_ActualPlayerPrefab_CombinedVisualFootprintMatchesMovementFootprint()
        {
            GameObject player = InstantiatePlayerPrefab();
            try
            {
                SpriteRenderer[] renderers = VisiblePlayerRenderers(player);
                Assert.That(renderers.Length, Is.EqualTo(2),
                    "The body and facing/head marker must both participate in the visible footprint.");

                foreach (SpriteRenderer renderer in renderers)
                {
                    Assert.That(renderer.sprite, Is.Not.Null);
                    Assert.That(renderer.sprite.bounds.size.x,
                        Is.EqualTo(ExpectedNativeSpriteSize).Within(StaticTolerance),
                        $"{renderer.name} native sprite width");
                    Assert.That(renderer.sprite.bounds.size.y,
                        Is.EqualTo(ExpectedNativeSpriteSize).Within(StaticTolerance),
                        $"{renderer.name} native sprite height");
                    Assert.That(renderer.sprite.pixelsPerUnit, Is.EqualTo(200f).Within(StaticTolerance),
                        $"{renderer.name} Pixels Per Unit");
                    Assert.That(renderer.drawMode, Is.EqualTo(SpriteDrawMode.Simple),
                        "Simple drawing is retained; movement must match the intentionally small placeholder.");
                }

                AssertVector3(
                    player.transform.localScale,
                    new Vector3(ExpectedPlayerScale, ExpectedPlayerScale, ExpectedPlayerScale),
                    "Player root scale");

                Bounds visualBounds = CombineBounds(renderers.Select(renderer => renderer.bounds).ToArray());
                float movementRadius = GetField<float>(player.GetComponent<PlayerController>(), "collisionRadius");
                Assert.That(Physics2D.defaultContactOffset,
                    Is.EqualTo(0.01f).Within(StaticTolerance),
                    "The authored movement radius assumes the project's 0.01m Physics2D contact offset.");
                float movementDiameter =
                    (movementRadius + Physics2D.defaultContactOffset) * 2f;

                Assert.That(visualBounds.center.x,
                    Is.EqualTo(player.transform.position.x).Within(StaticTolerance),
                    "Combined visual footprint must be centered on the movement probe X.");
                Assert.That(visualBounds.center.y,
                    Is.EqualTo(player.transform.position.y).Within(StaticTolerance),
                    "Combined visual footprint must be centered on the movement probe Y.");
                Assert.That(visualBounds.size.x,
                    Is.EqualTo(ExpectedVisualDiameter).Within(StaticTolerance),
                    "All visible Player sprites must stay inside the authored 0.32m body silhouette.");
                Assert.That(visualBounds.size.y,
                    Is.EqualTo(ExpectedVisualDiameter).Within(StaticTolerance));
                Assert.That(movementDiameter,
                    Is.EqualTo(visualBounds.size.x).Within(StaticTolerance),
                    "Effective movement diameter, including Physics2D contact offset, must match visible width.");
                Assert.That(movementDiameter,
                    Is.EqualTo(visualBounds.size.y).Within(StaticTolerance),
                    "Effective movement diameter, including Physics2D contact offset, must match visible height.");
                Assert.That(visualBounds.size.x, Is.LessThanOrEqualTo(0.5f),
                    "Step 12-2 must not enlarge the Player into an oversized map object.");
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void TestD_ActualPlayerPrefab_CombatHitZonesAndPeekCentersRemainSpecified()
        {
            GameObject player = InstantiatePlayerPrefab();
            try
            {
                CharacterHitZones zones = player.GetComponent<CharacterHitZones>();
                PeekController peek = player.GetComponent<PeekController>();
                PlayerController controller = player.GetComponent<PlayerController>();
                Assert.IsNotNull(zones);
                Assert.IsNotNull(peek);
                Assert.IsNotNull(controller);

                Transform bodyAnchor = GetField<Transform>(zones, "bodyAnchor");
                Transform headAnchor = GetField<Transform>(zones, "headAnchor");
                Assert.That(zones.HeadRadius, Is.EqualTo(0.15f).Within(StaticTolerance));
                Assert.That(zones.BodyRadius, Is.EqualTo(0.4f).Within(StaticTolerance));
                AssertVector3(bodyAnchor.localPosition, Vector3.zero, "BodyAnchor local position");
                AssertVector3(headAnchor.localPosition, Vector3.zero, "HeadAnchor local position");
                AssertVector2(zones.BodyCenter, player.transform.position, "Body shot center");
                AssertVector2(zones.HeadCenter, player.transform.position, "Head shot center");
                Assert.That(GetField<float>(controller, "moveSpeed"),
                    Is.EqualTo(4f).Within(StaticTolerance), "Player move speed");

                peek.Apply(peeking: true);
                AssertVector2(
                    zones.BodyCenter,
                    (Vector2)player.transform.position + Vector2.right * 0.5f,
                    "Peeking body center");
                AssertVector2(
                    zones.HeadCenter,
                    (Vector2)player.transform.position + Vector2.right * 0.8f,
                    "Peeking head center");

                peek.Apply(peeking: false);
                AssertVector2(zones.BodyCenter, player.transform.position, "Restored body center");
                AssertVector2(zones.HeadCenter, player.transform.position, "Restored head center");
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        private static GameObject InstantiatePlayerPrefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, $"Could not load real prefab at {PlayerPrefabPath}.");
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        private static SpriteRenderer[] VisiblePlayerRenderers(GameObject player) =>
            player.GetComponentsInChildren<SpriteRenderer>(includeInactive: true)
                .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy)
                .ToArray();

        private static Bounds CombineBounds(Bounds[] bounds)
        {
            Assert.That(bounds.Length, Is.GreaterThan(0));
            Bounds combined = bounds[0];
            for (int i = 1; i < bounds.Length; i++)
                combined.Encapsulate(bounds[i]);
            return combined;
        }

        private static T GetField<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Missing field {target.GetType().Name}.{name}");
            return (T)field.GetValue(target);
        }

        private static void AssertVector2(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(StaticTolerance), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(StaticTolerance), $"{context} Y");
        }

        private static void AssertVector3(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(StaticTolerance), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(StaticTolerance), $"{context} Y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(StaticTolerance), $"{context} Z");
        }
    }
}
