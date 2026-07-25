using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Map;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 4 DoD: at round start, the attacker (Player) and defender (Bot) spawn at clearly
    /// distinct, role-appropriate positions -- Player outside the building at the west perimeter
    /// entrance, Bot inside the west site room it defends -- and the Bot actually exists and can
    /// act (detect and engage), rather than sitting unencountered in a remote map corner.
    /// </summary>
    public class Fix4AttackerDefenderSpawnTests : InputTestFixture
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
        public IEnumerator PlayerSpawnsOutsideAtEntrance_BotSpawnsInsideAtSite()
        {
            yield return LoadScene();

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            MapRegionDefinition outdoorWest = layout.Regions.Single(r => r.Id == "region_outdoor_west");
            MapRegionDefinition siteWest = layout.Regions.Single(r => r.Id == "region_site_west");

            GameObject player = GameObject.Find("Player");
            GameObject bot = GameObject.Find("Bot");
            Assert.That(player, Is.Not.Null);
            Assert.That(bot, Is.Not.Null, "The Bot must exist in the committed scene.");

            AssertWithinRegion(player.transform.position, outdoorWest,
                "Player (attacker) must spawn in the west outdoor entrance lane.");
            AssertWithinRegion(bot.transform.position, siteWest,
                "Bot (defender) must spawn inside the west site room it defends.");

            // The two roles must not coincide -- a meaningfully different placement, not just a
            // technical pass through two overlapping regions.
            Assert.That(Vector2.Distance(player.transform.position, bot.transform.position),
                Is.GreaterThan(10f), "Attacker and defender spawns must be clearly distinct.");
        }

        [UnityTest]
        public IEnumerator BotActuallyExistsAndCanEngageANearbyTarget()
        {
            yield return LoadScene();

            GameObject bot = GameObject.Find("Bot");
            BotAI botAI = bot.GetComponent<BotAI>();
            Assert.That(botAI, Is.Not.Null, "The Bot must have a working BotAI.");
            Assert.That(botAI.enabled, Is.True);
            Assert.That(bot.GetComponent<SpriteRenderer>().enabled, Is.True,
                "The Bot must actually render, not just exist as inert data.");

            // Place a throwaway target directly in front of the Bot's own spawn facing, within
            // its near-circle, and confirm it can transition out of Searching -- i.e. the Bot is
            // a live, acting agent, not a static prop.
            var target = new GameObject("Fix4NearbyTarget");
            target.transform.position = bot.transform.position + (Vector3)((Vector2)bot.transform.right * 2f);
            var health = target.AddComponent<HealthComponent>();
            var zones = target.AddComponent<CharacterHitZones>();

            SetTarget(botAI, health, zones);
            botAI.Tick(0f);

            Assert.That(botAI.State, Is.EqualTo(BotState.Engaging),
                "The Bot must detect and engage a target placed in front of it.");

            Object.DestroyImmediate(target);
        }

        private static void SetTarget(BotAI botAI, HealthComponent health, CharacterHitZones zones)
        {
            var type = typeof(BotAI);
            type.GetField("targetHealth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(botAI, health);
            type.GetField("targetZones", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(botAI, zones);
        }

        private static void AssertWithinRegion(Vector2 position, MapRegionDefinition region, string message)
        {
            Vector2 offset = position - (Vector2)region.Position;
            Assert.That(Mathf.Abs(offset.x), Is.LessThanOrEqualTo(region.Size.x * 0.5f), message);
            Assert.That(Mathf.Abs(offset.y), Is.LessThanOrEqualTo(region.Size.y * 0.5f), message);
        }
    }
}
