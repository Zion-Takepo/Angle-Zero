using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Environment;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>Fix 4 DoD: the player can force a wall's stage forward by one via button input.</summary>
    public class BreachItemUserTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(BreachItemUser).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static DestructibleWall MakeWall(Vector3 position)
        {
            var occlusion = new GameObject("Occlusion").AddComponent<BoxCollider2D>();
            var blocking = new GameObject("Blocking").AddComponent<BoxCollider2D>();
            var wallGo = new GameObject("Wall");
            wallGo.transform.position = position;
            var sr = wallGo.AddComponent<SpriteRenderer>();

            var wall = wallGo.AddComponent<DestructibleWall>();
            typeof(DestructibleWall).GetField("occlusionCollider", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, occlusion);
            typeof(DestructibleWall).GetField("blockingCollider", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, blocking);
            typeof(DestructibleWall).GetField("spriteRenderer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wall, sr);
            return wall;
        }

        private static BreachItemUser MakeUser(DestructibleWall[] walls, float interactRadius = 1.5f)
        {
            var go = new GameObject("Player");
            var user = go.AddComponent<BreachItemUser>();
            SetField(user, "trackedWalls", walls);
            SetField(user, "interactRadius", interactRadius);
            return user;
        }

        [Test]
        public void WallWithinRange_AdvancesOneStage()
        {
            var wall = MakeWall(Vector3.zero);
            var user = MakeUser(new[] { wall });
            user.transform.position = new Vector3(1f, 0f, 0f); // within the 1.5m interact radius

            bool used = user.TryUseBreachItem();

            Assert.IsTrue(used);
            Assert.That(wall.State, Is.EqualTo(WallState.SmallHole));
        }

        [Test]
        public void PressingAgain_AdvancesToNextStage()
        {
            var wall = MakeWall(Vector3.zero);
            var user = MakeUser(new[] { wall });
            user.transform.position = Vector3.zero;

            user.TryUseBreachItem();
            user.TryUseBreachItem();

            Assert.That(wall.State, Is.EqualTo(WallState.LargeHole));
        }

        [Test]
        public void WallOutOfRange_IsNotAdvanced()
        {
            var wall = MakeWall(new Vector3(10f, 0f, 0f));
            var user = MakeUser(new[] { wall });
            user.transform.position = Vector3.zero;

            bool used = user.TryUseBreachItem();

            Assert.IsFalse(used);
            Assert.That(wall.State, Is.EqualTo(WallState.Intact));
        }

        [Test]
        public void NoWallsTracked_DoesNothing()
        {
            var user = MakeUser(null);
            Assert.DoesNotThrow(() => user.TryUseBreachItem());
        }

        [Test]
        public void MultipleWallsInRange_AdvancesOnlyTheNearestOne()
        {
            var nearWall = MakeWall(new Vector3(1f, 0f, 0f));
            var farWall = MakeWall(new Vector3(1.4f, 0f, 0f));
            var user = MakeUser(new[] { farWall, nearWall }); // deliberately out of distance order
            user.transform.position = Vector3.zero;

            user.TryUseBreachItem();

            Assert.That(nearWall.State, Is.EqualTo(WallState.SmallHole));
            Assert.That(farWall.State, Is.EqualTo(WallState.Intact));
        }
    }
}
