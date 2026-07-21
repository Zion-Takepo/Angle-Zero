using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Objective;

namespace AngleZero.Tests
{
    public class BombTests
    {
        private static Bomb MakeBomb(float fuseDuration)
        {
            var bomb = new GameObject("Bomb").AddComponent<Bomb>();
            typeof(Bomb).GetField("fuseDuration", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(bomb, fuseDuration);
            return bomb;
        }

        [Test]
        public void Armed_CountsDownAndExplodes_WhenFuseExpires()
        {
            var bomb = MakeBomb(10f);
            bool exploded = false;
            bool defused = false;
            bomb.OnExploded += () => exploded = true;
            bomb.OnDefused += () => defused = true;

            bomb.Arm();
            bomb.Tick(9.9f);
            Assert.IsFalse(bomb.IsResolved);

            bomb.Tick(0.2f);

            Assert.IsTrue(bomb.IsResolved);
            Assert.IsTrue(bomb.Exploded);
            Assert.IsTrue(exploded);
            Assert.IsFalse(defused);
        }

        [Test]
        public void Defused_BeforeFuseExpires_PreventsExplosion()
        {
            var bomb = MakeBomb(10f);
            bool exploded = false;
            bool defused = false;
            bomb.OnExploded += () => exploded = true;
            bomb.OnDefused += () => defused = true;

            bomb.Arm();
            bomb.Tick(3f);

            bool result = bomb.TryDefuse();

            Assert.IsTrue(result);
            Assert.IsTrue(bomb.IsResolved);
            Assert.IsTrue(bomb.WasDefused);
            Assert.IsTrue(defused);
            Assert.IsFalse(exploded);

            // Ticking further after defuse must not retroactively explode it.
            bomb.Tick(100f);
            Assert.IsFalse(bomb.Exploded);
        }

        [Test]
        public void CannotDefuse_AfterAlreadyExploded()
        {
            var bomb = MakeBomb(1f);
            bomb.Arm();
            bomb.Tick(1.1f);
            Assert.IsTrue(bomb.Exploded);

            bool result = bomb.TryDefuse();

            Assert.IsFalse(result);
            Assert.IsFalse(bomb.WasDefused);
        }
    }
}
