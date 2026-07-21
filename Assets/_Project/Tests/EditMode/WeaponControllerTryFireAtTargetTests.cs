using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// WeaponController.TryFireAtTarget's job is applying damage to whichever zone
    /// ShotResolver resolves -- ShotResolverTests already covers the statistical distribution
    /// itself, so these just prove the plumbing for the two deterministic outcomes (guaranteed
    /// head hit, guaranteed miss).
    /// </summary>
    public class WeaponControllerTryFireAtTargetTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(WeaponController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static WeaponDefinition MakeWeapon(float coneHalfAngle)
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 10f;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = coneHalfAngle;
            w.fullMoveConeHalfAngleDegrees = coneHalfAngle;
            w.effectiveRangeStaticMeters = 50f;
            return w;
        }

        [Test]
        public void GuaranteedCenterHit_AppliesLethalHeadDamage()
        {
            var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
            SetField(weaponController, "weapon", MakeWeapon(coneHalfAngle: 0f));

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(5f, 0f, 0f);
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();

            bool fired = weaponController.TryFireAtTarget(health, zones, obstructionMask: 0);

            Assert.IsTrue(fired);
            Assert.IsTrue(health.IsDead, "A guaranteed dead-center hit should resolve to the head, which is always lethal.");
        }

        [Test]
        public void GuaranteedMiss_DealsNoDamage_ButShotStillFires()
        {
            var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
            SetField(weaponController, "weapon", MakeWeapon(coneHalfAngle: 5f));

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(0f, 5f, 0f); // 90 degrees off aim
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();

            bool fired = weaponController.TryFireAtTarget(health, zones, obstructionMask: 0);

            Assert.IsTrue(fired, "The trigger still fires (consuming cooldown/cone) even on a miss.");
            Assert.That(health.CurrentHealth, Is.EqualTo(100f));
        }
    }
}
