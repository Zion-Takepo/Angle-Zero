using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>Fix 6 DoD: the cone gauge updates in real time as the weapon's accuracy cone
    /// expands and recovers.</summary>
    public class ConeGaugeUITests
    {
        private static void SetField<T>(T target, string name, object value) =>
            typeof(T).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static (ConeGaugeUI gauge, WeaponController weapon, Image image) MakeRig()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 10f;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = 3f;
            w.fullMoveConeHalfAngleDegrees = 18f;
            w.effectiveRangeStaticMeters = 12f;

            var weapon = new GameObject("Weapon").AddComponent<WeaponController>();
            SetField(weapon, "weapon", w);

            var image = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
            var gauge = new GameObject("ConeGauge").AddComponent<ConeGaugeUI>();
            SetField(gauge, "weapon", weapon);
            SetField(gauge, "fillImage", image);

            return (gauge, weapon, image);
        }

        [Test]
        public void AtRest_ShowsStaticConeAsFractionOfMax()
        {
            var (gauge, _, image) = MakeRig();
            gauge.Tick();

            // static 3 / full-move 18 = 1/6
            Assert.That(image.fillAmount, Is.EqualTo(3f / 18f).Within(0.001f));
        }

        [Test]
        public void ConeWideningFromFire_IncreasesFillAmount()
        {
            var (gauge, weapon, image) = MakeRig();
            gauge.Tick();
            float before = image.fillAmount;

            var target = new GameObject("Target").AddComponent<HealthComponent>();
            weapon.TryFireAt(target, HitZone.Body); // registers a shot, widening the cone
            gauge.Tick();

            Assert.That(image.fillAmount, Is.GreaterThan(before));
        }

        [Test]
        public void FillAmount_NeverExceedsOne_EvenAtMaxCone()
        {
            var (gauge, weapon, image) = MakeRig();

            for (int i = 0; i < 20; i++)
            {
                var target = new GameObject("Target").AddComponent<HealthComponent>();
                weapon.Tick(1f); // clear cooldown
                weapon.TryFireAt(target, HitZone.Body);
            }
            gauge.Tick();

            Assert.That(image.fillAmount, Is.LessThanOrEqualTo(1f));
        }
    }
}
