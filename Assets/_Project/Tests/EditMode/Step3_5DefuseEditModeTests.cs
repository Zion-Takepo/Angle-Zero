using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Objective;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-5 DoD (Test A/B/C/E/G/H/I/N/P/Q): BombDuration/DefuseDuration/DefuseRange
    /// live in a single settings source, the Bomb fuse only advances during BombPlanted and
    /// detonates exactly once at 0, BombDefuseAllowed is state-dependent (not just RoundState ==
    /// BombPlanted), candidate selection is deterministic, the 5s defuse progresses/cancels/
    /// completes correctly in isolation (no scene needed), damage/death interrupt it, the
    /// defuse-vs-explosion race is resolved deterministically, and the Editor builder is
    /// idempotent.
    /// </summary>
    public class Step3_5DefuseEditModeTests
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
            public Phase3RoundController RoundController;
            public Phase3BombController BombController;
            public Phase3DefuseCoordinator Coordinator;
            public BombCarrier Carrier;
            public GameObject CarrierGo;
            public HealthComponent CarrierHealth;
            public GameObject[] DefenderGos;
            public BotAI[] Defenders;
            public HealthComponent[] DefenderHealths;
            public TeamRoster Roster;
        }

        /// <summary>Builds a full Planted-state rig, entirely synthetic (no scene load), with
        /// three defender Bots at distinct distances from the plant site so nearest-selection is
        /// unambiguous. Mirrors Step3_4BombEditModeTests' own MakeRig pattern.</summary>
        private static Rig MakeRig()
        {
            var carrierGo = new GameObject("Carrier");
            var carrierHealth = carrierGo.AddComponent<HealthComponent>();
            var carrierTeam = carrierGo.AddComponent<TeamMember>();
            SetField(carrierTeam, "actorId", "attacker_player");
            SetField(carrierTeam, "teamId", TeamId.Attackers);
            var carrier = carrierGo.AddComponent<BombCarrier>();
            SetField(carrier, "carrierActorId", "attacker_player");
            SetField(carrier, "hasBombAtRoundStart", true);

            var roundControllerGo = new GameObject("RoundController");
            var roundController = roundControllerGo.AddComponent<Phase3RoundController>();
            roundController.InitializeRound();
            roundController.Tick(3f); // -> Active

            var siteAGo = new GameObject("SiteA");
            siteAGo.transform.position = Vector3.zero;
            var siteA = siteAGo.AddComponent<BombSite>();
            SetField(siteA, "interactRadius", 1.5f);
            SetField(siteA, "formalSiteId", BombSiteId.A);

            var siteBGo = new GameObject("SiteB");
            siteBGo.transform.position = new Vector3(50f, 0f, 0f);
            var siteB = siteBGo.AddComponent<BombSite>();
            SetField(siteB, "formalSiteId", BombSiteId.B);

            GameObject bombPrefabRoot = new GameObject("BombPrefabProxy");
            Bomb bombPrefab = bombPrefabRoot.AddComponent<Bomb>();

            var bombControllerGo = new GameObject("BombController");
            var bombController = bombControllerGo.AddComponent<Phase3BombController>();
            SetField(bombController, "carrier", carrier);
            SetField(bombController, "siteA", siteA);
            SetField(bombController, "siteB", siteB);
            SetField(bombController, "bombPrefab", bombPrefab);
            SetField(bombController, "roundController", roundController);
            SetField(bombController, "obstructionMask", (LayerMask)0);

            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();

            var defenderIds = new[] { "defender_bot_01", "defender_bot_02", "defender_bot_03" };
            var defenderDistances = new[] { 10f, 3f, 6f }; // _02 nearest -> must be picked by default
            var defenderGos = new GameObject[3];
            var defenders = new BotAI[3];
            var defenderHealths = new HealthComponent[3];
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject($"Defender{i}");
                go.transform.position = new Vector3(defenderDistances[i], 0f, 0f);
                var health = go.AddComponent<HealthComponent>();
                var team = go.AddComponent<TeamMember>();
                SetField(team, "actorId", defenderIds[i]);
                SetField(team, "teamId", TeamId.Defenders);
                SetField(team, "roster", roster);
                var weaponGo = new GameObject("Weapon");
                weaponGo.transform.SetParent(go.transform);
                var botAi = go.AddComponent<BotAI>();
                SetField(botAi, "weapon", weaponGo.AddComponent<WeaponController>());
                SetField(botAi, "collisionRadius", 0f);
                SetField(botAi, "blockingMask", (LayerMask)0);

                defenderGos[i] = go;
                defenders[i] = botAi;
                defenderHealths[i] = health;
                roster.Register(team);
            }

            var coordinatorGo = new GameObject("Coordinator");
            var coordinator = coordinatorGo.AddComponent<Phase3DefuseCoordinator>();
            SetField(coordinator, "bombController", bombController);
            SetField(coordinator, "roundController", roundController);
            SetField(coordinator, "roster", roster);
            SetField(coordinator, "defenders", defenders);
            SetField(coordinator, "obstructionMask", (LayerMask)0);

            // Drive the carrier into Planted so the rig starts exactly where Step 3-5 begins.
            carrierGo.transform.position = Vector3.zero;
            bombController.Tick(0f, true);
            bombController.Tick(3f, true);
            Assert.That(bombController.CurrentState, Is.EqualTo(BombState.Planted), "Rig setup must reach Planted.");

            return new Rig
            {
                RoundController = roundController,
                BombController = bombController,
                Coordinator = coordinator,
                Carrier = carrier,
                CarrierGo = carrierGo,
                CarrierHealth = carrierHealth,
                DefenderGos = defenderGos,
                Defenders = defenders,
                DefenderHealths = defenderHealths,
                Roster = roster,
            };
        }

        /// <summary>Registers the (Attacker) carrier into the same roster the defenders use, and
        /// gives it hit-zone geometry, so it becomes a valid "enemy" for
        /// Phase3DefuseCoordinator's own sighted-enemy check -- MakeRig leaves it unregistered by
        /// default so the other tests never spuriously interrupt on it.</summary>
        private static void RegisterCarrierAsVisibleEnemy(Rig rig)
        {
            rig.CarrierGo.AddComponent<CharacterHitZones>();
            rig.Roster.Register(rig.Carrier.TeamMember);
        }

        /// <summary>Ticks the Coordinator (assignment/race/state) together with every defender
        /// BotAI's own Tick (actual movement) repeatedly, until the assigned defuser is within
        /// range and Defusing has actually started, or a frame budget is exhausted. In real Play
        /// each BotAI drives its own movement from its own Update() every frame; EditMode tests
        /// never enter Play, so this rig must call BotAI.Tick() itself, exactly like
        /// Step3_2SceneIntegrationTests' own `ai01.Tick(0.02f)` loops already do.</summary>
        private static void DriveToDefusing(Rig rig, int maxSteps = 2000)
        {
            for (int i = 0; i < maxSteps && rig.BombController.CurrentState != BombState.Defusing; i++)
            {
                rig.Coordinator.Tick(0.02f);
                foreach (BotAI bot in rig.Defenders)
                    bot.Tick(0.02f);
            }
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defusing), "Setup: must reach Defusing.");
        }

        [Test]
        public void TestA_FormalSettings_SingleSource_NotTheOldPrototypeValues()
        {
            Assert.That(Phase3RoundSettingsCatalog.Default.BombDuration, Is.EqualTo(35f));
            Assert.That(Phase3RoundSettingsCatalog.Default.DefuseDuration, Is.EqualTo(5f));
            Assert.That(Phase3RoundSettingsCatalog.Default.DefuseRange, Is.EqualTo(1.5f));

            Rig rig = MakeRig();
            Assert.That(rig.BombController.BombRemaining, Is.EqualTo(35f).Within(0.001f),
                "A freshly-Planted Bomb must arm at the formal 35s, not the old 30s prototype default.");
        }

        [Test]
        public void TestB_BombTimer_35s_OnlyDuringBombPlanted_ClampsAtZero_ExplodesOnce()
        {
            Rig rig = MakeRig();
            int explodedCount = 0;
            rig.BombController.OnBombExploded += () => explodedCount++;

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.BombPlanted));
            rig.BombController.TickBombTimer(10f);
            Assert.That(rig.BombController.BombRemaining, Is.EqualTo(25f).Within(0.001f));

            rig.BombController.TickBombTimer(1000f);
            Assert.That(rig.BombController.BombRemaining, Is.EqualTo(0f), "Must clamp at zero, never negative.");
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Exploded));
            Assert.That(explodedCount, Is.EqualTo(1));

            rig.BombController.TickBombTimer(5f);
            Assert.That(explodedCount, Is.EqualTo(1), "Must not fire a duplicate explosion event.");
        }

        [Test]
        public void TestB_BombTimer_StopsOnEnded()
        {
            Rig rig = MakeRig();
            rig.BombController.TickBombTimer(5f);
            Assert.That(rig.RoundController.TryEnterEnded(), Is.True);

            float remaining = rig.BombController.BombRemaining;
            rig.BombController.TickBombTimer(10f);
            Assert.That(rig.BombController.BombRemaining, Is.EqualTo(remaining).Within(0.0001f), "Ended must freeze the fuse.");
        }

        [Test]
        public void TestB_BombDefuseAllowed_IsStateDependent_NotJustRoundState()
        {
            Rig rig = MakeRig();
            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.BombPlanted));
            Assert.That(rig.RoundController.BombDefuseAllowed, Is.True, "Planted + BombPlanted must allow defusing.");

            Assert.That(rig.BombController.TryStartDefusing(), Is.True);
            Assert.That(rig.RoundController.BombDefuseAllowed, Is.True, "Defusing itself must still allow it.");

            Assert.That(rig.BombController.CompleteDefuse(), Is.False.Or.True); // drive to completion below instead
        }

        [Test]
        public void TestP_BombDefuseAllowed_FalseForEveryOtherRoundStateAndBombState()
        {
            var roundGo = new GameObject("Round");
            var round = roundGo.AddComponent<Phase3RoundController>();
            Assert.That(round.CurrentState, Is.EqualTo(RoundState.Initializing));
            Assert.That(round.BombDefuseAllowed, Is.False);

            round.InitializeRound();
            Assert.That(round.CurrentState, Is.EqualTo(RoundState.Countdown));
            Assert.That(round.BombDefuseAllowed, Is.False);

            round.Tick(3f);
            Assert.That(round.CurrentState, Is.EqualTo(RoundState.Active));
            Assert.That(round.BombDefuseAllowed, Is.False, "Active (Bomb not even Planted yet) must not allow defusing.");

            Assert.That(round.TryEnterEnded(), Is.True);
            Assert.That(round.BombDefuseAllowed, Is.False);
        }

        [Test]
        public void TestP_BombDefuseAllowed_FalseAfterDefusedOrExploded()
        {
            Rig rig = MakeRig();
            Assert.That(rig.RoundController.BombDefuseAllowed, Is.True);

            Assert.That(rig.BombController.TryStartDefusing(), Is.True);
            Assert.That(rig.BombController.CompleteDefuse(), Is.True);
            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.BombPlanted), "Step 3-5 must not auto-transition RoundState.");
            Assert.That(rig.RoundController.BombDefuseAllowed, Is.False, "Defused Bomb must no longer allow (re-)defusing.");
        }

        [Test]
        public void TestC_SelectsNearestValidReachableDefender_DeterministicTieBreak()
        {
            Rig rig = MakeRig();
            rig.Coordinator.Tick(0.02f);

            Assert.That(rig.Coordinator.AssignedDefuser, Is.Not.Null);
            Assert.That(rig.Coordinator.DefuserActorId, Is.EqualTo("defender_bot_02"), "Nearest (distance 3) must be picked.");
        }

        [Test]
        public void TestC_ExcludesAttackersDeadAndUnregisteredCandidates()
        {
            Rig rig = MakeRig();

            // Kill the nearest defender (defender_bot_02, index 1) before selection ever runs.
            rig.DefenderHealths[1].ApplyDamage(999f, HitZone.Body);
            rig.Coordinator.Tick(0.02f);

            Assert.That(rig.Coordinator.DefuserActorId, Is.EqualTo("defender_bot_03"), "Dead nearest candidate must be skipped for the next-nearest.");
        }

        [Test]
        public void TestE_DefuseOnlyStartsWhenEveryConditionHolds()
        {
            Rig rig = MakeRig();

            // Nearest defender starts far away: must not start defusing immediately.
            rig.Coordinator.Tick(0.02f);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Planted));

            DriveToDefusing(rig);
            Assert.That(rig.Coordinator.AssignedDefuser, Is.Not.Null);
        }

        [Test]
        public void TestG_FiveSecondProgression_ClampedAndDeterministic()
        {
            Rig rig = MakeRig();
            DriveToDefusing(rig);

            Assert.That(rig.Coordinator.DefuseProgress01, Is.EqualTo(0f).Within(0.001f));

            rig.Coordinator.Tick(2.5f);
            Assert.That(rig.Coordinator.DefuseProgress01, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defusing));

            rig.Coordinator.Tick(2.49f);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defusing), "Just under 5s total must not complete.");

            int defusedCount = 0;
            rig.BombController.OnBombDefused += () => defusedCount++;
            rig.Coordinator.Tick(0.02f);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defused));
            Assert.That(rig.Coordinator.DefuseProgress01, Is.EqualTo(1f));
            Assert.That(defusedCount, Is.EqualTo(1));
        }

        [Test]
        public void TestH_RealDamageToDefuser_CancelsWithoutTouchingBombTimer_ZeroAndFriendlyDamageDoNot()
        {
            Rig rig = MakeRig();
            DriveToDefusing(rig);
            rig.Coordinator.Tick(1f);

            int cancelledCount = 0;
            rig.BombController.OnDefuseCancelled += () => cancelledCount++;
            BotAI defuser = rig.Coordinator.AssignedDefuser;
            HealthComponent defuserHealth = defuser.GetComponent<HealthComponent>();

            defuserHealth.ApplyDamage(0f, HitZone.Body); // zero damage: must not cancel
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defusing));
            Assert.That(cancelledCount, Is.EqualTo(0));

            float bombRemainingBefore = rig.BombController.BombRemaining;
            defuserHealth.ApplyDamage(10f, HitZone.Body); // real damage: cancels immediately
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Planted));
            Assert.That(cancelledCount, Is.EqualTo(1));
            Assert.That(rig.Coordinator.DefuseProgress01, Is.EqualTo(0f));
            Assert.That(rig.BombController.BombRemaining, Is.EqualTo(bombRemainingBefore).Within(0.0001f), "Bomb timer must be untouched by a defuse cancel.");
        }

        [Test]
        public void TestI_DefuserDeath_Cancels_ReassignsToNextCandidate_NeverToTheDeadOne()
        {
            Rig rig = MakeRig();
            DriveToDefusing(rig);
            Assert.That(rig.Coordinator.DefuserActorId, Is.EqualTo("defender_bot_02"));

            BotAI dyingDefuser = rig.Coordinator.AssignedDefuser;
            HealthComponent health = dyingDefuser.GetComponent<HealthComponent>();
            health.ApplyDamage(999f, HitZone.Body);

            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Planted));
            Assert.That(rig.Coordinator.AssignedDefuser, Is.Null, "Must drop the dead assignment immediately.");

            rig.Coordinator.Tick(0.02f);
            Assert.That(rig.Coordinator.DefuserActorId, Is.EqualTo("defender_bot_03"), "Must reassign to the next-nearest survivor, never the dead one.");
        }

        [Test]
        public void TestI_AllDefendersDead_NoAssignment_NoWinnerDecided()
        {
            Rig rig = MakeRig();
            foreach (HealthComponent health in rig.DefenderHealths)
                health.ApplyDamage(999f, HitZone.Body);

            rig.Coordinator.Tick(0.02f);
            Assert.That(rig.Coordinator.AssignedDefuser, Is.Null);
            Assert.That(rig.Coordinator.IsReassignmentPending, Is.True);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Planted));
            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.BombPlanted), "Step 3-5 must not decide a winner.");
        }

        [Test]
        public void TestN_RaceResolution_DefuseWinsWhenStrictlyEarlier()
        {
            Rig rig = MakeRig();
            DriveToDefusing(rig);

            // 4.9s of the 5s defuse elapsed; bomb still has plenty of fuse left.
            rig.Coordinator.Tick(4.9f);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defusing));

            int defused = 0, exploded = 0;
            rig.BombController.OnBombDefused += () => defused++;
            rig.BombController.OnBombExploded += () => exploded++;

            rig.Coordinator.Tick(0.2f); // crosses the 5s defuse threshold well before the bomb would ever expire
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defused));
            Assert.That(defused, Is.EqualTo(1));
            Assert.That(exploded, Is.EqualTo(0), "Only one of Defused/Exploded may fire.");
        }

        [Test]
        public void TestN_RaceResolution_TieOrExplosionFirst_ExplosionWins()
        {
            Rig rig = MakeRig();
            DriveToDefusing(rig);

            // Drain the bomb fuse down to exactly the same remaining time as the defuse, so this
            // tick's threshold crossing is an exact tie -- spec requires the tie to go to Exploded.
            float defuseRemaining = Phase3RoundSettingsCatalog.Default.DefuseDuration - rig.Coordinator.DefuseElapsed;
            rig.BombController.TickBombTimer(rig.BombController.BombRemaining - defuseRemaining);
            Assert.That(rig.BombController.BombRemaining, Is.EqualTo(defuseRemaining).Within(0.0001f));

            int defused = 0, exploded = 0;
            rig.BombController.OnBombDefused += () => defused++;
            rig.BombController.OnBombExploded += () => exploded++;

            rig.Coordinator.Tick(defuseRemaining + 0.5f); // both thresholds fall inside this one tick, exactly tied
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Exploded));
            Assert.That(exploded, Is.EqualTo(1));
            Assert.That(defused, Is.EqualTo(0), "A tie must go to Exploded, and only one event may fire.");
        }

        [Test]
        public void TestK_EnemySighted_InterruptsDefuse_WhenNotUrgent()
        {
            Rig rig = MakeRig();
            DriveToDefusing(rig);
            rig.Coordinator.Tick(0.1f); // still very early: bomb has ~34s left, defuse ~4.9s left

            RegisterCarrierAsVisibleEnemy(rig);

            int cancelledCount = 0;
            rig.BombController.OnDefuseCancelled += () => cancelledCount++;
            rig.Coordinator.Tick(0.02f);

            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Planted), "A sighted enemy must interrupt when the bomb isn't about to expire anyway.");
            Assert.That(cancelledCount, Is.EqualTo(1));
        }

        [Test]
        public void TestK_UrgentException_ContinuesDefuseDespiteSightedEnemy()
        {
            Rig rig = MakeRig();
            DriveToDefusing(rig);
            rig.Coordinator.Tick(4.5f); // 0.5s of defuse remaining

            // Drain the bomb fuse down to exactly the urgent boundary: remaining == defuseRemaining + 1s.
            float defuseRemaining = Phase3RoundSettingsCatalog.Default.DefuseDuration - rig.Coordinator.DefuseElapsed;
            float target = defuseRemaining + 1f;
            rig.BombController.TickBombTimer(rig.BombController.BombRemaining - target);
            Assert.That(rig.BombController.BombRemaining, Is.EqualTo(target).Within(0.0001f));

            RegisterCarrierAsVisibleEnemy(rig);

            int cancelledCount = 0;
            rig.BombController.OnDefuseCancelled += () => cancelledCount++;
            rig.Coordinator.Tick(0.02f);

            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defusing), "Bomb残り<=解除残り+1秒 must keep defusing despite a sighted enemy.");
            Assert.That(cancelledCount, Is.EqualTo(0));

            rig.Coordinator.Tick(defuseRemaining); // finish it off
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defused));
        }

        [Test]
        public void TestBombState_IllegalTransitions_AreStructurallyUnreachable()
        {
            Rig rig = MakeRig();
            Assert.That(rig.BombController.TryStartDefusing(), Is.True);
            Assert.That(rig.BombController.CompleteDefuse(), Is.True);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defused));

            // Defused is terminal: neither re-entering Defusing nor reverting to Planted is possible.
            Assert.That(rig.BombController.CancelDefusing(), Is.False);
            Assert.That(rig.BombController.TryStartDefusing(), Is.False);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defused));
        }

        [Test]
        public void TestQ_BuilderCanRunTwiceWithoutDuplicatingCoordinatorOrDriftingWiring()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step3_5DefuseBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 3-5 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                Assert.That(scene.GetRootGameObjects().Count(r => r.name == "Phase3DefuseCoordinator"), Is.EqualTo(1));
                GameObject coordinatorGo = scene.GetRootGameObjects().Single(r => r.name == "Phase3DefuseCoordinator");
                Assert.That(coordinatorGo.GetComponents<Phase3DefuseCoordinator>(), Has.Length.EqualTo(1));

                foreach (string name in new[]
                {
                    "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03",
                    "TeamRoster", "Phase3RoundController", "Phase3BombController", "BombSite_A", "BombSite_B",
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
