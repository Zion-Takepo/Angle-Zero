using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Map;
using AngleZero.Player;

namespace AngleZero.Tests
{
    public class Step12_8SpawnLayoutEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const float Tolerance = 0.001f;

        [Test]
        public void TestA_PlayerAndBotSitAtTheirFormalSpawnPositions()
        {
            WithScene(scene =>
            {
                SpawnDefinition playerSpawn = RequireSpawn(SpawnRole.Player);
                SpawnDefinition botSpawn = RequireSpawn(SpawnRole.Bot);
                AssertVector3(
                    Require(scene, "Player").position, playerSpawn.Position, "Player");
                AssertVector3(Require(scene, "Bot").position, botSpawn.Position, "Bot");
            });
        }

        [Test]
        public void TestB_PlayerAndBotFacingMatchTheirFormalSpawnAngles()
        {
            WithScene(scene =>
            {
                SpawnDefinition playerSpawn = RequireSpawn(SpawnRole.Player);
                SpawnDefinition botSpawn = RequireSpawn(SpawnRole.Bot);

                Transform player = Require(scene, "Player");
                Assert.That(
                    Mathf.DeltaAngle(player.eulerAngles.z, playerSpawn.RotationDegrees),
                    Is.EqualTo(0f).Within(Tolerance));

                Transform bot = Require(scene, "Bot");
                Assert.That(
                    Mathf.DeltaAngle(bot.eulerAngles.z, botSpawn.RotationDegrees),
                    Is.EqualTo(0f).Within(Tolerance));

                // BotAI's own facing (not transform.rotation) is what the vision cone actually
                // reads while Searching -- see BotAI's class doc.
                BotAI botAI = bot.GetComponent<BotAI>();
                Assert.That(botAI, Is.Not.Null);
                Vector2 facing = ReadFacingDirection(botAI);
                float facingAngle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
                Assert.That(Mathf.DeltaAngle(facingAngle, botSpawn.RotationDegrees),
                    Is.EqualTo(0f).Within(0.01f));
                Assert.That(facing.magnitude, Is.EqualTo(1f).Within(0.001f));
            });
        }

        [Test]
        public void TestC_SpawnsKeepClearOfWallsAndBombSitesByTheirClearanceRadius()
        {
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                MapElementDefinition[] avoided = layout.AllElements
                    .Where(item => spawn.AvoidElementKinds.Contains(item.ElementKind))
                    .ToArray();
                Assert.That(avoided, Is.Not.Empty);
                foreach (MapElementDefinition element in avoided)
                {
                    Vector2 offset = (Vector2)spawn.Position - (Vector2)element.Position;
                    Vector2 halfSize = element.Size * 0.5f;
                    float clearX = Mathf.Abs(offset.x) - halfSize.x;
                    float clearY = Mathf.Abs(offset.y) - halfSize.y;
                    bool clear = clearX > spawn.ClearanceRadius || clearY > spawn.ClearanceRadius;
                    Assert.That(clear, Is.True,
                        $"{spawn.Id} is not clear of {element.Id} by its clearance radius.");
                }
            }
        }

        [Test]
        public void TestD_SpawnsSitInsideTheirDeclaredRegion()
        {
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                MapRegionDefinition region = layout.Regions
                    .Single(item => item.Id == spawn.ConnectedRegionIds.Single());
                Vector2 offset = (Vector2)spawn.Position - (Vector2)region.Position;
                Assert.That(Mathf.Abs(offset.x), Is.LessThanOrEqualTo(region.Size.x * 0.5f));
                Assert.That(Mathf.Abs(offset.y), Is.LessThanOrEqualTo(region.Size.y * 0.5f));
            }
        }

        [Test]
        public void TestE_PriorStageAndBombSiteObjectsRemainUnchanged()
        {
            WithScene(scene =>
            {
                Assert.That(Require(scene, "Stage12_4_Generated"), Is.Not.Null);
                Assert.That(Require(scene, "Stage12_5_Interior_Generated"), Is.Not.Null);
                Assert.That(Require(scene, "Stage12_6_DestructibleWalls_Generated")
                    .GetComponentsInChildren(
                        Type.GetType("AngleZero.Environment.DestructibleWall, AngleZero.Runtime"),
                        true),
                    Has.Length.EqualTo(10));

                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                BombSiteDefinition westSite = layout.BombSites
                    .Single(item => item.Position.x < layout.Center.x);
                BombSiteDefinition eastSite = layout.BombSites
                    .Single(item => item.Position.x > layout.Center.x);
                AssertVector3(
                    Require(scene, "BombSite_A").position, westSite.Position, "BombSite_A");
                AssertVector3(
                    Require(scene, "BombSite_B").position, eastSite.Position, "BombSite_B");

                Assert.That(Require(scene, "Main Camera").GetComponent<Camera>(), Is.Not.Null);
                Assert.That(Require(scene, "Canvas"), Is.Not.Null);
                Assert.That(Require(scene, "FogOfWar").GetComponent("FogOfWarRenderer"),
                    Is.Not.Null);
            });
        }

        [Test]
        public void TestF_BuilderCanRunTwiceWithoutDuplicatesOrDriftingFacing()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step12_8SpawnBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 12-8 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Transform player = Require(scene, "Player");
                Transform bot = Require(scene, "Bot");
                BotAI botAI = bot.GetComponent<BotAI>();

                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                Assert.That(Require(scene, "Player"), Is.SameAs(player));
                Assert.That(Require(scene, "Bot"), Is.SameAs(bot));
                SpawnDefinition playerSpawn = RequireSpawn(SpawnRole.Player);
                SpawnDefinition botSpawn = RequireSpawn(SpawnRole.Bot);
                AssertVector3(player.position, playerSpawn.Position, "Player");
                AssertVector3(bot.position, botSpawn.Position, "Bot");
                Vector2 facing = ReadFacingDirection(botAI);
                float facingAngle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
                Assert.That(Mathf.DeltaAngle(facingAngle, botSpawn.RotationDegrees),
                    Is.EqualTo(0f).Within(0.01f));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static SpawnDefinition RequireSpawn(SpawnRole role) =>
            MapLayoutCatalog.LaunchMap.Spawns.Single(item => item.Role == role);

        private static Vector2 ReadFacingDirection(BotAI botAI)
        {
            FieldInfo field = typeof(BotAI).GetField(
                "facingDirection", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (Vector2)field.GetValue(botAI);
        }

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
