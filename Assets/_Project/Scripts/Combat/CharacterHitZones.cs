using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>
    /// Concentric hit-zone geometry from spec §2.2 (head 0.15m, body 0.4m). Head and body
    /// share the character's center by default; an optional head anchor lets the peek system
    /// (step 7) offset the head zone independently of the body without redesigning this class,
    /// per §2.1's requirement that visual and hitbox positions be managed separately.
    /// </summary>
    public class CharacterHitZones : MonoBehaviour
    {
        [SerializeField] private float headRadius = 0.15f;
        [SerializeField] private float bodyRadius = 0.4f;
        [SerializeField] private Transform headAnchor;

        public float HeadRadius => headRadius;
        public float BodyRadius => bodyRadius;

        public Vector2 HeadCenter => headAnchor != null ? (Vector2)headAnchor.position : (Vector2)transform.position;
        public Vector2 BodyCenter => transform.position;

        public Vector2 CenterFor(HitZone zone) => zone == HitZone.Head ? HeadCenter : BodyCenter;
    }
}
