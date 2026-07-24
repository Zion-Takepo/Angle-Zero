using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.AI;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>Step 11 DoD, wall-occlusion variant: a target within vision range/angle but
    /// hidden behind a wall still shouldn't be detected -- reusing the same Linecast occlusion
    /// as every other sightline in this game (spec §10.2 explicitly says detection reuses ch.5's
    /// vision rules).</summary>
    public class BotAIWallOcclusionTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(BotAI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        [UnityTest]
        public IEnumerator TargetBehindWall_WithinVisionRange_StillNotDetected()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            Assert.That(wallLayer, Is.Not.EqualTo(-1), "Wall layer must exist; run Step4WallsBootstrap first.");
            LayerMask wallMask = 1 << wallLayer;

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(10f, 0f, 0f);
            var targetHealth = targetGo.AddComponent<HealthComponent>();
            var targetZones = targetGo.AddComponent<CharacterHitZones>();

            var wallGo = new GameObject("Wall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = new Vector3(5f, 0f, 0f);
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
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(weapon, weaponDef);

            var bot = botGo.AddComponent<BotAI>();
            SetField(bot, "weapon", weapon);
            SetField(bot, "targetHealth", targetHealth);
            SetField(bot, "targetZones", targetZones);
            SetField(bot, "obstructionMask", wallMask);
            SetField(bot, "visionNearRadius", 4f);
            SetField(bot, "visionFarConeHalfAngleDegrees", 50f);
            SetField(bot, "visionFarRange", 15f);
            SetField(bot, "facingDirection", Vector2.right);

            // Driven exclusively by this test's own explicit Tick() calls below -- otherwise the
            // live Play session's own per-frame Update() loop also ticks this rig across every
            // yielded frame, racing with the deterministic single/paired-Tick timing these tests
            // depend on.
            bot.enabled = false;
            weapon.enabled = false;

            yield return null; // let the wall collider register

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching), "Target is within range/angle but hidden by a wall -- should not be detected.");
            Assert.That(targetHealth.CurrentHealth, Is.EqualTo(100f));

            Object.DestroyImmediate(wallGo);
            yield return null;

            bot.Tick(0.02f);
            Assert.That(bot.State, Is.EqualTo(BotState.Engaging), "With the wall gone, the same target should now be detected.");

            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(botGo);
        }

        /// <summary>
        /// Fix (Bot AIが対象を永久追跡するバグ) DoD's other half: unlike the facing-cone escape
        /// (covered in BotAITests, EditMode), wall occlusion was never actually broken by the old
        /// snap-to-target bug -- Physics2D.Linecast is re-evaluated fresh every tick regardless of
        /// facing. This just confirms an already-Engaging bot correctly drops back to Searching
        /// the moment the target steps behind a wall, not only "never detected in the first
        /// place" (the other test above).
        /// </summary>
        [UnityTest]
        public IEnumerator AlreadyEngaged_TargetStepsBehindWall_LosesTracking()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(10f, 0f, 0f);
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
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(weapon, weaponDef);

            var bot = botGo.AddComponent<BotAI>();
            SetField(bot, "weapon", weapon);
            SetField(bot, "targetHealth", targetHealth);
            SetField(bot, "targetZones", targetZones);
            SetField(bot, "obstructionMask", wallMask);
            SetField(bot, "visionNearRadius", 4f);
            SetField(bot, "visionFarConeHalfAngleDegrees", 50f);
            SetField(bot, "visionFarRange", 15f);
            // Distance (10m) stays within the hold-position band the whole test, so the bot
            // doesn't move -- keeps the wall placement simple.
            SetField(bot, "preferredRange", 12f);
            SetField(bot, "retreatRange", 1f);
            SetField(bot, "facingDirection", Vector2.right);

            bot.enabled = false;
            weapon.enabled = false;

            yield return null;

            bot.Tick(0.02f);
            Assert.That(bot.State, Is.EqualTo(BotState.Engaging), "Should engage with a clear line of sight.");

            var wallGo = new GameObject("Wall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = new Vector3(5f, 0f, 0f); // player has stepped behind cover
            wallGo.transform.localScale = new Vector3(0.3f, 3f, 1f);
            wallGo.AddComponent<BoxCollider2D>();
            yield return null; // let the wall collider register

            bot.Tick(0.02f);

            Assert.That(bot.State, Is.EqualTo(BotState.Searching),
                "An already-engaged bot should lose tracking the instant a wall blocks its line of sight to the target.");

            Object.DestroyImmediate(wallGo);
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(botGo);
        }
    }
}
