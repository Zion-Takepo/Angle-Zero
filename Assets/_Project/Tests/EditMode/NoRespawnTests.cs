using NUnit.Framework;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Tests
{
    /// <summary>
    /// Spec §7.4: no respawn -- once dead, a character stays dead for the rest of the round.
    /// This isn't separate logic to build; it falls directly out of HealthComponent never having
    /// a revive path. This test documents and locks in that behavior.
    /// </summary>
    public class NoRespawnTests
    {
        [Test]
        public void OnceDead_StaysDeadForever_RegardlessOfFurtherEvents()
        {
            var health = new GameObject("Target").AddComponent<HealthComponent>();

            health.ApplyDamage(999f, HitZone.Body);
            Assert.IsTrue(health.IsDead);

            // No further damage, healing, or any other call should bring it back.
            health.ApplyDamage(0f, HitZone.Body);
            Assert.IsTrue(health.IsDead);
            Assert.That(health.CurrentHealth, Is.EqualTo(0f));
        }
    }
}
