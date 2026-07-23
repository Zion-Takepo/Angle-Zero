using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix (死亡時の見た目上の処理漏れ) DoD: a character at 0 HP must not keep firing.
    /// WeaponController now checks its own sibling HealthComponent (if any) before firing.
    /// </summary>
    public class WeaponControllerDeathGateTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(WeaponController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static WeaponDefinition MakeWeapon()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 10f;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = 0f;
            w.fullMoveConeHalfAngleDegrees = 0f;
            w.effectiveRangeStaticMeters = 50f;
            return w;
        }

        [Test]
        public void DeadShooter_CannotFire()
        {
            var shooterGo = new GameObject("Shooter");
            var shooterHealth = shooterGo.AddComponent<HealthComponent>();
            var weapon = shooterGo.AddComponent<WeaponController>();
            SetField(weapon, "weapon", MakeWeapon());

            var target = new GameObject("Target").AddComponent<HealthComponent>();

            shooterHealth.ApplyDamage(999f, HitZone.Body); // kill the shooter itself
            Assert.IsTrue(shooterHealth.IsDead);

            bool fired = weapon.TryFireAt(target, HitZone.Body);

            Assert.IsFalse(fired, "A dead shooter should not be able to fire.");
        }

        [Test]
        public void LivingShooter_WithSiblingHealth_StillFiresNormally()
        {
            var shooterGo = new GameObject("Shooter");
            shooterGo.AddComponent<HealthComponent>(); // alive, full health
            var weapon = shooterGo.AddComponent<WeaponController>();
            SetField(weapon, "weapon", MakeWeapon());

            var target = new GameObject("Target").AddComponent<HealthComponent>();

            bool fired = weapon.TryFireAt(target, HitZone.Body);

            Assert.IsTrue(fired, "A living shooter with a sibling HealthComponent should fire normally.");
        }

        [Test]
        public void ShooterWithNoHealthComponent_StillFiresNormally()
        {
            // No HealthComponent at all on the shooter (e.g. every other pre-existing test rig)
            // -- should be unaffected by this fix.
            var weapon = new GameObject("Shooter").AddComponent<WeaponController>();
            SetField(weapon, "weapon", MakeWeapon());

            var target = new GameObject("Target").AddComponent<HealthComponent>();

            bool fired = weapon.TryFireAt(target, HitZone.Body);

            Assert.IsTrue(fired);
        }
    }
}
