using NUnit.Framework;
using UnityEngine;
using AngleZero.Vision;

namespace AngleZero.Tests
{
    public class VisionShapeTests
    {
        private const float NearRadius = 4f;
        private const float FarConeHalfAngle = 50f;
        private const float FarRange = 15f;

        [Test]
        public void PointWithinNearCircle_IsVisible_RegardlessOfAimDirection()
        {
            // 2m away but facing the opposite direction: near circle is all-around.
            bool visible = VisionShape.IsPointVisible(
                Vector2.zero, aimDirection: Vector2.left, point: new Vector2(2f, 0f),
                NearRadius, FarConeHalfAngle, FarRange, obstructionMask: 0);
            Assert.IsTrue(visible);
        }

        [Test]
        public void PointBeyondNearCircle_OutsideCone_IsNotVisible()
        {
            bool visible = VisionShape.IsPointVisible(
                Vector2.zero, aimDirection: Vector2.right, point: new Vector2(0f, 8f), // 90 deg off-aim
                NearRadius, FarConeHalfAngle, FarRange, obstructionMask: 0);
            Assert.IsFalse(visible);
        }

        [Test]
        public void PointBeyondNearCircle_WithinCone_IsVisible()
        {
            bool visible = VisionShape.IsPointVisible(
                Vector2.zero, aimDirection: Vector2.right, point: new Vector2(10f, 0f),
                NearRadius, FarConeHalfAngle, FarRange, obstructionMask: 0);
            Assert.IsTrue(visible);
        }

        [Test]
        public void PointBeyondFarRange_IsNotVisible_EvenWithinConeAngle()
        {
            bool visible = VisionShape.IsPointVisible(
                Vector2.zero, aimDirection: Vector2.right, point: new Vector2(20f, 0f),
                NearRadius, FarConeHalfAngle, FarRange, obstructionMask: 0);
            Assert.IsFalse(visible);
        }

        [Test]
        public void VisibilityFollowsAimDirection()
        {
            var point = new Vector2(0f, 10f); // straight up, beyond near circle

            bool visibleWhenAimingRight = VisionShape.IsPointVisible(
                Vector2.zero, Vector2.right, point, NearRadius, FarConeHalfAngle, FarRange, obstructionMask: 0);
            Assert.IsFalse(visibleWhenAimingRight, "Point 90 deg off aim should be hidden.");

            bool visibleWhenAimingUp = VisionShape.IsPointVisible(
                Vector2.zero, Vector2.up, point, NearRadius, FarConeHalfAngle, FarRange, obstructionMask: 0);
            Assert.IsTrue(visibleWhenAimingUp, "Rotating aim toward the point should reveal it.");
        }
    }
}
