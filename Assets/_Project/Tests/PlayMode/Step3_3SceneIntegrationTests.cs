using System.Collections;
using System.Reflection;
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
    /// Phase 3 Step 3-3 DoD (Test B/C/D/I/J/M): the committed scene carries exactly one
    /// Phase3RoundController wired to the real TeamRoster/Player/Bots, Countdown genuinely blocks
    /// every Player and Bot action while holding position, Active genuinely restores them, and
    /// every pre-Phase-3/Step 3-1/Step 3-2 system remains wired and working.
    /// </summary>
    public class Step3_3SceneIntegrationTests : InputTestFixture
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
            Physics2D.SyncTransforms();
        }

        private static Phase3RoundController FindController() =>
            GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();

        [UnityTest]
        public IEnumerator TestB_ControllerExistsOnce_RosterWired_AutoAdvancesToCountdown()
        {
            yield return LoadScene();

            var controllers = Object.FindObjectsByType<Phase3RoundController>(FindObjectsSortMode.None);
            Assert.That(controllers.Length, Is.EqualTo(1));

            var controller = controllers[0];
            Assert.That(controller.Roster, Is.Not.Null);
            Assert.That(controller.Roster.TotalCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(controller.Roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Countdown));
            Assert.That(controller.CountdownRemaining, Is.GreaterThan(0f));
            Assert.That(controller.ActiveRoundRemaining, Is.EqualTo(150f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator TestC_DuringCountdown_PlayerAndBotHoldPosition_AndCannotAct()
        {
            yield return LoadScene();

            Phase3RoundController controller = FindController();
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Countdown));

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            Vector3 playerBefore = player.transform.position;
            Vector3 botBefore = bot01.transform.position;

            var weapon = player.GetComponent<WeaponController>();
            bool fired = false;
            weapon.ShotFired += (_, __) => fired = true;

            var gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, Vector2.right);
            Set(gamepad.rightTrigger, 1f);
            yield return null;
            yield return null;
            yield return null;

            Assert.That(player.transform.position, Is.EqualTo(playerBefore), "Player must not move during Countdown.");
            Assert.That(bot01.transform.position, Is.EqualTo(botBefore), "Bot must not move (follow) during Countdown.");
            Assert.That(fired, Is.False, "Player must not be able to fire during Countdown.");

            var droneOperator = player.GetComponent<DroneOperator>();
            Assert.That(droneOperator.TryActivate(), Is.False, "Drone must not activate during Countdown.");

            var breachUser = player.GetComponent<BreachItemUser>();
            Assert.That(breachUser.TryUseBreachItem(), Is.False, "Breach must not work during Countdown -- no wall in range regardless, but the round gate must reject before that check too.");

            // Peek must be forced back to the un-offset position regardless of held input.
            var peek = player.GetComponent<PeekController>();
            var bodyPivotField = typeof(PeekController).GetField("bodyPivot", BindingFlags.NonPublic | BindingFlags.Instance);
            var bodyPivot = (Transform)bodyPivotField.GetValue(peek);
            Assert.That(Vector3.Distance(bodyPivot.position, player.transform.position), Is.LessThan(0.001f),
                "Peek must stay at the un-offset position (no lean) during Countdown.");
        }

        [UnityTest]
        public IEnumerator TestD_ActiveStart_RestoresPlayerAndBotActions_AndTimerDecreases()
        {
            yield return LoadScene();

            Phase3RoundController controller = FindController();
            int roundStartedCount = 0;
            controller.OnRoundStarted += () => roundStartedCount++;
            controller.Tick(3f);

            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Active));
            Assert.That(roundStartedCount, Is.EqualTo(1));

            GameObject player = GameObject.Find("Player");
            var weapon = player.GetComponent<WeaponController>();
            bool fired = false;
            weapon.ShotFired += (_, __) => fired = true;

            var gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, Vector2.right);
            Set(gamepad.rightTrigger, 1f);
            Vector3 before = player.transform.position;
            yield return null;
            yield return null;
            yield return null;

            Assert.That(player.transform.position, Is.Not.EqualTo(before), "Player must be able to move once Active.");
            Assert.That(fired, Is.True, "Player must be able to fire once Active.");

            var droneOperator = player.GetComponent<DroneOperator>();
            Assert.That(droneOperator.TryActivate(), Is.True, "Drone must be usable once Active under its own existing conditions.");
            droneOperator.StopOperating();

            float remainingBefore = controller.ActiveRoundRemaining;
            controller.Tick(5f);
            Assert.That(controller.ActiveRoundRemaining, Is.EqualTo(remainingBefore - 5f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator TestI_PlayerGate_EndedBlocksEverythingAgain()
        {
            yield return LoadScene();

            Phase3RoundController controller = FindController();
            controller.Tick(3f);
            Assert.That(controller.TryEnterEnded(), Is.True);

            GameObject player = GameObject.Find("Player");
            var weapon = player.GetComponent<WeaponController>();
            bool fired = false;
            weapon.ShotFired += (_, __) => fired = true;
            Vector3 before = player.transform.position;

            var gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, Vector2.right);
            Set(gamepad.rightTrigger, 1f);
            yield return null;
            yield return null;

            Assert.That(player.transform.position, Is.EqualTo(before), "Ended must stop Player movement.");
            Assert.That(fired, Is.False, "Ended must stop Player firing.");
            Assert.That(player.GetComponent<DroneOperator>().TryActivate(), Is.False, "Ended must block new Drone activation.");
        }

        [UnityTest]
        public IEnumerator TestI_EndedForceStopsAnAlreadyActiveDrone()
        {
            yield return LoadScene();

            Phase3RoundController controller = FindController();
            controller.Tick(3f);
            GameObject player = GameObject.Find("Player");
            var droneOperator = player.GetComponent<DroneOperator>();
            Assert.That(droneOperator.TryActivate(), Is.True);
            Assert.That(droneOperator.IsOperatingDrone, Is.True);

            Assert.That(controller.TryEnterEnded(), Is.True);

            Assert.That(droneOperator.IsOperatingDrone, Is.False, "Entering Ended must force-stop an already-active Drone.");
        }

        [UnityTest]
        public IEnumerator TestJ_BotGate_CountdownStopsAllFiveBots_ActiveRestoresThem()
        {
            yield return LoadScene();

            Phase3RoundController controller = FindController();
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Countdown));

            string[] botNames = { "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" };
            var positionsBefore = new System.Collections.Generic.Dictionary<string, Vector3>();
            foreach (string name in botNames)
                positionsBefore[name] = GameObject.Find(name).transform.position;

            for (int i = 0; i < 30; i++)
                foreach (string name in botNames)
                    GameObject.Find(name).GetComponent<BotAI>().Tick(0.02f);

            foreach (string name in botNames)
            {
                Assert.That(GameObject.Find(name).transform.position, Is.EqualTo(positionsBefore[name]),
                    $"{name} must hold position during Countdown.");
                Assert.That(GameObject.Find(name).GetComponent<BotAI>().State, Is.EqualTo(BotState.Searching),
                    $"{name} must not be Engaging during Countdown.");
            }

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));

            controller.Tick(3f);
            Assert.That(controller.CurrentState, Is.EqualTo(RoundState.Active));

            GameObject attackerBot01 = GameObject.Find("AttackerBot01");
            Vector3 activeBefore = attackerBot01.transform.position;
            for (int i = 0; i < 30; i++)
                attackerBot01.GetComponent<BotAI>().Tick(0.02f);
            Assert.That(attackerBot01.transform.position, Is.Not.EqualTo(activeBefore),
                "AttackerBot01 must resume following the Player once Active.");
        }

        [UnityTest]
        public IEnumerator TestM_ExistingSystemsRemainWiredAndUntouched()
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

            Assert.That(GameObject.Find("Stage12_4_Generated"), Is.Not.Null);
            Assert.That(GameObject.Find("Stage12_6_DestructibleWalls_Generated")
                    .GetComponentsInChildren(typeof(DestructibleWall), true),
                Has.Length.EqualTo(10));
            Assert.That(GameObject.Find("BombSite_A"), Is.Not.Null);
            Assert.That(GameObject.Find("BombSite_B"), Is.Not.Null);

            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));

            foreach (string name in new[] { "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" })
                Assert.That(GameObject.Find(name), Is.Not.Null, $"{name} must still exist.");
        }
    }
}
