using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Objective;

namespace AngleZero.Tests
{
    public class BombDefuserTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(BombDefuser).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static (BombDefuser defuser, Bomb bomb) MakeRig(float defuseDuration = 8f)
        {
            var bomb = new GameObject("Bomb").AddComponent<Bomb>();
            bomb.Arm();

            var defuserGo = new GameObject("Defuser");
            var defuser = defuserGo.AddComponent<BombDefuser>();
            SetField(defuser, "defuseDuration", defuseDuration);
            defuser.SetTargetBomb(bomb);

            return (defuser, bomb);
        }

        [Test]
        public void HoldingNearBomb_ForFullDuration_DefusesIt()
        {
            var (defuser, bomb) = MakeRig(defuseDuration: 8f);
            defuser.transform.position = bomb.transform.position;

            for (int i = 0; i < 7; i++)
            {
                defuser.Tick(1f, interactHeld: true);
                Assert.IsFalse(bomb.IsResolved, $"Should not be defused yet after {i + 1}s.");
            }
            defuser.Tick(1f, interactHeld: true);

            Assert.IsTrue(bomb.WasDefused);
        }

        [Test]
        public void ReleasingInteract_ResetsProgress()
        {
            var (defuser, bomb) = MakeRig(defuseDuration: 8f);
            defuser.transform.position = bomb.transform.position;

            defuser.Tick(5f, interactHeld: true);
            defuser.Tick(1f, interactHeld: false);

            Assert.That(defuser.Progress01, Is.EqualTo(0f));
        }

        [Test]
        public void OutOfRange_NeverDefuses()
        {
            var (defuser, bomb) = MakeRig(defuseDuration: 8f);
            defuser.transform.position = bomb.transform.position + new Vector3(50f, 0f, 0f);

            for (int i = 0; i < 20; i++)
                defuser.Tick(1f, interactHeld: true);

            Assert.IsFalse(bomb.IsResolved);
        }

        [Test]
        public void NoTargetBomb_DoesNothing()
        {
            var defuserGo = new GameObject("Defuser");
            var defuser = defuserGo.AddComponent<BombDefuser>();

            Assert.DoesNotThrow(() => defuser.Tick(1f, interactHeld: true));
        }
    }
}
