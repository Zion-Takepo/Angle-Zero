using NUnit.Framework;
using UnityEngine;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    public class DroneTests
    {
        private static Drone MakeDrone(float duration = 8f)
        {
            var go = new GameObject("Drone");
            var drone = go.AddComponent<Drone>();
            typeof(Drone).GetField("duration", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(drone, duration);
            return drone;
        }

        [Test]
        public void NotActive_UntilLaunched()
        {
            var drone = MakeDrone();
            Assert.IsFalse(drone.IsActive);
        }

        [Test]
        public void Launch_MakesItActive()
        {
            var drone = MakeDrone(duration: 8f);
            drone.Launch(null);
            Assert.IsTrue(drone.IsActive);
        }

        [Test]
        public void DetectionRadius_ExposesConfiguredLightRadius()
        {
            var drone = MakeDrone();
            typeof(Drone).GetField("lightRadius", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(drone, 5f);

            Assert.That(drone.DetectionRadius, Is.EqualTo(5f));
        }

        [Test]
        public void Tick_CountsDownDuration_AndExpiresAtZero()
        {
            var drone = MakeDrone(duration: 8f);
            drone.Launch(null);

            drone.Tick(7.9f, Vector2.zero);
            Assert.IsTrue(drone.IsActive);

            drone.Tick(0.2f, Vector2.zero);
            Assert.IsFalse(drone.IsActive, "Duration exhausted; drone should no longer be active.");
        }

        [Test]
        public void SteeringInput_MovesTheDrone()
        {
            var drone = MakeDrone();
            drone.Launch(null);
            Vector3 start = drone.transform.position;

            drone.Tick(1f, Vector2.right);

            Assert.That(drone.transform.position.x, Is.GreaterThan(start.x));
        }

        [Test]
        public void DestroyByHit_MakesItInactive_AndClearsDetection()
        {
            var drone = MakeDrone();
            drone.Launch(null);
            drone.Tick(0.1f, Vector2.zero);

            drone.DestroyByHit();

            Assert.IsFalse(drone.IsActive);
            Assert.That(drone.DetectedTargets.Count, Is.EqualTo(0));
        }
    }
}
