using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Environment;
using AngleZero.Map;
using AngleZero.Player;
using AngleZero.UI;

namespace AngleZero.Tests
{
    public class Step12_6DestructibleWallLayoutEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string GeneratedRootName = "Stage12_6_DestructibleWalls_Generated";
        private const string FoundationRootName = "Stage12_4_Generated";
        private const string InteriorRootName = "Stage12_5_Interior_Generated";
        private const string LegacyWallName = "DestructibleWall_Generated";
        private const float Tolerance = 0.001f;

        [Test]
        public void TestA_ExactlyTenFormalIdsArePlacedInFivePairs()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform root = Require(scene, GeneratedRootName);
                DestructibleWall[] walls =
                    root.GetComponentsInChildren<DestructibleWall>(true);

                Assert.That(layout.DestructibleWalls, Has.Count.EqualTo(10));
                Assert.That(walls, Has.Length.EqualTo(10));
                Assert.That(walls.Select(wall => wall.name).Distinct().Count(), Is.EqualTo(10));
                Assert.That(walls.Select(wall => wall.name),
                    Is.EquivalentTo(layout.DestructibleWalls.Select(item => item.Id)));
                Assert.That(root.childCount, Is.EqualTo(5));
                foreach (Transform pair in root)
                    Assert.That(pair.GetComponentsInChildren<DestructibleWall>(true),
                        Has.Length.EqualTo(2), pair.name);
            });
        }

        [Test]
        public void TestB_TransformsGeometrySymmetryAndClearanceMatchLaunchMap()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform root = Require(scene, GeneratedRootName);
                Vector2 mapHalf = new Vector2(layout.Width, layout.Height) * 0.5f;

                foreach (DestructibleWallDefinition definition in layout.DestructibleWalls)
                {
                    Transform instance = RequireDescendant(root, definition.Id);
                    AssertVector3(instance.position, definition.Position, definition.Id + " position");
                    AssertVector2(instance.localScale, definition.Size, definition.Id + " scale");
                    Assert.That(instance.eulerAngles.z,
                        Is.EqualTo(definition.RotationDegrees).Within(Tolerance));
                    Assert.That(instance.position.z, Is.EqualTo(layout.WorldZ).Within(Tolerance));
                    Assert.That(instance.GetComponent<MinimapStageElement>(), Is.Not.Null);
                    Assert.That(instance.GetComponentsInChildren<BoxCollider2D>(true),
                        Has.Length.EqualTo(4));

                    Vector2 min = (Vector2)definition.Position - definition.Size * 0.5f;
                    Vector2 max = (Vector2)definition.Position + definition.Size * 0.5f;
                    Assert.That(min.x, Is.GreaterThanOrEqualTo(layout.Center.x - mapHalf.x));
                    Assert.That(max.x, Is.LessThanOrEqualTo(layout.Center.x + mapHalf.x));
                    Assert.That(min.y, Is.GreaterThanOrEqualTo(layout.Center.y - mapHalf.y));
                    Assert.That(max.y, Is.LessThanOrEqualTo(layout.Center.y + mapHalf.y));

                    DestructibleWallDefinition mirror = layout.DestructibleWalls.Single(
                        item => item.Id == definition.MirrorId);
                    Assert.That(mirror.Position.x,
                        Is.EqualTo(-definition.Position.x).Within(Tolerance));
                    Assert.That(mirror.Position.y,
                        Is.EqualTo(definition.Position.y).Within(Tolerance));
                    AssertVector2(mirror.Size, definition.Size, definition.Id + " mirror size");
                    Assert.That(mirror.Orientation, Is.EqualTo(definition.Orientation));
                    Assert.That(mirror.BreachPurpose, Is.EqualTo(definition.BreachPurpose));

                    foreach (MapElementDefinition fixedElement in layout.FixedStructures.Where(item =>
                                 item.PrefabKind == LayoutPrefabKind.Wall &&
                                 !item.Id.StartsWith(
                                     "reserved_breach_closure_", StringComparison.Ordinal)))
                    {
                        AssertNoAreaOverlap(definition, fixedElement,
                            $"{definition.Id}/{fixedElement.Id}");
                    }

                    foreach (MapElementDefinition entrance in layout.FixedStructures.Where(item =>
                                 item.ElementKind == MapElementKind.Doorway &&
                                 item.ConnectedRegionIds.Any(id => id.Contains("outdoor"))))
                    {
                        AssertNoAreaOverlap(definition, entrance,
                            $"{definition.Id}/{entrance.Id}");
                    }
                }
            });
        }

        [Test]
        public void TestC_ReservedExteriorClosuresAreReplacedWithoutAffectingFormalEntrances()
        {
            WithScene(scene =>
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                Transform interior = Require(scene, InteriorRootName);
                Transform closures = RequireChild(interior, "ReservedBreachClosures");
                Assert.That(closures.childCount, Is.Zero,
                    "Step 12-6 must remove the two temporary fixed closures.");

                Transform root = Require(scene, GeneratedRootName);
                DestructibleWallDefinition[] exterior = layout.DestructibleWalls
                    .Where(item => item.ConnectedRegionIds.Any(id => id.Contains("outdoor")))
                    .OrderBy(item => item.Position.x)
                    .ToArray();
                Assert.That(exterior, Has.Length.EqualTo(2));
                foreach (DestructibleWallDefinition definition in exterior)
                {
                    Transform wall = RequireDescendant(root, definition.Id);
                    AssertVector3(wall.position, definition.Position, definition.Id);
                    AssertVector2(wall.localScale, definition.Size, definition.Id);
                }

                MapElementDefinition[] entrances = layout.FixedStructures
                    .Where(item =>
                        item.ElementKind == MapElementKind.Doorway &&
                        item.ConnectedRegionIds.Any(id => id.Contains("outdoor")))
                    .ToArray();
                Assert.That(entrances, Has.Length.EqualTo(2));
                Assert.That(entrances.All(item => Mathf.Abs(item.Position.y - 8f) <= Tolerance),
                    Is.True);
            });
        }

        [Test]
        public void TestD_LegacyWallIsRemovedAndExistingSceneObjectsRemainUnchanged()
        {
            WithScene(scene =>
            {
                Assert.That(Find(scene, LegacyWallName), Is.Null);
                Assert.That(Require(scene, FoundationRootName), Is.Not.Null);
                Assert.That(Require(scene, InteriorRootName), Is.Not.Null);
                AssertVector3(Require(scene, "BombSite_A").position,
                    new Vector3(-8f, 0f, 0f), "BombSite_A");
                AssertVector3(Require(scene, "BombSite_B").position,
                    new Vector3(8f, 0f, 0f), "BombSite_B");
                AssertVector3(Require(scene, "Player").position,
                    new Vector3(-15f, -19f, 0f), "Player");
                AssertVector3(Require(scene, "Bot").position,
                    new Vector3(13f, 19f, 0f), "Bot");
                Assert.That(Require(scene, "Main Camera").GetComponent<Camera>(), Is.Not.Null);
                Assert.That(Require(scene, "FogOfWar").GetComponent("FogOfWarRenderer"),
                    Is.Not.Null);

                Transform minimap = Require(scene, "Minimap");
                Assert.That(minimap.GetComponent("MinimapUI"), Is.Not.Null);
                Assert.That(minimap.Find("PlayerMarker"), Is.Not.Null);
                Assert.That(minimap.Find("BotMarker"), Is.Null);
                Assert.That(minimap.Find("DroneMarker"), Is.Null);

                var breachUser = Require(scene, "Player").GetComponent<BreachItemUser>();
                Assert.That(breachUser, Is.Not.Null);
                var serializedUser = new SerializedObject(breachUser);
                SerializedProperty trackedWalls = serializedUser.FindProperty("trackedWalls");
                Assert.That(trackedWalls.arraySize, Is.EqualTo(10));
                string[] trackedIds = Enumerable.Range(0, trackedWalls.arraySize)
                    .Select(index => trackedWalls.GetArrayElementAtIndex(index)
                        .objectReferenceValue?.name)
                    .ToArray();
                Assert.That(trackedIds,
                    Is.EquivalentTo(MapLayoutCatalog.LaunchMap.DestructibleWalls
                        .Select(definition => definition.Id)));
            });
        }

        [Test]
        public void TestJ_BuilderCanRunTwiceWithoutDuplicatesOrDeletingOtherSteps()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step12_6DestructibleWallBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 12-6 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(Scene) },
                modifiers: null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Transform foundation = Require(scene, FoundationRootName);
                Transform interior = Require(scene, InteriorRootName);
                Transform siteA = Require(scene, "BombSite_A");
                Transform siteB = Require(scene, "BombSite_B");
                Transform player = Require(scene, "Player");
                Transform bot = Require(scene, "Bot");
                var sentinel = new GameObject("Step12_6_Unrelated_Sentinel");
                SceneManager.MoveGameObjectToScene(sentinel, scene);

                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                Assert.That(scene.GetRootGameObjects().Count(go => go.name == GeneratedRootName),
                    Is.EqualTo(1));
                Transform root = Require(scene, GeneratedRootName);
                Assert.That(root.GetComponentsInChildren<DestructibleWall>(true),
                    Has.Length.EqualTo(10));
                Assert.That(root.GetComponentsInChildren<MinimapStageElement>(true),
                    Has.Length.EqualTo(10));
                Assert.That(Require(scene, FoundationRootName), Is.SameAs(foundation));
                Assert.That(Require(scene, InteriorRootName), Is.SameAs(interior));
                Assert.That(Require(scene, "BombSite_A"), Is.SameAs(siteA));
                Assert.That(Require(scene, "BombSite_B"), Is.SameAs(siteB));
                Assert.That(Require(scene, "Player"), Is.SameAs(player));
                Assert.That(Require(scene, "Bot"), Is.SameAs(bot));
                Assert.That(scene.GetRootGameObjects(), Has.Member(sentinel));
                Assert.That(Find(scene, LegacyWallName), Is.Null);
                Assert.That(RequireChild(interior, "ReservedBreachClosures").childCount, Is.Zero);
                var breachUser = player.GetComponent<BreachItemUser>();
                var serializedUser = new SerializedObject(breachUser);
                SerializedProperty trackedWalls = serializedUser.FindProperty("trackedWalls");
                Assert.That(trackedWalls.arraySize, Is.EqualTo(10));
                for (int index = 0; index < trackedWalls.arraySize; index++)
                {
                    Assert.That(trackedWalls.GetArrayElementAtIndex(index).objectReferenceValue,
                        Is.Not.Null);
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static void WithScene(Action<Scene> assertions)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                assertions(scene);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static Transform Find(Scene scene, string name) =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(transform => transform.name == name);

        private static Transform Require(Scene scene, string name)
        {
            Transform result = Find(scene, name);
            Assert.That(result, Is.Not.Null, $"Scene object {name} is missing.");
            return result;
        }

        private static Transform RequireChild(Transform root, string name)
        {
            Transform child = root.Find(name);
            Assert.That(child, Is.Not.Null, $"{root.name}/{name} is missing.");
            return child;
        }

        private static Transform RequireDescendant(Transform root, string name)
        {
            Transform result = root.GetComponentsInChildren<Transform>(true)
                .SingleOrDefault(item => item.name == name);
            Assert.That(result, Is.Not.Null, $"{root.name}/{name} is missing.");
            return result;
        }

        private static void AssertNoAreaOverlap(
            MapElementDefinition first,
            MapElementDefinition second,
            string context)
        {
            float overlapX = Mathf.Min(
                    first.Position.x + first.Size.x * 0.5f,
                    second.Position.x + second.Size.x * 0.5f)
                - Mathf.Max(
                    first.Position.x - first.Size.x * 0.5f,
                    second.Position.x - second.Size.x * 0.5f);
            float overlapY = Mathf.Min(
                    first.Position.y + first.Size.y * 0.5f,
                    second.Position.y + second.Size.y * 0.5f)
                - Mathf.Max(
                    first.Position.y - first.Size.y * 0.5f,
                    second.Position.y - second.Size.y * 0.5f);
            Assert.That(overlapX > Tolerance && overlapY > Tolerance, Is.False, context);
        }

        private static void AssertVector2(Vector2 actual, Vector2 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), context + " X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), context + " Y");
        }

        private static void AssertVector3(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), context + " X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), context + " Y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance), context + " Z");
        }
    }
}
