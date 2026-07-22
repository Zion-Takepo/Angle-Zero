using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 2 DoD: within effective range vs. beyond it, hit rate (or damage) measurably differs.
    /// Each trial gets a fresh WeaponController/target so the weapon's own cone-expansion-per-shot
    /// (spec §3.3) doesn't confound the within-range vs. beyond-range comparison.
    /// </summary>
    public class WeaponControllerRangeFalloffTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(WeaponController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static WeaponDefinition MakeWeapon()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 10f;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = 5f;
            w.fullMoveConeHalfAngleDegrees = 5f;
            w.effectiveRangeStaticMeters = 10f;
            return w;
        }

        private static int CountHitsAtDistance(float distance, int trials)
        {
            int hits = 0;
            for (int i = 0; i < trials; i++)
            {
                var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
                SetField(weaponController, "weapon", MakeWeapon());

                var targetGo = new GameObject("Target");
                targetGo.transform.position = new Vector3(distance, 0f, 0f);
                var health = targetGo.AddComponent<HealthComponent>();
                var zones = targetGo.AddComponent<CharacterHitZones>();

                weaponController.TryFireAtTarget(health, zones, obstructionMask: 0);
                if (health.CurrentHealth < 100f)
                    hits++;

                Object.DestroyImmediate(weaponController.gameObject);
                Object.DestroyImmediate(targetGo);
            }
            return hits;
        }

        [Test]
        public void HitRate_IsMeasurablyHigher_WithinEffectiveRange_ThanBeyondIt()
        {
            Random.InitState(54321);

            const int trials = 300;
            int hitsWithinRange = CountHitsAtDistance(distance: 8f, trials); // within the 10m effective range
            int hitsBeyondRange = CountHitsAtDistance(distance: 30f, trials); // 2x past the 10m effective range

            Assert.That(hitsWithinRange, Is.GreaterThan(hitsBeyondRange),
                $"Expected a clearly higher hit rate within range. Within: {hitsWithinRange}/{trials}, beyond: {hitsBeyondRange}/{trials}.");
            Assert.That(hitsBeyondRange, Is.LessThan(trials / 2),
                "Beyond 2x effective range, the widened cone should make most shots miss.");
        }
    }
}
