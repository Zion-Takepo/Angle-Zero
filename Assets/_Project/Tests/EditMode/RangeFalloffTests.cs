using NUnit.Framework;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    public class RangeFalloffTests
    {
        [Test]
        public void WithinEffectiveRange_ConeIsUnchanged()
        {
            float result = RangeFalloff.ApplyToConeHalfAngle(coneHalfAngleDegrees: 3f, distance: 8f, effectiveRangeMeters: 12f);
            Assert.That(result, Is.EqualTo(3f));
        }

        [Test]
        public void ExactlyAtEffectiveRange_ConeIsUnchanged()
        {
            float result = RangeFalloff.ApplyToConeHalfAngle(coneHalfAngleDegrees: 3f, distance: 12f, effectiveRangeMeters: 12f);
            Assert.That(result, Is.EqualTo(3f));
        }

        [Test]
        public void AtDoubleEffectiveRange_ConeIsDoubled()
        {
            float result = RangeFalloff.ApplyToConeHalfAngle(coneHalfAngleDegrees: 3f, distance: 24f, effectiveRangeMeters: 12f);
            Assert.That(result, Is.EqualTo(6f).Within(0.001f));
        }

        [Test]
        public void PartwayBeyondRange_ScalesProportionally()
        {
            // 18m is 50% past the 12m effective range -> +50% cone.
            float result = RangeFalloff.ApplyToConeHalfAngle(coneHalfAngleDegrees: 3f, distance: 18f, effectiveRangeMeters: 12f);
            Assert.That(result, Is.EqualTo(4.5f).Within(0.001f));
        }

        [Test]
        public void ZeroEffectiveRange_IsTreatedAsUnlimited_NoFalloff()
        {
            float result = RangeFalloff.ApplyToConeHalfAngle(coneHalfAngleDegrees: 3f, distance: 999f, effectiveRangeMeters: 0f);
            Assert.That(result, Is.EqualTo(3f));
        }
    }
}
