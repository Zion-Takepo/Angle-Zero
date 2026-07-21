using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>
    /// Concentric hit-zone geometry from spec §2.2 (head 0.15m, body 0.4m): outside of peeking,
    /// head and body share the character's center, via <see cref="bodyAnchor"/>/<see cref="headAnchor"/>
    /// both defaulting to this transform. While peeking (step 7), the peek system moves those
    /// anchors independently -- the head leaning further out than the body -- which is what
    /// makes §2.4's partial-exposure case (body's sightline blocked, head's isn't) possible.
    /// </summary>
    public class CharacterHitZones : MonoBehaviour
    {
        [SerializeField] private float headRadius = 0.15f;
        [SerializeField] private float bodyRadius = 0.4f;
        [SerializeField] private Transform bodyAnchor;
        [SerializeField] private Transform headAnchor;

        public float HeadRadius => headRadius;
        public float BodyRadius => bodyRadius;

        public Vector2 HeadCenter => headAnchor != null ? (Vector2)headAnchor.position : (Vector2)transform.position;
        public Vector2 BodyCenter => bodyAnchor != null ? (Vector2)bodyAnchor.position : (Vector2)transform.position;

        public Vector2 CenterFor(HitZone zone) => zone == HitZone.Head ? HeadCenter : BodyCenter;
    }
}
