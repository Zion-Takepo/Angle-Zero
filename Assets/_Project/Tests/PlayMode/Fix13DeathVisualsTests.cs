using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 13 DoD: a character reduced to 0 HP is visually removed from combat. Loads the real
    /// scene and kills the Bot and the Player in turn, checking each one's SpriteRenderers
    /// (root + Head) get disabled.
    ///
    /// Inherits InputTestFixture like every other test here that loads the real scene, so the
    /// virtual Gamepad device the scene's on-screen controls create on OnEnable doesn't leak into
    /// later tests, even though this test itself never simulates any input.
    /// </summary>
    public class Fix13DeathVisualsTests : InputTestFixture
    {
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator KillingTheBot_HidesItsSpriteRenderers()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var bot = GameObject.Find("Bot");
            Assert.IsNotNull(bot);

            var rootRenderer = bot.GetComponent<SpriteRenderer>();
            var headRenderer = bot.transform.Find("Head").GetComponent<SpriteRenderer>();
            Assert.IsTrue(rootRenderer.enabled);
            Assert.IsTrue(headRenderer.enabled);

            bot.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            yield return null;

            Assert.IsFalse(rootRenderer.enabled, "Bot's root SpriteRenderer should be hidden once it dies.");
            Assert.IsFalse(headRenderer.enabled, "Bot's Head SpriteRenderer should be hidden once it dies.");

            UnloadScene();
        }

        [UnityTest]
        public IEnumerator KillingThePlayer_HidesItsSpriteRenderers()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();

            var player = GameObject.Find("Player");
            Assert.IsNotNull(player);

            // Fix 5: the Player's body sprite lives on BodyPivot (so peeking actually moves it)
            // and Head is nested under HeadAnchor, not directly on/under the Player root.
            var rootRenderer = player.transform.Find("BodyPivot").GetComponent<SpriteRenderer>();
            var headRenderer = player.transform.Find("HeadAnchor/Head").GetComponent<SpriteRenderer>();
            Assert.IsTrue(rootRenderer.enabled);
            Assert.IsTrue(headRenderer.enabled);

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            yield return null;

            Assert.IsFalse(rootRenderer.enabled, "Player's root SpriteRenderer should be hidden once it dies.");
            Assert.IsFalse(headRenderer.enabled, "Player's Head SpriteRenderer should be hidden once it dies.");

            UnloadScene();
        }
    }
}
