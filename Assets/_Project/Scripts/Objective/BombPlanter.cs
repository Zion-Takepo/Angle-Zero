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

        // Phase 3 Step 3-3: optional round gate, retained only for the legacy path below (a
        // Phase3BombController-less rig, e.g. an older test). Once Step 3-4 wires a
        // Phase3BombController onto this Actor, Update() defers to it entirely and this field's
        // own BombPlantAllowed check is never consulted in the live scene.
        [SerializeField] private Phase3RoundController roundController;

        // Phase 3 Step 3-4: when wired, this component's Update() becomes a pure pass-through --
        // Phase3BombController owns real carrying/planting state (spec §20.6/§20.7's formal
        // Carrier/Site-ID/single-timer system) entirely independently. This field intentionally
        // does NOT feed into or wrap around the legacy Tick()/progress/sites logic below: that
        // logic is this class's original Phase 1 single-player debug plant path (8s duration,
        // string-array sites, no Carrier/TeamId/RoundState awareness at all), which several
        // pre-Phase-3 tests (Step3_1DeathInvalidationTests among them) call via Tick() directly
        // and depend on staying byte-for-byte unchanged. Keeping the two paths structurally
        // separate -- rather than threading Phase3BombController through Tick() -- guarantees
        // that guarantee holds regardless of what Phase3BombController's own logic does.
        [SerializeField] private Phase3BombController bombController;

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
            if (bombController != null)
                return; // Phase3BombController drives its own Update(); this component is inert.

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
