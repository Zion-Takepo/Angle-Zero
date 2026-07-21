using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 3 DoD: each of the 3 weapons reproduces its exact head-instant-kill and
    /// body-shot-count-kill behavior from spec §3.3's table.
    /// </summary>
    public class WeaponTtkTests
    {
        private static readonly FieldInfo WeaponField =
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance);

        private static WeaponDefinition MakeWeapon(string name, float bodyDamage, float fireInterval, float staticCone, float fullMoveCone, float range)
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = name;
            w.bodyDamage = bodyDamage;
            w.fireInterval = fireInterval;
            w.staticConeHalfAngleDegrees = staticCone;
            w.fullMoveConeHalfAngleDegrees = fullMoveCone;
            w.effectiveRangeStaticMeters = range;
            return w;
        }

        private static WeaponController MakeController(WeaponDefinition weapon)
        {
            var go = new GameObject("Weapon");
            var controller = go.AddComponent<WeaponController>();
            WeaponField.SetValue(controller, weapon);
            return controller;
        }

        private static HealthComponent MakeTarget()
        {
            var go = new GameObject("Target");
            return go.AddComponent<HealthComponent>();
        }

        private static void FireBodyShotsAndAssertKillOnNth(WeaponDefinition weapon, int expectedKillShot)
        {
            var target = MakeTarget();
            var controller = MakeController(weapon);

            for (int shot = 1; shot <= expectedKillShot; shot++)
            {
                bool fired = controller.TryFireAt(target, HitZone.Body);
                Assert.IsTrue(fired, $"{weapon.weaponName}: shot {shot} should not be blocked by cooldown.");

                if (shot < expectedKillShot)
                    Assert.IsFalse(target.IsDead, $"{weapon.weaponName}: target should survive shot {shot}.");

                controller.Tick(weapon.fireInterval); // let cooldown fully elapse before next shot
            }

            Assert.IsTrue(target.IsDead, $"{weapon.weaponName}: target should be dead after shot {expectedKillShot}.");

            Object.DestroyImmediate(target.gameObject);
            Object.DestroyImmediate(controller.gameObject);
        }

        [Test]
        public void AR_KillsBodyOnFourthShot()
        {
            var ar = MakeWeapon("AR", bodyDamage: 28f, fireInterval: 0.1f, staticCone: 3f, fullMoveCone: 18f, range: 12f);
            FireBodyShotsAndAssertKillOnNth(ar, expectedKillShot: 4);
        }

        [Test]
        public void Shotgun_KillsBodyOnSecondShot()
        {
            var shotgun = MakeWeapon("Shotgun", bodyDamage: 55f, fireInterval: 1.2f, staticCone: 8f, fullMoveCone: 25f, range: 5f);
            FireBodyShotsAndAssertKillOnNth(shotgun, expectedKillShot: 2);
        }

        [Test]
        public void Sniper_KillsBodyOnSecondShot()
        {
            var sniper = MakeWeapon("Sniper", bodyDamage: 60f, fireInterval: 1.5f, staticCone: 1f, fullMoveCone: 12f, range: 20f);
            FireBodyShotsAndAssertKillOnNth(sniper, expectedKillShot: 2);
        }

        [TestCase("AR", 28f, 0.1f, 3f, 18f, 12f)]
        [TestCase("Shotgun", 55f, 1.2f, 8f, 25f, 5f)]
        [TestCase("Sniper", 60f, 1.5f, 1f, 12f, 20f)]
        public void AnyWeapon_HeadShotIsInstantKill_RegardlessOfDamageValue(
            string name, float bodyDamage, float fireInterval, float staticCone, float fullMoveCone, float range)
        {
            var weapon = MakeWeapon(name, bodyDamage, fireInterval, staticCone, fullMoveCone, range);
            var target = MakeTarget();
            var controller = MakeController(weapon);

            bool fired = controller.TryFireAt(target, HitZone.Head);

            Assert.IsTrue(fired);
            Assert.IsTrue(target.IsDead, $"{name}: a single head shot must always be lethal.");

            Object.DestroyImmediate(target.gameObject);
            Object.DestroyImmediate(controller.gameObject);
        }
    }
}
