using UnityEngine;

namespace AngleZero.Environment
{
    /// <summary>
    /// Destructible wall progression from spec §4.2/§4.3. Two separate colliders carry the
    /// two independent things a wall stage controls: whether it blocks *bullets/vision* and
    /// whether it blocks *movement*. Intact blocks both; SmallHole lets shots through but still
    /// blocks movement ("small hole: bullets only"); LargeHole blocks neither ("people can pass").
    /// </summary>
    public class DestructibleWall : MonoBehaviour
    {
        [SerializeField] private float damageToAdvance = 150f;
        [SerializeField] private Collider2D occlusionCollider;
        [SerializeField] private Collider2D blockingCollider;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color intactColor = new Color(0.45f, 0.45f, 0.5f);
        [SerializeField] private Color smallHoleColor = new Color(0.6f, 0.5f, 0.25f);
        [SerializeField] private Color largeHoleColor = new Color(0.25f, 0.2f, 0.15f);

        private float accumulatedDamage;

        public WallState State { get; private set; } = WallState.Intact;

        public void ApplyGunfireDamage(float amount)
        {
            if (State == WallState.LargeHole)
                return;

            accumulatedDamage += amount;
            while (accumulatedDamage >= damageToAdvance && State != WallState.LargeHole)
            {
                accumulatedDamage -= damageToAdvance;
                Advance();
            }
        }

        public void ApplyBreachItem()
        {
            if (State == WallState.LargeHole)
                return;

            accumulatedDamage = 0f;
            Advance();
        }

        private void Advance()
        {
            State = State == WallState.Intact ? WallState.SmallHole : WallState.LargeHole;
            RefreshCollidersAndVisual();
        }

        private void RefreshCollidersAndVisual()
        {
            if (occlusionCollider != null)
                occlusionCollider.enabled = State == WallState.Intact;

            if (blockingCollider != null)
                blockingCollider.enabled = State != WallState.LargeHole;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = State switch
                {
                    WallState.Intact => intactColor,
                    WallState.SmallHole => smallHoleColor,
                    _ => largeHoleColor,
                };
            }
        }
    }
}
