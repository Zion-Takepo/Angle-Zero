using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Player;

namespace AngleZero.Tests
{
    /// <summary>
    /// Fix (プレイヤーのトレーサー不具合) DoD: firing at a target roughly in front of the player
    /// must actually attempt a shot (raising WeaponController.ShotFired), even when that target
    /// isn't precisely within the weapon's own (often tiny, 1-3 degree) accuracy cone. Before this
    /// fix, PlayerCombat used the weapon's live accuracy cone itself as the target-acquisition
    /// gate, so a real, imprecise human aim almost never lined up closely enough for
    /// TryFireAtTarget to be called at all -- no shot, no tracer -- unlike BotAI, which has no
    /// such pre-check.
    /// </summary>
    public class PlayerCombatTests
    {
        private static void SetField<T>(object target, string name, object value) =>
            typeof(T).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static WeaponDefinition MakeNarrowConeWeapon()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 10f;
            w.fireInterval = 0.01f;
            w.staticConeHalfAngleDegrees = 3f; // matches spec's AR: a real thumb rarely lands this precisely
            w.fullMoveConeHalfAngleDegrees = 18f;
            w.effectiveRangeStaticMeters = 50f;
            return w;
        }

        private static (PlayerCombat combat, WeaponController weapon) MakeCombat(GameObject[] targets)
        {
            var playerGo = new GameObject("Player");
            playerGo.transform.position = Vector3.zero;
            playerGo.transform.rotation = Quaternion.identity; // aim direction = +X

            var weapon = playerGo.AddComponent<WeaponController>();
            SetField<WeaponController>(weapon, "weapon", MakeNarrowConeWeapon());

            var combat = playerGo.AddComponent<PlayerCombat>();
            SetField<PlayerCombat>(combat, "weapon", weapon);
            SetField<PlayerCombat>(combat, "obstructionMask", (LayerMask)0);
            SetField<PlayerCombat>(combat, "potentialTargets", targets);

            return (combat, weapon);
        }

        private static GameObject MakeTargetAtAngle(float degreesFromPlayerForward, float distance = 5f)
        {
            var targetGo = new GameObject("Target");
            float radians = degreesFromPlayerForward * Mathf.Deg2Rad;
            targetGo.transform.position = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * distance;
            targetGo.AddComponent<HealthComponent>();
            targetGo.AddComponent<CharacterHitZones>();
            return targetGo;
        }

        [Test]
        public void TargetWellOutsideAccuracyCone_ButWithinAcquisitionAngle_StillFires()
        {
            // 20 degrees is far outside the weapon's 3-degree static accuracy cone, but well
            // within a normal "roughly in front of me" acquisition window.
            var target = MakeTargetAtAngle(20f);
            var (combat, weapon) = MakeCombat(new[] { target });

            bool shotFired = false;
            weapon.ShotFired += (origin, end) => shotFired = true;

            combat.Tick(deltaTime: 0f, fireHeld: true);

            Assert.IsTrue(shotFired, "Holding fire at a target 20 degrees off-aim should still attempt a shot " +
                "(the accuracy cone should only affect whether it lands, not whether it's attempted).");
        }

        [Test]
        public void TargetFarBehindPlayer_DoesNotFire()
        {
            // 170 degrees is behind the player -- acquisition should still have some limit.
            var target = MakeTargetAtAngle(170f);
            var (combat, weapon) = MakeCombat(new[] { target });

            bool shotFired = false;
            weapon.ShotFired += (origin, end) => shotFired = true;

            combat.Tick(deltaTime: 0f, fireHeld: true);

            Assert.IsFalse(shotFired, "A target almost directly behind the player should not be auto-targeted.");
        }

        [Test]
        public void NotHoldingFire_DoesNotFire_EvenAtACenteredTarget()
        {
            var target = MakeTargetAtAngle(0f);
            var (combat, weapon) = MakeCombat(new[] { target });

            bool shotFired = false;
            weapon.ShotFired += (origin, end) => shotFired = true;

            combat.Tick(deltaTime: 0f, fireHeld: false);

            Assert.IsFalse(shotFired);
        }
    }
}
