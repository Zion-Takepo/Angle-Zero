using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>Fix 6 DoD: the health bar updates in real time as HealthComponent changes.</summary>
    public class HealthBarUITests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(HealthBarUI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static (HealthBarUI bar, HealthComponent health, Image image) MakeRig()
        {
            var health = new GameObject("Target").AddComponent<HealthComponent>();
            var image = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
            var bar = new GameObject("HealthBar").AddComponent<HealthBarUI>();
            SetField(bar, "health", health);
            SetField(bar, "fillImage", image);
            return (bar, health, image);
        }

        [Test]
        public void FullHealth_FillsCompletely()
        {
            var (bar, _, image) = MakeRig();
            bar.Tick();
            Assert.That(image.fillAmount, Is.EqualTo(1f));
        }

        [Test]
        public void DamageTaken_ReducesFillAmount_ToMatchRemainingHealthFraction()
        {
            var (bar, health, image) = MakeRig();
            health.ApplyDamage(40f, HitZone.Body); // 100 -> 60

            bar.Tick();

            Assert.That(image.fillAmount, Is.EqualTo(0.6f).Within(0.001f));
        }

        [Test]
        public void Death_FillsToZero()
        {
            var (bar, health, image) = MakeRig();
            health.ApplyDamage(999f, HitZone.Head);

            bar.Tick();

            Assert.That(image.fillAmount, Is.EqualTo(0f));
        }

        [Test]
        public void UpdatesAcrossMultipleChanges()
        {
            var (bar, health, image) = MakeRig();

            health.ApplyDamage(30f, HitZone.Body);
            bar.Tick();
            Assert.That(image.fillAmount, Is.EqualTo(0.7f).Within(0.001f));

            health.ApplyDamage(30f, HitZone.Body);
            bar.Tick();
            Assert.That(image.fillAmount, Is.EqualTo(0.4f).Within(0.001f));
        }
    }
}
