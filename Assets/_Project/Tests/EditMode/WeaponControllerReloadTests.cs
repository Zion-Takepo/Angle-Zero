using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Reload system DoD: firing the weapon's magazine dry auto-enters reload, during which no
    /// further shots fire; the weapon becomes usable again (full magazine) once reload time
    /// elapses. magazineSize=0 (the default for any WeaponDefinition that doesn't set it, e.g.
    /// every other test's mock weapons predating this system) disables the whole system --
    /// unlimited ammo, matching pre-reload behavior -- verified here too so the two modes don't
    /// interfere with each other or with the rest of the test suite.
    /// </summary>
    public class WeaponControllerReloadTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(WeaponController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static WeaponDefinition MakeWeapon(int magazineSize, float reloadSeconds, float fireInterval = 0.01f)
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 10f;
            w.fireInterval = fireInterval;
            w.staticConeHalfAngleDegrees = 0f;
            w.fullMoveConeHalfAngleDegrees = 0f;
            w.effectiveRangeStaticMeters = 50f;
            w.magazineSize = magazineSize;
            w.reloadSeconds = reloadSeconds;
            return w;
        }

        private static (WeaponController weapon, HealthComponent target) MakeRig(int magazineSize, float reloadSeconds, float fireInterval = 0.01f)
        {
            var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
            SetField(weaponController, "weapon", MakeWeapon(magazineSize, reloadSeconds, fireInterval));

            var target = new GameObject("Target").AddComponent<HealthComponent>();
            return (weaponController, target);
        }

        [Test]
        public void FiringOutTheMagazine_EntersReload_AndBlocksFurtherShots()
        {
            var (weapon, target) = MakeRig(magazineSize: 3, reloadSeconds: 1f);

            for (int i = 0; i < 3; i++)
            {
                weapon.Tick(1f); // clear cooldown between shots
                bool fired = weapon.TryFireAt(target, HitZone.Body);
                Assert.IsTrue(fired, $"Shot {i + 1} of 3 should fire normally.");
            }

            Assert.IsTrue(weapon.IsReloading, "Emptying the magazine should automatically start a reload.");

            // Clear the (tiny, 0.01s) fire cooldown without also finishing the 1s reload --
            // Tick() advances both, so ticking a full second here would complete the reload
            // itself and mask the very block this test is checking for.
            weapon.Tick(0.02f);
            bool firedWhileReloading = weapon.TryFireAt(target, HitZone.Body);

            Assert.IsFalse(firedWhileReloading, "Should not be able to fire while reloading.");
        }

        [Test]
        public void ReloadCompletes_AfterReloadSeconds_RestoringFullMagazine()
        {
            var (weapon, target) = MakeRig(magazineSize: 2, reloadSeconds: 2f);

            weapon.Tick(1f);
            weapon.TryFireAt(target, HitZone.Body);
            weapon.Tick(1f);
            weapon.TryFireAt(target, HitZone.Body);
            Assert.IsTrue(weapon.IsReloading);

            weapon.Tick(1.9f); // not quite done reloading
            Assert.IsTrue(weapon.IsReloading);

            weapon.Tick(0.2f); // crosses the 2s reload threshold
            Assert.IsFalse(weapon.IsReloading);

            bool firedAfterReload = weapon.TryFireAt(target, HitZone.Body);
            Assert.IsTrue(firedAfterReload, "Should be able to fire again once reload completes.");

            // The freshly reloaded magazine should hold the full 2 rounds again, not just 1.
            weapon.Tick(1f);
            bool secondShotAfterReload = weapon.TryFireAt(target, HitZone.Body);
            Assert.IsTrue(secondShotAfterReload, "Reload should restore the full magazine size, not just one round.");
        }

        [Test]
        public void ZeroMagazineSize_DisablesReloadEntirely_UnlimitedAmmo()
        {
            var (weapon, target) = MakeRig(magazineSize: 0, reloadSeconds: 5f);

            for (int i = 0; i < 50; i++)
            {
                weapon.Tick(1f);
                bool fired = weapon.TryFireAt(target, HitZone.Body);
                Assert.IsTrue(fired, $"Shot {i + 1} should still fire -- magazineSize 0 means the reload system is disabled.");
            }

            Assert.IsFalse(weapon.IsReloading);
        }
    }
}
