using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12-12 DoD: no leftover legacy/test-only objects or provisional placements remain in
    /// the shipped Phase1 scene. Rather than trusting any report about what was cleaned up, this
    /// enumerates the actual saved scene's root objects and pins them to an exact allow-list --
    /// anything unexpected (a stray diagnostic object, an old test wall, a duplicate) fails loudly
    /// instead of silently sitting in the committed scene.
    /// </summary>
    public class Step12_12FinalMapEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        private static readonly string[] ExpectedRootObjects =
        {
            "AttackerBot01",
            "AttackerBot02",
            "BombSite_A",
            "BombSite_B",
            "Bot",
            "Canvas",
            "DefenderBot02",
            "DefenderBot03",
            "EventSystem",
            "FogOfWar",
            "InputManager",
            "Main Camera",
            "MatchManager",
            "Phase3BombController",
            "Phase3DefuseCoordinator",
            "Phase3RoundController",
            "Phase3RoundOutcomeController",
            "Phase3SpectatorController",
            "Player",
            "SoundPerception",
            "Stage12_4_Generated",
            "Stage12_5_Interior_Generated",
            "Stage12_6_DestructibleWalls_Generated",
            "TeamRoster",
            "VisualRefresh_Environment",
        };

        [Test]
        public void TestA_SceneContainsOnlyTheExpectedRootObjects_NoLeftoverLegacyOrTestObjects()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                string[] actual = scene.GetRootGameObjects()
                    .Select(root => root.name)
                    .OrderBy(name => name)
                    .ToArray();
                Assert.That(actual, Is.EquivalentTo(ExpectedRootObjects),
                    "The scene's root objects must exactly match the expected production set -- " +
                    "anything else is a leftover legacy/test/diagnostic object that must be removed.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        [Test]
        public void TestB_ReservedBreachClosuresContainerHoldsNoLeftoverObjects()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject interior = scene.GetRootGameObjects()
                    .Single(root => root.name == "Stage12_5_Interior_Generated");
                Transform closures = interior.transform.Find("ReservedBreachClosures");
                Assert.That(closures, Is.Not.Null,
                    "Step 12-5's reserved-breach container should still exist as an empty marker.");
                Assert.That(closures.childCount, Is.Zero,
                    "Step 12-6 replaced these reservations with real breach walls; no placeholder " +
                    "closures should remain physically present.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
