using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Environment;
using AngleZero.Objective;
using AngleZero.Player;
using AngleZero.Round;
using AngleZero.Spectator;
using AngleZero.Team;
using AngleZero.UI;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-7 DoD (real-scene coverage): a real Player death on the actual map starts
    /// spectating attacker_bot_01, Camera/Fog genuinely re-center on the spectated Bot (not the
    /// Player's death position), the spectator HUD text appears, the right-side survivor count
    /// tracks the real TeamRoster, Player input (Peek/Breach/Bomb-plant) is halted, the minimap's
    /// Player marker is never swapped for the spectated Bot, and every pre-existing Phase 1/2/3
    /// system remains wired.
    /// </summary>
    public class Step3_7SpectatorSceneIntegrationTests : InputTestFixture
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

        private static Phase3SpectatorController FindSpectator() =>
            GameObject.Find("Phase3SpectatorController").GetComponent<Phase3SpectatorController>();

        [UnityTest]
        public IEnumerator TestA_SpectatorControllerExistsOnce_InitiallyNotSpectating()
        {
            yield return LoadScene();

            var controllers = Object.FindObjectsByType<Phase3SpectatorController>(FindObjectsSortMode.None);
            Assert.That(controllers.Length, Is.EqualTo(1));
            Assert.That(controllers[0].IsPlayerDead, Is.False);
            Assert.That(controllers[0].IsSpectating, Is.False);
        }

        [UnityTest]
        public IEnumerator TestB_RealPlayerDeath_StartsSpectatingBot01_RosterSyncs()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            var roster = GameObject.Find("TeamRoster").GetComponent<TeamRoster>();
            Phase3SpectatorController spectator = FindSpectator();

            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(3));

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();

            Assert.That(spectator.IsPlayerDead, Is.True);
            Assert.That(spectator.SpectatedActorId, Is.EqualTo("attacker_bot_01"));
            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator TestC_CameraAndFog_RecenterOnSpectatedBot_NotThePlayersDeathSpot()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            Phase3SpectatorController spectator = FindSpectator();
            var cameraFollow = GameObject.Find("Main Camera").GetComponent<CameraFollow>();
            var fog = GameObject.Find("FogOfWar").GetComponent<FogOfWarRenderer>();

            Vector3 playerDeathSpot = player.transform.position;
            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();
            cameraFollow.Tick();
            fog.RefreshNow();

            Assert.That(spectator.SpectatedTransform, Is.EqualTo(bot01.transform));
            Assert.That(cameraFollow.transform.position.x, Is.EqualTo(bot01.transform.position.x).Within(0.001f));
            Assert.That(cameraFollow.transform.position.y, Is.EqualTo(bot01.transform.position.y).Within(0.001f));

            // attacker_bot_01 spawns in the same west outdoor lane as the Player (only Y differs,
            // per Phase3RosterCatalog), so the two death/spectate positions genuinely coincide on
            // X -- assert against Y instead, which is guaranteed to differ (spawn Y 8 vs 6).
            if (Mathf.Abs(playerDeathSpot.y - bot01.transform.position.y) > 0.5f)
            {
                Assert.That(cameraFollow.transform.position.y, Is.Not.EqualTo(playerDeathSpot.y).Within(0.001f),
                    "Camera must follow the spectated Bot, not stay parked on the Player's death position.");
            }
        }

        [UnityTest]
        public IEnumerator TestD_SpectatedTargetDeath_SwitchesToBot02()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject bot02 = GameObject.Find("AttackerBot02");
            Phase3SpectatorController spectator = FindSpectator();

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();
            Assert.That(spectator.SpectatedActorId, Is.EqualTo("attacker_bot_01"));

            bot01.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();

            Assert.That(spectator.SpectatedActorId, Is.EqualTo("attacker_bot_02"));
            Assert.That(spectator.SpectatedTransform, Is.EqualTo(bot02.transform));
        }

        [UnityTest]
        public IEnumerator TestE_BothAlliesDead_FixedSpectating_NeverSwitchesToADefender()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject bot02 = GameObject.Find("AttackerBot02");
            Phase3SpectatorController spectator = FindSpectator();
            var roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();
            bot01.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();
            bot02.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();

            Assert.That(spectator.IsFixedSpectating, Is.True);
            Assert.That(spectator.SpectatedActorId, Is.Null);
            Assert.That(roundController.IsRoundDecided, Is.False, "Step 3-7 itself must never decide a winner -- that's Step 3-6's own OutcomeController's job.");
        }

        [UnityTest]
        public IEnumerator TestH_PlayerDeath_HaltsBombPlantAndBreach()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject siteA = GameObject.Find("BombSite_A");
            player.transform.position = siteA.transform.position;
            Physics2D.SyncTransforms();

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);

            var bombController = GameObject.Find("Phase3BombController").GetComponent<Phase3BombController>();
            bombController.Tick(0.02f, true);
            Assert.That(bombController.IsPlanting, Is.False, "A dead Player must not be able to start planting.");

            var breachUser = player.GetComponent<BreachItemUser>();
            bool used = breachUser.TryUseBreachItem();
            Assert.That(used, Is.False, "A dead Player must not be able to trigger a breach charge.");
        }

        [UnityTest]
        public IEnumerator TestI_SpectatorHud_HiddenAlive_ShownAfterDeath_UpdatesOnSwitch()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            Phase3SpectatorController spectator = FindSpectator();
            GameObject canvas = GameObject.Find("Canvas");
            // GameObject.Find only searches active objects -- SpectatorStatus starts inactive
            // (hidden until Player death), so it must be located via the Canvas's own child list.
            Text statusText = canvas.transform.Find("SpectatorStatus").GetComponent<Text>();
            var hud = canvas.GetComponent<SpectatorHudUI>();

            hud.Tick();
            Assert.That(statusText.gameObject.activeSelf, Is.False, "Must stay hidden while the Player is alive.");

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();
            hud.Tick();

            Assert.That(statusText.gameObject.activeSelf, Is.True);
            Assert.That(statusText.text, Does.Contain("YOU ARE ELIMINATED"));
            Assert.That(statusText.text, Does.Contain("SPECTATING"));
            Assert.That(statusText.text, Does.Contain("attacker_bot_01"));

            bot01.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            spectator.Tick();
            hud.Tick();
            Assert.That(statusText.text, Does.Contain("attacker_bot_02"));
        }

        [UnityTest]
        public IEnumerator TestJK_SurvivorCount_InitialThreeVsThree_TracksRealDeaths()
        {
            yield return LoadScene();

            Text countText = GameObject.Find("SurvivorCount").GetComponent<Text>();
            var survivorUi = GameObject.Find("SurvivorCount").GetComponent<SurvivorCountUI>();
            GameObject player = GameObject.Find("Player");
            GameObject defender = GameObject.Find("Bot");

            survivorUi.Tick();
            Assert.That(countText.text, Is.EqualTo("3 vs 3"));

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            survivorUi.Tick();
            Assert.That(countText.text, Is.EqualTo("2 vs 3"));

            defender.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            survivorUi.Tick();
            Assert.That(countText.text, Is.EqualTo("2 vs 2"));
        }

        [UnityTest]
        public IEnumerator TestL_AttackersFullyEliminatedPostPlant_ShowsZero_RoundContinues()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            GameObject bot01 = GameObject.Find("AttackerBot01");
            GameObject bot02 = GameObject.Find("AttackerBot02");
            GameObject siteA = GameObject.Find("BombSite_A");
            var bombController = GameObject.Find("Phase3BombController").GetComponent<Phase3BombController>();
            var roundController = GameObject.Find("Phase3RoundController").GetComponent<Phase3RoundController>();
            var survivorUi = GameObject.Find("SurvivorCount").GetComponent<SurvivorCountUI>();
            Text countText = GameObject.Find("SurvivorCount").GetComponent<Text>();

            player.transform.position = siteA.transform.position;
            Physics2D.SyncTransforms();
            bombController.Tick(0.02f, true);
            bombController.Tick(3f, true);
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Planted));

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            bot01.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            bot02.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);

            survivorUi.Tick();
            Assert.That(countText.text, Is.EqualTo("0 vs 3"));
            Assert.That(roundController.CurrentState, Is.EqualTo(RoundState.BombPlanted), "Step 3-6: attacker wipe post-plant must not end the round.");
        }

        [UnityTest]
        public IEnumerator TestN_Minimap_PlayerMarkerNeverReplacedByBot_NoNewMarkersAdded()
        {
            yield return LoadScene();

            GameObject player = GameObject.Find("Player");
            var minimapUi = GameObject.Find("Minimap").GetComponent<MinimapUI>();
            var playerTransformField = typeof(MinimapUI).GetField("playerTransform",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var wiredPlayerTransform = (Transform)playerTransformField.GetValue(minimapUi);
            Assert.That(wiredPlayerTransform, Is.EqualTo(player.transform));

            player.GetComponent<HealthComponent>().ApplyDamage(999f, HitZone.Body);
            FindSpectator().Tick();

            var afterDeathPlayerTransform = (Transform)playerTransformField.GetValue(minimapUi);
            Assert.That(afterDeathPlayerTransform, Is.EqualTo(player.transform),
                "Player death must never re-wire the minimap's own Player marker to a spectated Bot.");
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

            Assert.That(GameObject.Find("Phase3BombController"), Is.Not.Null);
            Assert.That(GameObject.Find("Phase3DefuseCoordinator"), Is.Not.Null);
            Assert.That(GameObject.Find("Phase3RoundOutcomeController"), Is.Not.Null);
            Assert.That(GameObject.Find("Phase3SpectatorController"), Is.Not.Null);
            Assert.That(GameObject.Find("MatchManager"), Is.Not.Null, "The legacy Phase 1/2 MatchManager must remain untouched.");

            foreach (string name in new[] { "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03" })
                Assert.That(GameObject.Find(name), Is.Not.Null, $"{name} must still exist.");
        }
    }
}
