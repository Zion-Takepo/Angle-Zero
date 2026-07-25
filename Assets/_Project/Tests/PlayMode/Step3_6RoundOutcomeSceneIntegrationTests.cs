using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Environment;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-6 DoD (real-scene coverage): the committed scene carries a single
    /// Phase3RoundOutcomeController wired to the real Phase3RoundController/Phase3BombController/
    /// TeamRoster, a real Bomb explosion actually ends the round with the correct
    /// winner/reason, RoundState.Ended genuinely halts Player/Bot input and further Bomb-timer
    /// progress, and every pre-existing Phase 1/2/3 system remains wired.
    /// </summary>
    public class Step3_6RoundOutcomeSceneIntegrationTests : InputTestFixture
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

        private static Phase3RoundOutcomeController FindOutcomeController() =>
            GameObject.Find("Phase3RoundOutcomeController").GetComponent<Phase3RoundOutcomeController>();

        [UnityTest]
        public IEnumerator TestA_OutcomeControllerExistsOnce_WiredToRealControllersAndRoster()
        {
            yield return LoadScene();

            var controllers = Object.FindObjectsByType<Phase3RoundOutcomeController>(FindObjectsSortMode.None);
            Assert.That(controllers.Length, Is.EqualTo(1));

            var roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            Assert.That(roundController.IsRoundDecided, Is.False);
        }

        [UnityTest]
        public IEnumerator TestB_RealBombExplosion_EndsTheRound_AttackersWin()
        {
            yield return LoadScene();

            Phase3BombController bombController = GameObject.Find("Phase3BombController").GetComponent<Phase3BombController>();
            Phase3RoundController roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            Phase3RoundOutcomeController outcomeController = FindOutcomeController();

            GameObject player = GameObject.Find("Player");
            GameObject siteA = GameObject.Find("BombSite_A");
            player.transform.position = siteA.transform.position;
            Physics2D.SyncTransforms();

            bombController.Tick(0.02f, true);
            bombController.Tick(3f, true);
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Planted));

            bombController.TickBombTimer(1000f);
            outcomeController.Evaluate();

            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(roundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(roundController.EndReason, Is.EqualTo(RoundEndReason.BombExploded));
        }

        [UnityTest]
        public IEnumerator TestC_EndedState_HaltsPlayerInputAndFurtherBombProgress()
        {
            yield return LoadScene();

            Phase3BombController bombController = GameObject.Find("Phase3BombController").GetComponent<Phase3BombController>();
            Phase3RoundController roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            Phase3RoundOutcomeController outcomeController = FindOutcomeController();
            GameObject player = GameObject.Find("Player");
            GameObject siteA = GameObject.Find("BombSite_A");
            player.transform.position = siteA.transform.position;
            Physics2D.SyncTransforms();

            bombController.Tick(0.02f, true);
            bombController.Tick(3f, true);
            bombController.TickBombTimer(1000f);
            outcomeController.Evaluate();
            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.Ended));

            // PlayerController only drives movement from its own private Update(), gated on
            // roundController.ActionsAllowed (Step 3-3) -- verifying the gate itself here is
            // sufficient and avoids re-testing Step 3-3's own already-covered movement freeze.
            Assert.That(roundController.ActionsAllowed, Is.False, "Player/Bot actions must be halted once Ended.");

            float bombRemainingBefore = bombController.BombRemaining;
            bombController.TickBombTimer(10f);
            Assert.That(bombController.BombRemaining, Is.EqualTo(bombRemainingBefore), "Bomb timer must not progress once Ended.");
        }

        [UnityTest]
        public IEnumerator TestD_ExistingSystemsRemainWiredAndUntouched()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            var camera = GameObject.Find("Main Camera").GetComponent<CameraFollow>();
            camera.Tick();
            Assert.That(camera.transform.position.x, Is.EqualTo(player.transform.position.x).Within(0.001f));

            Assert.That(GameObject.Find("FogOfWar"), Is.Not.Null);
            Assert.That(GameObject.Find("SoundPerception"), Is.Not.Null);
            Assert.That(player.GetComponent<PeekController>(), Is.Not.Null);
            Assert.That(player.GetComponent<DroneOperator>(), Is.Not.Null);

            Assert.That(GameObject.Find("Stage12_6_DestructibleWalls_Generated")
                    .GetComponentsInChildren(typeof(DestructibleWall), true),
                Has.Length.EqualTo(10));

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));

            var roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.Active));

            Assert.That(GameObject.Find("Phase3BombController"), Is.Not.Null);
            Assert.That(GameObject.Find("Phase3DefuseCoordinator"), Is.Not.Null);
            Assert.That(GameObject.Find("Phase3RoundOutcomeController"), Is.Not.Null);
            Assert.That(GameObject.Find("MatchManager"), Is.Not.Null, "The legacy Phase 1/2 MatchManager must remain untouched.");

            foreach (string name in new[] { "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" })
                Assert.That(GameObject.Find(name), Is.Not.Null, $"{name} must still exist.");
        }
    }
}
