using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Environment;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 6 DoD, end to end: gunfire through WeaponController progressively damages a real
    /// DestructibleWall in the scene's physics world, and the wall's two colliders gate
    /// bullets vs. movement independently as it advances.
    /// </summary>
    public class DestructibleWallIntegrationTests
    {
        private static readonly FieldInfo WeaponField =
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance);

        private static WeaponDefinition MakeArLikeWeapon()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "AR";
            w.bodyDamage = 28f;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = 3f;
            w.fullMoveConeHalfAngleDegrees = 18f;
            w.effectiveRangeStaticMeters = 12f;
            return w;
        }

        [UnityTest]
        public IEnumerator RepeatedGunfire_ProgressesWall_BulletsThenPeoplePassAsExpected()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            int wallBlockingLayer = LayerMask.NameToLayer(PhysicsLayers.WallBlocking);
            Assert.That(wallLayer, Is.Not.EqualTo(-1));
            Assert.That(wallBlockingLayer, Is.Not.EqualTo(-1));
            LayerMask wallMask = 1 << wallLayer;
            LayerMask movementBlockMask = (1 << wallLayer) | (1 << wallBlockingLayer);

            var shooterGo = new GameObject("Shooter");
            shooterGo.transform.position = new Vector3(-3f, 0f, 0f);
            var weaponController = shooterGo.AddComponent<WeaponController>();
            WeaponField.SetValue(weaponController, MakeArLikeWeapon());

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(3f, 0f, 0f);
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();

            var wallGo = new GameObject("Wall");
            var occlusionGo = new GameObject("Occlusion");
            occlusionGo.transform.SetParent(wallGo.transform, false);
            occlusionGo.layer = wallLayer;
            var occlusionCollider = occlusionGo.AddComponent<BoxCollider2D>();
            var blockingGo = new GameObject("Blocking");
            blockingGo.transform.SetParent(wallGo.transform, false);
            blockingGo.layer = wallBlockingLayer;
            var blockingCollider = blockingGo.AddComponent<BoxCollider2D>();

            wallGo.transform.position = Vector3.zero;
            wallGo.transform.localScale = new Vector3(0.3f, 3f, 1f);

            var wall = wallGo.AddComponent<DestructibleWall>();
            typeof(DestructibleWall).GetField("occlusionCollider", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, occlusionCollider);
            typeof(DestructibleWall).GetField("blockingCollider", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, blockingCollider);
            typeof(DestructibleWall).GetField("damageToAdvance", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, 150f);

            yield return null; // let colliders register with the physics world

            // Intact: blocks the shot (wall absorbs damage), target takes none, movement blocked.
            weaponController.TryFireAtZone(health, zones, HitZone.Body, wallMask);
            Assert.That(health.CurrentHealth, Is.EqualTo(100f));
            Assert.IsTrue(Physics2D.OverlapCircle(Vector2.zero, 0.1f, movementBlockMask) != null, "Intact wall should block movement.");

            // 5 more AR shots (6 total * 28 = 168 >= 150) should push it to SmallHole.
            for (int i = 0; i < 5; i++)
            {
                weaponController.Tick(0.02f);
                weaponController.TryFireAtZone(health, zones, HitZone.Body, wallMask);
            }
            yield return null;

            Assert.That(wall.State, Is.EqualTo(WallState.SmallHole));
            Assert.That(health.CurrentHealth, Is.EqualTo(100f), "Target still shouldn't have taken damage; all shots hit the wall.");

            // Small hole: the next shot should now pass through and hit the target...
            weaponController.Tick(0.02f);
            weaponController.TryFireAtZone(health, zones, HitZone.Body, wallMask);
            Assert.That(health.CurrentHealth, Is.EqualTo(72f), "Small hole should let bullets through to the target.");
            // ...but movement should still be blocked.
            Assert.IsTrue(Physics2D.OverlapCircle(Vector2.zero, 0.1f, movementBlockMask) != null, "Small hole should still block movement.");

            // Small hole -> large hole: keep shooting the wall itself (TryFireAtWall), since shots
            // aimed at the target now pass through the gap and no longer touch the wall at all.
            for (int i = 0; i < 6; i++)
            {
                weaponController.Tick(0.02f);
                weaponController.TryFireAtWall(wall);
            }
            yield return null;

            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
            Assert.IsTrue(Physics2D.OverlapCircle(Vector2.zero, 0.1f, movementBlockMask) == null, "Large hole should let people pass.");

            Object.DestroyImmediate(shooterGo);
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(wallGo);
        }
    }
}
