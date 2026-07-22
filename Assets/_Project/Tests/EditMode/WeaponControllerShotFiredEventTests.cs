using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Environment;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix (弾のトレーサー) DoD: a shot must be visible on screen. WeaponController.ShotFired is
    /// the plumbing a tracer listens to -- these tests prove every firing path raises it with a
    /// sensible origin/end pair, independent of whether a listener (TracerEffect) is attached.
    /// </summary>
    public class WeaponControllerShotFiredEventTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(WeaponController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static WeaponDefinition MakeWeapon(float coneHalfAngle, float effectiveRange = 50f)
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 10f;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = coneHalfAngle;
            w.fullMoveConeHalfAngleDegrees = coneHalfAngle;
            w.effectiveRangeStaticMeters = effectiveRange;
            return w;
        }

        [Test]
        public void TryFireAtTarget_GuaranteedHit_RaisesShotFired_FromShooterToTargetZone()
        {
            var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
            weaponController.transform.position = Vector3.zero;
            SetField(weaponController, "weapon", MakeWeapon(coneHalfAngle: 0f));

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(5f, 0f, 0f);
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();

            Vector2? firedOrigin = null;
            Vector2? firedEnd = null;
            weaponController.ShotFired += (origin, end) => { firedOrigin = origin; firedEnd = end; };

            weaponController.TryFireAtTarget(health, zones, obstructionMask: 0);

            Assert.That(firedOrigin, Is.Not.Null, "ShotFired should have been raised.");
            Assert.That(firedOrigin.Value, Is.EqualTo(Vector2.zero));
            Assert.That(firedEnd.Value, Is.EqualTo((Vector2)targetGo.transform.position));
        }

        [Test]
        public void TryFireAtTarget_GuaranteedMiss_StillRaisesShotFired_OutToEffectiveRange()
        {
            var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
            weaponController.transform.position = Vector3.zero;
            SetField(weaponController, "weapon", MakeWeapon(coneHalfAngle: 5f, effectiveRange: 12f));

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(0f, 5f, 0f); // 90 degrees off aim -> guaranteed miss
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();

            Vector2? firedEnd = null;
            weaponController.ShotFired += (origin, end) => { firedEnd = end; };

            bool fired = weaponController.TryFireAtTarget(health, zones, obstructionMask: 0);

            Assert.IsTrue(fired);
            Assert.That(firedEnd, Is.Not.Null, "A miss should still draw a tracer out to the weapon's effective range.");
            Assert.That(firedEnd.Value.magnitude, Is.EqualTo(12f).Within(0.01f));
        }

        [Test]
        public void TryFireAtWall_RaisesShotFired_EndingAtTheWall()
        {
            var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
            weaponController.transform.position = Vector3.zero;
            SetField(weaponController, "weapon", MakeWeapon(coneHalfAngle: 0f));

            var wallGo = new GameObject("Wall");
            wallGo.transform.position = new Vector3(3f, 0f, 0f);
            var occlusion = new GameObject("Occlusion").AddComponent<BoxCollider2D>();
            var blocking = new GameObject("Blocking").AddComponent<BoxCollider2D>();
            var wall = wallGo.AddComponent<DestructibleWall>();
            typeof(DestructibleWall).GetField("occlusionCollider", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, occlusion);
            typeof(DestructibleWall).GetField("blockingCollider", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, blocking);
            typeof(DestructibleWall).GetField("spriteRenderer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, wallGo.AddComponent<SpriteRenderer>());

            Vector2? firedEnd = null;
            weaponController.ShotFired += (origin, end) => { firedEnd = end; };

            weaponController.TryFireAtWall(wall);

            Assert.That(firedEnd, Is.Not.Null);
            Assert.That(firedEnd.Value, Is.EqualTo((Vector2)wallGo.transform.position));
        }

        [Test]
        public void TryFireAtDrone_RaisesShotFired_EndingAtTheDrone()
        {
            var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
            weaponController.transform.position = Vector3.zero;
            SetField(weaponController, "weapon", MakeWeapon(coneHalfAngle: 0f));

            var droneGo = new GameObject("Drone");
            droneGo.transform.position = new Vector3(2f, 1f, 0f);
            var drone = droneGo.AddComponent<Drone>();

            Vector2? firedEnd = null;
            weaponController.ShotFired += (origin, end) => { firedEnd = end; };

            weaponController.TryFireAtDrone(drone);

            Assert.That(firedEnd, Is.Not.Null);
            Assert.That(firedEnd.Value, Is.EqualTo((Vector2)droneGo.transform.position));
        }

        [Test]
        public void NotArmed_DoesNotRaiseShotFired()
        {
            var weaponController = new GameObject("Weapon").AddComponent<WeaponController>();
            SetField(weaponController, "weapon", MakeWeapon(coneHalfAngle: 0f));

            var targetGo = new GameObject("Target");
            var health = targetGo.AddComponent<HealthComponent>();

            bool raised = false;
            weaponController.ShotFired += (origin, end) => raised = true;

            // Fire once to put the weapon on cooldown, then immediately try again.
            weaponController.TryFireAt(health, HitZone.Body);
            raised = false;
            bool secondShotFired = weaponController.TryFireAt(health, HitZone.Body);

            Assert.IsFalse(secondShotFired, "Still on cooldown from the first shot.");
            Assert.IsFalse(raised, "ShotFired must not fire when the weapon didn't actually fire.");
        }
    }
}
