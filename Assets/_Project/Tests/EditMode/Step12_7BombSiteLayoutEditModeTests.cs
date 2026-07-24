using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Map;
using AngleZero.Match;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.UI;

namespace AngleZero.Tests
{
    public class Step12_7BombSiteLayoutEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const float Tolerance = 0.001f;

        [Test]
        public void TestA_ExactlyTwoUniqueFormalSitesMatchLaunchMap()
        {
            WithScene(scene =>
            {
                BombSite[] sites = FindComponents<BombSite>(scene);
                Assert.That(sites, Has.Length.EqualTo(2));
                Assert.That(sites.Select(ReadSiteId), Is.EquivalentTo(
                    MapLayoutCatalog.LaunchMap.BombSites.Select(item => item.Id)));
                Assert.That(sites.Select(ReadSiteId).Distinct().ToArray(), Has.Length.EqualTo(2));

                foreach (BombSiteDefinition definition in MapLayoutCatalog.LaunchMap.BombSites)
                {
                    BombSite site = sites.Single(item => ReadSiteId(item) == definition.Id);
                    AssertVector3(site.transform.position, definition.Position, definition.Id);
                }
            });
        }

        [Test]
        public void TestB_TransformsVisualsAndSymmetryMatchFormalDefinitions()
        {
            WithScene(scene =>
            {
                BombSite[] sites = RequireFormalSites(scene);
                BombSite west = sites.Single(site => site.transform.position.x < 0f);
                BombSite east = sites.Single(site => site.transform.position.x > 0f);
                Assert.That(west.transform.position.x,
                    Is.EqualTo(-east.transform.position.x).Within(Tolerance));
                Assert.That(west.transform.position.y,
                    Is.EqualTo(east.transform.position.y).Within(Tolerance));

                foreach (BombSite site in sites)
                {
                    BombSiteDefinition definition = MapLayoutCatalog.LaunchMap.BombSites
                        .Single(item => item.Id == ReadSiteId(site));
                    SpriteRenderer renderer = site.GetComponent<SpriteRenderer>();
                    Assert.That(renderer, Is.Not.Null);
                    Assert.That(renderer.bounds.size.x,
                        Is.EqualTo(definition.Size.x).Within(Tolerance));
                    Assert.That(renderer.bounds.size.y,
                        Is.EqualTo(definition.Size.y).Within(Tolerance));
                    Assert.That(site.transform.position.z,
                        Is.EqualTo(MapLayoutCatalog.LaunchMap.WorldZ).Within(Tolerance));
                    Assert.That(site.transform.eulerAngles.z, Is.EqualTo(0f).Within(Tolerance));
                    Assert.That(renderer.sortingOrder, Is.EqualTo(-1));
                    Assert.That(site.GetComponents<Collider2D>(), Is.Empty,
                        "The logical plant area must not obstruct movement.");

                    MapRegionDefinition region = MapLayoutCatalog.LaunchMap.Regions
                        .Single(item => item.Id == definition.ConnectedRegionIds.Single());
                    Assert.That(IsInside(region, definition.Position), Is.True);
                }
            });
        }

        [Test]
        public void TestG_SerializedObjectiveReferencesPointToFormalSites()
        {
            WithScene(scene =>
            {
                BombSite[] sites = RequireFormalSites(scene);
                GameObject player = Require(scene, "Player").gameObject;
                BombPlanter planter = player.GetComponent<BombPlanter>();
                BombDefuser defuser = player.GetComponent<BombDefuser>();
                Assert.That(planter, Is.Not.Null);
                Assert.That(defuser, Is.Not.Null);

                SerializedProperty serializedSites =
                    new SerializedObject(planter).FindProperty("sites");
                Assert.That(serializedSites, Is.Not.Null);
                Assert.That(serializedSites.arraySize, Is.EqualTo(2));
                Assert.That(Enumerable.Range(0, serializedSites.arraySize)
                        .Select(index => serializedSites.GetArrayElementAtIndex(index)
                            .objectReferenceValue),
                    Is.EquivalentTo(sites.Cast<UnityEngine.Object>()));

                ObjectiveProgressUI progress = FindComponents<ObjectiveProgressUI>(scene).Single();
                SerializedObject serializedProgress = new SerializedObject(progress);
                Assert.That(serializedProgress.FindProperty("planter").objectReferenceValue,
                    Is.SameAs(planter));
                Assert.That(serializedProgress.FindProperty("defuser").objectReferenceValue,
                    Is.SameAs(defuser));

                MatchManager manager = FindComponents<MatchManager>(scene).Single();
                SerializedObject serializedManager = new SerializedObject(manager);
                AssertArrayContains(serializedManager, "bombPlantersToResetEachRound", planter);
                AssertArrayContains(serializedManager, "defusersToNotifyOnPlant", defuser);
            });
        }

