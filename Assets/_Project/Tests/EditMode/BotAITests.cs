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

        /// <summary>Swaps a Bot's dead target reference for a fresh, full-health one at the same
        /// position -- see Bot_SubjectToSameReloadConstraint_StopsFiringWhenMagazineEmpty's own
        /// comment for why this is needed.</summary>
        private static (GameObject targetGo, HealthComponent targetHealth, CharacterHitZones targetZones) ReplaceDeadTarget(
            BotAI bot, Vector3 position)
        {
            var targetGo = new GameObject("Target");
            targetGo.transform.position = position;
            var targetHealth = targetGo.AddComponent<HealthComponent>();
            var targetZones = targetGo.AddComponent<CharacterHitZones>();
            SetField(bot, "targetHealth", targetHealth);
            SetField(bot, "targetZones", targetZones);
            return (targetGo, targetHealth, targetZones);
        }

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

        private static void SetTargetAngle(CharacterHitZones targetZones, float angleDegrees, float distance)
        {
            float rad = angleDegrees * Mathf.Deg2Rad;
            targetZones.transform.position = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * distance;
        }

        /// <summary>
        /// Fix (Bot AIが対象を永久追跡するバグ) DoD: a target whose true angular speed around the
        /// bot outruns the bot's facing turn rate should eventually escape the facing cone --
        /// before the fix, facing snapped to the target's exact bearing every single Engaging
        /// tick, so the far-cone check could only ever be defeated by an unrealistic
        /// single-frame teleport (see LosingSight_ReturnsToSearching above), never by ordinary
        /// continuous movement. Distance is held within the hold-position band (retreat 3m ..
        /// preferred 8m) so the bot doesn't move and the angle math stays simple.
        /// </summary>
        [Test]
        public void GraduallyStrafingTarget_OutrunsTurnRate_EventuallyEscapesTracking_AndFacingFreezes()
        {
            var (bot, _, targetZones) = MakeRig(botFacing: Vector2.right); // facingTurnRateDegreesPerSecond defaults to 90
            const float distance = 5f;
            const float degreesPerTick = 20f; // bot's max turn is 90 deg/s * 0.1s = 9 deg/tick -- can't keep up
            const float deltaTime = 0.1f;

            float targetAngle = 0f;
            SetTargetAngle(targetZones, targetAngle, distance);
            bot.Tick(deltaTime);
            Assert.That(bot.State, Is.EqualTo(BotState.Engaging), "Should engage once aligned with the target.");

            for (int i = 0; i < 4; i++)
            {
                targetAngle += degreesPerTick;
                SetTargetAngle(targetZones, targetAngle, distance);
                bot.Tick(deltaTime);
            }

            Assert.That(bot.State, Is.EqualTo(BotState.Searching),
                "The target's angular speed (20 deg/tick) outruns the bot's turn rate (9 deg/tick): it should eventually escape the facing cone.");

            Vector2 facingWhenLost = bot.FacingDirection;

            // Move the target somewhere completely different and tick again -- a bot that's lost
            // sight shouldn't keep silently tracking it.
            SetTargetAngle(targetZones, 200f, distance);
            bot.Tick(deltaTime);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching));
            Assert.That(bot.FacingDirection.x, Is.EqualTo(facingWhenLost.x).Within(0.0001f),
                "Facing should freeze at its last value once sight is lost, not keep silently tracking.");
            Assert.That(bot.FacingDirection.y, Is.EqualTo(facingWhenLost.y).Within(0.0001f));
        }

        /// <summary>
        /// Reload system DoD: "Bot AIも同じ制約を受ける". The reload system lives entirely in
        /// WeaponController (shared by Player and Bot alike), so this just confirms the Bot's own
        /// firing path (BotAI.Tick -> WeaponController.TryFireAtTarget) actually goes through it
        /// -- not a separate reimplementation.
        /// </summary>
        [Test]
        public void Bot_SubjectToSameReloadConstraint_StopsFiringWhenMagazineEmpty()
        {
            var (bot, targetHealth, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(10f, 0f, 0f);

            var weapon = ((GameObject)bot.gameObject).GetComponent<WeaponController>();
            var weaponDef = MakeWeapon();
            weaponDef.magazineSize = 2;
            weaponDef.reloadSeconds = 5f;
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(weapon, weaponDef);

            // Fire out the 2-round magazine. BotAI.Tick() doesn't itself advance the weapon's own
            // cooldown/reload countdown (that's WeaponController.Update() in real play, per
            // Engaging_FiresAtTheTarget above), so each shot attempt needs its own weapon.Tick().
            for (int i = 0; i < 2; i++)
            {
                // Phase 3 Step 3-1 added a targetAlive check to BotAI.Tick() (a Bot must not keep
                // engaging an already-dead Actor). ShotResolver resolves head-vs-body randomly
                // per shot (spec 3.2/Fix1's ShotResolver, seeded per-test-run by NUnit), and a
                // head hit is always a 999-damage instakill regardless of the weapon's actual
                // bodyDamage -- so the first of these two "regular" shots could occasionally
                // resolve as a head hit and kill the target early. Before Step 3-1 that was
                // harmless (a dead-target shot was still a no-op ApplyDamage but the Bot kept
                // "firing" and consuming ammo either way); now the Bot correctly stops engaging a
                // dead target, so the second shot would never even fire -- starving the magazine
                // count this test depends on for a reason unrelated to what it's actually
                // testing. Recreate a fresh, full-health target if the current one died, so this
                // test deterministically exercises "2 shots empty a 2-round magazine" regardless
                // of ShotResolver's per-run random seed.
                if (targetHealth.IsDead)
                {
                    (_, targetHealth, targetZones) = ReplaceDeadTarget(bot, targetZones.transform.position);
                }

                bot.Tick(0.02f);
                weapon.Tick(1f);
            }

            Assert.IsTrue(weapon.IsReloading, "Bot's weapon should auto-reload once its magazine empties, same as the player's.");

            float healthBeforeReloadAttempt = targetHealth.CurrentHealth;
            bot.Tick(0.02f); // Bot tries to fire again while still reloading

            Assert.That(targetHealth.CurrentHealth, Is.EqualTo(healthBeforeReloadAttempt),
                "Bot should not be able to fire while its weapon is reloading.");
        }

        /// <summary>
        /// Fix (死亡時の見た目上の処理漏れ) DoD: a dead Bot must not keep chasing/turning/firing.
        /// MakeRig doesn't attach a HealthComponent to the bot itself (only to its target), so
        /// this test wires one on directly to exercise BotAI's own IsDead check.
        /// </summary>
        [Test]
        public void DeadBot_StopsActing_NeitherMovingNorFiring()
        {
            var (bot, targetHealth, targetZones) = MakeRig(botFacing: Vector2.right);
            targetZones.transform.position = new Vector3(10f, 0f, 0f); // beyond preferred range -> would approach

            var botHealth = bot.gameObject.AddComponent<HealthComponent>();
            botHealth.ApplyDamage(999f, HitZone.Body);
            Assert.IsTrue(botHealth.IsDead);

            Vector3 positionBefore = bot.transform.position;
            float targetHealthBefore = targetHealth.CurrentHealth;

            bot.Tick(0.1f);

            Assert.That(bot.transform.position, Is.EqualTo(positionBefore), "A dead bot should not move.");
            Assert.That(targetHealth.CurrentHealth, Is.EqualTo(targetHealthBefore), "A dead bot should not fire.");
        }
    }
}
