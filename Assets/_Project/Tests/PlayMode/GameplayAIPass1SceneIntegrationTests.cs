using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;

namespace AngleZero.Tests
{
    /// <summary>
    /// Gameplay AI Pass 1: confirms GameplayAIPass1NavigationBootstrap actually wired the real
    /// Phase1.unity scene as intended -- a NavigationGraph with waypoints exists, and it's assigned
    /// to every Bot that does cross-room movement (but deliberately not defender_bot_01, per Step
    /// 3-2's own ConfigureDefenderBot01 doc). The synthetic-rig behavior itself (routing around a
    /// wall, stuck-recompute) is covered separately by GameplayAIPass1NavigationTests -- this file
    /// only checks that the scene bootstrap wired things the way that logic expects.
    /// </summary>
    public class GameplayAIPass1SceneIntegrationTests : InputTestFixture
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

        private static object GetField(BotAI ai, string name) =>
            typeof(BotAI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(ai);

        [UnityTest]
        public IEnumerator TestA_NavigationGraphExistsWithWaypoints()
        {
            yield return LoadScene();

            GameObject graphGo = GameObject.Find("NavigationGraph");
            Assert.That(graphGo, Is.Not.Null, "The Navigation Graph root must exist in the scene.");

            var graph = graphGo.GetComponent<NavigationGraph>();
            Assert.That(graph, Is.Not.Null);
            Assert.That(graph.HasWaypoints, Is.True);
            Assert.That(graphGo.transform.childCount, Is.GreaterThanOrEqualTo(15),
                "Expect the map's own doorways/sites/junctions to each have a waypoint.");
        }

        [UnityTest]
        public IEnumerator TestB_CrossRoomBotsHaveTheGraphWired_DefenderBot01DoesNot()
        {
            yield return LoadScene();

            GameObject graphGo = GameObject.Find("NavigationGraph");
            var graph = graphGo.GetComponent<NavigationGraph>();

            foreach (string name in new[] { "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" })
            {
                var ai = GameObject.Find(name).GetComponent<BotAI>();
                Assert.That(GetField(ai, "navigationGraph"), Is.EqualTo(graph), $"{name} must have the Navigation Graph wired.");
            }

            var defenderBot01 = GameObject.Find("Bot").GetComponent<BotAI>();
            Assert.That(GetField(defenderBot01, "navigationGraph"), Is.Null,
                "defender_bot_01 must stay unwired (Step 3-2's own ConfigureDefenderBot01 pins its legacy behavior).");
        }
    }
}
