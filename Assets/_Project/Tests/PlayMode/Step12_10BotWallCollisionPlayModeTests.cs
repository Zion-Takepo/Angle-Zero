using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>Step 12-10 DoD: the Bot's own movement (approach/retreat) is blocked by walls,
    /// the same way PlayerController's movement already is.</summary>
    public class Step12_10BotWallCollisionPlayModeTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(BotAI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);

        [UnityTest]
        public IEnumerator ApproachingBot_IsStoppedByAWallBlockingCollider_InsteadOfPassingThrough()
        {
            int blockingLayer = LayerMask.NameToLayer(PhysicsLayers.WallBlocking);
            Assert.That(blockingLayer, Is.Not.EqualTo(-1));
            LayerMask blockingMask = 1 << blockingLayer;

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(20f, 0f, 0f); // far beyond preferredRange
            var targetHealth = targetGo.AddComponent<HealthComponent>();
            var targetZones = targetGo.AddComponent<CharacterHitZones>();

            var wallGo = new GameObject("Wall");
            wallGo.layer = blockingLayer;
            wallGo.transform.position = new Vector3(2f, 0f, 0f);
            wallGo.transform.localScale = new Vector3(0.3f, 3f, 1f);
            wallGo.AddComponent<BoxCollider2D>();

            var botGo = new GameObject("Bot");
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
            SetField(bot, "targetZones", targetZones);
            SetField(bot, "visionNearRadius", 4f);
            SetField(bot, "visionFarConeHalfAngleDegrees", 50f);
            SetField(bot, "visionFarRange", 30f);
            SetField(bot, "preferredRange", 8f);
            SetField(bot, "retreatRange", 3f);
            SetField(bot, "moveSpeed", 4f);
            SetField(bot, "facingDirection", Vector2.right);
            SetField(bot, "collisionRadius", 0.15f);
            SetField(bot, "blockingMask", blockingMask);

            // Driven exclusively by this test's own explicit Tick() calls below -- otherwise the
            // live Play session's own per-frame Update() loop also ticks this rig across every
            // yielded frame, racing with (and sometimes double-counting against) the deterministic
            // Tick-count-based movement this test depends on.
            bot.enabled = false;
            weapon.enabled = false;

            yield return null; // let the wall collider register

            for (int i = 0; i < 60; i++)
                bot.Tick(0.05f); // 3s of simulated approach at 4m/s: 12m if ever unblocked

            Assert.That(bot.transform.position.x, Is.LessThan(1.85f),
                "The Bot must stop at the wall (2m position minus its own + the wall's half-width), not pass through it.");
            Assert.That(bot.State, Is.EqualTo(BotState.Engaging), "Should still be engaging; only movement is blocked.");

            Object.DestroyImmediate(wallGo);
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(botGo);
        }

        [UnityTest]
        public IEnumerator ApproachingBot_WithNoWall_MovesFreely()
        {
            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(20f, 0f, 0f);
            var targetHealth = targetGo.AddComponent<HealthComponent>();
            var targetZones = targetGo.AddComponent<CharacterHitZones>();

            var botGo = new GameObject("Bot");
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
            SetField(bot, "targetZones", targetZones);
            SetField(bot, "visionNearRadius", 4f);
            SetField(bot, "visionFarConeHalfAngleDegrees", 50f);
            SetField(bot, "visionFarRange", 30f);
            SetField(bot, "preferredRange", 8f);
            SetField(bot, "retreatRange", 3f);
            SetField(bot, "moveSpeed", 4f);
            SetField(bot, "facingDirection", Vector2.right);
            SetField(bot, "collisionRadius", 0.15f);
            SetField(bot, "blockingMask", (LayerMask)(1 << LayerMask.NameToLayer(PhysicsLayers.WallBlocking)));

            bot.enabled = false;
            weapon.enabled = false;

            yield return null;

            for (int i = 0; i < 60; i++)
                bot.Tick(0.05f);

            Assert.That(bot.transform.position.x, Is.GreaterThan(2f),
                "With no wall present, the Bot should approach unobstructed same as before Step 12-10.");

            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(botGo);
        }
    }
}
