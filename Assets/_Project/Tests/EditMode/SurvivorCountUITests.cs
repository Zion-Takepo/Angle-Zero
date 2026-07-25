using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.Team;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>Phase 3 Step 3-7 DoD: the right-side survivor count reads directly from
    /// TeamRoster.AliveCount, in "X vs Y" form, never a fixed value or Scene object count.</summary>
    public class SurvivorCountUITests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(SurvivorCountUI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static void SetTeamField(TeamMember member, string name, object value) =>
            typeof(TeamMember).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(member, value);

        private static TeamMember MakeMember(TeamRoster roster, string actorId, TeamId teamId)
        {
            var go = new GameObject(actorId);
            go.AddComponent<HealthComponent>();
            var member = go.AddComponent<TeamMember>();
            SetTeamField(member, "actorId", actorId);
            SetTeamField(member, "teamId", teamId);
            roster.Register(member);
            return member;
        }

        private static (SurvivorCountUI ui, Text text, TeamRoster roster) MakeUi()
        {
            var roster = new GameObject("Roster").AddComponent<TeamRoster>();
            var ui = new GameObject("SurvivorCount").AddComponent<SurvivorCountUI>();
            var text = ui.gameObject.AddComponent<Text>();
            SetField(ui, "roster", roster);
            SetField(ui, "countText", text);
            return (ui, text, roster);
        }

        [Test]
        public void InitialThreeVsThree_ShowsFormalFormat()
        {
            var (ui, text, roster) = MakeUi();
            MakeMember(roster, "attacker_player", TeamId.Attackers);
            MakeMember(roster, "attacker_bot_01", TeamId.Attackers);
            MakeMember(roster, "attacker_bot_02", TeamId.Attackers);
            MakeMember(roster, "defender_bot_01", TeamId.Defenders);
            MakeMember(roster, "defender_bot_02", TeamId.Defenders);
            MakeMember(roster, "defender_bot_03", TeamId.Defenders);

            ui.Tick();

            Assert.That(text.text, Is.EqualTo("3 vs 3"));
        }

        [Test]
        public void DeadMembers_AreExcludedFromAliveCount_OnBothSides()
        {
            var (ui, text, roster) = MakeUi();
            TeamMember player = MakeMember(roster, "attacker_player", TeamId.Attackers);
            MakeMember(roster, "attacker_bot_01", TeamId.Attackers);
            MakeMember(roster, "attacker_bot_02", TeamId.Attackers);
            TeamMember defender01 = MakeMember(roster, "defender_bot_01", TeamId.Defenders);
            MakeMember(roster, "defender_bot_02", TeamId.Defenders);
            MakeMember(roster, "defender_bot_03", TeamId.Defenders);

            player.Health.ApplyDamage(999f, HitZone.Body);
            ui.Tick();
            Assert.That(text.text, Is.EqualTo("2 vs 3"));

            defender01.Health.ApplyDamage(999f, HitZone.Body);
            ui.Tick();
            Assert.That(text.text, Is.EqualTo("2 vs 2"));
        }

        [Test]
        public void FullyEliminatedSide_ShowsZero_NotFixedValue()
        {
            var (ui, text, roster) = MakeUi();
            TeamMember attacker = MakeMember(roster, "attacker_player", TeamId.Attackers);
            MakeMember(roster, "defender_bot_01", TeamId.Defenders);

            attacker.Health.ApplyDamage(999f, HitZone.Body);
            ui.Tick();

            Assert.That(text.text, Is.EqualTo("0 vs 1"));
        }

        [Test]
        public void NoRosterOrText_DoesNotThrow()
        {
            var ui = new GameObject("SurvivorCount").AddComponent<SurvivorCountUI>();
            Assert.DoesNotThrow(() => ui.Tick());
        }
    }
}
