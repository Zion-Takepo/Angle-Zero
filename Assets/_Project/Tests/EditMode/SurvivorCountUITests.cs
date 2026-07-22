using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using AngleZero.Combat;
using AngleZero.UI;

namespace AngleZero.Tests
{
    /// <summary>§18 HUD DoD: shows how many allies/enemies are still alive.</summary>
    public class SurvivorCountUITests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(SurvivorCountUI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static HealthComponent MakeHealth() => new GameObject("Combatant").AddComponent<HealthComponent>();

        private static (SurvivorCountUI ui, Text text) MakeUi(HealthComponent[] allies, HealthComponent[] enemies)
        {
            var ui = new GameObject("SurvivorCount").AddComponent<SurvivorCountUI>();
            var text = ui.gameObject.AddComponent<Text>();
            SetField(ui, "allies", allies);
            SetField(ui, "enemies", enemies);
            SetField(ui, "countText", text);
            return (ui, text);
        }

        [Test]
        public void AllAlive_ShowsFullCounts()
        {
            var (ui, text) = MakeUi(new[] { MakeHealth() }, new[] { MakeHealth() });

            ui.Tick();

            Assert.That(text.text, Is.EqualTo("味方 1/1　敵 1/1"));
        }

        [Test]
        public void DeadAlly_IsExcludedFromAliveCount_ButNotFromTotal()
        {
            var deadAlly = MakeHealth();
            deadAlly.ApplyDamage(999f, HitZone.Body);

            var (ui, text) = MakeUi(new[] { deadAlly }, new[] { MakeHealth() });

            ui.Tick();

            Assert.That(text.text, Is.EqualTo("味方 0/1　敵 1/1"));
        }

        [Test]
        public void NoText_DoesNotThrow()
        {
            var ui = new GameObject("SurvivorCount").AddComponent<SurvivorCountUI>();
            SetField(ui, "allies", new[] { MakeHealth() });
            SetField(ui, "enemies", new[] { MakeHealth() });

            Assert.DoesNotThrow(() => ui.Tick());
        }
    }
}
