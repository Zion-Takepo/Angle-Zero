using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.CameraControl;
using AngleZero.Combat;
using AngleZero.Round;
using AngleZero.Spectator;
using AngleZero.Team;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-7 DoD: Phase3SpectatorController is the single owner of "is the Player dead
    /// / are we spectating / who", the attacker_bot_01 -&gt; attacker_bot_02 -&gt; fixed-spectate
    /// priority holds, a mid-spectate target death switches immediately, RoundState gates when
    /// spectating may begin, events fire exactly once each, and Camera/Fog spectate-target
    /// overrides are applied correctly.
    /// </summary>
    public class Step3_7SpectatorEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"Missing field {target.GetType().Name}.{name}");
            field.SetValue(target, value);
        }

        private sealed class Rig
        {
            public Phase3SpectatorController Spectator;
            public Phase3RoundController RoundController;
            public TeamRoster Roster;
            public HealthComponent PlayerHealth;
            public TeamMember AttackerBot01;
            public HealthComponent AttackerBot01Health;
            public TeamMember AttackerBot02;
            public HealthComponent AttackerBot02Health;
            public CameraFollow CameraFollow;
            public FogOfWarRenderer Fog;
        }

        private static TeamMember MakeMember(GameObject go, TeamRoster roster, string actorId, TeamId teamId, out HealthComponent health)
        {
            health = go.AddComponent<HealthComponent>();
            var member = go.AddComponent<TeamMember>();
            SetField(member, "actorId", actorId);
            SetField(member, "teamId", teamId);
            roster.Register(member);
            return member;
        }

        private static Rig MakeRig(bool startActive = true)
        {
            var roundControllerGo = new GameObject("RoundController");
            var roundController = roundControllerGo.AddComponent<Phase3RoundController>();
            roundController.InitializeRound();
            if (startActive)
                roundController.Tick(3f); // -> Active

            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();

            var playerGo = new GameObject("Player");
            var playerMember = MakeMember(playerGo, roster, "attacker_player", TeamId.Attackers, out HealthComponent playerHealth);

            var bot01Go = new GameObject("AttackerBot01");
            var bot01 = MakeMember(bot01Go, roster, "attacker_bot_01", TeamId.Attackers, out HealthComponent bot01Health);

            var bot02Go = new GameObject("AttackerBot02");
            var bot02 = MakeMember(bot02Go, roster, "attacker_bot_02", TeamId.Attackers, out HealthComponent bot02Health);

            var defenderGo = new GameObject("Defender");
            MakeMember(defenderGo, roster, "defender_bot_01", TeamId.Defenders, out _);

            var camGo = new GameObject("Camera", typeof(Camera));
            var cameraFollow = camGo.AddComponent<CameraFollow>();

            var fogGo = new GameObject("Fog", typeof(SpriteRenderer));
            var fog = fogGo.AddComponent<FogOfWarRenderer>();

            var spectatorGo = new GameObject("Spectator");
            var spectator = spectatorGo.AddComponent<Phase3SpectatorController>();
            SetField(spectator, "roundController", roundController);
            SetField(spectator, "roster", roster);
            SetField(spectator, "playerHealth", playerHealth);
            SetField(spectator, "attackerBot01", bot01);
            SetField(spectator, "attackerBot02", bot02);
            SetField(spectator, "cameraFollow", cameraFollow);
            SetField(spectator, "fogOfWarRenderer", fog);

            // OnEnable already ran (before roundController/etc. were wired) when AddComponent was
            // called above; re-invoke it now that playerHealth is actually set, matching the same
            // "wire then subscribe explicitly" pattern other Step 3-x rigs use for Start()-driven
            // subscriptions.
            typeof(Phase3SpectatorController).GetMethod("Subscribe", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(spectator, null);

            return new Rig
            {
                Spectator = spectator,
                RoundController = roundController,
                Roster = roster,
                PlayerHealth = playerHealth,
                AttackerBot01 = bot01,
                AttackerBot01Health = bot01Health,
                AttackerBot02 = bot02,
                AttackerBot02Health = bot02Health,
                CameraFollow = cameraFollow,
                Fog = fog,
            };
        }

        private static void Kill(HealthComponent health) => health.ApplyDamage(999f, HitZone.Body);

        [Test]
        public void TestA_InitialState_NotSpectating()
        {
            Rig rig = MakeRig();

            Assert.That(rig.Spectator.IsPlayerDead, Is.False);
            Assert.That(rig.Spectator.IsSpectating, Is.False);
            Assert.That(rig.Spectator.SpectatedTransform, Is.Null);
        }

        [Test]
        public void TestB_PlayerDeath_DuringActive_StartsSpectating_SelectsBot01()
        {
            Rig rig = MakeRig();
            int started = 0, changed = 0;
            rig.Spectator.OnSpectatingStarted += () => started++;
            rig.Spectator.OnSpectatedActorChanged += () => changed++;

            Kill(rig.PlayerHealth);

            Assert.That(rig.Spectator.IsPlayerDead, Is.True);
            Assert.That(rig.Spectator.IsSpectating, Is.True);
            Assert.That(rig.Spectator.SpectatedActorId, Is.EqualTo("attacker_bot_01"));
            Assert.That(rig.Roster.AliveCount(TeamId.Attackers), Is.EqualTo(2));
            Assert.That(started, Is.EqualTo(1));
            Assert.That(changed, Is.EqualTo(1));
        }

        [Test]
        public void TestC_Priority_Bot01DeadBeforehand_SelectsBot02()
        {
            Rig rig = MakeRig();
            Kill(rig.AttackerBot01Health);

            Kill(rig.PlayerHealth);

            Assert.That(rig.Spectator.SpectatedActorId, Is.EqualTo("attacker_bot_02"));
        }

        [Test]
        public void TestC_Priority_Bot02DeadBeforehand_StaysOnBot01()
        {
            Rig rig = MakeRig();
            Kill(rig.AttackerBot02Health);

            Kill(rig.PlayerHealth);

            Assert.That(rig.Spectator.SpectatedActorId, Is.EqualTo("attacker_bot_01"));
        }

        [Test]
        public void TestC_Priority_BothDeadBeforehand_GoesStraightToFixedSpectating()
        {
            Rig rig = MakeRig();
            Kill(rig.AttackerBot01Health);
            Kill(rig.AttackerBot02Health);
            int noAlly = 0;
            rig.Spectator.OnNoAllyAvailable += () => noAlly++;

            Kill(rig.PlayerHealth);

            Assert.That(rig.Spectator.IsFixedSpectating, Is.True);
            Assert.That(rig.Spectator.SpectatedActorId, Is.Null);
            Assert.That(noAlly, Is.EqualTo(1));
        }

        [Test]
        public void TestD_SpectatedTargetDies_SwitchesImmediately_NoStaleReference()
        {
            Rig rig = MakeRig();
            Kill(rig.PlayerHealth);
            Assert.That(rig.Spectator.SpectatedActorId, Is.EqualTo("attacker_bot_01"));

            int changed = 0;
            rig.Spectator.OnSpectatedActorChanged += () => changed++;

            Kill(rig.AttackerBot01Health);
            Assert.That(rig.Roster.AliveCount(TeamId.Attackers), Is.EqualTo(1));

            rig.Spectator.Tick(); // switching happens on the next Tick, matching every other Phase 3 controller's polling convention

            Assert.That(rig.Spectator.SpectatedActorId, Is.EqualTo("attacker_bot_02"));
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(rig.Spectator.SpectatedTransform, Is.EqualTo(rig.AttackerBot02.transform));
        }

        [Test]
        public void TestE_AllAlliesDead_FixedSpectating_NeverSwitchesToDefender()
        {
            Rig rig = MakeRig();
            Kill(rig.PlayerHealth);
            Kill(rig.AttackerBot01Health);
            rig.Spectator.Tick();
            Kill(rig.AttackerBot02Health);
            rig.Spectator.Tick();

            Assert.That(rig.Spectator.IsFixedSpectating, Is.True);
            Assert.That(rig.Spectator.SpectatedActorId, Is.Null);
            Assert.That(rig.RoundController.IsRoundDecided, Is.False, "Step 3-7 must never decide a winner itself.");

            // The fixed anchor must stay put across further ticks, not drift toward any Defender.
            Vector3 anchorPosition = rig.Spectator.SpectatedTransform.position;
            rig.Spectator.Tick();
            rig.Spectator.Tick();
            Assert.That(rig.Spectator.SpectatedTransform.position, Is.EqualTo(anchorPosition));
        }

        [Test]
        public void TestF_CameraCentersOnSpectatedTarget_NoOffsetDrift()
        {
            Rig rig = MakeRig();
            rig.AttackerBot01.transform.position = new Vector3(12f, -7f, 0f);
            Kill(rig.PlayerHealth);
            rig.Spectator.Tick(); // applies the spectate-target override to CameraFollow

            rig.CameraFollow.Tick();

            Assert.That(rig.CameraFollow.transform.position.x, Is.EqualTo(12f).Within(0.001f));
            Assert.That(rig.CameraFollow.transform.position.y, Is.EqualTo(-7f).Within(0.001f));
        }

        [Test]
        public void TestG_FogRecentersOnSpectatedTarget()
        {
            Rig rig = MakeRig();
            SetField(rig.Fog, "worldSize", 44f);
            SetField(rig.Fog, "resolution", 16);
            SetField(rig.Fog, "nearRadius", 4f);
            rig.AttackerBot01.transform.position = Vector3.zero;
            Kill(rig.PlayerHealth);

            rig.Fog.SetSpectateViewer(rig.Spectator.SpectatedTransform);
            rig.Fog.RefreshNow();

            Color? nearby = rig.Fog.SampleWorldPosition(Vector2.zero);
            Assert.That(nearby, Is.Not.Null);
            Assert.That(nearby.Value.a, Is.LessThan(0.1f), "A point right at the spectated Bot must be lit (near-circle), not hidden.");
        }

        [Test]
        public void TestO_Countdown_PlayerDeath_DoesNotStartSpectating()
        {
            Rig rig = MakeRig(startActive: false); // still Countdown
            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Countdown));

            Kill(rig.PlayerHealth);

            Assert.That(rig.Spectator.IsSpectating, Is.False);
            Assert.That(rig.Spectator.IsPlayerDead, Is.False);
        }

        [Test]
        public void TestO_Ended_StopsSearchingForANewTarget()
        {
            Rig rig = MakeRig();
            Kill(rig.PlayerHealth);
            Assert.That(rig.Spectator.SpectatedActorId, Is.EqualTo("attacker_bot_01"));

            Assert.That(rig.RoundController.TryEnterEnded(), Is.True);
            Kill(rig.AttackerBot01Health); // the currently-spectated Bot dies after Ended

            rig.Spectator.Tick();
            rig.Spectator.Tick();

            Assert.That(rig.Spectator.SpectatedActorId, Is.EqualTo("attacker_bot_01"),
                "Ended must freeze the current target rather than searching for attacker_bot_02.");
        }

        [Test]
        public void TestP_EventsFireExactlyOnceEach_NoDuplicateOnRepeatedTicks()
        {
            Rig rig = MakeRig();
            int started = 0, changed = 0, noAlly = 0;
            rig.Spectator.OnSpectatingStarted += () => started++;
            rig.Spectator.OnSpectatedActorChanged += () => changed++;
            rig.Spectator.OnNoAllyAvailable += () => noAlly++;

            Kill(rig.PlayerHealth);
            for (int i = 0; i < 10; i++)
                rig.Spectator.Tick();

            Assert.That(started, Is.EqualTo(1));
            Assert.That(changed, Is.EqualTo(1), "Re-ticking with the same live target must not re-fire the change event.");
            Assert.That(noAlly, Is.EqualTo(0));
        }

        [Test]
        public void TestQ_BuilderCanRunTwiceWithoutDuplicatingSpectatorControllerOrDriftingWiring()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step3_7SpectatorBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 3-7 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                Assert.That(scene.GetRootGameObjects().Count(r => r.name == "Phase3SpectatorController"), Is.EqualTo(1));
                GameObject spectatorGo = scene.GetRootGameObjects().Single(r => r.name == "Phase3SpectatorController");
                Assert.That(spectatorGo.GetComponents<Phase3SpectatorController>(), Has.Length.EqualTo(1));

                GameObject canvas = scene.GetRootGameObjects().Single(r => r.name == "Canvas");
                Assert.That(canvas.transform.Cast<Transform>().Count(t => t.name == "SpectatorStatus"), Is.EqualTo(1));
                Assert.That(canvas.GetComponents<AngleZero.UI.SpectatorHudUI>(), Has.Length.EqualTo(1));

                foreach (string name in new[]
                {
                    "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03",
                    "TeamRoster", "Phase3RoundController", "Phase3BombController", "Phase3DefuseCoordinator",
                    "Phase3RoundOutcomeController", "MatchManager",
                })
                {
                    Assert.That(scene.GetRootGameObjects().Count(r => r.name == name), Is.EqualTo(1), $"{name} must still be exactly one root.");
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
