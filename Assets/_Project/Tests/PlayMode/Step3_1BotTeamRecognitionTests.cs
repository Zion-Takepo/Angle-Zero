using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-1 DoD (Test F): a Bot must never detect/target/fire on its own team, must
    /// keep detecting the enemy team exactly as before, must not (re-)target an already-dead
    /// Actor, and must keep working correctly after a GameObject rename (proving detection is
    /// TeamId-based, not name/Tag-based).
    /// </summary>
    public class Step3_1BotTeamRecognitionTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(BotAI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static void SetTeamField(TeamMember member, string name, object value) =>
            typeof(TeamMember).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(member, value);

        private static (GameObject botGo, BotAI bot, GameObject targetGo, HealthComponent targetHealth) BuildBotWithTarget(
            TeamId botTeam, TeamId targetTeam)
        {
            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(3f, 0f, 0f);
            var targetHealth = targetGo.AddComponent<HealthComponent>();
            targetGo.AddComponent<CharacterHitZones>();
            var targetMember = targetGo.AddComponent<TeamMember>();
            SetTeamField(targetMember, "teamId", targetTeam);
            SetTeamField(targetMember, "actorId", "target_actor");

            var botGo = new GameObject("Bot");
            botGo.transform.position = Vector3.zero;
            var botMember = botGo.AddComponent<TeamMember>();
            SetTeamField(botMember, "teamId", botTeam);
            SetTeamField(botMember, "actorId", "bot_actor");

            var weapon = botGo.AddComponent<WeaponController>();
            var weaponDef = ScriptableObject.CreateInstance<WeaponDefinition>();
            weaponDef.bodyDamage = 10f;
            weaponDef.fireInterval = 0.01f;
            weaponDef.staticConeHalfAngleDegrees = 3f;
            weaponDef.fullMoveConeHalfAngleDegrees = 18f;
            weaponDef.effectiveRangeStaticMeters = 50f;
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(weapon, weaponDef);

            var bot = botGo.AddComponent<BotAI>();
            SetField(bot, "weapon", weapon);
            SetField(bot, "targetHealth", targetHealth);
            SetField(bot, "targetZones", targetGo.GetComponent<CharacterHitZones>());
            SetField(bot, "obstructionMask", (LayerMask)0);
            SetField(bot, "visionNearRadius", 4f);
            SetField(bot, "visionFarConeHalfAngleDegrees", 50f);
            SetField(bot, "visionFarRange", 15f);
            SetField(bot, "facingDirection", Vector2.right);

            // Disable automatic Update() on both: this rig is driven exclusively by the test's
            // own explicit Tick() calls below. Otherwise the live Play session's own per-frame
            // Update() loop also ticks these components across every yielded frame -- including
            // ones shared with adjacent tests in the same fixture -- which raced with (and
            // sometimes clobbered) the deterministic single-Tick timing these tests depend on.
            bot.enabled = false;
            weapon.enabled = false;

            return (botGo, bot, targetGo, targetHealth);
        }

        [UnityTest]
        public IEnumerator BotNeverEngagesOrFiresOnItsOwnTeam()
        {
            var (botGo, bot, targetGo, targetHealth) = BuildBotWithTarget(TeamId.Defenders, TeamId.Defenders);
            yield return null;

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching), "A Bot must not engage a teammate.");
            Assert.That(targetHealth.CurrentHealth, Is.EqualTo(100f), "A Bot must not damage a teammate.");

            Object.DestroyImmediate(botGo);
            Object.DestroyImmediate(targetGo);
        }

        [UnityTest]
        public IEnumerator BotStillEngagesAndDamagesTheEnemyTeam()
        {
            var (botGo, bot, targetGo, targetHealth) = BuildBotWithTarget(TeamId.Defenders, TeamId.Attackers);
            yield return null;

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Engaging), "A Bot must still engage the enemy team, unaffected.");
            Assert.That(targetHealth.CurrentHealth, Is.LessThan(100f), "A Bot must still be able to damage the enemy team.");

            Object.DestroyImmediate(botGo);
            Object.DestroyImmediate(targetGo);
        }

        [UnityTest]
        public IEnumerator BotDoesNotTargetAnAlreadyDeadEnemy()
        {
            var (botGo, bot, targetGo, targetHealth) = BuildBotWithTarget(TeamId.Defenders, TeamId.Attackers);
            targetHealth.ApplyDamage(999f, HitZone.Body);
            yield return null;

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching), "A Bot must not target an already-dead Actor.");

            Object.DestroyImmediate(botGo);
            Object.DestroyImmediate(targetGo);
        }

        [UnityTest]
        public IEnumerator TeamRecognitionSurvivesGameObjectRename()
        {
            var (botGo, bot, targetGo, targetHealth) = BuildBotWithTarget(TeamId.Defenders, TeamId.Defenders);
            botGo.name = "TotallyDifferentName";
            targetGo.name = "AlsoRenamed";
            yield return null;

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching),
                "Renaming the GameObjects must not change team-based detection.");

            Object.DestroyImmediate(botGo);
            Object.DestroyImmediate(targetGo);
        }
    }
}
