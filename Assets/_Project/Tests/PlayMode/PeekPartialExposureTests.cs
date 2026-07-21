using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>
    /// Step 7 DoD: only while the peek button is held does a state exist where the head can be
    /// hit but the body can't -- reproduced end to end with a real WeaponController raycast
    /// against a real wall collider and a real PeekController-driven CharacterHitZones.
    /// </summary>
    public class PeekPartialExposureTests
    {
        private static readonly FieldInfo WeaponField =
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance);

        private static WeaponDefinition MakeWeapon()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 10f;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = 3f;
            w.fullMoveConeHalfAngleDegrees = 18f;
            w.effectiveRangeStaticMeters = 50f;
            return w;
        }

        private static void SetField<T>(T target, string name, object value) =>
            typeof(T).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        [UnityTest]
        public IEnumerator OnlyWhilePeeking_HeadIsHittable_ButBodyStaysBlockedByCover()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            Assert.That(wallLayer, Is.Not.EqualTo(-1), "Wall layer must exist; run Step4WallsBootstrap first.");
            LayerMask wallMask = 1 << wallLayer;

            // Shooter far to the side so the sightline to the cover position grazes shallowly
            // past the wall's top edge -- the geometry a real corner-peek clears.
            var shooterGo = new GameObject("Shooter");
            shooterGo.transform.position = new Vector3(-20f, 0f, 0f);
            var weaponController = shooterGo.AddComponent<WeaponController>();
            WeaponField.SetValue(weaponController, MakeWeapon());

            // Wall spanning x in [0, 0.2], y in [-5, 0] -- its top edge is what gets peeked around.
            var wallGo = new GameObject("Wall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = new Vector3(0.1f, -2.5f, 0f);
            wallGo.transform.localScale = new Vector3(0.2f, 5f, 1f);
            wallGo.AddComponent<BoxCollider2D>();

            // Target in cover just past the wall, near its top edge.
            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(0.5f, -1f, 0f);
            var health = targetGo.AddComponent<HealthComponent>();
            var zones = targetGo.AddComponent<CharacterHitZones>();
            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(targetGo.transform, false);
            var headAnchor = new GameObject("HeadAnchor").transform;
            headAnchor.SetParent(targetGo.transform, false);
            SetField(zones, "bodyAnchor", bodyPivot);
            SetField(zones, "headAnchor", headAnchor);

            var peek = targetGo.AddComponent<PeekController>();
            SetField(peek, "bodyPivot", bodyPivot);
            SetField(peek, "headAnchor", headAnchor);
            SetField(peek, "bodyPeekOffset", 0.7f);
            SetField(peek, "headExtraPeekOffset", 0.5f);
            SetField(peek, "peekWorldDirection", Vector3.up);

            yield return null; // let the wall collider register

            Vector2 shooterPos = shooterGo.transform.position;

            // Not peeking: both zones coincide at the cover position, fully behind the wall.
            // Checked via the same LineOfSight query WeaponController uses internally -- a head
            // hit is always lethal (spec §2.2), so probing exposure this way lets the target
            // survive through every state transition instead of dying on the first landed shot.
            peek.Apply(peeking: false);
            Assert.IsFalse(LineOfSight.IsClear(shooterPos, zones.BodyCenter, wallMask), "Fully in cover: body should be blocked.");
            Assert.IsFalse(LineOfSight.IsClear(shooterPos, zones.HeadCenter, wallMask), "Fully in cover: head coincides with body, so it should be blocked too.");

            // Peeking: body stays behind the wall, but the head has leaned far enough out to clear it.
            peek.Apply(peeking: true);
            Assert.IsFalse(LineOfSight.IsClear(shooterPos, zones.BodyCenter, wallMask), "Peeking: body should still be blocked by cover.");
            Assert.IsTrue(LineOfSight.IsClear(shooterPos, zones.HeadCenter, wallMask), "Peeking: the head should now be exposed.");

            // Confirm this is real, not just geometry: firing at the exposed head through the
            // actual WeaponController pipeline should land and be lethal.
            bool headShotFired = weaponController.TryFireAtZone(health, zones, HitZone.Head, wallMask);
            Assert.IsTrue(headShotFired);
            Assert.IsTrue(health.IsDead, "A head shot that lands should always be lethal.");

            // Releasing the button snaps back -- head is no longer exposed.
            peek.Apply(peeking: false);
            Assert.IsFalse(LineOfSight.IsClear(shooterPos, zones.HeadCenter, wallMask), "After releasing peek, the head should be covered again.");

            Object.DestroyImmediate(shooterGo);
            Object.DestroyImmediate(wallGo);
            Object.DestroyImmediate(targetGo);
        }
    }
}
