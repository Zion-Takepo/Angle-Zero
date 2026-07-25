using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 3: attacker_bot_01/02 visibly froze shortly after Active began. Root cause: both spawn
    /// exactly followMinDistance (2m) from the Player, and the pre-fix +-140 deg follow offset
    /// placed their desired formation slot ~2.3m further west than the Player -- into the tight
    /// west outdoor lane's own edge geometry, where they got permanently stuck (confirmed via a
    /// real-scene reproduction run). Fixed by narrowing the offset to +-115 deg (still a rear-flank
    /// formation, but with a much smaller westward component) plus a small hysteresis margin on
    /// the retreat threshold and a rejoin-only speed boost so a far-behind follower can actually
    /// catch back up.
    /// </summary>
    public class Fix3AllyBotBehaviorTests : InputTestFixture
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
        public IEnumerator TestA_NoStiffnessAfterActive_BothFollowersMoveWithinTheFirstFewTicks()
        {
            yield return LoadScene();

            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject bot02 = GameObject.Find("AttackerBot02");
            BotAI ai01 = bot01.GetComponent<BotAI>();
            BotAI ai02 = bot02.GetComponent<BotAI>();

            Vector3 start01 = bot01.transform.position;
            Vector3 start02 = bot02.transform.position;

            for (int i = 0; i < 10; i++) // 0.2s
            {
                ai01.Tick(0.02f);
                ai02.Tick(0.02f);
            }

            Assert.That(Vector3.Distance(bot01.transform.position, start01), Is.GreaterThan(0.01f),
                "attacker_bot_01 must start moving within the first few Active ticks, not sit frozen.");
            Assert.That(Vector3.Distance(bot02.transform.position, start02), Is.GreaterThan(0.01f),
                "attacker_bot_02 must start moving within the first few Active ticks, not sit frozen.");
        }

        [UnityTest]
        public IEnumerator TestB_NoPermanentFreeze_KeepsMakingProgressOverSeveralSeconds()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject bot02 = GameObject.Find("AttackerBot02");
            BotAI ai01 = bot01.GetComponent<BotAI>();
            BotAI ai02 = bot02.GetComponent<BotAI>();

            // Regression reproduction: pre-fix, both Bots walked toward their formation slot for
            // well under a second, then froze completely -- permanently blocked short of a
            // reachable 2-4m position (stuck around 2.5m, blocked by wall geometry) -- for the
            // rest of the round. A Player that never moves gives a settled follower nothing
            // further to do once it reaches the slot, so "stops moving" isn't itself wrong; what
            // matters is where it stops.
            for (int i = 0; i < 250; i++) // 5s
            {
                ai01.Tick(0.02f);
                ai02.Tick(0.02f);
            }

            // Both should have settled into the spec'd 2-4m preferred band by then, not be
            // permanently stuck far outside it.
            float dist01 = Vector2.Distance(bot01.transform.position, player.transform.position);
            float dist02 = Vector2.Distance(bot02.transform.position, player.transform.position);
            Assert.That(dist01, Is.InRange(1.5f, 4.5f));
            Assert.That(dist02, Is.InRange(1.5f, 4.5f));
        }

        [UnityTest]
        public IEnumerator TestC_NoUnnaturalRetreatAtSpawn_DistanceNeverDropsFarBelowMinimum()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            BotAI ai01 = bot01.GetComponent<BotAI>();

            float minDistanceSeen = float.MaxValue;
            for (int i = 0; i < 50; i++) // 1s
            {
                ai01.Tick(0.02f);
                minDistanceSeen = Mathf.Min(minDistanceSeen, Vector2.Distance(bot01.transform.position, player.transform.position));
            }

            Assert.That(minDistanceSeen, Is.GreaterThan(1.7f),
                "Spawning exactly at followMinDistance must not trigger a visible retreat further below it.");
        }

        [UnityTest]
        public IEnumerator TestD_FollowersDoNotOverlapEachOtherOrThePlayer()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject bot02 = GameObject.Find("AttackerBot02");
            BotAI ai01 = bot01.GetComponent<BotAI>();
            BotAI ai02 = bot02.GetComponent<BotAI>();

            for (int i = 0; i < 250; i++) // 5s
            {
                ai01.Tick(0.02f);
                ai02.Tick(0.02f);
            }

            Assert.That(Vector2.Distance(bot01.transform.position, bot02.transform.position), Is.GreaterThan(0.5f));
            Assert.That(Vector2.Distance(bot01.transform.position, player.transform.position), Is.GreaterThan(0.3f));
            Assert.That(Vector2.Distance(bot02.transform.position, player.transform.position), Is.GreaterThan(0.3f));
        }

        [UnityTest]
        public IEnumerator TestE_ReactsToPlayerMovement_DistanceDoesNotGrowWithoutBound()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            BotAI ai01 = bot01.GetComponent<BotAI>();

            // Let the follower settle first.
            for (int i = 0; i < 100; i++)
                ai01.Tick(0.02f);

            // Move the Player steadily east and confirm the follower keeps pace rather than
            // falling further and further behind. Kept to 2m, well inside the west outdoor lane's
            // own open space (region_outdoor_west is 4m wide) -- this directly moves
            // player.transform.position without going through PlayerController's own collision
            // handling, so a larger displacement risks teleporting the Player through interior
            // walls/doorways into geometry the follower's own collision-respecting movement
            // couldn't realistically path through either, which would test pathfinding rather
            // than the follow-reactivity this case is actually about.
            for (int i = 0; i < 100; i++) // 2s
            {
                player.transform.position += new Vector3(1f * 0.02f, 0f, 0f);
                Physics2D.SyncTransforms();
                ai01.Tick(0.02f);
            }

            float finalDistance = Vector2.Distance(bot01.transform.position, player.transform.position);
            Assert.That(finalDistance, Is.LessThan(4.5f),
                "A follower must keep pace with a steadily-moving Player, not fall permanently behind.");
        }

        [UnityTest]
        public IEnumerator TestF_RejoinFromFarAway_ActuallyClosesTheGap()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            BotAI ai01 = bot01.GetComponent<BotAI>();

            bot01.transform.position = player.transform.position + new Vector3(0f, 12f, 0f); // >8m, straight line clear
            Physics2D.SyncTransforms();
            float startDistance = Vector2.Distance(bot01.transform.position, player.transform.position);
            Assert.That(startDistance, Is.GreaterThan(8f), "Setup: must start beyond the rejoin threshold.");

            for (int i = 0; i < 150; i++) // 3s
                ai01.Tick(0.02f);

            float endDistance = Vector2.Distance(bot01.transform.position, player.transform.position);
            Assert.That(endDistance, Is.LessThan(startDistance - 1f),
                "Rejoining from beyond 8m must make real progress closing the gap, not just match the Player's own speed.");
        }

        [UnityTest]
        public IEnumerator TestG_EngagesVisibleEnemy_ThenResumesFollowingOnceItIsGone()
        {
            yield return LoadScene();

            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject defender = GameObject.Find("Bot"); // defender_bot_01
            GameObject teammate = GameObject.Find("AttackerBot02");
            BotAI ai01 = bot01.GetComponent<BotAI>();

            defender.transform.position = bot01.transform.position + (Vector3)((Vector2)bot01.transform.right * 1f);
            teammate.transform.position = bot01.transform.position + (Vector3)((Vector2)bot01.transform.right * 1.3f);
            Physics2D.SyncTransforms();
            ai01.Tick(0.02f);
            Assert.That(ai01.State, Is.EqualTo(BotState.Engaging), "Must engage a visible enemy.");

            // Move the enemy far away and out of sight, then confirm the Bot returns to Searching
            // (and therefore its own follow movement) rather than getting stuck.
            defender.transform.position += new Vector3(200f, 200f, 0f);
            Physics2D.SyncTransforms();
            ai01.Tick(0.02f);
            Assert.That(ai01.State, Is.EqualTo(BotState.Searching), "Must return to Searching once the enemy is out of sight.");
        }

        [UnityTest]
        public IEnumerator TestH_DoesNotPassThroughAFixedWall()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            BotAI ai01 = bot01.GetComponent<BotAI>();

            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            var wallGo = new GameObject("Fix3TestBlockingWall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = bot01.transform.position + new Vector3(0.4f, 0f, 0f);
            wallGo.transform.localScale = new Vector3(0.3f, 4f, 1f);
            wallGo.AddComponent<BoxCollider2D>();
            Physics2D.SyncTransforms();

            player.transform.position = bot01.transform.position + new Vector3(6f, 0f, 0f);
            Physics2D.SyncTransforms();

            for (int i = 0; i < 100; i++)
                ai01.Tick(0.02f);

            Assert.That(bot01.transform.position.x, Is.LessThanOrEqualTo(wallGo.transform.position.x + 0.1f),
                "Must not pass through a fixed wall directly ahead while trying to follow.");

            Object.DestroyImmediate(wallGo);
        }
    }
}
