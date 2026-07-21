using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Environment;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 6 DoD: repeated gunfire progresses a wall Intact -> SmallHole -> LargeHole,
    /// irreversibly, and a breach item forces the next stage regardless of accumulated damage.
    /// </summary>
    public class DestructibleWallTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(DestructibleWall).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static (DestructibleWall wall, Collider2D occlusion, Collider2D blocking) MakeWall(float damageToAdvance = 150f)
        {
            var occlusion = new GameObject("Occlusion").AddComponent<BoxCollider2D>();
            var blocking = new GameObject("Blocking").AddComponent<BoxCollider2D>();
            var root = new GameObject("Wall");
            var sr = root.AddComponent<SpriteRenderer>();
            var wall = root.AddComponent<DestructibleWall>();

            SetField(wall, "damageToAdvance", damageToAdvance);
            SetField(wall, "occlusionCollider", occlusion);
            SetField(wall, "blockingCollider", blocking);
            SetField(wall, "spriteRenderer", sr);

            return (wall, occlusion, blocking);
        }

        [Test]
        public void StartsIntact_BothCollidersEnabled()
        {
            var (wall, occlusion, blocking) = MakeWall();
            Assert.That(wall.State, Is.EqualTo(WallState.Intact));
            Assert.IsTrue(occlusion.enabled);
            Assert.IsTrue(blocking.enabled);
        }

        [Test]
        public void GunfireBelowThreshold_DoesNotAdvance()
        {
            var (wall, _, _) = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(149f);
            Assert.That(wall.State, Is.EqualTo(WallState.Intact));
        }

        [Test]
        public void GunfireReachingThreshold_AdvancesToSmallHole_BulletsPassButMovementStillBlocked()
        {
            var (wall, occlusion, blocking) = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(28f); // 6 AR shots = 168, matching spec's own worked example
            wall.ApplyGunfireDamage(28f);
            wall.ApplyGunfireDamage(28f);
            wall.ApplyGunfireDamage(28f);
            wall.ApplyGunfireDamage(28f);
            wall.ApplyGunfireDamage(28f);

            Assert.That(wall.State, Is.EqualTo(WallState.SmallHole));
            Assert.IsFalse(occlusion.enabled, "Small hole: bullets/vision should pass.");
            Assert.IsTrue(blocking.enabled, "Small hole: people should still be blocked.");
        }

        [Test]
        public void FurtherGunfire_AdvancesToLargeHole_PeopleCanNowPass()
        {
            var (wall, occlusion, blocking) = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(150f); // -> SmallHole
            wall.ApplyGunfireDamage(150f); // -> LargeHole

            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
            Assert.IsFalse(occlusion.enabled);
            Assert.IsFalse(blocking.enabled, "Large hole: people should be able to pass.");
        }

        [Test]
        public void LargeHole_IsFinal_FurtherGunfireHasNoEffect()
        {
            var (wall, _, _) = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(150f);
            wall.ApplyGunfireDamage(150f);
            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));

            wall.ApplyGunfireDamage(9999f);
            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
        }

        [Test]
        public void BreachItem_InstantlyAdvancesOneStage_RegardlessOfAccumulatedDamage()
        {
            var (wall, occlusion, blocking) = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(10f); // far below threshold

            wall.ApplyBreachItem();
            Assert.That(wall.State, Is.EqualTo(WallState.SmallHole));
            Assert.IsFalse(occlusion.enabled);
            Assert.IsTrue(blocking.enabled);

            wall.ApplyBreachItem();
            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
            Assert.IsFalse(blocking.enabled);
        }
    }
}
