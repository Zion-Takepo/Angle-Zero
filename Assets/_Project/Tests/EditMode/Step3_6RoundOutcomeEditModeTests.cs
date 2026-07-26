using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Combat;
using AngleZero.Objective;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-6 DoD: RoundEndReason is a real 5-value type-safe enum, every win trigger
    /// (explosion/defuse/elimination/timeout) is decided through a single priority-ordered
    /// evaluator, the pre-plant and post-plant priority tables (spec §20.16) and the §20.15
    /// simultaneous-wipe/post-plant-attacker-wipe special cases hold, the round is decided at most
    /// once, RoundState formally reaches Ended, and the Editor builder is idempotent.
    /// </summary>
    public class Step3_6RoundOutcomeEditModeTests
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
            public Phase3RoundOutcomeController OutcomeController;
            public BombCarrier Carrier;
            public HealthComponent[] AttackerHealths;
            public HealthComponent[] DefenderHealths;
            public TeamRoster Roster;
        }

        private static Rig MakeRig()
        {
            var roundControllerGo = new GameObject("RoundController");
            var roundController = roundControllerGo.AddComponent<Phase3RoundController>();
            roundController.InitializeRound();
            roundController.Tick(3f); // -> Active

            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();

            var attackerIds = new[] { "attacker_player", "attacker_bot_01", "attacker_bot_02" };
            var attackerHealths = new HealthComponent[3];
            BombCarrier carrier = null;
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject($"Attacker{i}");
                var health = go.AddComponent<HealthComponent>();
                var team = go.AddComponent<TeamMember>();
                SetField(team, "actorId", attackerIds[i]);
                SetField(team, "teamId", TeamId.Attackers);
                roster.Register(team);
                attackerHealths[i] = health;

                if (i == 0)
                {
                    carrier = go.AddComponent<BombCarrier>();
                    SetField(carrier, "carrierActorId", "attacker_player");
                    SetField(carrier, "hasBombAtRoundStart", true);
                }
            }

            var defenderIds = new[] { "defender_bot_01", "defender_bot_02", "defender_bot_03" };
            var defenderHealths = new HealthComponent[3];
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject($"Defender{i}");
                var health = go.AddComponent<HealthComponent>();
                var team = go.AddComponent<TeamMember>();
                SetField(team, "actorId", defenderIds[i]);
                SetField(team, "teamId", TeamId.Defenders);
                roster.Register(team);
                defenderHealths[i] = health;
            }

            var siteAGo = new GameObject("SiteA");
            var siteA = siteAGo.AddComponent<BombSite>();
            SetField(siteA, "formalSiteId", BombSiteId.A);
            SetField(siteA, "interactRadius", 100f);
            carrier.transform.position = siteAGo.transform.position;

            var siteBGo = new GameObject("SiteB");
            siteBGo.transform.position = new Vector3(50f, 0f, 0f); // far from SiteA/the carrier, so FindCandidateSite never sees "inside both"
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

            var outcomeGo = new GameObject("OutcomeController");
            var outcomeController = outcomeGo.AddComponent<Phase3RoundOutcomeController>();
            SetField(outcomeController, "roundController", roundController);
            SetField(outcomeController, "bombController", bombController);
            SetField(outcomeController, "roster", roster);

            return new Rig
            {
                RoundController = roundController,
                BombController = bombController,
                OutcomeController = outcomeController,
                Carrier = carrier,
                AttackerHealths = attackerHealths,
                DefenderHealths = defenderHealths,
                Roster = roster,
            };
        }

        private static void KillAll(HealthComponent[] healths)
        {
            foreach (HealthComponent health in healths)
                health.ApplyDamage(999f, HitZone.Body);
        }

        private static void PlantAtSiteA(Rig rig)
        {
            rig.BombController.Tick(0f, true);
            rig.BombController.Tick(3f, true);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Planted));
            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.BombPlanted));
        }

        [Test]
        public void TestA_FiveReasons_TypeSafe()
        {
            Assert.That(Enum.GetValues(typeof(RoundEndReason)).Length, Is.EqualTo(5));
            Assert.That(Enum.GetValues(typeof(RoundEndReason)).Cast<RoundEndReason>(), Is.EquivalentTo(new[]
            {
                RoundEndReason.BombExploded, RoundEndReason.BombDefused,
                RoundEndReason.AttackersEliminated, RoundEndReason.DefendersEliminated,
                RoundEndReason.TimeExpired,
            }));
        }

        // ---- Pre-plant (Bomb未設置) 4 patterns ----

        [Test]
        public void TestB_PrePlant_DefendersEliminated_AttackersWin()
        {
            Rig rig = MakeRig();
            KillAll(rig.DefenderHealths);

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.DefendersEliminated));
        }

        [Test]
        public void TestC_PrePlant_AttackersEliminated_DefendersWin()
        {
            Rig rig = MakeRig();
            KillAll(rig.AttackerHealths);

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Defenders));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.AttackersEliminated));
        }

        [Test]
        public void TestD_PrePlant_TimeExpired_DefendersWin()
        {
            Rig rig = MakeRig();
            rig.RoundController.Tick(120f); // exhausts the 120s active timer -> RoundTimeExpired

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Defenders));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.TimeExpired));
        }

        [Test]
        public void TestE_PrePlant_SimultaneousWipe_DefendersWin_NotAttackers()
        {
            Rig rig = MakeRig();
            KillAll(rig.DefenderHealths);
            KillAll(rig.AttackerHealths);

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Defenders),
                "spec §20.15: a simultaneous pre-plant wipe of both teams favors Defenders, not the higher-priority-table Attackers.");
        }

        [Test]
        public void TestF_PrePlant_DefendersEliminated_OutranksTimeExpired()
        {
            Rig rig = MakeRig();
            rig.RoundController.Tick(120f); // time already expired
            KillAll(rig.DefenderHealths); // but defenders also wiped this same instant

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.DefendersEliminated),
                "spec §20.16: 防衛側全滅 (priority 2) outranks 時間切れ (priority 4).");
        }

        // ---- Post-plant (Bomb設置後) 4 patterns ----

        [Test]
        public void TestG_PostPlant_BombDefused_DefendersWin()
        {
            Rig rig = MakeRig();
            PlantAtSiteA(rig);
            Assert.That(rig.BombController.TryStartDefusing(), Is.True);
            Assert.That(rig.BombController.CompleteDefuse(), Is.True);

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Defenders));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.BombDefused));
        }

        [Test]
        public void TestH_PostPlant_BombExploded_AttackersWin()
        {
            Rig rig = MakeRig();
            PlantAtSiteA(rig);
            rig.BombController.TickBombTimer(1000f); // far past the 35s fuse

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.BombExploded));
        }

        [Test]
        public void TestI_PostPlant_DefendersEliminated_AttackersWin()
        {
            Rig rig = MakeRig();
            PlantAtSiteA(rig);
            KillAll(rig.DefenderHealths);

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Ended));
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.DefendersEliminated),
                "spec §20.11: 防衛全滅は設置前後どちらでも即攻撃勝利.");
        }

        [Test]
        public void TestJ_PostPlant_AttackersEliminated_DoesNotEndTheRound()
        {
            Rig rig = MakeRig();
            PlantAtSiteA(rig);
            KillAll(rig.AttackerHealths);

            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.BombPlanted),
                "spec §20.13: Bomb設置後に攻撃側が全滅しても、即防衛勝利にはしない -- the round must continue.");
            Assert.That(rig.RoundController.IsRoundDecided, Is.False);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Planted), "the Bomb must remain live, requiring a defuse.");

            // The Bomb still resolves normally afterward -- explosion still wins the round.
            rig.BombController.TickBombTimer(1000f);
            rig.OutcomeController.Evaluate();
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Attackers));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.BombExploded));
        }

        [Test]
        public void TestK_PostPlant_DefuseAndExplosion_RaceAlreadyResolvedByBombState_DefuseWins()
        {
            Rig rig = MakeRig();
            PlantAtSiteA(rig);
            // Bomb still has plenty of fuse remaining when the defuse completes.
            Assert.That(rig.BombController.TryStartDefusing(), Is.True);
            Assert.That(rig.BombController.CompleteDefuse(), Is.True);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defused));

            // Bomb is already resolved (TickBombTimer's own IsResolved guard) -- explosion can never
            // retroactively happen once Defused.
            rig.BombController.TickBombTimer(1000f);
            Assert.That(rig.BombController.CurrentState, Is.EqualTo(BombState.Defused));

            rig.OutcomeController.Evaluate();
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Defenders));
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.BombDefused));
        }

        // ---- Double-decide / Ended gating ----

        [Test]
        public void TestL_RoundNeverDecidedTwice()
        {
            Rig rig = MakeRig();
            int decidedCount = 0;
            rig.RoundController.OnRoundEndDecided += (winner, reason) => decidedCount++;

            KillAll(rig.DefenderHealths);
            rig.OutcomeController.Evaluate();
            Assert.That(decidedCount, Is.EqualTo(1));
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Attackers));

            // Try to force a contradictory outcome afterward: must be completely ignored.
            KillAll(rig.AttackerHealths);
            rig.OutcomeController.Evaluate();
            rig.OutcomeController.Evaluate();
            rig.RoundController.TryDeclareRoundEnded(TeamId.Defenders, RoundEndReason.TimeExpired);

            Assert.That(decidedCount, Is.EqualTo(1), "OnRoundEndDecided must fire exactly once, ever.");
            Assert.That(rig.RoundController.Winner, Is.EqualTo(TeamId.Attackers), "The first decision must stick.");
            Assert.That(rig.RoundController.EndReason, Is.EqualTo(RoundEndReason.DefendersEliminated));
        }

        [Test]
        public void TestM_EndedState_StopsFurtherRoundAndBombTimerProgress()
        {
            Rig rig = MakeRig();
            PlantAtSiteA(rig);
            rig.BombController.TickBombTimer(1000f);
            rig.OutcomeController.Evaluate();
            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Ended));

            Assert.That(rig.RoundController.ActionsAllowed, Is.False);
            Assert.That(rig.RoundController.BombDefuseAllowed, Is.False);

            float bombRemainingBefore = rig.BombController.BombRemaining;
            rig.BombController.TickBombTimer(10f); // must be a no-op: RoundState is no longer BombPlanted
            Assert.That(rig.BombController.BombRemaining, Is.EqualTo(bombRemainingBefore));
        }

        /// <summary>Fix (Round State同期バグ): a fresh 3v3 rig with nobody dead and no Bomb planted
        /// must never be judged Ended, no matter how many times the evaluator runs -- this is the
        /// baseline every other test in this file implicitly relies on, made explicit here as its
        /// own regression guard.</summary>
        [Test]
        public void TestN_NoOneEliminatedAndNoBombPlanted_RoundStaysUndecided()
        {
            Rig rig = MakeRig();

            rig.OutcomeController.Evaluate();
            rig.OutcomeController.Evaluate();
            rig.OutcomeController.Evaluate();

            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Active));
            Assert.That(rig.RoundController.IsRoundDecided, Is.False);
            Assert.That(rig.RoundController.Winner, Is.Null);
            Assert.That(rig.Roster.AliveCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(rig.Roster.AliveCount(TeamId.Defenders), Is.EqualTo(3));
        }

        [Test]
        public void TestQ_BuilderCanRunTwiceWithoutDuplicatingOutcomeControllerOrDriftingWiring()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step3_6RoundOutcomeBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 3-6 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                Assert.That(scene.GetRootGameObjects().Count(r => r.name == "Phase3RoundOutcomeController"), Is.EqualTo(1));
                GameObject outcomeGo = scene.GetRootGameObjects().Single(r => r.name == "Phase3RoundOutcomeController");
                Assert.That(outcomeGo.GetComponents<Phase3RoundOutcomeController>(), Has.Length.EqualTo(1));

                foreach (string name in new[]
                {
                    "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03",
                    "TeamRoster", "Phase3RoundController", "Phase3BombController", "Phase3DefuseCoordinator",
                    "MatchManager",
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
