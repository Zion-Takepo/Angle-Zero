using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Recon;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 8 DoD: the drone can detect a target's position within its light radius (respecting
    /// wall occlusion like every other sightline in this game), and detection stops the instant
    /// the drone is destroyed.
    /// </summary>
    public class DroneDetectionTests
    {
        private static void SetField(object target, string name, object value) =>
            typeof(Drone).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        [UnityTest]
        public IEnumerator DetectsWithinRadius_RespectsWallOcclusion_AndStopsOnDestruction()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            Assert.That(wallLayer, Is.Not.EqualTo(-1), "Wall layer must exist; run Step4WallsBootstrap first.");
            LayerMask wallMask = 1 << wallLayer;

            var droneGo = new GameObject("Drone");
            var drone = droneGo.AddComponent<Drone>();
            SetField(drone, "lightRadius", 5f);
            SetField(drone, "visionObstructionMask", wallMask);
            drone.Launch(null);

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(3f, 0f, 0f); // within the 5m light radius
            targetGo.AddComponent<CircleCollider2D>();
            var detectable = targetGo.AddComponent<Detectable>();

            yield return null; // let colliders register

            drone.Tick(0.01f, Vector2.zero);
            Assert.That(drone.DetectedTargets, Has.Member(detectable), "Unobstructed target within light radius should be detected.");

            // Occlude with a wall between drone and target.
            var wallGo = new GameObject("Wall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = new Vector3(1.5f, 0f, 0f);
            wallGo.transform.localScale = new Vector3(0.3f, 3f, 1f);
            wallGo.AddComponent<BoxCollider2D>();
            yield return null;

            drone.Tick(0.01f, Vector2.zero);
            Assert.That(drone.DetectedTargets, Has.No.Member(detectable), "Occluded by a wall, should no longer be detected.");

            Object.DestroyImmediate(wallGo);
            yield return null;

            drone.Tick(0.01f, Vector2.zero);
            Assert.That(drone.DetectedTargets, Has.Member(detectable), "Wall removed, detection should resume.");

            // Destroying the drone should stop detection immediately -- this is the DoD's core claim.
            drone.DestroyByHit();
            Assert.That(drone.DetectedTargets.Count, Is.EqualTo(0), "Detection should stop the instant the drone is destroyed.");

            Object.DestroyImmediate(droneGo);
            Object.DestroyImmediate(targetGo);
        }

        [UnityTest]
        public IEnumerator TargetOutsideLightRadius_IsNotDetected()
        {
            var droneGo = new GameObject("Drone");
            var drone = droneGo.AddComponent<Drone>();
            SetField(drone, "lightRadius", 5f);
            drone.Launch(null);

            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(10f, 0f, 0f); // outside the 5m radius
            targetGo.AddComponent<CircleCollider2D>();
            var detectable = targetGo.AddComponent<Detectable>();

            yield return null;

            drone.Tick(0.01f, Vector2.zero);
            Assert.That(drone.DetectedTargets, Has.No.Member(detectable));

            Object.DestroyImmediate(droneGo);
            Object.DestroyImmediate(targetGo);
        }

        [UnityTest]
        public IEnumerator TryFireAtDrone_DestroysItInOneHit_RegardlessOfWeaponDamage()
        {
            var droneGo = new GameObject("Drone");
            var drone = droneGo.AddComponent<Drone>();
            drone.Launch(null);

            var shooterGo = new GameObject("Shooter");
            var weaponController = shooterGo.AddComponent<WeaponController>();
            var weakWeapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            weakWeapon.bodyDamage = 1f; // trivially small; destruction must not depend on damage magnitude
            weakWeapon.fireInterval = 0.01f;
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(weaponController, weakWeapon);

            bool fired = weaponController.TryFireAtDrone(drone);

            Assert.IsTrue(fired);
            Assert.IsFalse(drone.IsActive, "A single hit, of any weapon, should destroy the drone.");

            Object.DestroyImmediate(droneGo);
            Object.DestroyImmediate(shooterGo);
            yield return null;
        }
    }
}
