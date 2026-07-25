using System;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Round;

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

        // Phase 3 Step 3-3: optional round gate. No formal Bomb Carrier/plant system exists yet
        // (Step 3-4), so when wired this always forces interactHeld to false regardless of
        // RoundState -- see Phase3RoundController.BombPlantAllowed's own doc. Null (every
        // pre-Phase-3 test, and any direct Tick() call) leaves this component's existing
        // behavior completely untouched.
        [SerializeField] private Phase3RoundController roundController;

        private BombSite siteBeingPlanted;
        private float progress;
        private HealthComponent health;

        public float Progress01 => Mathf.Clamp01(progress / plantDuration);
        public Bomb PlantedBomb { get; private set; }
        public BombSite PlantedAtSite { get; private set; }

        /// <summary>Fired the moment a plant completes, so match management (step 10) can hook
        /// the new bomb's OnExploded/OnDefused into round-outcome handling without this class
        /// needing to know anything about rounds.</summary>
        public event Action<Bomb> BombPlanted;

        // Lazily fetched (not Awake/Start), matching the pattern already used throughout
        // Combat/AI/Player. Null (no HealthComponent, e.g. existing test rigs) means "no death
        // state to check".
        private HealthComponent Health => health ??= GetComponent<HealthComponent>();

        private void Update()
        {
            bool interactHeld = input != null && input.InteractHeld;
            if (roundController != null && !roundController.BombPlantAllowed)
                interactHeld = false;
            Tick(Time.deltaTime, interactHeld);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime, bool interactHeld)
        {
            if (PlantedBomb != null)
                return;

            // Phase 3 Step 3-1: a dead Actor cannot plant (previously nothing checked this at
            // all). Treated the same as losing range -- progress resets rather than freezing, so
            // a corpse can't be left "mid-plant" in a way a later system would need to unwind.
            if (Health != null && Health.IsDead)
            {
                siteBeingPlanted = null;
                progress = 0f;
                return;
            }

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
