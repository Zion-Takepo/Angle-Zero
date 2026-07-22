using UnityEngine;
using AngleZero.Player;

namespace AngleZero.CameraControl
{
    /// <summary>
    /// Fix 5: the Main Camera has been fixed at the origin since step 1. Keeps the camera
    /// centered on the target (the player) every frame so the character stays on screen as it
    /// moves, instead of an eased/lagging follow -- simplicity and an exact guarantee over
    /// tunable smoothing that has no interactive session available to tune it against.
    ///
    /// Fix (ドローン操作中のカメラ): while <see cref="droneOperator"/> reports
    /// <see cref="DroneOperator.IsOperatingDrone"/>, follows the drone instead of the player, so
    /// the player can actually see what the drone is scouting (spec 6.1's whole point). Reverts
    /// to the player automatically the instant operation ends -- duration running out or the
    /// drone being destroyed both flip IsOperatingDrone back to false on their own -- rather than
    /// needing an explicit "operation ended" notification.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = Vector2.zero;
        [SerializeField] private DroneOperator droneOperator;

        private void LateUpdate()
        {
            Tick();
        }

        /// <summary>Exposed separately from LateUpdate so tests can drive it deterministically.</summary>
        public void Tick()
        {
            Transform effectiveTarget = droneOperator != null && droneOperator.IsOperatingDrone
                ? droneOperator.ActiveDroneTransform
                : target;

            if (effectiveTarget == null)
                return;

            Vector3 targetPosition = effectiveTarget.position;
            transform.position = new Vector3(targetPosition.x + offset.x, targetPosition.y + offset.y, transform.position.z);
        }
    }
}
