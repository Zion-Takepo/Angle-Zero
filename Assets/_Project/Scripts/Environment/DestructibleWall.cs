using UnityEngine;

namespace AngleZero.Environment
{
    /// <summary>
    /// Destructible wall progression from spec §4.2/§4.3. Two independent pairs of colliders
    /// carry the two things a wall stage controls: whether it blocks *bullets/vision*
    /// (occlusion, Wall layer) and whether it blocks *movement* (blocking, WallBlocking layer).
    ///
    /// Fix (壁の見た目と当たり判定の不一致): each pair used to be a single collider simply
    /// toggled on/off for the whole panel -- so "small hole" meant the *entire* wall's bullet
    /// occlusion vanished at once, while the sprite stayed the same full-length rectangle just
    /// recolored. Visually a solid-looking wall let shots through anywhere along its length,
    /// which is what got flagged as visually broken in a real playthrough. Each pair is now two
    /// segments (A/B) anchored to the wall's two ends, with a real gap opening symmetrically
    /// from the center as the wall progresses -- occlusionColliderA/B double as the wall's own
    /// visible SpriteRenderer, so what you see through is exactly what a Physics2D.Linecast
    /// passes through, by construction rather than by separately-synced state. Blocking stays
    /// full (no gap) through SmallHole per spec ("小穴...人は通れない"), only gaining a matching
    /// gap at LargeHole.
    /// </summary>
    public class DestructibleWall : MonoBehaviour
    {
        private const float SmallHoleGapFraction = 0.5f;
        private const float LargeHoleGapFraction = 0.85f;

        [SerializeField] private float damageToAdvance = 150f;
        [SerializeField] private BoxCollider2D occlusionColliderA;
        [SerializeField] private BoxCollider2D occlusionColliderB;
        [SerializeField] private BoxCollider2D blockingColliderA;
        [SerializeField] private BoxCollider2D blockingColliderB;
        [SerializeField] private Color intactColor = new Color(0.45f, 0.45f, 0.5f);
        [SerializeField] private Color smallHoleColor = new Color(0.6f, 0.5f, 0.25f);
        [SerializeField] private Color largeHoleColor = new Color(0.25f, 0.2f, 0.15f);

        private float accumulatedDamage;

        public WallState State { get; private set; } = WallState.Intact;

        /// <summary>Fraction (0..1) of the wall's long-axis extent currently open to
        /// bullets/vision, exposed so tests can verify the geometry computation directly instead
        /// of reverse-engineering transform values.</summary>
        public float OcclusionGapFraction => State switch
        {
            WallState.Intact => 0f,
            WallState.SmallHole => SmallHoleGapFraction,
            _ => LargeHoleGapFraction,
        };

        /// <summary>Fraction (0..1) of the wall's long-axis extent currently open to movement.
        /// Stays 0 through SmallHole (spec §4.2: bullets pass, people still can't) and only
        /// matches <see cref="OcclusionGapFraction"/> once LargeHole is reached.</summary>
        public float BlockingGapFraction => State == WallState.LargeHole ? LargeHoleGapFraction : 0f;

        /// <summary>
        /// Establishes correct segment geometry for the wall's current State (Intact by default)
        /// from its current transform.localScale. Must be called once by whichever code
        /// constructs this wall, after setting its scale and wiring the four collider references
        /// -- correct initial geometry depends on the wall's per-instance orientation/scale,
        /// which isn't known until construction finishes, so it can't just be baked into the
        /// prefab. Not done automatically in Awake()/OnEnable(), which this project's EditMode
        /// tests never reliably trigger (see WeaponController/HealthComponent's own lazy-init
        /// pattern for the same reasoning) -- an explicit call sidesteps that ambiguity entirely.
        /// </summary>
        public void InitializeGeometry() => RefreshCollidersAndVisual();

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
            ApplyGap(occlusionColliderA, occlusionColliderB, OcclusionGapFraction);
            ApplyGap(blockingColliderA, blockingColliderB, BlockingGapFraction);

            Color color = State switch
            {
                WallState.Intact => intactColor,
                WallState.SmallHole => smallHoleColor,
                _ => largeHoleColor,
            };
            SetColor(occlusionColliderA, color);
            SetColor(occlusionColliderB, color);

            // Collider2D.bounds (and any Physics2D query, e.g. the same-frame Linecast that
            // resolved the shot which just triggered this Advance()) otherwise lags one physics
            // step behind transform changes made here -- confirmed by logging actual
            // collider.bounds immediately after repositioning, which still reported the *previous*
            // stage's geometry. An explicit sync makes the new gap real immediately instead of a
            // frame late.
            Physics2D.SyncTransforms();
        }

        // Local (pre-parent-scale) overlap added to each segment's *inner* (gap-facing) edge
        // only -- its outer edge stays anchored exactly at the wall's true end. Without this, at
        // gapFraction 0 the two segments merely touch at the exact mathematical center, and a
        // Linecast queried at exactly that center (as both a real gunfire shot down the wall's
        // midline and this fix's own DoD test do) can float-precision-slip through the
        // infinitesimal seam between them. A deliberate small overlap costs a few centimeters of
        // gap size on the largest wall this project uses -- imperceptible -- in exchange for a
        // physically real, never-flaky boundary.
        private const float SegmentOverlapPadding = 0.02f;

        /// <summary>
        /// Sizes/positions the two segments so a gap of <paramref name="gapFraction"/> (0..1, as
        /// a fraction of the wall's own long-axis extent) opens symmetrically from the center,
        /// leaving a solid remnant anchored at each end -- rather than the whole panel toggling
        /// as one piece. At gapFraction 0 the two segments overlap slightly in the middle (see
        /// <see cref="SegmentOverlapPadding"/>), reconstructing what looks like (and blocks like)
        /// a single solid wall with no seam.
        /// </summary>
        private void ApplyGap(BoxCollider2D segmentA, BoxCollider2D segmentB, float gapFraction)
        {
            if (segmentA == null || segmentB == null)
                return;

            bool longAxisIsY = transform.localScale.y >= transform.localScale.x;
            float segmentLength = (1f - gapFraction) / 2f + SegmentOverlapPadding;
            float centerOffset = 0.5f - segmentLength / 2f;

            PositionSegment(segmentA, longAxisIsY, -centerOffset, segmentLength);
            PositionSegment(segmentB, longAxisIsY, centerOffset, segmentLength);
        }

        private static void PositionSegment(BoxCollider2D segment, bool longAxisIsY, float centerOffset, float length)
        {
            Transform segmentTransform = segment.transform;
            segmentTransform.localScale = longAxisIsY
                ? new Vector3(1f, length, 1f)
                : new Vector3(length, 1f, 1f);
            segmentTransform.localPosition = longAxisIsY
                ? new Vector3(0f, centerOffset, 0f)
                : new Vector3(centerOffset, 0f, 0f);
        }

        private static void SetColor(BoxCollider2D segment, Color color)
        {
            if (segment == null)
                return;

            var spriteRenderer = segment.GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
                spriteRenderer.color = color;
        }
    }
}
