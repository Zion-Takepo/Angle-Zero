using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.CameraControl;
using AngleZero.Map;

namespace AngleZero.Tests
{
    public class Step12_9CameraLayoutEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const float Tolerance = 0.001f;

        private static void SetField(object target, string name, object value) =>
            typeof(CameraFollow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);

        [Test]
        public void TestA_RealMainCameraHasMapBoundsClampEnabled()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject mainCamera = scene.GetRootGameObjects()
                    .Single(root => root.name == "Main Camera");
                CameraFollow follow = mainCamera.GetComponent<CameraFollow>();
                Assert.That(follow, Is.Not.Null);
                SerializedProperty clamp =
                    new SerializedObject(follow).FindProperty("clampToMapBounds");
                Assert.That(clamp, Is.Not.Null);
                Assert.That(clamp.boolValue, Is.True);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        [Test]
        public void TestB_ClampKeepsTheViewportInsideTheMap_ButFollowsExactlyWellInsideIt()
        {
            var camGo = new GameObject("Camera", typeof(Camera));
            var camera = camGo.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var follow = camGo.AddComponent<CameraFollow>();

            var targetGo = new GameObject("Target");
            SetField(follow, "target", targetGo.transform);
            SetField(follow, "clampToMapBounds", true);

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * camera.aspect;

            // Well inside the map: exact, unclamped follow.
            targetGo.transform.position = new Vector3(3f, -2f, 0f);
            follow.Tick();
            Assert.That(follow.transform.position.x, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(follow.transform.position.y, Is.EqualTo(-2f).Within(Tolerance));

            // Past the map's edge (unreachable in the real game, but exercises the clamp itself):
            // the camera's own edge must never cross the map boundary.
            targetGo.transform.position = new Vector3(layout.MaximumX + 50f, layout.MaximumY + 50f, 0f);
            follow.Tick();
            Assert.That(follow.transform.position.x + halfWidth,
                Is.LessThanOrEqualTo(layout.MaximumX + Tolerance));
            Assert.That(follow.transform.position.y + halfHeight,
                Is.LessThanOrEqualTo(layout.MaximumY + Tolerance));

            targetGo.transform.position = new Vector3(layout.MinimumX - 50f, layout.MinimumY - 50f, 0f);
            follow.Tick();
            Assert.That(follow.transform.position.x - halfWidth,
                Is.GreaterThanOrEqualTo(layout.MinimumX - Tolerance));
            Assert.That(follow.transform.position.y - halfHeight,
                Is.GreaterThanOrEqualTo(layout.MinimumY - Tolerance));
        }

        [Test]
        public void TestC_BuilderCanRunTwiceWithoutDuplicatesOrBrokenReferences()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step12_9CameraBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 12-9 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject mainCamera = scene.GetRootGameObjects()
                    .Single(root => root.name == "Main Camera");
                CameraFollow follow = mainCamera.GetComponent<CameraFollow>();

                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                Assert.That(mainCamera.GetComponent<CameraFollow>(), Is.SameAs(follow));
                Assert.That(mainCamera.GetComponents<CameraFollow>(), Has.Length.EqualTo(1));
                SerializedProperty clamp = new SerializedObject(follow).FindProperty("clampToMapBounds");
                Assert.That(clamp.boolValue, Is.True);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
