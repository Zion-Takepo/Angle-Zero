using UnityEngine;

namespace AngleZero.Objective
{
    /// <summary>
    /// One of the map's 2 plantable locations (spec §7.5). <see cref="SiteId"/> (the pre-Phase-3
    /// string, e.g. "BombSite_A") is kept exactly as Step 12-7 wired it, since the legacy
    /// BombPlanter/Step 12 regression tests read it directly; <see cref="FormalSiteId"/> is the
    /// new Phase 3 §20.7 type-safe identity Phase3BombController actually uses, set once by the
    /// Step 3-4 bootstrap alongside it.
    /// </summary>
    public class BombSite : MonoBehaviour
    {
        [SerializeField] private string siteId;
        [SerializeField] private float interactRadius = 1.5f;
        [SerializeField] private BombSiteId formalSiteId;
        [SerializeField] private Transform plantAnchor;

        public string SiteId => siteId;
        public float InteractRadius => interactRadius;
        public BombSiteId FormalSiteId => formalSiteId;

        /// <summary>Where a completed plant places the Bomb -- falls back to this Site's own
        /// transform if no dedicated anchor is wired, so a rig that predates the anchor field
        /// still gets a sensible position instead of null.</summary>
        public Transform PlantAnchor => plantAnchor != null ? plantAnchor : transform;

        public bool IsWithinRange(Vector2 position) =>
            Vector2.Distance(transform.position, position) <= interactRadius;
    }
}
