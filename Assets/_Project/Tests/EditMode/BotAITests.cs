using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.AI;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 11 DoD: the bot detects the player and attacks; outside detection range, it doesn't
    /// notice. No walls involved here (obstructionMask left at 0, which trivially never blocks
    /// Physics2D.Linecast), so this exercises the state machine/geometry logic without needing
    /// PlayMode -- wall occlusion specifically is covered by a separate PlayMode test.
    /// </summary>
    public class BotAITests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(BotAI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static WeaponDefinition MakeWeapon() =>
            MakeWeaponWithDamage(10f);

        private static WeaponDefinition MakeWeaponWithDamage(float damage)
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = damage;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = 3f;
            w.fullMoveConeHalfAngleDegrees = 18f;
            w.effectiveRangeStaticMeters = 50f;
            return w;
        }

        private static (BotAI bot, HealthComponent targetHealth, CharacterHitZones targetZones) MakeRig(Vector2 botFacing)
        {
            var targetGo = new GameObject("Target");
            var targetHealth = targetGo.AddComponent<HealthComponent>();
            var targetZones = targetGo.AddComponent<CharacterHitZones>();

            var botGo = new GameObject("Bot");
            var weapon = botGo.AddComponent<WeaponController>();
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(weapon, MakeWeapon());

            var bot = botGo.AddComponent<BotAI>();
            SetField(bot, "weapon", weapon);
            SetField(bot, "targetHealth", targetHealth);
            SetField(bot, "targetZones", targetZones);
            SetField(bot, "visionNearRadius", 4f);
            SetField(bot, "visionFarConeHalfAngleDegrees", 50f);
            SetField(bot, "visionFarRange", 15f);
            SetField(bot, "preferredRange", 8f);
            SetField(bot, "retreatRange", 3f);
            SetField(bot, "moveSpeed", 4f);
            SetField(bot, "facingDirection", botFacing);

            return (bot, targetHealth, targetZones);
        }

        [Test]
        public void TargetFarAway_OutsideVisionRange_NeverDetectedOrEngaged()
        {
            var (bot, targetHealth, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(50f, 0f, 0f); // beyond the 15m far range

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching));
            Assert.That(targetHealth.CurrentHealth, Is.EqualTo(100f), "Should never fire on an undetected target.");
        }

        [Test]
        public void TargetOutsideFacingCone_ButBeyondNearCircle_NotDetected()
        {
            var (bot, _, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(0f, 10f, 0f); // 90 deg off facing, beyond near circle

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching), "Outside the facing cone and near circle: should go unnoticed.");
        }

        [Test]
        public void TargetWithinNearCircle_Detected_EvenBehindTheBot()
        {
            var (bot, _, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(-2f, 0f, 0f); // behind the bot, but within the 4m near circle

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Engaging));
        }

        [Test]
        public void TargetWithinFacingCone_Detected()
        {
            var (bot, _, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(10f, 0f, 0f); // straight ahead, within cone+range

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Engaging));
        }

        [Test]
        public void Engaging_FiresAtTheTarget()
        {
            // Since Fix 1, an individual shot can land on either zone or miss entirely (resolved
            // randomly from the cone's spread), so a single Tick() is no longer guaranteed to
            // deal damage. Ticking repeatedly (each respecting the weapon's own cooldown) makes
            // "the bot shoots at all while engaging" a statistical near-certainty instead.
            //
            // BotAI.Tick() doesn't itself advance WeaponController's cooldown -- in real play
            // that happens via WeaponController's own Update(), which Unity calls every frame
            // regardless of BotAI. A test driving Tick() manually has to do that step itself too,
            // or the weapon's cooldown never elapses past the first shot.
            var (bot, targetHealth, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(10f, 0f, 0f);
            var weaponController = ((GameObject)bot.gameObject).GetComponent<WeaponController>();

            for (int i = 0; i < 20 && targetHealth.CurrentHealth >= 100f; i++)
            {
                bot.Tick(0.02f);
                weaponController.Tick(0.02f);
            }

            Assert.That(targetHealth.CurrentHealth, Is.LessThan(100f), "Should shoot and land at least one hit while continuously engaging.");
        }

        [Test]
        public void TargetBeyondPreferredRange_BotApproaches()
        {
            var (bot, _, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(12f, 0f, 0f); // beyond the 8m preferred range

            Vector3 start = bot.transform.position;
            bot.Tick(0.1f);

            Assert.That(bot.transform.position.x, Is.GreaterThan(start.x), "Should approach when farther than its preferred range.");
        }

        [Test]
        public void TargetWithinRetreatRange_BotRetreats()
        {
            var (bot, _, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(1f, 0f, 0f); // inside the 3m retreat range

            Vector3 start = bot.transform.position;
            bot.Tick(0.1f);

            Assert.That(bot.transform.position.x, Is.LessThan(start.x), "Should back away when the target is too close.");
        }

        [Test]
        public void TargetAtPreferredRange_BotHoldsPosition()
        {
            var (bot, _, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(5f, 0f, 0f); // between retreat (3m) and preferred (8m)

            Vector3 start = bot.transform.position;
            bot.Tick(0.1f);

            Assert.That(bot.transform.position, Is.EqualTo(start), "Should hold position in the comfortable combat band.");
        }

        [Test]
        public void LosingSight_ReturnsToSearching()
        {
            var (bot, _, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(10f, 0f, 0f);
            bot.Tick(0.02f);
            Assert.That(bot.State, Is.EqualTo(BotState.Engaging));

            targetZones.transform.position = new Vector3(0f, -10f, 0f); // moves out of both circle and cone
            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching));
        }
    }
}
