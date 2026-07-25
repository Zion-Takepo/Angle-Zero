using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Map;
using AngleZero.Player;
using AngleZero.Team;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-1 DoD (Test H/I): the TeamRoster wiring integrates cleanly into the real,
    /// committed scene -- present once, no missing references, no drift in registered counts
    /// across frames -- without disturbing anything Step 3-1 was told not to touch (Spawn
    /// positions, Step 12 map generated objects, Camera/Fog/Peek/sound-perception/Drone wiring).
    /// Also confirms repeated Scene loads (standing in for Step 3-9's eventual rematch reload,
    /// which doesn't exist yet) never leak state between loads, since TeamRoster/TeamMember carry
    /// no static fields.
    /// </summary>
    public class Step3_1SceneIntegrationTests : InputTestFixture
    {
        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator TestH_RosterExistsOnce_NoMissingReferences_CountsStableAcrossFrames()
        {
            yield return LoadScene();

            TeamRoster[] rosters = Object.FindObjectsByType<TeamRoster>(FindObjectsSortMode.None);
            Assert.That(rosters.Length, Is.EqualTo(1), "Exactly one TeamRoster must exist.");

            var roster = rosters[0];
            // Phase 3 Step 3-2 replaced the provisional 1v1 with the formal 3v3 roster; the
            // Player/Bot-specific assertions right below (ActorId, TeamId, still-formal-spawn)
            // are unaffected since Step 3-2 re-wires those two Actors in place rather than
            // replacing them.
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));

            var player = GameObject.Find("Player");
            var bot = GameObject.Find("Bot");
            var playerMember = player.GetComponent<TeamMember>();
            var botMember = bot.GetComponent<TeamMember>();
            Assert.That(playerMember, Is.Not.Null);
            Assert.That(botMember, Is.Not.Null);
            Assert.That(playerMember.ActorId, Is.EqualTo("attacker_player"));
            Assert.That(botMember.ActorId, Is.EqualTo("defender_bot_01"));
            Assert.That(playerMember.TeamId, Is.EqualTo(TeamId.Attackers));
            Assert.That(botMember.TeamId, Is.EqualTo(TeamId.Defenders));

            // No missing references on the newly-added components.
            var rosterField = typeof(TeamMember).GetField("roster",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(rosterField.GetValue(playerMember), Is.Not.Null,
                "Player's TeamMember must have a real TeamRoster reference, not a missing/null one.");

            for (int i = 0; i < 5; i++)
            {
                yield return null;
                Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3),
                    "Registered counts must not drift across frames once Play has started.");
                Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));
            }
        }

        [UnityTest]
        public IEnumerator TestH_ExistingSystemsRemainWired_AndSpawnsUnchanged()
        {
            yield return LoadScene();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            var player = GameObject.Find("Player");
            var bot = GameObject.Find("Bot");

            Vector2 playerSpawn = layout.Spawns.Single(s => s.Role == SpawnRole.Player).Position;
            Vector2 botSpawn = layout.Spawns.Single(s => s.Role == SpawnRole.Bot).Position;
            Assert.That((Vector2)player.transform.position, Is.EqualTo(playerSpawn),
                "Step 3-1 must not move the Player's formal spawn.");
            Assert.That((Vector2)bot.transform.position, Is.EqualTo(botSpawn),
                "Step 3-1 must not move the Bot's formal spawn.");

            // Camera (§18.3), Fog (§5/Fix2), sound perception (§19/Fix6), Drone all still present
            // and wired.
            var camera = GameObject.Find("Main Camera").GetComponent<CameraFollow>();
            Assert.That(camera, Is.Not.Null);
            Assert.That(GameObject.Find("FogOfWar").GetComponent<FogOfWarRenderer>(), Is.Not.Null);
            Assert.That(GameObject.Find("SoundPerception").GetComponent<SoundPerceptionRenderer>(), Is.Not.Null);
            Assert.That(player.GetComponent<PeekController>(), Is.Not.Null);
            Assert.That(player.GetComponent<DroneOperator>(), Is.Not.Null);

            // Step 12 map generated objects untouched.
            Assert.That(GameObject.Find("Stage12_4_Generated"), Is.Not.Null);
            Assert.That(GameObject.Find("Stage12_5_Interior_Generated"), Is.Not.Null);
            Assert.That(GameObject.Find("Stage12_6_DestructibleWalls_Generated"), Is.Not.Null);
            Assert.That(GameObject.Find("BombSite_A"), Is.Not.Null);
            Assert.That(GameObject.Find("BombSite_B"), Is.Not.Null);

            camera.Tick();
            Assert.That(camera.transform.position.x, Is.EqualTo(player.transform.position.x).Within(0.001f),
                "§18.3 strict player-centering must be unaffected by Step 3-1.");
        }

        // Test I is split across three separate [UnityTest] methods rather than looping
        // SceneManager.LoadScene inside one method: repeatedly loading a scene full of
        // OnScreenButtons within a single test's body outruns InputTestFixture's own device
        // cleanup (only run between test methods, via SetUp/TearDown), which surfaced as a real
        // but unrelated Input System exception (OnScreenControl.OnDisable hitting a torn-down
        // control). Separate test methods give each load a clean InputTestFixture cycle, which is
        // what actually matters here: TeamRoster/TeamMember carry no static state at all, so each
        // fresh load is guaranteed to start clean regardless of how many prior loads happened in
        // other tests.
        [UnityTest]
        public IEnumerator TestI_FirstLoad_RosterStartsCleanAndAttackerDeathIsTracked()
        {
            yield return LoadScene();
            AssertFreshRosterThenKillAttacker(0);
        }

        [UnityTest]
        public IEnumerator TestI_SecondLoad_RosterStartsCleanAgain()
        {
            yield return LoadScene();
            AssertFreshRosterThenKillAttacker(1);
        }

        [UnityTest]
        public IEnumerator TestI_ThirdLoad_RosterStartsCleanAgain()
        {
            yield return LoadScene();
            AssertFreshRosterThenKillAttacker(2);
        }

        private static void AssertFreshRosterThenKillAttacker(int loadIndex)
        {
            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3),
                $"Load #{loadIndex}: exactly three Attackers must be registered, no leftover from a prior load.");
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3),
                $"Load #{loadIndex}: exactly three Defenders must be registered, no leftover from a prior load.");
            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.AliveCount(TeamId.Defenders), Is.EqualTo(3));
            Assert.That(roster.IsTeamEliminated(TeamId.Attackers), Is.False);
            Assert.That(roster.IsTeamEliminated(TeamId.Defenders), Is.False);

            // Kill the Player on this load only -- must not affect any other load's fresh
            // Roster/TeamMember instances at all (each is its own scene load in its own test).
            // With the formal 3v3 roster (Step 3-2), the Player's death alone no longer
            // eliminates the Attackers team -- two ally Bots remain.
            GameObject.Find("Player").GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(1));
            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(2));
            Assert.That(roster.IsTeamEliminated(TeamId.Attackers), Is.False);
        }
    }
}
