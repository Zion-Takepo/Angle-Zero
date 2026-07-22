using System;
using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>
    /// Max HP 100 (spec §2.2). A head hit is always lethal regardless of the weapon's
    /// damage value; a body hit applies the weapon's damage normally.
    /// </summary>
    public class HealthComponent : MonoBehaviour
    {
        private const float HeadHitDamage = 999f;

        [SerializeField] private float maxHealth = 100f;

        // Lazily initialized on first access rather than in Awake: Awake's timing relative to
        // component construction isn't guaranteed (e.g. edit-mode tests never enter Play Mode).
        private float? currentHealth;
        public float CurrentHealth => currentHealth ??= maxHealth;
        public float MaxHealth => maxHealth;
        public bool IsDead { get; private set; }

        public event Action Died;

        public void ApplyDamage(float amount, HitZone zone)
        {
            if (IsDead)
                return;

            float effectiveDamage = zone == HitZone.Head ? HeadHitDamage : amount;
            currentHealth = Mathf.Max(0f, CurrentHealth - effectiveDamage);

            if (currentHealth <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }
    }
}
