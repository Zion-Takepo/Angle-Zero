using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 4 DoD: a target directly behind a wall cannot be hit by a shot through that wall.
    /// </summary>
    public class WallOcclusionTests
    {
        private static readonly FieldInfo WeaponField =
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance);

        private static WeaponDefinition MakeWeapon()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 40f;
            w.fireInterval = 0.1f;
            w.staticConeHalfAngleDegrees = 3f;
            w.fullMoveConeHalfAngleDegrees = 18f;
            w.effectiveRangeStaticMeters = 12f;
            return w;
        }

        [UnityTest]
        public IEnumerator ShotBlockedByWall_DealsNoDamage_ButSameShotLandsOnceWallIsGone()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            Assert.That(wallLayer, Is.Not.EqualTo(-1), "Wall layer must exist; run Step4WallsBootstrap first.");
            LayerMask wallMask = 1 << wallLayer;

            var shooterGo = new GameObject("Shooter");
            shooterGo.transform.position = new Vector3(-3f, 0f, 0f);
            var weaponController = shooterGo.AddComponent<WeaponController>();
            WeaponField.SetValue(weaponController, MakeWeapon());

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(3f, 0f, 0f);
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();

            var wallGo = new GameObject("BlockingWall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = Vector3.zero;
            wallGo.transform.localScale = new Vector3(0.3f, 3f, 1f);
            wallGo.AddComponent<BoxCollider2D>();

            yield return null; // let the collider register with the physics world

            bool fired = weaponController.TryFireAtZone(health, zones, HitZone.Body, wallMask);
            Assert.IsTrue(fired, "The shot itself should still fire (consume cooldown) even when blocked.");
            Assert.That(health.CurrentHealth, Is.EqualTo(100f), "A target directly behind a wall must take no damage.");
            Assert.IsFalse(health.IsDead);

            Object.DestroyImmediate(wallGo);
            yield return null; // let the collider deregister

            weaponController.Tick(0.1f); // let cooldown elapse
            fired = weaponController.TryFireAtZone(health, zones, HitZone.Body, wallMask);
            Assert.IsTrue(fired);
            Assert.That(health.CurrentHealth, Is.EqualTo(60f), "With the wall gone, the same shot should land normally.");

            Object.DestroyImmediate(shooterGo);
            Object.DestroyImmediate(targetGo);
        }
    }
}
