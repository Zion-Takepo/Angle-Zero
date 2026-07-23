using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Environment;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 6 DoD: repeated gunfire progresses a wall Intact -> SmallHole -> LargeHole,
    /// irreversibly, and a breach item forces the next stage regardless of accumulated damage.
    ///
    /// Fix (壁の見た目と当たり判定の不一致) DoD: verified here via the wall's own
    /// OcclusionGapFraction/BlockingGapFraction (the same values RefreshCollidersAndVisual uses
    /// to size/position the segment colliders and the wall's own visible SpriteRenderer) --
    /// the geometry computation itself. The actual spatial claim (a Physics2D.Linecast really
    /// does pass/not-pass exactly where these fractions say) needs real physics registration and
    /// is covered separately by DestructibleWallIntegrationTests (PlayMode).
    /// </summary>
    public class DestructibleWallTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(DestructibleWall).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static DestructibleWall MakeWall(float damageToAdvance = 150f)
        {
            var root = new GameObject("Wall");
            root.transform.localScale = new Vector3(0.3f, 3f, 1f); // vertical wall, matching the real prefab

            var occlusionA = new GameObject("OcclusionA");
            occlusionA.transform.SetParent(root.transform, false);
            occlusionA.AddComponent<SpriteRenderer>();
            occlusionA.AddComponent<BoxCollider2D>().size = Vector2.one; // a SpriteRenderer with no sprite can otherwise auto-fit this to zero

            var occlusionB = new GameObject("OcclusionB");
            occlusionB.transform.SetParent(root.transform, false);
            occlusionB.AddComponent<SpriteRenderer>();
            occlusionB.AddComponent<BoxCollider2D>().size = Vector2.one;

            var blockingA = new GameObject("BlockingA");
            blockingA.transform.SetParent(root.transform, false);
            blockingA.AddComponent<BoxCollider2D>().size = Vector2.one;

            var blockingB = new GameObject("BlockingB");
            blockingB.transform.SetParent(root.transform, false);
            blockingB.AddComponent<BoxCollider2D>().size = Vector2.one;

            var wall = root.AddComponent<DestructibleWall>();
            SetField(wall, "damageToAdvance", damageToAdvance);
            SetField(wall, "occlusionColliderA", occlusionA.GetComponent<BoxCollider2D>());
            SetField(wall, "occlusionColliderB", occlusionB.GetComponent<BoxCollider2D>());
            SetField(wall, "blockingColliderA", blockingA.GetComponent<BoxCollider2D>());
            SetField(wall, "blockingColliderB", blockingB.GetComponent<BoxCollider2D>());
            wall.InitializeGeometry();

            return wall;
        }

        [Test]
        public void StartsIntact_NoGapAnywhere()
        {
            var wall = MakeWall();
            Assert.That(wall.State, Is.EqualTo(WallState.Intact));
            Assert.That(wall.OcclusionGapFraction, Is.EqualTo(0f));
            Assert.That(wall.BlockingGapFraction, Is.EqualTo(0f));
        }

        [Test]
        public void GunfireBelowThreshold_DoesNotAdvance()
        {
            var wall = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(149f);
            Assert.That(wall.State, Is.EqualTo(WallState.Intact));
        }

        [Test]
        public void GunfireReachingThreshold_AdvancesToSmallHole_BulletsPassButMovementStillBlocked()
        {
            var wall = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(28f); // 6 AR shots = 168, matching spec's own worked example
            wall.ApplyGunfireDamage(28f);
            wall.ApplyGunfireDamage(28f);
            wall.ApplyGunfireDamage(28f);
            wall.ApplyGunfireDamage(28f);
            wall.ApplyGunfireDamage(28f);

            Assert.That(wall.State, Is.EqualTo(WallState.SmallHole));
            Assert.That(wall.OcclusionGapFraction, Is.GreaterThan(0f), "Small hole: bullets/vision should have a real gap to pass through.");
            Assert.That(wall.BlockingGapFraction, Is.EqualTo(0f), "Small hole: people should still be fully blocked.");
        }

        [Test]
        public void FurtherGunfire_AdvancesToLargeHole_PeopleCanNowPass()
        {
            var wall = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(150f); // -> SmallHole
            wall.ApplyGunfireDamage(150f); // -> LargeHole

            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
            Assert.That(wall.BlockingGapFraction, Is.GreaterThan(0f), "Large hole: people should be able to pass.");
            Assert.That(wall.BlockingGapFraction, Is.EqualTo(wall.OcclusionGapFraction),
                "At large hole, the passable-by-people gap should match what's already passable to bullets/vision.");
        }

        [Test]
        public void LargeHole_IsFinal_FurtherGunfireHasNoEffect()
        {
            var wall = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(150f);
            wall.ApplyGunfireDamage(150f);
            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));

            wall.ApplyGunfireDamage(9999f);
            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
        }

        [Test]
        public void BreachItem_InstantlyAdvancesOneStage_RegardlessOfAccumulatedDamage()
        {
            var wall = MakeWall(damageToAdvance: 150f);
            wall.ApplyGunfireDamage(10f); // far below threshold

            wall.ApplyBreachItem();
            Assert.That(wall.State, Is.EqualTo(WallState.SmallHole));
            Assert.That(wall.OcclusionGapFraction, Is.GreaterThan(0f));
            Assert.That(wall.BlockingGapFraction, Is.EqualTo(0f));

            wall.ApplyBreachItem();
            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
            Assert.That(wall.BlockingGapFraction, Is.GreaterThan(0f));
        }
    }
}
