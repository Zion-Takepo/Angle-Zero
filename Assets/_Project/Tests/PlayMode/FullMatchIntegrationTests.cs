using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Match;
using AngleZero.Objective;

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
        public IEnumerator FullMatch_PlaysFromPrepToDecision_WithoutErrors()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();

            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null; // let every object's Awake/Start run
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            DisableStep125GeometryForPhase1Integration();

            var matchManagerGo = GameObject.Find("MatchManager");
            var playerGo = GameObject.Find("Player");
            var botGo = GameObject.Find("Bot");
            Assert.IsNotNull(matchManagerGo, "MatchManager should exist in the scene.");
            Assert.IsNotNull(playerGo);
            Assert.IsNotNull(botGo);

            var matchManager = matchManagerGo.GetComponent<MatchManager>();
            var botHealth = botGo.GetComponent<HealthComponent>();

            // Step 12-8 moved the formal spawns off this straight shot. This test's own purpose
            // (proving the live input -> combat -> elimination -> round-end wiring chain, not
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

            // MatchManager should have auto-started (its own Start()) into round 1's prep phase.
            Assert.That(matchManager.CurrentRoundNumber, Is.EqualTo(1));
            Assert.That(matchManager.CurrentPhase, Is.EqualTo(RoundPhase.Prep));

            // Fast-forward through the prep phase (skip real wall-clock waiting; auto-ticking
            // itself was already exercised by the two real frames above without erroring).
            matchManager.Tick(11f);
            Assert.That(matchManager.CurrentPhase, Is.EqualTo(RoundPhase.Main));

            // Round 1, played for real: move/aim/fire via simulated input and let the live
            // pipeline resolve it on its own -- input -> PlayerController facing -> PlayerCombat
            // targeting -> WeaponController -> HealthComponent -> Died -> MatchEliminationBridge
            // -> MatchManager. This is exactly the chain that was silently broken before step 12
            // (no Fire input existed, and event wiring done in the editor bootstrap never
            // actually survived into Play mode).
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

            yield return null; // let the Died event / elimination bridge / round-end propagate

            Assert.That(matchManager.CurrentPhase, Is.EqualTo(RoundPhase.Ended));
            Assert.That(matchManager.AttackerRoundWins, Is.EqualTo(1),
                "Killing the bot (defender) should score the round for attackers via the real death -> elimination wiring, not a direct Notify call.");

            Set(gamepad.rightTrigger, 0f);

            // Play out the rest of the match via direct round-outcome calls: combat correctness
            // itself is already covered by steps 3-11's own tests, and round 1 above already
            // proved the live combat -> elimination -> round-end chain connects for real. What's
            // left to prove here is that MatchManager threads a whole match through to a decision.
            matchManager.StartNextRound();
            Assert.That(matchManager.CurrentRoundNumber, Is.EqualTo(2));
            Assert.That(matchManager.CurrentPhase, Is.EqualTo(RoundPhase.Prep));

            matchManager.NotifyBombDefused(); // round 2: defenders (1-1)
            matchManager.StartNextRound();
            matchManager.NotifyBombExploded(); // round 3: attackers (2-1)
            matchManager.StartNextRound();
            matchManager.NotifyBombExploded(); // round 4: attackers (3-1)
            matchManager.StartNextRound();
            matchManager.NotifyBombExploded(); // round 5: attackers (4-1) -> match decided

            Assert.That(matchManager.MatchWinner, Is.EqualTo(RoundWinner.Attackers));
            Assert.That(matchManager.AttackerRoundWins, Is.EqualTo(4));
            Assert.That(matchManager.DefenderRoundWins, Is.EqualTo(1));
            Assert.That(matchManager.CurrentRoundNumber, Is.EqualTo(5));

            matchManager.StartNextRound(); // match over: further advancement is a no-op
            Assert.That(matchManager.CurrentRoundNumber, Is.EqualTo(5));

            UnloadScene();
        }

        [UnityTest]
        public IEnumerator RealBombPlanterAndDefuser_WireIntoMatchManager_OnceTheSceneIsLoaded()
        {
            // Specifically targets a bug found during step 12's own integration audit: the
            // editor bootstrap called MatchManager.ObservePlanter() directly at edit time, but
            // C# event subscriptions aren't serialized data -- that call had zero effect once
            // the scene was saved and later played. Fixed by moving the wiring into
            // MatchManager.Start(). This test would have caught that regression.
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Phase3RoundTestSupport.SkipCountdownIfPresent();
            DisableStep125GeometryForPhase1Integration();

            var playerGo = GameObject.Find("Player");
            var siteGo = GameObject.Find("BombSite_A");
            Assert.IsNotNull(playerGo);
            Assert.IsNotNull(siteGo, "BombSite_A should exist in the scene.");

            var planter = playerGo.GetComponent<BombPlanter>();
            var defuser = playerGo.GetComponent<BombDefuser>();
            Assert.IsNotNull(planter);
            Assert.IsNotNull(defuser);

            playerGo.transform.position = siteGo.transform.position;

            planter.Tick(9f, interactHeld: true); // exceeds the 8s plant duration in one step
            Assert.IsNotNull(planter.PlantedBomb, "Planting at a real site in the loaded scene should work.");

            yield return null; // let the BombPlanted event (and MatchManager's subscription) run

            defuser.Tick(9f, interactHeld: true); // exceeds the 8s defuse duration in one step

            Assert.IsTrue(planter.PlantedBomb.WasDefused,
                "The real BombDefuser's target should have been auto-assigned by MatchManager's runtime wiring -- if it wasn't, this Tick would be a no-op against a null target.");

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
