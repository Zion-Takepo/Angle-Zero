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
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-2 DoD (Test A/B/C): the four brand-new Actors (attacker_bot_01/02,
    /// defender_bot_02/03) are uniquely identified with the correct TeamId/role, their formal
    /// spawn positions avoid every fixed structure/destructible wall/BombSite footprint and keep
    /// >=1m same-team clearance, and the Editor builder is idempotent when run twice on the same
    /// scene.
    /// </summary>
    public class Step3_2RosterCatalogEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [Test]
        public void TestA_CatalogHasFourUniqueNewActorsWithCorrectTeamsAndRoles()
        {
            var spawns = Phase3RosterCatalog.NewActorSpawns;
            Assert.That(spawns.Count, Is.EqualTo(4));
            Assert.That(spawns.Select(s => s.ActorId).Distinct().Count(), Is.EqualTo(4),
                "All four new Actor IDs must be unique.");

            var attackerBot01 = spawns.Single(s => s.ActorId == "attacker_bot_01");
            var attackerBot02 = spawns.Single(s => s.ActorId == "attacker_bot_02");
            var defenderBot02 = spawns.Single(s => s.ActorId == "defender_bot_02");
            var defenderBot03 = spawns.Single(s => s.ActorId == "defender_bot_03");

            Assert.That(attackerBot01.TeamId, Is.EqualTo(TeamId.Attackers));
            Assert.That(attackerBot02.TeamId, Is.EqualTo(TeamId.Attackers));
            Assert.That(defenderBot02.TeamId, Is.EqualTo(TeamId.Defenders));
            Assert.That(defenderBot03.TeamId, Is.EqualTo(TeamId.Defenders));

            Assert.That(attackerBot01.Role, Is.EqualTo(BotRole.AttackerFollower));
            Assert.That(attackerBot02.Role, Is.EqualTo(BotRole.AttackerFollower));
            Assert.That(defenderBot02.Role, Is.EqualTo(BotRole.DefenderSiteB));
            Assert.That(defenderBot03.Role, Is.EqualTo(BotRole.DefenderRoamer));
        }

        [Test]
        public void TestB_NewActorSpawnsAvoidFixedStructuresDestructibleWallsAndBombSites()
        {
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            const float actorFootprintRadius = 0.16f; // matches PlayerController/BotAI collisionRadius + skin

            foreach (var spawn in Phase3RosterCatalog.NewActorSpawns)
            {
                foreach (var element in layout.FixedStructures
                    .Concat<MapElementDefinition>(layout.DestructibleWalls)
                    .Concat(layout.BombSites))
                {
                    Vector2 offset = (Vector2)spawn.Position - (Vector2)element.Position;
                    Vector2 halfSize = element.Size * 0.5f;
                    float clearX = Mathf.Abs(offset.x) - halfSize.x;
                    float clearY = Mathf.Abs(offset.y) - halfSize.y;
                    bool clear = clearX > actorFootprintRadius || clearY > actorFootprintRadius;
                    Assert.That(clear, Is.True,
                        $"{spawn.ActorId} overlaps {element.Id}.");
                }

                Assert.That(spawn.Position.x, Is.InRange(layout.MinimumX, layout.MaximumX));
                Assert.That(spawn.Position.y, Is.InRange(layout.MinimumY, layout.MaximumY));
            }
        }

        [Test]
        public void TestB_AllSixActorsAreSeparatedAtRoundStart()
        {
            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            Vector2 playerSpawn = layout.Spawns.Single(s => s.Role == SpawnRole.Player).Position;
            Vector2 defenderBot01Spawn = layout.Spawns.Single(s => s.Role == SpawnRole.Bot).Position;

            var all = new System.Collections.Generic.List<(string id, TeamId team, Vector2 pos)>();
            foreach (var s in Phase3RosterCatalog.NewActorSpawns)
                all.Add((s.ActorId, s.TeamId, s.Position));
            all.Add(("attacker_player", TeamId.Attackers, playerSpawn));
            all.Add(("defender_bot_01", TeamId.Defenders, defenderBot01Spawn));

            Assert.That(all.Select(a => a.id).Distinct().Count(), Is.EqualTo(6));
            Assert.That(all.Count(a => a.team == TeamId.Attackers), Is.EqualTo(3));
            Assert.That(all.Count(a => a.team == TeamId.Defenders), Is.EqualTo(3));

            foreach (var a in all)
            foreach (var b in all)
            {
                if (a.id == b.id)
                    continue;

                float distance = Vector2.Distance(a.pos, b.pos);
                if (a.team == b.team)
                    Assert.That(distance, Is.GreaterThanOrEqualTo(1f),
                        $"{a.id} and {b.id} (same team) must be >=1m apart at spawn.");
                else
                    Assert.That(distance, Is.GreaterThanOrEqualTo(8f),
                        $"{a.id} and {b.id} (opposing teams) must not start close enough to immediately engage.");
            }
        }

        [Test]
        public void TestC_BuilderCanRunTwiceWithoutDuplicatingActorsOrDriftingWiring()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step3_2ThreeVsThreeBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 3-2 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                string[] expectedNames =
                {
                    "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03",
                };
                foreach (string name in expectedNames)
                {
                    GameObject[] matches = scene.GetRootGameObjects().Where(r => r.name == name).ToArray();
                    Assert.That(matches.Length, Is.EqualTo(1), $"Expected exactly one root named {name}.");
                }

                string[] actorIds = scene.GetRootGameObjects()
                    .Select(r => r.GetComponent<TeamMember>())
                    .Where(m => m != null)
                    .Select(m => ReadActorId(m))
                    .ToArray();
                Assert.That(actorIds.Length, Is.EqualTo(6));
                Assert.That(actorIds.Distinct().Count(), Is.EqualTo(6), "No duplicate ActorId after a second Rebuild.");
                Assert.That(actorIds, Is.EquivalentTo(new[]
                {
                    "attacker_player", "attacker_bot_01", "attacker_bot_02",
                    "defender_bot_01", "defender_bot_02", "defender_bot_03",
                }));

                // Step 12 map generated content must be untouched by a second Rebuild.
                Assert.That(scene.GetRootGameObjects().Count(r => r.name == "Stage12_4_Generated"), Is.EqualTo(1));
                Assert.That(scene.GetRootGameObjects().Count(r => r.name == "Stage12_6_DestructibleWalls_Generated"), Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static string ReadActorId(TeamMember member)
        {
            FieldInfo field = typeof(TeamMember).GetField("actorId", BindingFlags.NonPublic | BindingFlags.Instance);
            return (string)field.GetValue(member);
        }
    }
}
