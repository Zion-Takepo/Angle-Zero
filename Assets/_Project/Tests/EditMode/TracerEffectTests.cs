using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix (弾のトレーサー) DoD: "射撃時に弾のトレーサーが画面に表示される". TracerEffect is the
    /// listener side of WeaponController.ShotFired -- these prove it becomes visible on a shot and
    /// disappears again after its display window, without needing to load a scene.
    /// </summary>
    public class TracerEffectTests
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
        public void NoShotYet_TracerNotVisible()
        {
            var go = new GameObject("Weapon");
            go.AddComponent<WeaponController>();
            var tracer = go.AddComponent<TracerEffect>();

            tracer.Tick(0f);

            Assert.IsFalse(tracer.IsTracerVisible);
        }

        [Test]
        public void OnShotFired_TracerBecomesVisible()
        {
            var go = new GameObject("Weapon");
            go.transform.position = Vector3.zero;
            var weapon = go.AddComponent<WeaponController>();
            SetField(weapon, "weapon", MakeWeapon());
            var tracer = go.AddComponent<TracerEffect>();
            tracer.Tick(0f); // establishes the subscription

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(5f, 0f, 0f);
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();

            weapon.TryFireAtTarget(health, zones, obstructionMask: 0);

            Assert.IsTrue(tracer.IsTracerVisible, "A shot should make the tracer visible.");
        }

        [Test]
        public void TracerHides_AfterDisplayDurationElapses()
        {
            var go = new GameObject("Weapon");
            go.transform.position = Vector3.zero;
            var weapon = go.AddComponent<WeaponController>();
            SetField(weapon, "weapon", MakeWeapon());
            var tracer = go.AddComponent<TracerEffect>();
            typeof(TracerEffect).GetField("displaySeconds", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(tracer, 0.08f);
            tracer.Tick(0f);

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(5f, 0f, 0f);
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();

            weapon.TryFireAtTarget(health, zones, obstructionMask: 0);
            Assert.IsTrue(tracer.IsTracerVisible);

            tracer.Tick(0.05f);
            Assert.IsTrue(tracer.IsTracerVisible, "Should still be visible before the display window elapses.");

            tracer.Tick(0.05f); // total 0.10s > 0.08s display window
            Assert.IsFalse(tracer.IsTracerVisible, "Should hide again once the display window elapses.");
        }
    }
}
