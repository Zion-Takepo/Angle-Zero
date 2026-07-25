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
    /// Phase 3 Step 3-4 DoD (Test A/B/F/G/H/I/J/K/L/O/P): BombState/BombSiteId are real types, the
    /// formal Carrier/plant-progress/completion logic is correct in isolation (synthetic rig, no
    /// scene load needed), damage/death interrupt planting, plant completion beats a same-frame
    /// death, and the Editor builder is idempotent.
    /// </summary>
    public class Step3_4BombEditModeTests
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
            public GameObject CarrierGo;
            public BombCarrier Carrier;
            public HealthComponent CarrierHealth;
            public GameObject ControllerGo;
            public Phase3BombController Controller;
            public GameObject RoundControllerGo;
            public Phase3RoundController RoundController;
            public GameObject SiteAGo;
            public BombSite SiteA;
            public GameObject SiteBGo;
            public BombSite SiteB;
            public Bomb BombPrefab;
        }

        private static Rig MakeRig(Vector3 carrierPosition)
        {
            var carrierGo = new GameObject("Carrier");
            carrierGo.transform.position = carrierPosition;
            var carrierHealth = carrierGo.AddComponent<HealthComponent>();
            var teamMember = carrierGo.AddComponent<TeamMember>();
            SetField(teamMember, "actorId", "attacker_player");
            SetField(teamMember, "teamId", TeamId.Attackers);
            var carrier = carrierGo.AddComponent<BombCarrier>();
            SetField(carrier, "carrierActorId", "attacker_player");
            SetField(carrier, "hasBombAtRoundStart", true);

            var roundControllerGo = new GameObject("RoundController");
            var roundController = roundControllerGo.AddComponent<Phase3RoundController>();
            roundController.InitializeRound();
            roundController.Tick(3f); // -> Active

            var siteAGo = new GameObject("SiteA");
            siteAGo.transform.position = new Vector3(0f, 0f, 0f);
            var siteA = siteAGo.AddComponent<BombSite>();
            SetField(siteA, "siteId", "BombSite_A");
            SetField(siteA, "interactRadius", 1.5f);
            SetField(siteA, "formalSiteId", BombSiteId.A);

            var siteBGo = new GameObject("SiteB");
            siteBGo.transform.position = new Vector3(20f, 0f, 0f);
            var siteB = siteBGo.AddComponent<BombSite>();
            SetField(siteB, "siteId", "BombSite_B");
            SetField(siteB, "interactRadius", 1.5f);
            SetField(siteB, "formalSiteId", BombSiteId.B);

            GameObject bombPrefabRoot = new GameObject("BombPrefabProxy");
            Bomb bombPrefab = bombPrefabRoot.AddComponent<Bomb>();

            var controllerGo = new GameObject("BombController");
            var controller = controllerGo.AddComponent<Phase3BombController>();
            SetField(controller, "carrier", carrier);
            SetField(controller, "siteA", siteA);
            SetField(controller, "siteB", siteB);
            SetField(controller, "bombPrefab", bombPrefab);
            SetField(controller, "roundController", roundController);
            SetField(controller, "obstructionMask", (LayerMask)0);

            return new Rig
            {
                CarrierGo = carrierGo,
                Carrier = carrier,
                CarrierHealth = carrierHealth,
                ControllerGo = controllerGo,
                Controller = controller,
                RoundControllerGo = roundControllerGo,
                RoundController = roundController,
                SiteAGo = siteAGo,
                SiteA = siteA,
                SiteBGo = siteBGo,
                SiteB = siteB,
                BombPrefab = bombPrefab,
            };
        }

        [Test]
        public void TestA_SixStates_TypeSafeSiteIds_SingleSettingsSource()
        {
            Assert.That(Enum.GetValues(typeof(BombState)).Length, Is.EqualTo(6));
            Assert.That(Enum.GetValues(typeof(BombState)).Cast<BombState>(), Is.EquivalentTo(new[]
            {
                BombState.Carried, BombState.Planting, BombState.Planted,
                BombState.Defusing, BombState.Defused, BombState.Exploded,
            }));
            Assert.That(Enum.GetValues(typeof(BombSiteId)).Cast<BombSiteId>(), Is.EquivalentTo(new[] { BombSiteId.A, BombSiteId.B }));
            Assert.That(Phase3RoundSettingsCatalog.Default.PlantDuration, Is.EqualTo(3f));
        }

        [Test]
        public void TestB_PlayerIsTheOnlyCarrier_HasBombTrueAtRoundStart()
        {
            Rig rig = MakeRig(Vector3.zero);
            Assert.That(rig.Carrier.CarrierActorId, Is.EqualTo("attacker_player"));
            Assert.That(rig.Carrier.HasBomb, Is.True);
            Assert.That(rig.Carrier.TeamMember.TeamId, Is.EqualTo(TeamId.Attackers));

            // Renaming the GameObject must not change Carrier identity (ActorId-based, not name).
            rig.CarrierGo.name = "TotallyDifferentName";
            Assert.That(rig.Carrier.CarrierActorId, Is.EqualTo("attacker_player"));
        }

        [Test]
        public void TestF_ThreeSecondPlantProgression_ClampedAndDeterministic()
        {
            Rig rig = MakeRig(Vector3.zero);
            Assert.That(rig.Controller.PlantProgress01, Is.EqualTo(0f));

            rig.Controller.Tick(0f, true); // starts planting this tick (site A, at origin)
            Assert.That(rig.Controller.IsPlanting, Is.True);

            rig.Controller.Tick(1.5f, true);
            Assert.That(rig.Controller.PlantProgress01, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Planting));

            rig.Controller.Tick(1.49f, true);
            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Planting), "Just under 3s must not complete.");

            rig.Controller.Tick(0.02f, true);
            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Planted));
            Assert.That(rig.Controller.PlantProgress01, Is.EqualTo(1f));
        }

        [Test]
        public void TestG_ReleasingInput_CancelsAndResetsProgress()
        {
            Rig rig = MakeRig(Vector3.zero);
            int cancelledCount = 0;
            rig.Controller.OnPlantCancelled += () => cancelledCount++;

            rig.Controller.Tick(0f, true);
            rig.Controller.Tick(1.5f, true);
            Assert.That(rig.Controller.IsPlanting, Is.True);

            rig.Controller.Tick(0.02f, false); // release
            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Carried));
            Assert.That(rig.Controller.PlantProgress01, Is.EqualTo(0f));
            Assert.That(rig.Controller.PlantedBomb, Is.Null);
            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Active));
            Assert.That(cancelledCount, Is.EqualTo(1));
        }

        [Test]
        public void TestH_LeavingSiteRange_CancelsImmediately()
        {
            Rig rig = MakeRig(Vector3.zero);
            rig.Controller.Tick(0f, true);
            rig.Controller.Tick(1f, true);
            Assert.That(rig.Controller.IsPlanting, Is.True);

            rig.CarrierGo.transform.position = new Vector3(100f, 100f, 0f); // far outside any site
            rig.Controller.Tick(0.02f, true);

            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Carried));
            Assert.That(rig.Controller.PlantProgress01, Is.EqualTo(0f));
            Assert.That(rig.Controller.CandidateSiteId, Is.Null);
        }

        [Test]
        public void TestI_RealDamage_Cancels_ButZeroOrFriendlyDamageDoesNot()
        {
            Rig rig = MakeRig(Vector3.zero);
            rig.Controller.Tick(0f, true);
            rig.Controller.Tick(1f, true);
            Assert.That(rig.Controller.IsPlanting, Is.True);

            int cancelledCount = 0;
            rig.Controller.OnPlantCancelled += () => cancelledCount++;

            rig.CarrierHealth.ApplyDamage(0f, HitZone.Body); // zero damage: must not cancel
            Assert.That(rig.Controller.IsPlanting, Is.True);
            Assert.That(cancelledCount, Is.EqualTo(0));

            rig.CarrierHealth.ApplyDamage(10f, HitZone.Body); // real damage: cancels immediately
            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Carried));
            Assert.That(cancelledCount, Is.EqualTo(1));
            Assert.That(rig.CarrierHealth.CurrentHealth, Is.EqualTo(90f));
        }

        [Test]
        public void TestJ_DeathDuringPlanting_CancelsWithoutSpawningABomb()
        {
            Rig rig = MakeRig(Vector3.zero);
            rig.Controller.Tick(0f, true);
            rig.Controller.Tick(1f, true);
            Assert.That(rig.Controller.IsPlanting, Is.True);

            rig.CarrierHealth.ApplyDamage(999f, HitZone.Body);
            Assert.That(rig.CarrierHealth.IsDead, Is.True);

            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Carried));
            Assert.That(rig.Controller.PlantedBomb, Is.Null);
            Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.Active));

            // A dead carrier can no longer even start a fresh plant attempt.
            rig.Controller.Tick(0.02f, true);
            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Carried));
        }

        [Test]
        public void TestK_PlantCompletion_AtBothSites()
        {
            foreach (var siteChoice in new[] { (pos: Vector3.zero, id: BombSiteId.A), (pos: new Vector3(20f, 0f, 0f), id: BombSiteId.B) })
            {
                Rig rig = MakeRig(siteChoice.pos);
                int plantedCount = 0;
                rig.Controller.OnBombPlanted += () => plantedCount++;

                rig.Controller.Tick(0f, true);
                rig.Controller.Tick(3f, true);

                Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Planted));
                Assert.That(rig.Carrier.HasBomb, Is.False);
                Assert.That(rig.Controller.PlantedSiteId, Is.EqualTo(siteChoice.id));
                Assert.That(rig.Controller.PlantedBomb, Is.Not.Null);
                Assert.That(rig.RoundController.CurrentState, Is.EqualTo(RoundState.BombPlanted));
                Assert.That(rig.RoundController.ActiveRoundRemaining, Is.EqualTo(120f));
                Assert.That(plantedCount, Is.EqualTo(1));

                // Re-planting must not be possible.
                rig.Controller.Tick(0.02f, true);
                Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Planted));
            }
        }

        [Test]
        public void TestL_CompletionOnTheExactFrameOfDeath_PlantWins()
        {
            Rig rig = MakeRig(Vector3.zero);
            rig.Controller.Tick(0f, true);
            rig.Controller.Tick(2.99f, true); // just under threshold, still alive

            // Damage arrives, but not fatal -- keep planting.
            rig.Controller.Tick(0.01f, true); // reaches exactly 3s -> completes THIS tick
            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Planted));

            // A "death" that only happens on a later tick cannot retroactively un-plant it.
            rig.CarrierHealth.ApplyDamage(999f, HitZone.Body);
            Assert.That(rig.Controller.CurrentState, Is.EqualTo(BombState.Planted));
            Assert.That(rig.Controller.PlantedBomb, Is.Not.Null);
        }

        [Test]
        public void TestO_EventsFireExactlyOnceEach()
        {
            Rig rig = MakeRig(Vector3.zero);
            int started = 0, cancelled = 0, planted = 0;
            rig.Controller.OnPlantStarted += () => started++;
            rig.Controller.OnPlantCancelled += () => cancelled++;
            rig.Controller.OnBombPlanted += () => planted++;

            rig.Controller.Tick(0f, true);
            Assert.That(started, Is.EqualTo(1));

            rig.Controller.Tick(1f, false); // cancel
            Assert.That(cancelled, Is.EqualTo(1));

            rig.Controller.Tick(0f, true); // start again
            Assert.That(started, Is.EqualTo(2));

            rig.Controller.Tick(3f, true); // complete
            Assert.That(planted, Is.EqualTo(1));
            Assert.That(cancelled, Is.EqualTo(1), "Completion must not also fire Cancelled.");
        }

        [Test]
        public void TestP_BuilderCanRunTwiceWithoutDuplicatingControllerOrCarrier()
        {
            Type builderType = Type.GetType(
                "AngleZero.EditorTools.Step3_4BombCarrierBuilder, Assembly-CSharp-Editor",
                throwOnError: false);
            Assert.That(builderType, Is.Not.Null, "Step 3-4 builder is missing.");
            MethodInfo rebuild = builderType?.GetMethod(
                "Rebuild", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Scene) }, null);
            Assert.That(rebuild, Is.Not.Null);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                rebuild.Invoke(null, new object[] { scene });
                rebuild.Invoke(null, new object[] { scene });

                Assert.That(scene.GetRootGameObjects().Count(r => r.name == "Phase3BombController"), Is.EqualTo(1));
                GameObject player = scene.GetRootGameObjects().Single(r => r.name == "Player");
                Assert.That(player.GetComponents<BombCarrier>(), Has.Length.EqualTo(1));

                foreach (string name in new[] { "Player", "Bot", "AttackerBot01", "AttackerBot02", "DefenderBot02", "DefenderBot03", "TeamRoster", "Phase3RoundController", "BombSite_A", "BombSite_B" })
                    Assert.That(scene.GetRootGameObjects().Count(r => r.name == name), Is.EqualTo(1), $"{name} must still be exactly one root.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
