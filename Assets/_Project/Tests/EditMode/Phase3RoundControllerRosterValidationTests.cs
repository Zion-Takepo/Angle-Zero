using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Core Gameplay Rework 1-1, Fix B: "Phase3RoundController: TeamRoster does not report the
    /// formal 3v3 roster" was firing on a real, formally-3v3 scene because Phase3RoundController's
    /// own Start() (InitializeRound()) is not guaranteed by Unity to run after all six
    /// TeamMember.Start() registration calls in the same frame -- a transient ordering race, not a
    /// real shortfall. These tests simulate that exact race directly (constructing the objects and
    /// driving InitializeRound()/Tick() in a chosen order, the same way Step3_1TeamRosterTests
    /// exercises TeamRoster without a real scene) to prove: (1) the race no longer produces a
    /// false-positive warning, and (2) a genuine, persistent shortfall is still caught once Tick()
    /// actually runs.
    /// </summary>
    public class Phase3RoundControllerRosterValidationTests
    {
        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"Missing field {target.GetType().Name}.{name}");
            field.SetValue(target, value);
        }

        private static TeamMember CreateMember(string actorId, TeamId team)
        {
            var go = new GameObject(actorId);
            go.AddComponent<HealthComponent>();
            var member = go.AddComponent<TeamMember>();
            SetField(member, "actorId", actorId);
            SetField(member, "teamId", team);
            return member;
        }

        private static Phase3RoundController MakeController(TeamRoster roster)
        {
            var go = new GameObject("Controller");
            var controller = go.AddComponent<Phase3RoundController>();
            SetField(controller, "teamRoster", roster);
            return controller;
        }

        private static List<string> CaptureWarnings(System.Action act)
        {
            var warnings = new List<string>();
            void Handler(string condition, string trace, LogType type)
            {
                if (type == LogType.Warning)
                    warnings.Add(condition);
            }
            Application.logMessageReceived += Handler;
            try
            {
                act();
            }
            finally
            {
                Application.logMessageReceived -= Handler;
            }
            return warnings;
        }

        [Test]
        public void TestA_InitializeRoundAlone_NeverWarns_EvenWithAnEmptyRoster()
        {
            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();
            var controller = MakeController(roster);

            // Simulates the exact real-scene race: this controller's own Start() runs before any
            // of the six TeamMember.Start() registration calls have executed yet.
            List<string> warnings = CaptureWarnings(() => controller.InitializeRound());

            Assert.That(warnings, Is.Empty,
                "InitializeRound() (Start()) must never validate the roster itself -- that would " +
                "still race TeamMember.Start() the same way the original bug did.");
        }

        [Test]
        public void TestB_FirstTickAfterFullRegistration_ReportsNoWarning_FormalSceneShape()
        {
            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();
            var controller = MakeController(roster);

            // All six TeamMember.Start() calls completing before this controller's first Tick() --
            // the guaranteed ordering (every Start() before any Update() in the same frame) that
            // the fix now relies on instead of Start()-to-Start() ordering.
            roster.Register(CreateMember("attacker_player", TeamId.Attackers));
            roster.Register(CreateMember("attacker_bot_01", TeamId.Attackers));
            roster.Register(CreateMember("attacker_bot_02", TeamId.Attackers));
            roster.Register(CreateMember("defender_bot_01", TeamId.Defenders));
            roster.Register(CreateMember("defender_bot_02", TeamId.Defenders));
            roster.Register(CreateMember("defender_bot_03", TeamId.Defenders));

            controller.InitializeRound();
            List<string> warnings = CaptureWarnings(() => controller.Tick(0f));

            Assert.That(warnings, Is.Empty, "A genuinely-complete 3v3 roster must never warn.");
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(3));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(3));
        }

        [Test]
        public void TestC_GenuineShortfall_IsStillDetectedOnFirstTick()
        {
            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();
            var controller = MakeController(roster);

            // Only 2 Attackers ever register -- a real, persistent shortfall (e.g. a broken test
            // rig or an incomplete bootstrap), not a timing artifact.
            roster.Register(CreateMember("attacker_player", TeamId.Attackers));
            roster.Register(CreateMember("attacker_bot_01", TeamId.Attackers));
            roster.Register(CreateMember("defender_bot_01", TeamId.Defenders));
            roster.Register(CreateMember("defender_bot_02", TeamId.Defenders));
            roster.Register(CreateMember("defender_bot_03", TeamId.Defenders));

            controller.InitializeRound();
            List<string> warnings = CaptureWarnings(() => controller.Tick(0f));

            Assert.That(warnings, Has.Some.Contains("does not report the formal 3v3 roster"),
                "A real, persistent shortfall must still be reported once Tick() runs -- this fix " +
                "only removes the false positive, not real detection.");
        }

        [Test]
        public void TestD_NoTeamRosterWired_IsReportedOnFirstTick_NotAtInitializeRound()
        {
            var controllerGo = new GameObject("Controller");
            var controller = controllerGo.AddComponent<Phase3RoundController>();

            List<string> atInit = CaptureWarnings(() => controller.InitializeRound());
            Assert.That(atInit, Is.Empty);

            List<string> atTick = CaptureWarnings(() => controller.Tick(0f));
            Assert.That(atTick, Has.Some.Contains("no TeamRoster reference wired"));
        }

        [Test]
        public void TestE_ValidationRunsExactlyOnce_NotEveryTick()
        {
            var controllerGo = new GameObject("Controller");
            var controller = controllerGo.AddComponent<Phase3RoundController>();
            controller.InitializeRound();

            List<string> warnings = CaptureWarnings(() =>
            {
                controller.Tick(0f);
                controller.Tick(0f);
                controller.Tick(0f);
            });

            Assert.That(warnings.FindAll(w => w.Contains("no TeamRoster reference wired")), Has.Count.EqualTo(1),
                "Roster validation must run exactly once (first Tick()), not spam a warning every frame.");
        }
    }
}
