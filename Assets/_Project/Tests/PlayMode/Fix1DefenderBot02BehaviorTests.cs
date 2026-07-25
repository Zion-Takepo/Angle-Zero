using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Objective;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 1: defender_bot_02 (Site B, east side) visibly glided sideways while patrolling --
    /// BotAI.MoveWithCollision never updated facingDirection/transform.rotation during non-combat
    /// movement (only Engaging's own combat branch did), so a Bot's facing stayed frozen at
    /// whatever it was at spawn regardless of which way it actually walked. defender_bot_02 spawns
    /// facing 135 deg while patrolling a horizontal (0/180 deg) axis -- a large, visible mismatch.
    /// defender_bot_03's own spawn facing (180 deg) happens to coincide with its own horizontal
    /// patrol axis, which is why the same underlying defect went unnoticed there.
    /// </summary>
    public class Fix1DefenderBot02BehaviorTests : InputTestFixture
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
        public IEnumerator TestA_SpawnedWithCorrectIdentityAndRole()
        {
            yield return LoadScene();

            GameObject bot = GameObject.Find("DefenderBot02");
            Assert.That(bot, Is.Not.Null);

            var team = bot.GetComponent<TeamMember>();
            Assert.That(team.ActorId, Is.EqualTo("defender_bot_02"));
            Assert.That(team.TeamId, Is.EqualTo(TeamId.Defenders));

            var ai = bot.GetComponent<BotAI>();
            Assert.That(ai.Role, Is.EqualTo(BotRole.DefenderSiteB));

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Assert.That(roster.Survivors, Has.Some.Matches<TeamMember>(m => m.ActorId == "defender_bot_02"));
        }

        [UnityTest]
        public IEnumerator TestB_PatrolPointsAreClearOfWallsCoverAndBombSite()
        {
            yield return LoadScene();

            GameObject bot = GameObject.Find("DefenderBot02");
            var ai = bot.GetComponent<BotAI>();
            Vector2 pointA = ReadVector2Field(ai, "patrolPointA");
            Vector2 pointB = ReadVector2Field(ai, "patrolPointB");

            int blockingMask = 1 << LayerMask.NameToLayer(AngleZero.Combat.PhysicsLayers.WallBlocking);
            Assert.That(Physics2D.OverlapCircle(pointA, 0.1f, blockingMask), Is.Null, "patrolPointA must not sit inside a blocking wall.");
            Assert.That(Physics2D.OverlapCircle(pointB, 0.1f, blockingMask), Is.Null, "patrolPointB must not sit inside a blocking wall.");

            GameObject siteB = GameObject.Find("BombSite_B");
            Assert.That(Vector2.Distance(pointA, siteB.transform.position), Is.GreaterThan(0.1f));
        }

        [UnityTest]
        public IEnumerator TestC_DoesNotEngageWithoutASightedEnemy()
        {
            yield return LoadScene();

            GameObject bot = GameObject.Find("DefenderBot02");
            var ai = bot.GetComponent<BotAI>();

            for (int i = 0; i < 50; i++)
                ai.Tick(0.02f);

            Assert.That(ai.State, Is.EqualTo(BotState.Searching), "Must not start Engaging with no enemy actually in sight.");
        }

        [UnityTest]
        public IEnumerator TestD_PatrolsSmoothlyBetweenPatrolPoints_NoWallPushing_NoJitter()
        {
            yield return LoadScene();

            GameObject bot = GameObject.Find("DefenderBot02");
            var ai = bot.GetComponent<BotAI>();
            Vector2 pointA = ReadVector2Field(ai, "patrolPointA");
            Vector2 pointB = ReadVector2Field(ai, "patrolPointB");

            float minX = Mathf.Min(pointA.x, pointB.x) - 0.3f;
            float maxX = Mathf.Max(pointA.x, pointB.x) + 0.3f;

            Vector3 previous = bot.transform.position;
            int reversalCount = 0;
            float lastDeltaX = 0f;
            for (int i = 0; i < 500; i++) // 10 simulated seconds
            {
                ai.Tick(0.02f);
                Vector3 current = bot.transform.position;

                Assert.That(current.x, Is.InRange(minX, maxX), "Must stay within its own patrol span, not push through a wall past it.");

                float deltaX = current.x - previous.x;
                if (Mathf.Abs(deltaX) > 0.0001f && Mathf.Abs(lastDeltaX) > 0.0001f && Mathf.Sign(deltaX) != Mathf.Sign(lastDeltaX))
                    reversalCount++;
                if (Mathf.Abs(deltaX) > 0.0001f)
                    lastDeltaX = deltaX;

                previous = current;
            }

            // A clean back-and-forth patrol over 10s reverses direction only a handful of times
            // (once per leg); rapid oscillation ("小刻みな方向反転") would produce dozens.
            Assert.That(reversalCount, Is.LessThan(15), $"Reversed direction {reversalCount} times in 10s -- looks like jitter, not a clean patrol.");
        }

        [UnityTest]
        public IEnumerator TestE_FacingTracksActualPatrolMovementDirection_NotFrozenAtSpawnAngle()
        {
            yield return LoadScene();

            GameObject bot = GameObject.Find("DefenderBot02");
            var ai = bot.GetComponent<BotAI>();
            Vector2 spawnFacing = ai.FacingDirection;

            // The patrol leg is only 1.5m (patrolPointA is the bot's own spawn point, so it heads
            // toward patrolPointB immediately), so it reverses direction roughly every ~0.8s --
            // sample continuously across a few legs rather than checking one fixed-time snapshot,
            // which could land right at a reversal (facing mid-transition between +X and -X).
            float maxFacingX = float.NegativeInfinity;
            bool everMovedPositiveX = false;
            for (int i = 0; i < 200; i++) // 4s, several full patrol legs
            {
                Vector3 prevPos = bot.transform.position;
                ai.Tick(0.02f);
                if (bot.transform.position.x > prevPos.x)
                    everMovedPositiveX = true;
                maxFacingX = Mathf.Max(maxFacingX, ai.FacingDirection.x);
            }

            Assert.That(everMovedPositiveX, Is.True, "Setup: the bot should move in +X at some point while patrolling this leg.");
            Assert.That(ai.FacingDirection, Is.Not.EqualTo(spawnFacing),
                "Facing must update while patrolling, not stay frozen at the spawn angle.");
            Assert.That(maxFacingX, Is.GreaterThan(0.5f),
                "Facing should track the actual +X patrol movement direction at some point, not stay pinned off at the unrelated 135 deg spawn angle.");
        }

        [UnityTest]
        public IEnumerator TestF_NeverTargetsAnAlly()
        {
            yield return LoadScene();

            GameObject bot = GameObject.Find("DefenderBot02");
            GameObject otherDefender = GameObject.Find("Bot"); // defender_bot_01
            var ai = bot.GetComponent<BotAI>();

            otherDefender.transform.position = bot.transform.position + (Vector3)((Vector2)bot.transform.right * 1f);
            Physics2D.SyncTransforms();
            ai.Tick(0.02f);

            Assert.That(ai.State, Is.EqualTo(BotState.Searching), "A Defender must never engage another Defender.");
        }

        [UnityTest]
        public IEnumerator TestG_CanBecomeTheDefuseAssignee_AndResumesPatrolAfterwards()
        {
            yield return LoadScene();

            Phase3BombController bombController = GameObject.Find("Phase3BombController").GetComponent<Phase3BombController>();
            Phase3DefuseCoordinator coordinator = GameObject.Find("Phase3DefuseCoordinator").GetComponent<Phase3DefuseCoordinator>();
            GameObject player = GameObject.Find("Player");
            GameObject siteB = GameObject.Find("BombSite_B");
            player.transform.position = siteB.transform.position;
            Physics2D.SyncTransforms();

            bombController.Tick(0.02f, true);
            bombController.Tick(3f, true);
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Planted));

            // Unlike defender_bot_01, defender_bot_02 has a live TeamRoster reference (Step 3-2's
            // own ConfigureDefenderBot01 doc explains why _01 alone keeps its legacy hardcoded
            // target instead), so it dynamically retargets the nearest visible enemy every tick.
            // Leaving the Player standing on the Bomb would make it immediately visible and pull
            // defender_bot_02 into Engaging, where TickApproach's own "not mid-fight" condition
            // never lets it start defusing -- retreat the Player first, mirroring
            // Step3_5DefuseSceneIntegrationTests' own PlantAtSiteA helper.
            player.transform.position += new Vector3(0f, 100f, 0f);
            Physics2D.SyncTransforms();

            GameObject bot = GameObject.Find("DefenderBot02");
            var ai = bot.GetComponent<BotAI>();
            for (int i = 0; i < 2000 && bombController.CurrentState != BombState.Defusing; i++)
            {
                coordinator.Tick(0.05f);
                ai.Tick(0.05f);
            }

            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Defusing));
            Assert.That(coordinator.DefuserActorId, Is.EqualTo("defender_bot_02"),
                "The nearest defender to BombSite_B should be assigned.");
            Assert.That(ai.ExternalActionsSuspended, Is.True);

            // Cancel the defuse (out of range) and confirm the Bot's own AI resumes normal patrol
            // (not stuck suspended, not stuck with a stale moveOverrideTarget).
            bot.transform.position += new Vector3(0f, 10f, 0f);
            Physics2D.SyncTransforms();
            for (int i = 0; i < 10; i++)
            {
                coordinator.Tick(0.05f);
                ai.Tick(0.05f);
            }

            Assert.That(ai.ExternalActionsSuspended, Is.False, "Must resume normal AI once the defuse is cancelled.");
        }

        private static Vector2 ReadVector2Field(BotAI ai, string fieldName)
        {
            var field = typeof(BotAI).GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"Missing field BotAI.{fieldName}");
            return (Vector2)(Vector3)field.GetValue(ai); // patrolPointA/B are Vector3 fields
        }
    }
}
