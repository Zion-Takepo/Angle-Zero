using NUnit.Framework;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    public class AccuracyConeTests
    {
        [Test]
        public void StartsAtStaticHalfAngle()
        {
            var cone = new AccuracyCone(staticHalfAngle: 3f, fullMoveHalfAngle: 18f);
            Assert.That(cone.CurrentHalfAngleDegrees, Is.EqualTo(3f));
        }

        [Test]
        public void ExpandsTwoDegreesPerShot_CappedAtFullMoveAngle()
        {
            var cone = new AccuracyCone(staticHalfAngle: 3f, fullMoveHalfAngle: 18f);

            for (int i = 0; i < 3; i++)
                cone.RegisterShot();
            Assert.That(cone.CurrentHalfAngleDegrees, Is.EqualTo(9f).Within(0.01f), "3 shots * 2 deg = +6 over the 3 deg static base.");

            for (int i = 0; i < 20; i++)
                cone.RegisterShot();
            Assert.That(cone.CurrentHalfAngleDegrees, Is.EqualTo(18f).Within(0.01f), "Fire-driven expansion should cap at the full-move half angle.");
        }

        [Test]
        public void RecoversAtTenDegreesPerSecond_WhenStationaryAndNotFiring()
        {
            var cone = new AccuracyCone(staticHalfAngle: 3f, fullMoveHalfAngle: 18f);
            for (int i = 0; i < 5; i++)
                cone.RegisterShot(); // +10 deg -> 13 deg

            cone.Tick(moveSpeedFraction: 0f, isTriggerHeld: false, deltaTime: 0.5f); // -5 deg
            Assert.That(cone.CurrentHalfAngleDegrees, Is.EqualTo(8f).Within(0.01f));
        }

        [Test]
        public void DoesNotRecover_WhileMoving()
        {
            var cone = new AccuracyCone(staticHalfAngle: 3f, fullMoveHalfAngle: 18f);
            cone.RegisterShot(); // +2 deg

            cone.Tick(moveSpeedFraction: 1f, isTriggerHeld: false, deltaTime: 1f);
            // At full move speed the movement-derived base alone already equals fullMoveHalfAngle,
            // so the total is capped there even though the fire bonus itself isn't decayed.
            Assert.That(cone.CurrentHalfAngleDegrees, Is.EqualTo(18f).Within(0.01f));
            Assert.That(cone.FireBonusDegrees, Is.EqualTo(2f).Within(0.01f), "Fire bonus should not decay while moving.");
        }

        [Test]
        public void WidensWithMovementFraction_WhenNoShotsFired()
        {
            var cone = new AccuracyCone(staticHalfAngle: 3f, fullMoveHalfAngle: 18f);
            cone.Tick(moveSpeedFraction: 0.5f, isTriggerHeld: false, deltaTime: 0f);
            Assert.That(cone.CurrentHalfAngleDegrees, Is.EqualTo(10.5f).Within(0.01f), "Halfway to full move speed should be halfway between static and full-move angles.");
        }
    }
}
