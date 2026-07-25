using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Environment;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Team;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-2 DoD (Test A/D/E/F/G/H/I/J): the committed scene carries the formal
    /// 6-Actor roster, ally-follow and defender-patrol behaviors work, all six respect team-based
    /// friend/foe recognition and wall/cover obstruction, no Actor fully overlaps another, the
    /// Player's death doesn't stop the ally Bots, and every pre-existing system (Camera, Fog,
    /// Peek, sound-perception, Drone, minimap, Step 12 walls/sites, Step 3-1 TeamRoster) remains
    /// wired exactly as before.
    /// </summary>
    public class Step3_2SceneIntegrationTests : InputTestFixture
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

        private static readonly string[] AttackerIds = { "attacker_player", "attacker_bot_01", "attacker_bot_02" };
        private static readonly string[] DefenderIds = { "defender_bot_01", "defender_bot_02", "defender_bot_03" };

        [UnityTest]
        public IEnumerator TestA_SixActorsRegisteredWithCorrectTeamsAndUniqueIds()
        {
            yield return LoadScene();

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));
            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.AliveCount(TeamId.Defenders), Is.EqualTo(3));
            Assert.That(roster.TotalCount(TeamId.Neutral), Is.EqualTo(0));

            var allMembers = Object.FindObjectsByType<TeamMember>(FindObjectsSortMode.None);
            Assert.That(allMembers.Length, Is.EqualTo(6));
            Assert.That(allMembers.Select(m => m.ActorId).Distinct().Count(), Is.EqualTo(6));
            Assert.That(allMembers.Where(m => m.TeamId == TeamId.Attackers).Select(m => m.ActorId),
                Is.EquivalentTo(AttackerIds));
            Assert.That(allMembers.Where(m => m.TeamId == TeamId.Defenders).Select(m => m.ActorId),
                Is.EquivalentTo(DefenderIds));
        }

        [UnityTest]
        public IEnumerator TestD_AttackerFollowersHoldDistinctPreferredDistanceAndRejoinWhenFar()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject bot02 = GameObject.Find("AttackerBot02");
            BotAI ai01 = bot01.GetComponent<BotAI>();
            BotAI ai02 = bot02.GetComponent<BotAI>();

            for (int i = 0; i < 300; i++)
                ai01.Tick(0.02f);
            for (int i = 0; i < 300; i++)
                ai02.Tick(0.02f);

            float d01 = Vector2.Distance(bot01.transform.position, player.transform.position);
            float d02 = Vector2.Distance(bot02.transform.position, player.transform.position);
            Assert.That(d01, Is.InRange(1.5f, 4.5f), "Follower 1 should settle near the 2-4m preferred band.");
            Assert.That(d02, Is.InRange(1.5f, 4.5f), "Follower 2 should settle near the 2-4m preferred band.");
            Assert.That(Vector2.Distance(bot01.transform.position, bot02.transform.position),
                Is.GreaterThan(0.5f), "The two followers must occupy distinct positions.");

            // Move the player far away and confirm the follower rejoins instead of loitering.
            player.transform.position += new Vector3(30f, 0f, 0f);
            Physics2D.SyncTransforms();
            Vector3 before = bot01.transform.position;
            ai01.Tick(0.5f);
            Assert.That(Vector2.Distance(bot01.transform.position, player.transform.position),
                Is.LessThan(Vector2.Distance(before, player.transform.position)),
                "A follower more than 8m from the Player must move to rejoin.");
        }

        [UnityTest]
        public IEnumerator TestE_AttackerFollowersEngageDefendersButNeverAttackers()
        {
            yield return LoadScene();

            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject defender = GameObject.Find("Bot"); // defender_bot_01
            GameObject teammate = GameObject.Find("AttackerBot02");
            BotAI ai01 = bot01.GetComponent<BotAI>();

            // Place the defender directly in front of the follower, within near-circle range.
            // 1m/1.3m (not the map-scale 2m/2.5m) deliberately stays well clear of the west
            // outdoor lane's own building_shell_west_01 wall, which sits only 2m further east of
            // attacker_bot_01's own spawn -- a real generated Step 12-5 wall a first version of
            // this test placed the defender directly inside of.
            defender.transform.position = bot01.transform.position + (Vector3)((Vector2)bot01.transform.right * 1f);
            teammate.transform.position = bot01.transform.position + (Vector3)((Vector2)bot01.transform.right * 1.3f);
            Physics2D.SyncTransforms();

            ai01.Tick(0.02f);

            Assert.That(ai01.State, Is.EqualTo(BotState.Engaging), "A follower must engage a visible enemy.");

            var targetHealthField = typeof(BotAI).GetField("targetHealth", BindingFlags.NonPublic | BindingFlags.Instance);
            var targetHealth = (HealthComponent)targetHealthField.GetValue(ai01);
            Assert.That(targetHealth, Is.EqualTo(defender.GetComponent<HealthComponent>()),
                "The nearest visible enemy (the Defender) must be selected, never the teammate.");
        }

        [UnityTest]
        public IEnumerator TestF_DefenderRolesSitNearSitesAndCenterAndNeverAttackEachOther()
        {
            yield return LoadScene();

            GameObject defender01 = GameObject.Find("Bot");
            GameObject defender02 = GameObject.Find("DefenderBot02");
            GameObject defender03 = GameObject.Find("DefenderBot03");
            GameObject siteA = GameObject.Find("BombSite_A");
            GameObject siteB = GameObject.Find("BombSite_B");

            Assert.That(Vector2.Distance(defender01.transform.position, siteA.transform.position), Is.LessThan(6f));
            Assert.That(Vector2.Distance(defender02.transform.position, siteB.transform.position), Is.LessThan(6f));
            Assert.That(Vector2.Distance(defender03.transform.position, siteA.transform.position), Is.GreaterThan(6f));
            Assert.That(Vector2.Distance(defender03.transform.position, siteB.transform.position), Is.GreaterThan(6f),
                "Defender 03 (roamer) should hold the connector corridor, not either site.");

            BotAI ai01 = defender01.GetComponent<BotAI>();
            Assert.That(ai01.Role, Is.EqualTo(BotRole.DefenderSiteA));
            Assert.That(defender02.GetComponent<BotAI>().Role, Is.EqualTo(BotRole.DefenderSiteB));
            Assert.That(defender03.GetComponent<BotAI>().Role, Is.EqualTo(BotRole.DefenderRoamer));

            // Defenders never engage each other even at close range.
            defender02.transform.position = defender01.transform.position + (Vector3)((Vector2)defender01.transform.right * 2f);
            Physics2D.SyncTransforms();
            ai01.Tick(0.02f);
            Assert.That(ai01.State, Is.EqualTo(BotState.Searching), "A Defender must never engage another Defender.");
        }

        [UnityTest]
        public IEnumerator TestF_DefenderPatrolStaysWithinASmallRadiusOfItsHomeArea()
        {
            yield return LoadScene();

            // defender_bot_01 ("Bot") deliberately keeps its pre-Phase-3 behavior unchanged (see
            // Step3_2ThreeVsThreeBuilder.ConfigureDefenderBot01's own doc) and has no patrol of
            // its own; DefenderBot02 is one of the two brand-new patrol-enabled defenders.
            GameObject defender02 = GameObject.Find("DefenderBot02");
            Vector3 home = defender02.transform.position;
            BotAI ai02 = defender02.GetComponent<BotAI>();

            for (int i = 0; i < 500; i++)
                ai02.Tick(0.02f);

            Assert.That(Vector2.Distance(defender02.transform.position, home), Is.LessThan(3f),
                "Patrol must stay within a small radius of the defender's initial area.");
        }

        [UnityTest]
        public IEnumerator TestG_AllBotsAreBlockedByAFixedWall()
        {
            yield return LoadScene();

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            var wallGo = new GameObject("TestBlockingWall");
            wallGo.layer = wallLayer;
            var collider = wallGo.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(4f, 4f);

            foreach (string name in new[] { "AttackerBot01", "AttackerBot02", "Bot", "DefenderBot02", "DefenderBot03" })
            {
                GameObject bot = GameObject.Find(name);
                wallGo.transform.position = bot.transform.position + new Vector3(0.5f, 0f, 0f);
                Physics2D.SyncTransforms();

                var patrolEnabledField = typeof(BotAI).GetField("patrolEnabled", BindingFlags.NonPublic | BindingFlags.Instance);
                var followTargetField = typeof(BotAI).GetField("followTarget", BindingFlags.NonPublic | BindingFlags.Instance);
                BotAI ai = bot.GetComponent<BotAI>();

                Vector3 before = bot.transform.position;
                bool hasMovementDriver = (bool)patrolEnabledField.GetValue(ai) || followTargetField.GetValue(ai) != null;
                if (hasMovementDriver)
                {
                    for (int i = 0; i < 50; i++)
                        ai.Tick(0.1f);
                    Assert.That(bot.transform.position.x, Is.LessThanOrEqualTo(before.x + 0.55f),
                        $"{name} must not pass through a fixed wall directly ahead.");
                }
            }

            Object.DestroyImmediate(wallGo);
        }

        [UnityTest]
        public IEnumerator TestH_NoTwoActorsFullyOverlapAtSpawn()
        {
            yield return LoadScene();

            string[] allNames = { "Player", "AttackerBot01", "AttackerBot02", "Bot", "DefenderBot02", "DefenderBot03" };
            GameObject[] actors = allNames.Select(GameObject.Find).ToArray();

            for (int i = 0; i < actors.Length; i++)
            for (int j = i + 1; j < actors.Length; j++)
            {
                float distance = Vector2.Distance(actors[i].transform.position, actors[j].transform.position);
                Assert.That(distance, Is.GreaterThan(0.05f),
                    $"{actors[i].name} and {actors[j].name} must not fully overlap at spawn.");
            }
        }

        [UnityTest]
        public IEnumerator TestI_PlayerDeathLeavesAllyBotsActingAndRosterAtTwoSurvivors()
        {
            yield return LoadScene();

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            BotAI ai01 = bot01.GetComponent<BotAI>();

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);

            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(2));
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(1));
            Assert.That(roster.IsTeamEliminated(TeamId.Attackers), Is.False,
                "Two ally Bots still alive: Attackers must not be considered eliminated.");

            // The ally Bot must keep acting (following/engaging), not freeze because the Player died.
            Assert.That(ai01.enabled, Is.True);
            Vector3 before = bot01.transform.position;
            player.transform.position += new Vector3(5f, 0f, 0f);
            Physics2D.SyncTransforms();
            for (int i = 0; i < 50; i++)
                ai01.Tick(0.02f);
            Assert.That(bot01.transform.position, Is.Not.EqualTo(before),
                "An ally Bot must keep acting (still following) after the Player dies.");
        }

        [UnityTest]
        public IEnumerator TestJ_ExistingSystemsRemainWiredAndUntouched()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            var camera = GameObject.Find("Main Camera").GetComponent<CameraFollow>();
            camera.Tick();
            Assert.That(camera.transform.position.x, Is.EqualTo(player.transform.position.x).Within(0.001f),
                "§18.3 strict player-centering must be unaffected by Step 3-2.");

            Assert.That(GameObject.Find("FogOfWar").GetComponent<FogOfWarRenderer>(), Is.Not.Null);
            Assert.That(GameObject.Find("SoundPerception").GetComponent("SoundPerceptionRenderer"), Is.Not.Null);
            Assert.That(player.GetComponent<PeekController>(), Is.Not.Null);
            Assert.That(player.GetComponent<DroneOperator>(), Is.Not.Null);

            Assert.That(GameObject.Find("Stage12_4_Generated"), Is.Not.Null);
            Assert.That(GameObject.Find("Stage12_5_Interior_Generated"), Is.Not.Null);
            Assert.That(GameObject.Find("Stage12_6_DestructibleWalls_Generated")
                    .GetComponentsInChildren(typeof(DestructibleWall), true),
                Has.Length.EqualTo(10));
            Assert.That(GameObject.Find("BombSite_A"), Is.Not.Null);
            Assert.That(GameObject.Find("BombSite_B"), Is.Not.Null);

            var minimapMarkers = Object.FindObjectsByType<AngleZero.UI.MinimapStageElement>(FindObjectsSortMode.None);
            foreach (var marker in minimapMarkers)
            {
                Assert.That(marker.GetComponentInParent<BotAI>(), Is.Null,
                    "No Bot must register itself on the minimap (Fix19: Player + static stage only).");
            }

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Assert.That(roster, Is.Not.Null, "Step 3-1's TeamRoster must still exist.");
        }
    }
}
