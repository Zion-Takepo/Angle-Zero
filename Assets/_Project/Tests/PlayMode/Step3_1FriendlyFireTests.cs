using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AngleZero.Combat;
using AngleZero.Team;

namespace AngleZero.Tests
{
    /// <summary>
    /// Phase 3 Step 3-1 DoD (Test E): no friendly fire. A shot at a teammate still fires (cooldown/
    /// cone/tracer unaffected) and still travels all the way to the teammate's hit-zone position
    /// (characters were never colliders in the obstruction mask to begin with, so a shot already
    /// passed through a teammate's position by construction -- this only confirms damage itself is
    /// withheld), while a shot at the enemy team and wall occlusion both behave exactly as before.
    /// </summary>
    public class Step3_1FriendlyFireTests
    {
        private static readonly FieldInfo WeaponField =
            typeof(WeaponController).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance);

        private static WeaponDefinition MakeWeapon()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.weaponName = "Test";
            w.bodyDamage = 40f;
            w.fireInterval = 0.1f;
            w.staticConeHalfAngleDegrees = 3f;
            w.fullMoveConeHalfAngleDegrees = 18f;
            w.effectiveRangeStaticMeters = 12f;
            return w;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"Missing field {target.GetType().Name}.{name}");
            field.SetValue(target, value);
        }

        private static TeamMember AddTeam(GameObject go, TeamId team, string actorId)
        {
            var member = go.AddComponent<TeamMember>();
            SetField(member, "teamId", team);
            SetField(member, "actorId", actorId);
            return member;
        }

        [UnityTest]
        public IEnumerator ShotAtSameTeam_FiresButDealsNoDamage_AndStillReachesTheTarget()
        {
            var shooterGo = new GameObject("Shooter");
            shooterGo.transform.position = new Vector3(-3f, 0f, 0f);
            AddTeam(shooterGo, TeamId.Attackers, "attacker_player");
            var weaponController = shooterGo.AddComponent<WeaponController>();
            WeaponField.SetValue(weaponController, MakeWeapon());

            var allyGo = new GameObject("Ally");
            allyGo.transform.position = new Vector3(3f, 0f, 0f);
            var allyHealth = allyGo.AddComponent<HealthComponent>();
            var allyZones = allyGo.AddComponent<CharacterHitZones>();
            AddTeam(allyGo, TeamId.Attackers, "attacker_bot_01");

            Vector2 lastTo = default;
            weaponController.ShotFired += (from, to) => lastTo = to;

            yield return null;

            bool fired = weaponController.TryFireAtZone(allyHealth, allyZones, HitZone.Body, ~0);
            Assert.IsTrue(fired, "The shot itself must still fire (cooldown/cone/tracer) against a teammate.");
            Assert.That(allyHealth.CurrentHealth, Is.EqualTo(100f), "A teammate must take no damage.");
            Assert.That(lastTo, Is.EqualTo((Vector2)allyGo.transform.position),
                "The shot must still travel all the way to the teammate's hit-zone (no wall in the way) -- damage is withheld, the raycast itself is unaffected.");

            Object.DestroyImmediate(shooterGo);
            Object.DestroyImmediate(allyGo);
        }

        [UnityTest]
        public IEnumerator ShotAtEnemyTeam_DealsDamage_Unaffected()
        {
            var shooterGo = new GameObject("Shooter");
            shooterGo.transform.position = new Vector3(-3f, 0f, 0f);
            AddTeam(shooterGo, TeamId.Attackers, "attacker_player");
            var weaponController = shooterGo.AddComponent<WeaponController>();
            WeaponField.SetValue(weaponController, MakeWeapon());

            var enemyGo = new GameObject("Enemy");
            enemyGo.transform.position = new Vector3(3f, 0f, 0f);
            var enemyHealth = enemyGo.AddComponent<HealthComponent>();
            var enemyZones = enemyGo.AddComponent<CharacterHitZones>();
            AddTeam(enemyGo, TeamId.Defenders, "defender_bot_01");

            yield return null;

            bool fired = weaponController.TryFireAtZone(enemyHealth, enemyZones, HitZone.Body, ~0);
            Assert.IsTrue(fired);
            Assert.That(enemyHealth.CurrentHealth, Is.EqualTo(60f), "A shot at the enemy team must deal damage exactly as before.");

            Object.DestroyImmediate(shooterGo);
            Object.DestroyImmediate(enemyGo);
        }

        [UnityTest]
        public IEnumerator WallOcclusion_StillBlocksShotsRegardlessOfTeam()
        {
            int wallLayer = LayerMask.NameToLayer(PhysicsLayers.Wall);
            Assert.That(wallLayer, Is.Not.EqualTo(-1));
            LayerMask wallMask = 1 << wallLayer;

            var shooterGo = new GameObject("Shooter");
            shooterGo.transform.position = new Vector3(-3f, 0f, 0f);
            AddTeam(shooterGo, TeamId.Attackers, "attacker_player");
            var weaponController = shooterGo.AddComponent<WeaponController>();
            WeaponField.SetValue(weaponController, MakeWeapon());

            var enemyGo = new GameObject("Enemy");
            enemyGo.transform.position = new Vector3(3f, 0f, 0f);
            var enemyHealth = enemyGo.AddComponent<HealthComponent>();
            var enemyZones = enemyGo.AddComponent<CharacterHitZones>();
            AddTeam(enemyGo, TeamId.Defenders, "defender_bot_01");

            var wallGo = new GameObject("BlockingWall");
            wallGo.layer = wallLayer;
            wallGo.transform.position = Vector3.zero;
            wallGo.transform.localScale = new Vector3(0.3f, 3f, 1f);
            wallGo.AddComponent<BoxCollider2D>();

            yield return null;

            bool fired = weaponController.TryFireAtZone(enemyHealth, enemyZones, HitZone.Body, wallMask);
            Assert.IsTrue(fired);
            Assert.That(enemyHealth.CurrentHealth, Is.EqualTo(100f),
                "A fixed wall must still block a shot at the enemy team exactly as before Phase 3.");

            Object.DestroyImmediate(shooterGo);
            Object.DestroyImmediate(enemyGo);
            Object.DestroyImmediate(wallGo);
        }
    }
}
