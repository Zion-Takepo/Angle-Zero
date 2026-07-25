using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Environment;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12-1 spatial verification against the real prefab instances saved in Phase1.unity.
    /// Every sampled point compares visible remnant/hole geometry with real Linecast and overlap
    /// results, because outer bounds alone cannot distinguish a solid panel from a centered hole.
    /// </summary>
    public class WallPrefabVisualPhysicsTests : InputTestFixture
    {
        private const float BoundsTolerance = 0.0001f;
        private const float MovementProbeRadius = 0.01f;
        private const int GridIntervals = 100;

        private static void UnloadScene()
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator ActualFixedWallPrefab_VerticalAndHorizontal_VisibleGridMatchesPhysics()
        {
            InputSystem.AddDevice<Gamepad>();
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            GameObject generatedRoot = GameObject.Find("Stage12_4_Generated")
                ?.transform.Find("OuterWalls")?.gameObject;
            Assert.IsNotNull(generatedRoot);
            GameObject source = generatedRoot.GetComponentInChildren<BoxCollider2D>()?.gameObject;
            Assert.IsNotNull(source, "The scene must contain an instance of the actual Wall.prefab.");

            Vector3[] scales =
            {
                new(0.3f, 3f, 1f),
                new(3f, 0.3f, 1f),
            };

            for (int i = 0; i < scales.Length; i++)
            {
                GameObject wall = Object.Instantiate(source);
                wall.name = i == 0 ? "ActualWall_Vertical" : "ActualWall_Horizontal";
                wall.transform.SetParent(null);
                wall.transform.position = new Vector3(100f + i * 10f, 100f, 0f);
                wall.transform.localScale = scales[i];
                Physics2D.SyncTransforms();
                yield return null;

                AssertFixedWallGeometry(wall, i == 0 ? "vertical" : "horizontal");
                Object.DestroyImmediate(wall);
            }

            UnloadScene();
        }

        [UnityTest]
        public IEnumerator ActualDestructibleWallPrefab_AllStatesAndOrientations_VisibleGridMatchesPhysics()
        {
            InputSystem.AddDevice<Gamepad>();
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            GameObject source = GameObject
                .Find("Stage12_6_DestructibleWalls_Generated")
                ?.GetComponentInChildren<DestructibleWall>()?.gameObject;
            Assert.IsNotNull(source, "The scene must contain an instance of the actual DestructibleWall.prefab.");

            Vector3[] scales =
            {
                new(0.3f, 3f, 1f),
                new(3f, 0.3f, 1f),
            };

            for (int i = 0; i < scales.Length; i++)
            {
                GameObject wallObject = Object.Instantiate(source);
                string orientation = i == 0 ? "vertical" : "horizontal";
                wallObject.name = $"ActualDestructibleWall_{orientation}";
                wallObject.transform.position = new Vector3(100f + i * 10f, 120f, 0f);
                wallObject.transform.localScale = scales[i];

                var wall = wallObject.GetComponent<DestructibleWall>();
                Assert.IsNotNull(wall);
                wall.InitializeGeometry();
                yield return null;

                AssertDestructibleWallGeometry(wall, orientation, WallState.Intact);

                wall.ApplyBreachItem();
                yield return null;
                AssertDestructibleWallGeometry(wall, orientation, WallState.SmallHole);

                wall.ApplyBreachItem();
                yield return null;
                AssertDestructibleWallGeometry(wall, orientation, WallState.LargeHole);

                Object.DestroyImmediate(wallObject);
            }

            UnloadScene();
        }

        private static void AssertFixedWallGeometry(GameObject wall, string orientation)
        {
            var renderer = wall.GetComponent<SpriteRenderer>();
            var collider = wall.GetComponent<BoxCollider2D>();
            Assert.IsNotNull(renderer);
            Assert.IsNotNull(collider);
            AssertBounds2D(renderer.bounds, collider.bounds, $"{orientation} fixed wall outer bounds");

            LayerMask wallMask = 1 << wall.layer;
            for (int i = -GridIntervals / 2 + 1; i < GridIntervals / 2; i++)
            {
                float normalizedLongAxis = i / (GridIntervals / 2f);
                Vector2 point = PointAlongLongAxis(collider.bounds, normalizedLongAxis);
                bool visible = Contains2D(renderer.bounds, point);
                bool shotBlocked = IsLinecastBlocked(collider.bounds, point, wallMask);
                bool movementBlocked = Physics2D.OverlapPoint(point, wallMask) != null;

                Assert.That(shotBlocked, Is.EqualTo(visible),
                    $"{orientation} fixed wall shot mismatch at normalized {normalizedLongAxis:F2}");
                Assert.That(movementBlocked, Is.EqualTo(visible),
                    $"{orientation} fixed wall movement mismatch at normalized {normalizedLongAxis:F2}");
            }

            Assert.IsNotNull(
                Physics2D.OverlapCircle(collider.bounds.center, MovementProbeRadius, wallMask),
                $"{orientation} fixed wall must block a character-sized movement probe at its center.");
        }

        private static void AssertDestructibleWallGeometry(
            DestructibleWall wall, string orientation, WallState expectedState)
        {
            Assert.That(wall.State, Is.EqualTo(expectedState));

            SpriteRenderer[] renderers = wall.GetComponentsInChildren<SpriteRenderer>();
            BoxCollider2D[] occlusionColliders = renderers
                .Select(renderer => renderer.GetComponent<BoxCollider2D>())
                .ToArray();
            Assert.That(renderers.Length, Is.EqualTo(2));
            Assert.That(occlusionColliders, Has.None.Null);

            Bounds visibleOuterBounds = CombineBounds(renderers.Select(renderer => renderer.bounds).ToArray());
            Bounds occlusionOuterBounds = CombineBounds(
                occlusionColliders.Select(collider => collider.bounds).ToArray());
            AssertBounds2D(
                visibleOuterBounds,
                occlusionOuterBounds,
                $"{orientation} {expectedState} outer bounds");

            LayerMask wallMask = 1 << LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask movementMask =
                (1 << LayerMask.NameToLayer(PhysicsLayers.Wall))
                | (1 << LayerMask.NameToLayer(PhysicsLayers.WallBlocking));

            for (int i = -GridIntervals / 2 + 1; i < GridIntervals / 2; i++)
            {
                float normalizedLongAxis = i / (GridIntervals / 2f);
                Vector2 point = PointAlongLongAxis(visibleOuterBounds, normalizedLongAxis);
                bool visible = renderers.Any(renderer => Contains2D(renderer.bounds, point));
                bool shotBlocked = IsLinecastBlocked(visibleOuterBounds, point, wallMask);
                bool movementBlocked = Physics2D.OverlapPoint(point, movementMask) != null;

                Assert.That(shotBlocked, Is.EqualTo(visible),
                    $"{orientation} {expectedState} shot mismatch at normalized {normalizedLongAxis:F2}");

                bool expectedMovementBlocked = expectedState == WallState.SmallHole || visible;
                Assert.That(movementBlocked, Is.EqualTo(expectedMovementBlocked),
                    $"{orientation} {expectedState} movement mismatch at normalized {normalizedLongAxis:F2}");
            }

            Vector2 center = visibleOuterBounds.center;
            bool centerVisible = renderers.Any(renderer => Contains2D(renderer.bounds, center));
            bool centerShotBlocked = IsLinecastBlocked(visibleOuterBounds, center, wallMask);
            bool centerMovementBlocked =
                Physics2D.OverlapCircle(center, MovementProbeRadius, movementMask) != null;

            if (expectedState == WallState.Intact)
            {
                Assert.IsTrue(centerVisible, $"{orientation} intact wall must have no visual hole.");
                Assert.IsTrue(centerShotBlocked, $"{orientation} intact wall must block the center shot.");
                Assert.IsTrue(centerMovementBlocked, $"{orientation} intact wall must block center movement.");
            }
            else if (expectedState == WallState.SmallHole)
            {
                Assert.IsFalse(centerVisible, $"{orientation} small hole must be visibly open.");
                Assert.IsFalse(centerShotBlocked, $"{orientation} small hole must pass the center shot.");
                Assert.IsTrue(centerMovementBlocked, $"{orientation} small hole must still block center movement.");
            }
            else
            {
                Assert.IsFalse(centerVisible, $"{orientation} large hole must be visibly open.");
                Assert.IsFalse(centerShotBlocked, $"{orientation} large hole must pass the center shot.");
                Assert.IsFalse(centerMovementBlocked, $"{orientation} large hole must pass center movement.");
            }

            Vector2 remnantPoint = PointAlongLongAxis(visibleOuterBounds, 0.95f);
            Assert.IsTrue(renderers.Any(renderer => Contains2D(renderer.bounds, remnantPoint)),
                $"{orientation} {expectedState} must retain visible wall at the outer edge.");
            Assert.IsTrue(IsLinecastBlocked(visibleOuterBounds, remnantPoint, wallMask),
                $"{orientation} {expectedState} visible outer remnant must block shots.");
            Assert.IsNotNull(Physics2D.OverlapCircle(remnantPoint, MovementProbeRadius, movementMask),
                $"{orientation} {expectedState} visible outer remnant must block movement.");
        }

        private static Vector2 PointAlongLongAxis(Bounds bounds, float normalized)
        {
            bool longAxisIsY = bounds.size.y >= bounds.size.x;
            return longAxisIsY
                ? new Vector2(bounds.center.x, bounds.center.y + normalized * bounds.extents.y)
                : new Vector2(bounds.center.x + normalized * bounds.extents.x, bounds.center.y);
        }

        private static bool IsLinecastBlocked(Bounds wallBounds, Vector2 point, LayerMask mask)
        {
            bool longAxisIsY = wallBounds.size.y >= wallBounds.size.x;
            Vector2 shortAxis = longAxisIsY ? Vector2.right : Vector2.up;
            float castHalfLength = (longAxisIsY ? wallBounds.extents.x : wallBounds.extents.y) + 1f;
            return Physics2D.Linecast(
                point - shortAxis * castHalfLength,
                point + shortAxis * castHalfLength,
                mask).collider != null;
        }

        private static bool Contains2D(Bounds bounds, Vector2 point) =>
            point.x >= bounds.min.x - BoundsTolerance
            && point.x <= bounds.max.x + BoundsTolerance
            && point.y >= bounds.min.y - BoundsTolerance
            && point.y <= bounds.max.y + BoundsTolerance;

        private static Bounds CombineBounds(Bounds[] bounds)
        {
            Assert.That(bounds.Length, Is.GreaterThan(0));
            Bounds combined = bounds[0];
            for (int i = 1; i < bounds.Length; i++)
                combined.Encapsulate(bounds[i]);
            return combined;
        }

        private static void AssertBounds2D(Bounds visible, Bounds physical, string context)
        {
            Assert.That(visible.center.x, Is.EqualTo(physical.center.x).Within(BoundsTolerance), $"{context} center X");
            Assert.That(visible.center.y, Is.EqualTo(physical.center.y).Within(BoundsTolerance), $"{context} center Y");
            Assert.That(visible.size.x, Is.EqualTo(physical.size.x).Within(BoundsTolerance), $"{context} size X");
            Assert.That(visible.size.y, Is.EqualTo(physical.size.y).Within(BoundsTolerance), $"{context} size Y");
        }
    }
}
