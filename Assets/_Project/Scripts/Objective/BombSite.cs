using UnityEngine;

namespace AngleZero.Objective
{
    /// <summary>One of the map's 2 plantable locations (spec §7.5).</summary>
    public class BombSite : MonoBehaviour
    {
        [SerializeField] private float interactRadius = 1.5f;

        public float InteractRadius => interactRadius;

        public bool IsWithinRange(Vector2 position) =>
            Vector2.Distance(transform.position, position) <= interactRadius;
    }
}
