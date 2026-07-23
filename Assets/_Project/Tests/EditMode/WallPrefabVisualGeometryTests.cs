using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using AngleZero.Environment;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12-1 static prefab verification. These tests deliberately load the real prefab
    /// assets and their real built-in UI sprite instead of constructing a sprite-less test rig:
    /// the latter is how the sprite's 0.16-unit native size escaped the earlier geometry tests.
    /// </summary>
    public class WallPrefabVisualGeometryTests
    {
        private const string WallPrefabPath = "Assets/_Project/Prefabs/Wall.prefab";
        private const string DestructibleWallPrefabPath = "Assets/_Project/Prefabs/DestructibleWall.prefab";
        private const float Tolerance = 0.0001f;

        [TestCase(0.3f, 3f, "vertical")]
        [TestCase(3f, 0.3f, "horizontal")]
        public void ActualFixedWallPrefab_VisibleAndColliderOuterBoundsMatch(
            float scaleX, float scaleY, string orientation)
        {
            GameObject instance = InstantiatePrefab(WallPrefabPath);
            try
            {
                instance.transform.localScale = new Vector3(scaleX, scaleY, 1f);
                Physics2D.SyncTransforms();

                var renderer = instance.GetComponent<SpriteRenderer>();
                var collider = instance.GetComponent<BoxCollider2D>();
                Assert.IsNotNull(renderer);
                Assert.IsNotNull(collider);

                Assert.That(renderer.sprite.bounds.size.x, Is.EqualTo(0.16f).Within(Tolerance),
                    "Regression premise: Unity's real built-in UISprite is 0.16 units wide.");
                Assert.That(renderer.sprite.bounds.size.y, Is.EqualTo(0.16f).Within(Tolerance),
                    "Regression premise: Unity's real built-in UISprite is 0.16 units high.");
                Assert.That(renderer.drawMode, Is.EqualTo(SpriteDrawMode.Sliced),
                    "The native 0.16-unit sprite must be explicitly sized instead of drawn Simple.");
                AssertVector2(renderer.size, Vector2.one, $"{orientation} fixed wall authored renderer size");
                AssertBounds2D(renderer.bounds, collider.bounds, $"{orientation} fixed wall");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [TestCase(0.3f, 3f, "vertical")]
        [TestCase(3f, 0.3f, "horizontal")]
        public void ActualDestructibleWallPrefab_AllStates_RendererSegmentsMatchOcclusionColliders(
            float scaleX, float scaleY, string orientation)
        {
            GameObject instance = InstantiatePrefab(DestructibleWallPrefabPath);
            try
            {
                instance.transform.localScale = new Vector3(scaleX, scaleY, 1f);
                var wall = instance.GetComponent<DestructibleWall>();
                Assert.IsNotNull(wall);
                wall.InitializeGeometry();

                AssertStateGeometry(instance, orientation, WallState.Intact);

                wall.ApplyBreachItem();
                AssertStateGeometry(instance, orientation, WallState.SmallHole);

                wall.ApplyBreachItem();
                AssertStateGeometry(instance, orientation, WallState.LargeHole);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static GameObject InstantiatePrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, $"Could not load real prefab at {path}.");
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        private static void AssertStateGeometry(GameObject instance, string orientation, WallState expectedState)
        {
            var wall = instance.GetComponent<DestructibleWall>();
            Assert.That(wall.State, Is.EqualTo(expectedState));

            SpriteRenderer[] renderers = instance.GetComponentsInChildren<SpriteRenderer>();
            Assert.That(renderers.Length, Is.EqualTo(2),
                "The two visible remnants must be the same objects that own the occlusion colliders.");

            foreach (SpriteRenderer renderer in renderers)
            {
                var collider = renderer.GetComponent<BoxCollider2D>();
                Assert.IsNotNull(collider, $"{renderer.name} must own its matching occlusion collider.");
                Assert.That(renderer.sprite.bounds.size.x, Is.EqualTo(0.16f).Within(Tolerance));
                Assert.That(renderer.sprite.bounds.size.y, Is.EqualTo(0.16f).Within(Tolerance));
                Assert.That(renderer.drawMode, Is.EqualTo(SpriteDrawMode.Sliced));
                AssertVector2(renderer.size, Vector2.one, $"{renderer.name} authored renderer size");
                AssertBounds2D(
                    renderer.bounds,
                    collider.bounds,
                    $"{orientation} {expectedState} {renderer.name}");
            }

            Bounds visibleOuterBounds = CombineBounds(renderers.Select(renderer => renderer.bounds).ToArray());
            Bounds occlusionOuterBounds = CombineBounds(
                renderers.Select(renderer => renderer.GetComponent<BoxCollider2D>().bounds).ToArray());
            AssertBounds2D(
                visibleOuterBounds,
                occlusionOuterBounds,
                $"{orientation} {expectedState} combined outer bounds");
        }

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
            Assert.That(visible.center.x, Is.EqualTo(physical.center.x).Within(Tolerance), $"{context} center X");
            Assert.That(visible.center.y, Is.EqualTo(physical.center.y).Within(Tolerance), $"{context} center Y");
            Assert.That(visible.size.x, Is.EqualTo(physical.size.x).Within(Tolerance), $"{context} size X");
            Assert.That(visible.size.y, Is.EqualTo(physical.size.y).Within(Tolerance), $"{context} size Y");
        }

        private static void AssertVector2(Vector2 actual, Vector2 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), $"{context} X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), $"{context} Y");
        }
    }
}
