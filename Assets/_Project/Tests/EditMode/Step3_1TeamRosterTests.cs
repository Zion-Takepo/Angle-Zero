using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-1 DoD: TeamId/TeamMember/TeamRoster's core bookkeeping -- registration,
    /// uniqueness, death tracking, and elimination -- verified as pure logic, without needing the
    /// real scene (see Step3_1SceneIntegrationTests for the scene-level checks).
    /// </summary>
    public class Step3_1TeamRosterTests
    {
        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"Missing field {target.GetType().Name}.{name}");
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(method, Is.Not.Null, $"Missing method {target.GetType().Name}.{methodName}");
            method.Invoke(target, args);
        }

        private static TeamMember CreateMember(string actorId, TeamId team, TeamRoster roster, bool withHealth = true)
        {
            var go = new GameObject(actorId);
            if (withHealth)
                go.AddComponent<HealthComponent>();
            var member = go.AddComponent<TeamMember>();
            SetField(member, "actorId", actorId);
            SetField(member, "teamId", team);
            SetField(member, "roster", roster);
            return member;
        }

        private static void Destroy(params Component[] components)
        {
            foreach (Component c in components)
                if (c != null)
                    UnityEngine.Object.DestroyImmediate(c.gameObject);
        }

        [Test]
        public void TestA_TeamIdAndTeamMember()
        {
            var values = (TeamId[])Enum.GetValues(typeof(TeamId));
            Assert.That(values, Is.EquivalentTo(new[] { TeamId.Attackers, TeamId.Defenders, TeamId.Neutral }),
                "TeamId must define exactly Attackers/Defenders/Neutral.");

            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();
            var attacker = CreateMember("attacker_player", TeamId.Attackers, roster);
            var defender = CreateMember("defender_bot_01", TeamId.Defenders, roster);
            var neutral = CreateMember("neutral_prop", TeamId.Neutral, roster);

            Assert.That(attacker.TeamId, Is.EqualTo(TeamId.Attackers));
            Assert.That(defender.TeamId, Is.EqualTo(TeamId.Defenders));
            Assert.That(attacker.ActorId, Is.EqualTo("attacker_player"));
            Assert.That(defender.ActorId, Is.EqualTo("defender_bot_01"));

            // GameObject name changes must not affect the formal TeamId/ActorId.
            attacker.gameObject.name = "RenamedSomethingElse";
            Assert.That(attacker.TeamId, Is.EqualTo(TeamId.Attackers));
            Assert.That(attacker.ActorId, Is.EqualTo("attacker_player"));

            // Neutral is never accepted into either roster.
            Assert.That(roster.Register(neutral), Is.EqualTo(TeamRegistrationResult.Rejected));
            Assert.That(roster.Register(attacker), Is.EqualTo(TeamRegistrationResult.Registered));
            Assert.That(roster.Register(defender), Is.EqualTo(TeamRegistrationResult.Registered));
            Assert.That(roster.TotalCount(TeamId.Neutral), Is.EqualTo(0));

            Destroy(rosterGo.transform, attacker, defender, neutral);
        }

        [Test]
        public void TestB_RosterRegistration()
        {
            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();
            var attacker = CreateMember("attacker_player", TeamId.Attackers, roster);
            var defender = CreateMember("defender_bot_01", TeamId.Defenders, roster);

            Assert.That(roster.Register(attacker), Is.EqualTo(TeamRegistrationResult.Registered));
            Assert.That(roster.Register(defender), Is.EqualTo(TeamRegistrationResult.Registered));

            // Same instance registered twice must not double-count.
            Assert.That(roster.Register(attacker), Is.EqualTo(TeamRegistrationResult.AlreadyRegistered));

            // A different instance reusing the same ActorId must be detected, not silently
            // overwritten.
            var duplicateId = CreateMember("attacker_player", TeamId.Attackers, roster);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("already registered"));
            Assert.That(roster.Register(duplicateId), Is.EqualTo(TeamRegistrationResult.DuplicateActorId));

            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(1));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(1));
            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(1));
            Assert.That(roster.AliveCount(TeamId.Defenders), Is.EqualTo(1));

            Assert.That(roster.Unregister(attacker), Is.True);
            Assert.That(roster.TotalCount(TeamId.Attackers), Is.EqualTo(0));
            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(0));
            Assert.That(roster.TotalCount(TeamId.Defenders), Is.EqualTo(1), "Unregistering one Actor must not affect the other team.");

            // Re-registering the same ActorId after a clean unregister must succeed.
            Assert.That(roster.Register(duplicateId), Is.EqualTo(TeamRegistrationResult.Registered));

            Destroy(rosterGo.transform, attacker, defender, duplicateId);
        }

        [Test]
        public void TestC_DeathTracking()
        {
            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();
            var alpha = CreateMember("attacker_bot_01", TeamId.Attackers, roster);
            var bravo = CreateMember("attacker_bot_02", TeamId.Attackers, roster);
            roster.Register(alpha);
            roster.Register(bravo);

            alpha.Health.ApplyDamage(999f, HitZone.Body);

            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(1));
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(1));
            Assert.That(roster.Casualties, Has.Member(alpha));

            // A second real death notification for the same Actor (e.g. extra damage after
            // death) must not double the tally. HealthComponent itself already refuses to
            // re-invoke Died once IsDead, so drive the Roster's own guard directly.
            InvokePrivate(roster, "HandleMemberDied", alpha);
            InvokePrivate(roster, "HandleMemberDied", alpha);
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(1),
                "A duplicate death notification for the same Actor must not be double-counted.");

            // Additional damage after death must not change the Roster's tally either.
            alpha.Health.ApplyDamage(999f, HitZone.Body);
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(1));
            Assert.That(roster.AliveCount(TeamId.Attackers), Is.EqualTo(1));

            // Registering an already-dead Actor must reflect its death immediately.
            var charlie = CreateMember("attacker_bot_03", TeamId.Attackers, roster);
            charlie.Health.ApplyDamage(999f, HitZone.Body);
            Assert.That(roster.Register(charlie), Is.EqualTo(TeamRegistrationResult.Registered));
            Assert.That(roster.DeadCount(TeamId.Attackers), Is.EqualTo(2));
            Assert.That(roster.Casualties, Has.Member(charlie));

            Destroy(rosterGo.transform, alpha, bravo, charlie);
        }

        [Test]
        public void TestD_EliminationEvent()
        {
            var rosterGo = new GameObject("Roster");
            var roster = rosterGo.AddComponent<TeamRoster>();
            var alpha = CreateMember("defender_bot_01", TeamId.Defenders, roster);
            var bravo = CreateMember("defender_bot_02", TeamId.Defenders, roster);
            var neutralProp = CreateMember("some_prop", TeamId.Neutral, roster);
            roster.Register(alpha);
            roster.Register(bravo);

            int eliminatedCount = 0;
            TeamId? eliminatedTeam = null;
            roster.TeamEliminated += team =>
            {
                eliminatedCount++;
                eliminatedTeam = team;
            };

            alpha.Health.ApplyDamage(999f, HitZone.Body);
            Assert.That(roster.IsTeamEliminated(TeamId.Defenders), Is.False,
                "One survivor remaining must not count as eliminated.");
            Assert.That(eliminatedCount, Is.EqualTo(0));

            bravo.Health.ApplyDamage(999f, HitZone.Body);
            Assert.That(roster.IsTeamEliminated(TeamId.Defenders), Is.True);
            Assert.That(eliminatedCount, Is.EqualTo(1));
            Assert.That(eliminatedTeam, Is.EqualTo(TeamId.Defenders));

            // The event must fire exactly once even if death bookkeeping is re-evaluated.
            InvokePrivate(roster, "HandleMemberDied", bravo);
            Assert.That(eliminatedCount, Is.EqualTo(1), "TeamEliminated must fire exactly once per team.");

            // A team with no registered members at all is not "eliminated".
            Assert.That(roster.IsTeamEliminated(TeamId.Attackers), Is.False);

            // Neutral was never registered, and its death (never applied here) must not be able
            // to influence elimination for either real team.
            Assert.That(roster.TotalCount(TeamId.Neutral), Is.EqualTo(0));

            Destroy(rosterGo.transform, alpha, bravo, neutralProp);
        }
    }
}
