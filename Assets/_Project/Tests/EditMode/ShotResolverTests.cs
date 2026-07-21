using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix 1 DoD: under the same conditions, repeated fire statistically lands on both the head
    /// and body zones -- not always the same zone, as the pre-fix PlayerCombat/BotAI did.
    /// </summary>
    public class ShotResolverTests
    {
        private static CharacterHitZones MakeTarget(Vector3 position)
        {
            var go = new GameObject("Target");
            go.transform.position = position;
            return go.AddComponent<CharacterHitZones>();
        }

        [Test]
        public void ZeroConeAndZeroDeviation_AlwaysHitsHead()
        {
            var target = MakeTarget(new Vector3(5f, 0f, 0f));

            for (int i = 0; i < 20; i++)
            {
                HitZone? result = ShotResolver.Resolve(Vector2.zero, Vector2.right, coneHalfAngleDegrees: 0f, target);
                Assert.That(result, Is.EqualTo(HitZone.Head));
            }
        }

        [Test]
        public void TargetFarOutsideConeAngle_AlwaysMisses()
        {
            // Target sits 90 degrees off the aim direction; even the widest deviation the cone
            // allows (5 degrees) can never reach it.
            var target = MakeTarget(new Vector3(0f, 5f, 0f));

            for (int i = 0; i < 20; i++)
            {
                HitZone? result = ShotResolver.Resolve(Vector2.zero, Vector2.right, coneHalfAngleDegrees: 5f, target);
                Assert.That(result, Is.Null);
            }
        }

        [Test]
        public void RepeatedFire_UnderSameConditions_StatisticallyHitsBothHeadAndBody()
        {
            Random.InitState(12345);
            var target = MakeTarget(new Vector3(5f, 0f, 0f));

            int headHits = 0;
            int bodyHits = 0;
            int misses = 0;

            const int trials = 2000;
            const float coneHalfAngle = 3f; // AR's stationary cone, per spec §3.3's table

            for (int i = 0; i < trials; i++)
            {
                HitZone? result = ShotResolver.Resolve(Vector2.zero, Vector2.right, coneHalfAngle, target);
                if (result == HitZone.Head) headHits++;
                else if (result == HitZone.Body) bodyHits++;
                else misses++;
            }

            Assert.That(headHits, Is.GreaterThan(50), "Head should be hit a meaningful number of times, not zero/rare.");
            Assert.That(bodyHits, Is.GreaterThan(50), "Body should be hit a meaningful number of times, not zero/rare.");
            Assert.That(headHits + bodyHits + misses, Is.EqualTo(trials));
        }
    }
}
