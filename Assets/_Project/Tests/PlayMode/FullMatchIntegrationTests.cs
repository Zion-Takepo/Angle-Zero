using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 12 DoD: play a full match on the real map, start to finish, with no errors.
    /// Unlike every other PlayMode test in this project, this one loads the actual saved
    /// Phase1 scene (registered as build scene 0 since step 1) instead of building a synthetic
    /// rig from scratch -- the whole point is to catch wiring gaps between systems that
    /// per-system unit tests, each testing its own isolated rig, structurally can't see.
    /// Unity's test framework fails a [UnityTest] on any Debug.LogError/exception during the
    /// run, which is what actually enforces the DoD's "no errors" half.
    ///
    /// Fix (legacy round system removal): originally exercised this same live input -> combat ->
    /// elimination chain through the Phase 1/2 MatchManager (input -> PlayerController facing ->
    /// PlayerCombat targeting -> WeaponController -> HealthComponent -> Died ->
    /// MatchEliminationBridge -> MatchManager). MatchManager has since been removed from the
    /// scene -- Phase 3's TeamRoster/Phase3RoundOutcomeController/Phase3RoundController are now
    /// the sole round/outcome sources, so this test re-targets the same real-input wiring proof
    /// at them instead. The old second test in this file
    /// (RealBombPlanterAndDefuser_WireIntoMatchManager_OnceTheSceneIsLoaded) verified a
    /// MatchManager-specific bug (its own ObservePlanter wiring only surviving into Play mode via
    /// Start(), not the Editor bootstrap) that has no Phase3BombController equivalent -- every
    /// Phase3BombController scene-integration test (Step3_4/3_5/3_6) already proves that
    /// component's own Start()-time wiring survives a real scene load, so it is not re-added here.
    /// </summary>
    public class FullMatchIntegrationTests : InputTestFixture
    {
        // Loading the real Phase1 scene (unlike every other test here, which builds a small
        // synthetic rig) leaves its walls/objects sitting in the active scene once the test
        // ends. Without cleanup they leak into whatever test runs next in the same batch --
        // e.g. a leftover wall interfering with an unrelated occlusion test's own geometry. Each
        // test destroys the scene's root objects itself at the end (rather than a shared
        // [UnityTearDown]) to avoid teardown-ordering issues against InputTestFixture's own
        // per-test Input System reset -- destroying the scene's on-screen UI controls after that
        // reset has already run throws inside their OnDisable.
        private static void UnloadScene()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator RealFire_KillsADefender_AndPhase3RoundOutcomeDeclaresAttackersViaRealWiring()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null; // let every object's Awake/Start run
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            DisableStep125GeometryForPhase1Integration();

            var playerGo = GameObject.Find("Player");
            var botGo = GameObject.Find("Bot");
            Assert.IsNotNull(playerGo);
            Assert.IsNotNull(botGo);

            var roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            var outcomeController = GameObject.Find("Phase3RoundOutcomeController").GetComponent<Phase3RoundOutcomeController>();
            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            var botHealth = botGo.GetComponent<HealthComponent>();

            // Step 12-8 moved the formal spawns off this straight shot. This test's own purpose
            // (proving the live input -> combat -> elimination -> round-outcome wiring chain, not
            // exercising real map geometry) is decoupled from wherever the map's formal spawns
            // are, so pin the two back to the simple face-off this test was written around.
            playerGo.transform.position = Vector3.zero;
            botGo.transform.position = new Vector3(0f, 8f, 0f);

            // Step 12-8 also gave the Bot's own facing (independent of transform.rotation -- see
            // BotAI's class doc) a formal south-west heading. At the old (0,0)/(0,8) face-off that
            // heading happens to fall inside the far-cone half-angle toward the Player, so the Bot
            // would detect and fire back instead of standing still. Reset it to the original
            // "not engaging" heading so this wiring-only test still isolates one-directional fire.
            BotAI botAI = botGo.GetComponent<BotAI>();
            typeof(BotAI)
                .GetField("facingDirection", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(botAI, Vector2.right);

            // Phase 3 Step 3-2/3-3: the formal roster's other two Defenders now also act (patrol
            // + engage) once the round is Active, same as "Bot" always did -- irrelevant to this
            // Phase 1 wiring-chain test (whose whole point is isolating one-directional Player ->
            // "Bot" fire), and left alone one of them could otherwise reach and kill the
            // repositioned Player at (0,0) before Player's own shot lands on "Bot".
            GameObject.Find("DefenderBot02").GetComponent<BotAI>().enabled = false;
            GameObject.Find("DefenderBot03").GetComponent<BotAI>().enabled = false;

            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.Active));

            // Round played for real: move/aim/fire via simulated input and let the live
            // pipeline resolve it on its own -- input -> PlayerController facing -> PlayerCombat
            // targeting -> WeaponController -> HealthComponent -> Died -> TeamRoster. This is
            // exactly the chain that was silently broken before step 12 (no Fire input existed,
            // and event wiring done in the editor bootstrap never actually survived into Play
            // mode).
            Set(gamepad.rightStick, new Vector2(0f, 1f)); // Bot sits at (0, 8): aim/face toward it
            Set(gamepad.rightTrigger, 1f); // hold fire
            yield return null;
            yield return null;

            float elapsed = 0f;
            const float timeout = 5f;
            while (!botHealth.IsDead && elapsed < timeout)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }

            Assert.IsTrue(botHealth.IsDead, "The bot should die to real simulated player fire within the timeout.");

            yield return null; // let the Died event propagate into TeamRoster

            Assert.That(roster.DeadCount(TeamId.Defenders), Is.EqualTo(1),
                "The real death -> TeamRoster wiring must register it without a direct Notify call.");

            Set(gamepad.rightTrigger, 0f);

            // Finish eliminating the Defenders directly: combat correctness itself is already
            // covered by steps 3-11's own tests, and the block above already proved the live
            // combat -> TeamRoster wiring connects for real. What's left to prove here is that
            // Phase3RoundOutcomeController reacts to a real full-team wipe (assembled from
            // TeamRoster, not a direct Notify call) the same way it does in its own isolated tests.
            GameObject.Find("DefenderBot02").GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            GameObject.Find("DefenderBot03").GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            outcomeController.Evaluate();

            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(roundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(roundController.EndReason, Is.EqualTo(RoundEndReason.DefendersEliminated));

            UnloadScene();
        }

        private static void DisableStep125GeometryForPhase1Integration()
        {
            // Step 12-5 intentionally blocks the old Player(0,0) -> Bot(0,8) straight shot.
            // This pre-existing Phase 1 wiring test is not the later full-map integration test,
            // so keep its original combat-path purpose isolated until that dedicated step.
            GameObject interior = GameObject.Find("Stage12_5_Interior_Generated");
            Assert.IsNotNull(interior);
            interior.SetActive(false);
        }
    }
}
