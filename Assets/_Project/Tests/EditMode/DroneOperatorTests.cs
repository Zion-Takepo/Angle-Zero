using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Player;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    /// <summary>Step 8 DoD support: the drone is a one-time-per-round resource (spec §6.4),
    /// not a reusable ability.</summary>
    public class DroneOperatorTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(DroneOperator).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static DroneOperator MakeOperator()
        {
            var template = new GameObject("DroneTemplate").AddComponent<Drone>();
            var opGo = new GameObject("Operator");
            var op = opGo.AddComponent<DroneOperator>();
            SetField(op, "dronePrefab", template);
            return op;
        }

        [Test]
        public void FirstActivation_Succeeds()
        {
            var op = MakeOperator();
            Assert.IsTrue(op.TryActivate());
            Assert.IsTrue(op.IsOperatingDrone);
        }

        [Test]
        public void SecondActivation_WhileFirstStillActive_Fails()
        {
            var op = MakeOperator();
            op.TryActivate();

            bool secondSucceeded = op.TryActivate();

            Assert.IsFalse(secondSucceeded, "Should be a one-time-per-round resource, not reusable on demand.");
        }

        [Test]
        public void ResetForNewRound_AllowsActivatingAgain()
        {
            var op = MakeOperator();
            op.TryActivate();

            op.ResetForNewRound();

            Assert.IsTrue(op.TryActivate());
        }

        [Test]
        public void StopOperating_EndsActiveDroneWithoutRefundingRoundUse()
        {
            var op = MakeOperator();
            Assert.IsTrue(op.TryActivate());

            Assert.IsTrue(op.StopOperating());
            Assert.IsFalse(op.IsOperatingDrone);
            Assert.IsFalse(op.TryActivate(), "Manual exit must not refund the one-use-per-round skill.");
        }
    }
}
