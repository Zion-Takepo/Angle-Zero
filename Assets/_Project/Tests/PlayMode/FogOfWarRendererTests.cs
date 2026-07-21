using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.Vision;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 5 DoD: changing aim direction moves the visible range, and out-of-range points
    /// render dark. Verified by reading back the actual fog texture, not just the pure-logic
    /// VisionShape (covered separately in EditMode), since the DoD is specifically visual.
    /// </summary>
    public class FogOfWarRendererTests
    {
        private static readonly FieldInfo ViewerField =
            typeof(FogOfWarRenderer).GetField("viewer", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo ObstructionMaskField =
            typeof(FogOfWarRenderer).GetField("obstructionMask", BindingFlags.NonPublic | BindingFlags.Instance);

        private static bool IsHidden(Color? c) => c.HasValue && c.Value.a > 0.5f;
        private static bool IsVisible(Color? c) => c.HasValue && c.Value.a < 0.1f;

        [UnityTest]
        public IEnumerator FogFollowsAimDirection_AndDarkensOutOfRangePoints()
        {
            var viewerGo = new GameObject("Viewer");
            viewerGo.transform.position = Vector3.zero;

            var fogGo = new GameObject("Fog");
            var fog = fogGo.AddComponent<FogOfWarRenderer>();
            ViewerField.SetValue(fog, viewerGo.transform);
            ObstructionMaskField.SetValue(fog, (LayerMask)0);

            fog.RefreshNow();

            Assert.IsTrue(IsVisible(fog.SampleWorldPosition(new Vector2(2f, 0f))), "Near point should be visible regardless of aim.");
            Assert.IsTrue(IsVisible(fog.SampleWorldPosition(new Vector2(10f, 0f))), "Far point along aim (+X) should be visible.");
            Assert.IsTrue(IsHidden(fog.SampleWorldPosition(new Vector2(0f, 10f))), "Far point 90 deg off aim should be dark.");

            // Rotate the viewer to face +Y and confirm the visible far range follows.
            viewerGo.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            fog.RefreshNow();

            Assert.IsTrue(IsVisible(fog.SampleWorldPosition(new Vector2(0f, 10f))), "After aiming +Y, that far point should now be visible.");
            Assert.IsTrue(IsHidden(fog.SampleWorldPosition(new Vector2(10f, 0f))), "The old aim direction should now be dark.");

            Object.DestroyImmediate(viewerGo);
            Object.DestroyImmediate(fogGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator WallOcclusion_DarkensPointsEvenWithinNearCircle()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            Assert.That(wallLayer, Is.Not.EqualTo(-1), "Wall layer must exist; run Step4WallsBootstrap first.");

            var viewerGo = new GameObject("Viewer");
            viewerGo.transform.position = Vector3.zero;

            var wallGo = new GameObject("Wall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = new Vector3(1f, 0f, 0f);
            wallGo.transform.localScale = new Vector3(0.3f, 3f, 1f);
            wallGo.AddComponent<BoxCollider2D>();

            var fogGo = new GameObject("Fog");
            var fog = fogGo.AddComponent<FogOfWarRenderer>();
            ViewerField.SetValue(fog, viewerGo.transform);
            ObstructionMaskField.SetValue(fog, (LayerMask)(1 << wallLayer));

            yield return null; // let the collider register

            fog.RefreshNow();

            Assert.IsTrue(IsHidden(fog.SampleWorldPosition(new Vector2(2f, 0f))),
                "A point within the near circle but behind a wall should still be dark.");
            Assert.IsTrue(IsVisible(fog.SampleWorldPosition(new Vector2(0f, 2f))),
                "An unobstructed point within the near circle should remain visible.");

            Object.DestroyImmediate(viewerGo);
            Object.DestroyImmediate(wallGo);
            Object.DestroyImmediate(fogGo);
        }
    }
}
