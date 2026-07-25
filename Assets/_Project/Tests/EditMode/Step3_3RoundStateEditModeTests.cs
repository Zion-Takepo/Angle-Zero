using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-3 DoD (Test A/B/C/E/F/G/H/K/L): RoundState is a real 5-value enum,
    /// Phase3RoundController drives Initializing -> Countdown -> Active automatically, the 3s
    /// countdown/120s round timer come from a single settings source, time-expiry and the
    /// BombPlanted/Ended entry points behave exactly as specified, every event fires exactly
    /// once per real transition, and the Editor builder is idempotent.
    /// </summary>
    public class Step3_3RoundStateEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        private static Phase3RoundController MakeController()
        {
            var go = new GameObject("RoundController");
            return go.AddComponent<Phase3RoundController>();
        }

        [Test]
        public void TestA_FiveStatesExist_InitialStateIsInitializing()
        {
            Array values = Enum.GetValues(typeof(RoundState));
            Assert.That(values.Length, Is.EqualTo(5));
            Assert.That(values.Cast<RoundState>(), Is.EquivalentTo(new[]
            {
                RoundState.Initializing, RoundState.Countdown, RoundState.Active,
                RoundState.BombPlanted, RoundState.Ended,
            }));

            var controller = MakeController();
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Initializing));
        }

        [Test]
        public void TestA_InvalidTransitions_AreRejectedAndEndedIsTerminal()
        {
            var controller = MakeController();
            controller.InitializeRound();
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Countdown));

            Assert.That(controller.TryEnterBombPlanted(), Is.False, "Countdown -> BombPlanted must be rejected.");
            Assert.That(controller.TryEnterEnded(), Is.False, "Countdown -> Ended must be rejected.");
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Countdown));

            controller.Tick(3f);
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Active));

            Assert.That(controller.TryEnterEnded(), Is.True);
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Ended));

            Assert.That(controller.TryEnterBombPlanted(), Is.False, "Ended -> BombPlanted must be rejected.");
            Assert.That(controller.TryEnterEnded(), Is.False, "Ended is terminal; re-entering must be rejected.");
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Ended));
        }

        [Test]
        public void TestB_Initialize_SetsFormalDurations_FiresOnce_AndAdvancesToCountdownOnce()
        {
            var controller = MakeController();
            int initialized = 0, countdownStarted = 0;
            controller.OnRoundInitialized += () => initialized++;
            controller.OnCountdownStarted += () => countdownStarted++;

            controller.InitializeRound();
            controller.InitializeRound(); // double-initialization guard

            Assert.That(initialized, Is.EqualTo(1));
            Assert.That(countdownStarted, Is.EqualTo(1));
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Countdown));
            Assert.That(controller.CountdownRemaining, Is.EqualTo(3f).Within(0.0001f));
            Assert.That(controller.ActiveRoundRemaining, Is.EqualTo(120f).Within(0.0001f));
        }

        [Test]
        public void TestC_CountdownDisplaySeconds_Is3Then2Then1_NeverZeroOrFourMidCountdown()
        {
            var controller = MakeController();
            controller.InitializeRound();
            Assert.That(controller.CountdownDisplaySeconds, Is.EqualTo(3));

            controller.Tick(1.5f);
            Assert.That(controller.CountdownDisplaySeconds, Is.EqualTo(2));

            controller.Tick(1.0f);
            Assert.That(controller.CountdownDisplaySeconds, Is.EqualTo(1));

            controller.Tick(0.49f);
            Assert.That(controller.CountdownDisplaySeconds, Is.EqualTo(1), "Must not show 0 before the transition.");

            controller.Tick(0.02f);
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Active));
            Assert.That(controller.CountdownDisplaySeconds, Is.EqualTo(0), "0 once Countdown has actually ended.");
        }

        [Test]
        public void TestC_NormalTimerDoesNotDecreaseDuringCountdown()
        {
            var controller = MakeController();
            controller.InitializeRound();
            controller.Tick(2f);
            Assert.That(controller.ActiveRoundRemaining, Is.EqualTo(120f).Within(0.0001f));
        }

        [Test]
        public void TestE_ActiveTimer_DecreasesOnlyDuringActive_AndClampsAtZero()
        {
            var controller = MakeController();
            controller.InitializeRound();
            controller.Tick(3f);
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Active));

            controller.Tick(10f);
            Assert.That(controller.ActiveRoundRemaining, Is.EqualTo(110f).Within(0.0001f));

            controller.Tick(1000f);
            Assert.That(controller.ActiveRoundRemaining, Is.EqualTo(0f));
        }

        [Test]
        public void TestE_ActiveTimer_StopsOnceBombPlanted()
        {
            var controller = MakeController();
            controller.InitializeRound();
            controller.Tick(3f);
            controller.Tick(20f);
            Assert.That(controller.TryEnterBombPlanted(), Is.True);
            float remaining = controller.ActiveRoundRemaining;

            controller.Tick(10f);
            Assert.That(controller.ActiveRoundRemaining, Is.EqualTo(remaining).Within(0.0001f));
        }

        [Test]
        public void TestF_TimeExpired_FiresExactlyOnce_NoWinnerNoReload()
        {
            var controller = MakeController();
            controller.InitializeRound();
            controller.Tick(3f);
            int expiredCount = 0;
            controller.OnRoundTimeExpired += () => expiredCount++;

            controller.Tick(120f);
            Assert.That(controller.RoundTimeExpired, Is.True);
            Assert.That(controller.ActiveRoundRemaining, Is.EqualTo(0f));
            Assert.That(expiredCount, Is.EqualTo(1));

            controller.Tick(50f);
            Assert.That(expiredCount, Is.EqualTo(1), "Must not fire a duplicate time-expired event.");
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Active),
                "Step 3-3 must not auto-transition to Ended or decide a winner on time-out.");
        }

        [Test]
        public void TestG_BombPlantedEntry_OnlyFromActive_StopsTheNormalTimer()
        {
            var controller = MakeController();
            controller.InitializeRound();
            Assert.That(controller.TryEnterBombPlanted(), Is.False, "Countdown -> BombPlanted must be rejected.");

            controller.Tick(3f);
            int enteredCount = 0;
            controller.OnBombPlantedStateEntered += () => enteredCount++;
            Assert.That(controller.TryEnterBombPlanted(), Is.True);
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.BombPlanted));
            Assert.That(enteredCount, Is.EqualTo(1));

            Assert.That(controller.TryEnterBombPlanted(), Is.False, "Already BombPlanted; re-entry must be rejected.");
            Assert.That(enteredCount, Is.EqualTo(1));
        }

        [Test]
        public void TestH_EndedEntry_FromActiveOrBombPlanted_GatesEverythingAndSetsNoWinner()
        {
            var controller = MakeController();
            controller.InitializeRound();
            controller.Tick(3f);
            Assert.That(controller.TryEnterBombPlanted(), Is.True);

            int endedCount = 0;
            controller.OnRoundEndedStateEntered += () => endedCount++;
            Assert.That(controller.TryEnterEnded(), Is.True, "BombPlanted -> Ended must be allowed.");
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(endedCount, Is.EqualTo(1));
            Assert.That(controller.ActionsAllowed, Is.False);
            Assert.That(controller.BombPlantAllowed, Is.False);
            Assert.That(controller.BombDefuseAllowed, Is.False);
        }

        [Test]
        public void TestH_EndedEntry_DirectlyFromActive_IsAllowed()
        {
            var controller = MakeController();
            controller.InitializeRound();
            controller.Tick(3f);
            Assert.That(controller.TryEnterEnded(), Is.True);
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Ended));
        }

        [Test]
        public void TestK_StateChangedEvent_FiresOncePerRealTransitionOnly()
        {
            var controller = MakeController();
            int changes = 0;
            controller.OnRoundStateChanged += _ => changes++;

            controller.InitializeRound();
            Assert.That(changes, Is.EqualTo(1), "Initializing -> Countdown.");

            controller.Tick(3f);
            Assert.That(changes, Is.EqualTo(2), "Countdown -> Active.");

            Assert.That(controller.TryEnterBombPlanted(), Is.True);
            Assert.That(changes, Is.EqualTo(3), "Active -> BombPlanted.");

            Assert.That(controller.TryEnterBombPlanted(), Is.False);
            Assert.That(changes, Is.EqualTo(3), "Rejected re-entry must not fire a duplicate change.");

            Assert.That(controller.TryEnterEnded(), Is.True);
            Assert.That(changes, Is.EqualTo(4), "BombPlanted -> Ended.");
        }

        [Test]
        public void TestL_BuilderCanRunTwiceWithoutDuplicatingControllerOrDriftingWiring()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step3_3RoundControllerBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 3-3 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                GameObject[] controllers = scene.GetRootGameObjects()
                    .Where(root => root.name == "Phase3RoundController")
                    .ToArray();
                Assert.That(controllers.Length, Is.EqualTo(1), "Exactly one Phase3RoundController root.");
                Assert.That(controllers[0].GetComponents<Phase3RoundController>(), Has.Length.EqualTo(1));

                // Step 12 / Step 3-1 / Step 3-2 generated content untouched by a second Rebuild.
                Assert.That(scene.GetRootGameObjects().Count(r => r.name == "TeamRoster"), Is.EqualTo(1));
                Assert.That(scene.GetRootGameObjects().Count(r => r.name == "Stage12_6_DestructibleWalls_Generated"), Is.EqualTo(1));
                foreach (string name in new[] { "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" })
                    Assert.That(scene.GetRootGameObjects().Count(r => r.name == name), Is.EqualTo(1), $"{name} must still be exactly one root.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