        [Test]
        public void TestI_PriorStageAndGameplayObjectsRemainUnchanged()
        {
            WithScene(scene =>
            {
                RequireFormalSites(scene);
                Assert.That(Require(scene, "Stage12_4_Generated"), Is.Not.Null);
                Assert.That(Require(scene, "Stage12_5_Interior_Generated"), Is.Not.Null);
                Transform destructibleRoot =
                    Require(scene, "Stage12_6_DestructibleWalls_Generated");
                Assert.That(destructibleRoot.GetComponentsInChildren(
                    Type.GetType("AngleZero.Environment.DestructibleWall, AngleZero.Runtime"), true),
                    Has.Length.EqualTo(10));
                AssertVector3(Require(scene, "Player").position,
                    new Vector3(-15f, -19f, 0f), "Player");
                AssertVector3(Require(scene, "Bot").position,
                    new Vector3(13f, 19f, 0f), "Bot");
                Assert.That(Require(scene, "Main Camera").GetComponent<Camera>(), Is.Not.Null);
                Assert.That(Require(scene, "Canvas"), Is.Not.Null);

                DroneOperator droneOperator = Require(scene, "Player")
                    .GetComponent<DroneOperator>();
                Assert.That(droneOperator, Is.Not.Null,
                    "The Drone only exists once instantiated at runtime; the Player must still " +
                    "carry the DroneOperator that launches it.");
                Assert.That(new SerializedObject(droneOperator)
                        .FindProperty("dronePrefab").objectReferenceValue,
                    Is.Not.Null, "DroneOperator must keep its Drone prefab reference wired.");

                Assert.That(Require(scene, "FogOfWar").GetComponent("FogOfWarRenderer"),
                    Is.Not.Null);
            });
        }

        [Test]
        public void TestJ_BuilderCanRunTwiceWithoutDuplicatesOrBrokenReferences()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step12_7BombSiteBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 12-7 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Transform foundation = Require(scene, "Stage12_4_Generated");
                Transform interior = Require(scene, "Stage12_5_Interior_Generated");
                Transform walls = Require(scene, "Stage12_6_DestructibleWalls_Generated");
                Transform player = Require(scene, "Player");
                Transform bot = Require(scene, "Bot");
                BombSite originalA = Require(scene, "BombSite_A").GetComponent<BombSite>();
                BombSite originalB = Require(scene, "BombSite_B").GetComponent<BombSite>();

                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                BombSite[] sites = RequireFormalSites(scene);
                Assert.That(sites, Has.Length.EqualTo(2));
                Assert.That(Require(scene, "BombSite_A").GetComponent<BombSite>(),
                    Is.SameAs(originalA));
                Assert.That(Require(scene, "BombSite_B").GetComponent<BombSite>(),
                    Is.SameAs(originalB));
                Assert.That(Require(scene, "Stage12_4_Generated"), Is.SameAs(foundation));
                Assert.That(Require(scene, "Stage12_5_Interior_Generated"), Is.SameAs(interior));
                Assert.That(Require(scene, "Stage12_6_DestructibleWalls_Generated"),
                    Is.SameAs(walls));
                Assert.That(Require(scene, "Player"), Is.SameAs(player));
                Assert.That(Require(scene, "Bot"), Is.SameAs(bot));

                BombPlanter planter = player.GetComponent<BombPlanter>();
                SerializedProperty serializedSites =
                    new SerializedObject(planter).FindProperty("sites");
                Assert.That(serializedSites.arraySize, Is.EqualTo(2));
                Assert.That(serializedSites.GetArrayElementAtIndex(0).objectReferenceValue,
                    Is.SameAs(originalA));
                Assert.That(serializedSites.GetArrayElementAtIndex(1).objectReferenceValue,
                    Is.SameAs(originalB));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static BombSite[] RequireFormalSites(Scene scene)
        {
            BombSite[] sites = FindComponents<BombSite>(scene);
            Assert.That(sites, Has.Length.EqualTo(2));
            Assert.That(sites.Select(ReadSiteId), Is.EquivalentTo(
                MapLayoutCatalog.LaunchMap.BombSites.Select(item => item.Id)));
            return sites;
        }

        private static string ReadSiteId(BombSite site)
        {
            SerializedProperty property = new SerializedObject(site).FindProperty("siteId");
            Assert.That(property, Is.Not.Null, "BombSite must serialize its formal Site ID.");
            return property.stringValue;
        }

        private static void AssertArrayContains(
            SerializedObject serializedObject, string fieldName, UnityEngine.Object expected)
        {
            SerializedProperty array = serializedObject.FindProperty(fieldName);
            Assert.That(array, Is.Not.Null);
            Assert.That(Enumerable.Range(0, array.arraySize).Any(index =>
                array.GetArrayElementAtIndex(index).objectReferenceValue == expected), Is.True);
        }

        private static bool IsInside(MapRegionDefinition region, Vector3 point)
        {
            Vector2 offset = (Vector2)point - (Vector2)region.Position;
            return Mathf.Abs(offset.x) <= region.Size.x * 0.5f + Tolerance &&
                   Mathf.Abs(offset.y) <= region.Size.y * 0.5f + Tolerance;
        }

        private static T[] FindComponents<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .ToArray();

        private static Transform Require(Scene scene, string name)
        {
            Transform result = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(item => item.name == name);
            Assert.That(result, Is.Not.Null, $"Scene object {name} is missing.");
            return result;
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

        private static void AssertVector3(Vector3 actual, Vector3 expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), context + " X");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), context + " Y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance), context + " Z");
        }
    }
}
