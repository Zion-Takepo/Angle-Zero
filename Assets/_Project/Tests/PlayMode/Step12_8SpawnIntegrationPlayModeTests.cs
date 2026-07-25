using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Player;

namespace AngleZero.Tests
{
    public class Step12_8SpawnIntegrationPlayModeTests : InputTestFixture
    {
        private const float Tolerance = 0.001f;

        public override void TearDown()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(root);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TestG_PlayerAndBotFormalSpawnPointsAreClearOfBlockingColliders()
        {
            yield return LoadScene();

            GameObject playerGo = GameObject.Find("Player");
            PlayerController player = playerGo.GetComponent<PlayerController>();
            float radius = ReadPrivate<float>(player, "collisionRadius");
            LayerMask mask = ReadPrivate<LayerMask>(player, "blockingMask");

            Assert.That(Physics2D.OverlapCircle(playerGo.transform.position, radius, mask),
                Is.Null, "Player's formal spawn point must not be embedded in a blocking wall.");

            GameObject botGo = GameObject.Find("Bot");
            Assert.That(Physics2D.OverlapCircle(botGo.transform.position, radius, mask),
                Is.Null, "Bot's formal spawn point must not be embedded in a blocking wall.");
        }

        [UnityTest]
        public IEnumerator TestH_BotDoesNotEngagePlayerAtRoundStart()
        {
            yield return LoadScene();

            BotAI botAI = GameObject.Find("Bot").GetComponent<BotAI>();
            botAI.Tick(0f);

            Assert.That(botAI.State, Is.EqualTo(BotState.Searching),
                "The formal spawns must not hand the Bot a free initial detection of the Player.");
        }

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            Physics2D.SyncTransforms();
        }

        private static T ReadPrivate<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(target);
        }
    }
}
