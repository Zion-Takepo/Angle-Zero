using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Recon;

namespace AngleZero.Player
{
    /// <summary>
    /// Drone activation from spec §6.1/§6.4: a one-time-per-round skill, not a reusable
    /// tool -- once launched, it can't be relaunched until <see cref="ResetForNewRound"/> is
    /// called (a hook for step 10's round loop, which doesn't exist yet). While operating,
    /// <see cref="IsOperatingDrone"/> is what PlayerController/WeaponController check to apply
    /// the body slowdown and weapon lock from §6.2.
    /// </summary>
    public class DroneOperator : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private Drone dronePrefab;

        private Drone activeDrone;
        private bool usedThisRound;
        private HealthComponent health;

        public bool IsOperatingDrone => activeDrone != null && activeDrone.IsActive;
        public Drone ActiveDrone => IsOperatingDrone ? activeDrone : null;

        /// <summary>The currently-launched drone's transform, or null if none is active. Lets a
        /// listener (CameraFollow) know what to follow while operating without needing its own
        /// reference to the Drone instance, which only exists once launched at runtime.</summary>
        public Transform ActiveDroneTransform => activeDrone != null ? activeDrone.transform : null;

        private void Update()
        {
            if (IsOperatingDrone && Health != null && Health.IsDead)
            {
                StopOperating();
                return;
            }

            if (input == null || !input.DroneActivatePressed)
                return;

            if (IsOperatingDrone)
                StopOperating();
            else
                TryActivate();
        }

        private HealthComponent Health => health ??= GetComponent<HealthComponent>();

        /// <summary>Attempts to launch the drone now. Exposed separately from Update so tests can
        /// call it directly without needing a live InputReader to drive the trigger.</summary>
        public bool TryActivate()
        {
            // Phase 3 Step 3-1: a dead Actor cannot launch the Drone. Previously only the
            // "currently operating and then dies" path was guarded (above, in Update); a dead
            // Player who was never operating the Drone could still press the button and launch
            // one, which this closes.
            if (Health != null && Health.IsDead)
                return false;

            if (usedThisRound || activeDrone != null)
                return false;

            usedThisRound = true;
            activeDrone = Instantiate(dronePrefab, transform.position, Quaternion.identity);
            activeDrone.Launch(input);
            return true;
        }

        /// <summary>Manual exit path for the same Drone button used to launch the one-shot skill.</summary>
        public bool StopOperating()
        {
            if (!IsOperatingDrone)
                return false;

            activeDrone.EndOperation();
            return true;
        }

        /// <summary>Hook for step 10's round loop to make the drone usable again each round.</summary>
        public void ResetForNewRound()
        {
            if (IsOperatingDrone)
                activeDrone.EndOperation();

            usedThisRound = false;
            activeDrone = null;
        }
    }
}
