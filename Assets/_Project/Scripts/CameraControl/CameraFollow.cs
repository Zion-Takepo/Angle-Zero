using UnityEngine;

namespace AngleZero.CameraControl
{
    /// <summary>
    /// Fix 5: the Main Camera has been fixed at the origin since step 1. Keeps the camera
    /// centered on the target (the player) every frame so the character stays on screen as it
    /// moves, instead of an eased/lagging follow -- simplicity and an exact guarantee over
    /// tunable smoothing that has no interactive session available to tune it against.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = Vector2.zero;

        private void LateUpdate()
        {
            Tick();
        }

        /// <summary>Exposed separately from LateUpdate so tests can drive it deterministically.</summary>
        public void Tick()
        {
            if (target == null)
                return;

            Vector3 targetPosition = target.position;
            transform.position = new Vector3(targetPosition.x + offset.x, targetPosition.y + offset.y, transform.position.z);
        }
    }
}
