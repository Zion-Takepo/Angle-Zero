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
    /// DestructibleWall in the scene's physics world, and the wall's two collider pairs gate
    /// bullets vs. movement independently as it advances.
    ///
    /// Fix (壁の見た目と当たり判定の不一致) DoD: verified with real Physics2D queries against a
    /// real wall -- a Linecast aimed at the gap actually passes, the same Linecast aimed at the
    /// still-solid remnant at either end is still blocked, and this tracks the wall's own visible
    /// geometry (the segments this test wires up double as the wall's SpriteRenderer, same as the
    /// real prefab), not just an internal fraction number.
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

        private static DestructibleWall MakeWall(int wallLayer, int wallBlockingLayer, Vector3 position, Vector3 scale, float damageToAdvance = 150f)
        {
            var root = new GameObject("Wall");
            root.transform.position = position;
            root.transform.localScale = scale;

            var occlusionA = MakeSegment(root.transform, "OcclusionA", wallLayer, withSprite: true);
            var occlusionB = MakeSegment(root.transform, "OcclusionB", wallLayer, withSprite: true);
            var blockingA = MakeSegment(root.transform, "BlockingA", wallBlockingLayer, withSprite: false);
            var blockingB = MakeSegment(root.transform, "BlockingB", wallBlockingLayer, withSprite: false);

            var wall = root.AddComponent<DestructibleWall>();
            typeof(DestructibleWall).GetField("occlusionColliderA", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, occlusionA);
            typeof(DestructibleWall).GetField("occlusionColliderB", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, occlusionB);
            typeof(DestructibleWall).GetField("blockingColliderA", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, blockingA);
            typeof(DestructibleWall).GetField("blockingColliderB", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, blockingB);
            typeof(DestructibleWall).GetField("damageToAdvance", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, damageToAdvance);
            wall.InitializeGeometry();

            return wall;
        }

        private static BoxCollider2D MakeSegment(Transform parent, string name, int layer, bool withSprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            if (withSprite)
                go.AddComponent<SpriteRenderer>();
            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one; // a SpriteRenderer with no sprite assigned can otherwise auto-fit this to zero
            return collider;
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

            var wall = MakeWall(wallLayer, wallBlockingLayer, Vector3.zero, new Vector3(0.3f, 3f, 1f));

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
            Object.DestroyImmediate(wall.gameObject);
        }

        [UnityTest]
        public IEnumerator VisualGapMatchesLinecastPassage_AtEachStage()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            LayerMask wallMask = 1 << wallLayer;

            // Vertical wall, 3m tall, centered at the origin -- long axis is Y.
            var wall = MakeWall(wallLayer, LayerMask.NameToLayer(PhysicsLayers.WallBlocking), Vector3.zero, new Vector3(0.3f, 3f, 1f));
            yield return null;

            Vector2 from = new Vector2(-5f, 0f);

            // Intact: nowhere along the wall's height should a shot get through.
            AssertBlocked(from, 0f, wallMask, true, "Intact: center should be blocked.");
            AssertBlocked(from, 1.4f, wallMask, true, "Intact: near the top edge should also be blocked.");

            wall.ApplyBreachItem(); // -> SmallHole (gap fraction 0.5 of the 3m height -> +/-0.75m open)
            yield return null;

            AssertBlocked(from, 0f, wallMask, false, "Small hole: the gap at the center should let a shot through.");
            AssertBlocked(from, 1.4f, wallMask, true, "Small hole: the remaining solid corner near the top edge should still block a shot.");

            wall.ApplyBreachItem(); // -> LargeHole (gap fraction 0.85 -> +/-1.275m open)
            yield return null;

            AssertBlocked(from, 1.0f, wallMask, false, "Large hole: the now-larger gap should let a shot through further out than small hole did.");
            AssertBlocked(from, 1.4f, wallMask, true, "Large hole: a sliver of solid wall should still remain right at the very edge.");

            Object.DestroyImmediate(wall.gameObject);
        }

        private static void AssertBlocked(Vector2 from, float toY, LayerMask wallMask, bool expectBlocked, string message)
        {
            Vector2 to = new Vector2(5f, toY);
            RaycastHit2D hit = Physics2D.Linecast(new Vector2(from.x, toY), to, wallMask);
            Assert.That(hit.collider != null, Is.EqualTo(expectBlocked), message);
        }
    }
}
