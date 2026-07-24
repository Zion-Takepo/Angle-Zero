using System;
using UnityEngine;
using AngleZero.Input;

namespace AngleZero.Objective
{
    /// <summary>
    /// Hold-to-plant at either of the map's plant sites (spec §7.5: 2 sites; 7-10s to plant,
    /// 8s as the concrete initial value within that range). Releasing the interact button or
    /// leaving whichever site's range resets progress -- planting is not a one-shot action, it
    /// must be held through to completion.
    /// </summary>
    public class BombPlanter : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private BombSite[] sites;
        [SerializeField] private Bomb bombPrefab;
        [SerializeField] private float plantDuration = 8f;

        private BombSite siteBeingPlanted;
        private float progress;

        public float Progress01 => Mathf.Clamp01(progress / plantDuration);
        public Bomb PlantedBomb { get; private set; }
        public BombSite PlantedAtSite { get; private set; }

        /// <summary>Fired the moment a plant completes, so match management (step 10) can hook
        /// the new bomb's OnExploded/OnDefused into round-outcome handling without this class
        /// needing to know anything about rounds.</summary>
        public event Action<Bomb> BombPlanted;

        private void Update()
        {
            Tick(Time.deltaTime, input != null && input.InteractHeld);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime, bool interactHeld)
        {
            if (PlantedBomb != null)
                return;

            BombSite siteInRange = FindSiteInRange();

            // Moving to a different site (or losing range entirely) resets progress, same as
            // releasing the button -- you can't split partial progress across two sites.
            if (siteInRange != siteBeingPlanted)
            {
                siteBeingPlanted = siteInRange;
                progress = 0f;
            }

            if (interactHeld && siteInRange != null)
            {
                progress += deltaTime;
                if (progress >= plantDuration)
                    CompletePlant(siteInRange);
            }
            else
            {
                progress = 0f;
            }
        }

        private BombSite FindSiteInRange()
        {
            if (sites == null)
                return null;

            foreach (var site in sites)
            {
                if (site != null && site.IsWithinRange(transform.position))
                    return site;
            }
            return null;
        }

        private void CompletePlant(BombSite site)
        {
            PlantedBomb = Instantiate(bombPrefab, site.transform.position, Quaternion.identity);
            PlantedAtSite = site;
            PlantedBomb.Arm();
            BombPlanted?.Invoke(PlantedBomb);
        }

        /// <summary>Hook for step 10's round loop: clears the resolved bomb so the site can be
        /// planted again next round.</summary>
        public void ResetForNewRound()
        {
            if (PlantedBomb != null)
                Destroy(PlantedBomb.gameObject);

            PlantedBomb = null;
            PlantedAtSite = null;
            siteBeingPlanted = null;
            progress = 0f;
        }
    }
}
