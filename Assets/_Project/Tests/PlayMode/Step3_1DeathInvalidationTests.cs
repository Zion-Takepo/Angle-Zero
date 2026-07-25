using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-1 DoD (Test G): confirms the Actor-death invalidations this step actually
    /// added -- Drone activation, Bomb plant, and Bomb defuse all newly gate on
    /// HealthComponent.IsDead (previously none of the three checked it at all) -- and that a
    /// dead Actor's own lack of a Collider2D means it was never able to block anyone else's
    /// movement to begin with (spec's "死体が通路を塞がない"). Movement/shooting/AI death-gating on
    /// PlayerController/BotAI/WeaponController predates this step and is only spot-checked here
    /// as a regression guard, not re-derived.
    /// </summary>
    public class Step3_1DeathInvalidationTests : InputTestFixture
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
        public IEnumerator PlayerDeath_BlocksDroneActivation()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player");
            var droneOperator = player.GetComponent<DroneOperator>();
            var health = player.GetComponent<HealthComponent>();

            health.ApplyDamage(999f, HitZone.Body);

            Assert.That(droneOperator.TryActivate(), Is.False,
                "A dead Player must not be able to launch the Drone.");
        }

        [UnityTest]
        public IEnumerator PlayerDeath_BlocksBombPlantProgress()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player");
            var planter = player.GetComponent<BombPlanter>();
            var siteWest = GameObject.Find("BombSite_A");
            var health = player.GetComponent<HealthComponent>();

            player.transform.position = siteWest.transform.position;
            health.ApplyDamage(999f, HitZone.Body);

            planter.Tick(9f, true);

            Assert.That(planter.PlantedBomb, Is.Null, "A dead Player must not be able to plant the bomb.");
            Assert.That(planter.Progress01, Is.EqualTo(0f), "Plant progress must stay at zero once dead.");
        }

        [UnityTest]
        public IEnumerator PlayerDeath_BlocksBombDefuseProgress()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player");
            var planter = player.GetComponent<BombPlanter>();
            var defuser = player.GetComponent<BombDefuser>();
            var siteWest = GameObject.Find("BombSite_A");
            var health = player.GetComponent<HealthComponent>();

            player.transform.position = siteWest.transform.position;
            planter.Tick(9f, true);
            Assert.That(planter.PlantedBomb, Is.Not.Null, "Setup: a real plant must succeed while alive.");

            defuser.SetTargetBomb(planter.PlantedBomb);
            health.ApplyDamage(999f, HitZone.Body);

            defuser.Tick(9f, true);

            Assert.That(planter.PlantedBomb.WasDefused, Is.False, "A dead Player must not be able to defuse the bomb.");
            Assert.That(defuser.Progress01, Is.EqualTo(0f), "Defuse progress must stay at zero once dead.");
        }

        [UnityTest]
        public IEnumerator BotDeath_StopsEngagingAndFiring()
        {
            yield return LoadScene();

            var bot = GameObject.Find("Bot");
            var botAI = bot.GetComponent<BotAI>();
            var botHealth = bot.GetComponent<HealthComponent>();
            var player = GameObject.Find("Player");
            var playerHealth = player.GetComponent<HealthComponent>();

            // Bring the Player into the Bot's vision so it would normally engage and fire.
            player.transform.position = bot.transform.position + (Vector3)((Vector2)bot.transform.right * 2f);

            botAI.Tick(0.02f);
            Assert.That(botAI.State, Is.EqualTo(BotState.Engaging),
                "Setup: the Bot must engage the Player when placed in its vision cone.");

            botHealth.ApplyDamage(999f, HitZone.Body);
            float healthAtDeath = playerHealth.CurrentHealth;

            for (int i = 0; i < 10; i++)
                botAI.Tick(0.02f);

            Assert.That(playerHealth.CurrentHealth, Is.EqualTo(healthAtDeath),
                "A dead Bot must stop acting entirely -- no further engagement or fire.");
        }

        [UnityTest]
        public IEnumerator DeadActor_HasNoColliderThatBlocksMovement()
        {
            yield return LoadScene();

            var player = GameObject.Find("Player");
            var health = player.GetComponent<HealthComponent>();
            health.ApplyDamage(999f, HitZone.Body);
            yield return null;

            // The dead Player must not itself be a movement obstacle: neither Player nor Bot ever
            // carries a Collider2D on its own root/children (movement blocking is a pure
            // OverlapCircle-vs-Wall-layer check, not character-vs-character collision), so a
            // corpse can never "block a corridor" regardless of death state.
            Assert.That(player.GetComponentsInChildren<Collider2D>(true), Is.Empty,
                "A (dead or alive) Player must carry no Collider2D of its own that could obstruct others.");

            var botGo = GameObject.Find("Bot");
            Assert.That(botGo.GetComponentsInChildren<Collider2D>(true), Is.Empty,
                "A Bot must likewise carry no Collider2D of its own.");
        }

        [UnityTest]
        public IEnumerator PlayerDeath_RosterReflectsSurvivorAndCasualtyCounts()
        {
            yield return LoadScene();

            var rosterGo = GameObject.Find("TeamRoster");
            Assert.That(rosterGo, Is.Not.Null, "TeamRoster must exist in the committed scene.");
            var roster = rosterGo.GetComponent<AngleZero.Team.TeamRoster>();

            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(0));

            var player = GameObject.Find("Player");
            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);

            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(2));
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(1));
            Assert.That(roster.IsTeamEliminated(TeamId.Attackers), Is.False,
                "With the formal 3v3 roster (Step 3-2), two ally Bots remain after the Player alone dies.");

            // Applying more damage to the same (already-dead) Actor must not change the tally.
            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(1));
        }
    }
}
