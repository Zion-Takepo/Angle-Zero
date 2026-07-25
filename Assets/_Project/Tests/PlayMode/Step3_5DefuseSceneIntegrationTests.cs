using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AngleZero.AI;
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
    /// Phase 3 Step 3-5 DoD (Test C/D/F/J/Q/R): the committed scene carries a single
    /// Phase3DefuseCoordinator wired to the real defender Bots/Phase3BombController/
    /// Phase3RoundController/TeamRoster, an assigned defender actually walks to a real planted
    /// Bomb using existing collision-respecting movement, the assigned Bot's action gate engages
    /// while Defusing (and only that one Bot), and every pre-existing Phase 1/2/3 system remains
    /// wired.
    /// </summary>
    public class Step3_5DefuseSceneIntegrationTests : InputTestFixture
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

        private static Phase3DefuseCoordinator FindCoordinator() =>
            GameObject.Find("Phase3DefuseCoordinator").GetComponent<Phase3DefuseCoordinator>();

        private static Phase3BombController FindBombController() =>
            GameObject.Find("Phase3BombController").GetComponent<Phase3BombController>();

        /// <summary>Plants at BombSite_A using the real Player/Phase3BombController, exactly like
        /// Step3_4BombSceneIntegrationTests' own tests reach Planted -- then retreats the Player
        /// far away, mirroring a real attacker vacating the site after planting. defender_bot_01
        /// ("Bot") keeps its pre-Phase-3 hardcoded single target (the Player -- see
        /// Step3_2ThreeVsThreeBuilder.ConfigureDefenderBot01's own doc for why); leaving the
        /// Player standing on the Bomb would keep that defender permanently Engaging it and never
        /// reaching TickApproach's "not mid-fight" condition to start defusing.</summary>
        private static void PlantAtSiteA()
        {
            Phase3BombController bombController = FindBombController();
            GameObject player = GameObject.Find("Player");
            GameObject siteA = GameObject.Find("BombSite_A");
            player.transform.position = siteA.transform.position;
            Physics2D.SyncTransforms();

            bombController.Tick(0.02f, true);
            bombController.Tick(3f, true);
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Planted));

            player.transform.position += new Vector3(0f, 30f, 0f);
            Physics2D.SyncTransforms();
        }

        private static readonly string[] DefenderNames = { "Bot", "DefenderBot02", "DefenderBot03" };

        /// <summary>Drives the Coordinator and every real defender BotAI's own Tick together, one
        /// simulated step at a time. A tight synchronous loop like this never yields a frame, so
        /// Unity's real per-frame Update() (which would otherwise move each BotAI) never runs --
        /// exactly the same reason EditMode's own synthetic rig has to tick BotAI itself instead of
        /// relying on Update().</summary>
        private static void DriveCoordinator(Phase3DefuseCoordinator coordinator, int steps, float dt = 0.05f)
        {
            BotAI[] defenders = DefenderNames.Select(n => GameObject.Find(n).GetComponent<BotAI>()).ToArray();
            for (int i = 0; i < steps; i++)
            {
                coordinator.Tick(dt);
                foreach (BotAI bot in defenders)
                    bot.Tick(dt);
            }
        }

        /// <summary>As DriveCoordinator, but stops the instant a defender is first assigned.
        /// Needed because an unconditional fixed-count loop long enough to guarantee an assignment
        /// happens is also long enough to run the whole encounter through to Defused -- at which
        /// point AssignedDefuser correctly goes back to null (spec's own "no more assignment
        /// needed once resolved"), which a test asserting "someone got assigned" must not
        /// mistake for "no one ever did".</summary>
        private static void DriveUntilAssigned(Phase3DefuseCoordinator coordinator, int maxSteps = 2000, float dt = 0.05f)
        {
            BotAI[] defenders = DefenderNames.Select(n => GameObject.Find(n).GetComponent<BotAI>()).ToArray();
            for (int i = 0; i < maxSteps && !coordinator.HasAssignment; i++)
            {
                coordinator.Tick(dt);
                foreach (BotAI bot in defenders)
                    bot.Tick(dt);
            }
        }

        /// <summary>As DriveCoordinator, but stops the instant BombState first reaches Defusing
        /// (or gives up after maxSteps) instead of always running the full budget -- a fixed-count
        /// loop long enough to guarantee reaching Defusing is also long enough to run straight
        /// through the 5s defuse to Defused, so any test asserting the Defusing state itself must
        /// stop driving the moment it's reached.</summary>
        private static void DriveUntilDefusing(Phase3DefuseCoordinator coordinator, Phase3BombController bombController, int maxSteps = 2000, float dt = 0.05f)
        {
            BotAI[] defenders = DefenderNames.Select(n => GameObject.Find(n).GetComponent<BotAI>()).ToArray();
            for (int i = 0; i < maxSteps && bombController.CurrentState != BombState.Defusing; i++)
            {
                coordinator.Tick(dt);
                foreach (BotAI bot in defenders)
                    bot.Tick(dt);
            }
        }

        [UnityTest]
        public IEnumerator TestC_CoordinatorExistsOnce_WiredToRealDefendersAndControllers()
        {
            yield return LoadScene();

            var coordinators = Object.FindObjectsByType<Phase3DefuseCoordinator>(FindObjectsSortMode.None);
            Assert.That(coordinators.Length, Is.EqualTo(1));

            PlantAtSiteA();
            Phase3DefuseCoordinator coordinator = coordinators[0];
            DriveUntilAssigned(coordinator);

            Assert.That(coordinator.AssignedDefuser, Is.Not.Null, "A real defender must be selected once a Bomb is Planted.");
            Assert.That(new[] { "defender_bot_01", "defender_bot_02", "defender_bot_03" }, Does.Contain(coordinator.DefuserActorId));
        }

        [UnityTest]
        public IEnumerator TestD_AssignedDefenderWalksToTheRealBombAndReachesDefusing()
        {
            yield return LoadScene();
            PlantAtSiteA();

            Phase3DefuseCoordinator coordinator = FindCoordinator();
            Phase3BombController bombController = FindBombController();

            DriveUntilDefusing(coordinator, bombController);

            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Defusing),
                "A defender starting near BombSite_A must be able to walk (real wall collision, real map) into range and start defusing.");
        }

        [UnityTest]
        public IEnumerator TestF_OnlyTheAssignedDefenderIsSuspended_OthersKeepActing()
        {
            yield return LoadScene();
            PlantAtSiteA();

            Phase3DefuseCoordinator coordinator = FindCoordinator();
            Phase3BombController bombController = FindBombController();
            DriveUntilDefusing(coordinator, bombController);
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Defusing));

            BotAI assigned = coordinator.AssignedDefuser;
            Assert.That(assigned.ExternalActionsSuspended, Is.True);

            string[] defenderNames = { "Bot", "DefenderBot02", "DefenderBot03" };
            var others = defenderNames
                .Select(GameObject.Find)
                .Select(go => go.GetComponent<BotAI>())
                .Where(ai => ai != assigned)
                .ToArray();
            Assert.That(others, Has.Length.EqualTo(2));
            foreach (BotAI other in others)
                Assert.That(other.ExternalActionsSuspended, Is.False, "Only the assigned defuser may be suspended.");

            Vector3 beforeAssigned = assigned.transform.position;
            assigned.Tick(0.5f);
            Assert.That(assigned.transform.position, Is.EqualTo(beforeAssigned), "The Defusing Bot must not move.");
        }

        [UnityTest]
        public IEnumerator TestJ_BombDefuseAllowedTracksRealBombState()
        {
            yield return LoadScene();

            Phase3RoundController roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            Assert.That(roundController.BombDefuseAllowed, Is.False, "No Bomb Planted yet.");

            PlantAtSiteA();
            Assert.That(roundController.BombDefuseAllowed, Is.True);

            Phase3DefuseCoordinator coordinator = FindCoordinator();
            Phase3BombController bombController = FindBombController();
            DriveUntilDefusing(coordinator, bombController);
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Defusing));
            Assert.That(roundController.BombDefuseAllowed, Is.True);

            DriveCoordinator(coordinator, 200); // finish the 5s defuse
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Defused));
            Assert.That(roundController.BombDefuseAllowed, Is.False);
        }

        [UnityTest]
        public IEnumerator TestQ_BombDefuserPrototypeStaysUnwired_NoDoubleTimer()
        {
            yield return LoadScene();

            foreach (string name in new[] { "Bot", "DefenderBot02", "DefenderBot03" })
            {
                GameObject defender = GameObject.Find(name);
                Assert.That(defender.GetComponent<BombDefuser>(), Is.Null,
                    "Step 3-5's real path drives BotAI directly; the Step 3-4 BombDefuser prototype must stay unattached to avoid a second, competing timer.");
            }
        }

        [UnityTest]
        public IEnumerator TestR_ExistingSystemsRemainWiredAndUntouched()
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

            foreach (string name in new[] { "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" })
                Assert.That(GameObject.Find(name), Is.Not.Null, $"{name} must still exist.");

            Assert.That(GameObject.Find("Phase3BombController"), Is.Not.Null);
            Assert.That(GameObject.Find("Phase3DefuseCoordinator"), Is.Not.Null);
        }
    }
}
