using UnityEngine;
using AngleZero.Map;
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
    ///
    /// Step 12-9: <see cref="clampToMapBounds"/> keeps the camera's own viewport inside
    /// MapLayoutCatalog.LaunchMap so it never shows the void past the map edge when the
    /// target nears a boundary. Defaults to off so every pre-existing synthetic test rig here
    /// (built with arbitrary, unbounded coordinates) keeps its exact unclamped follow behaviour;
    /// only the real Phase1 scene's Main Camera opts in (Step12_9CameraBootstrap).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = Vector2.zero;
        [SerializeField] private DroneOperator droneOperator;
        [SerializeField] private bool clampToMapBounds = false;

        private Camera cachedCamera;
        private Camera AttachedCamera => cachedCamera ??= GetComponent<Camera>();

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
            float x = targetPosition.x + offset.x;
            float y = targetPosition.y + offset.y;

            if (clampToMapBounds)
            {
                MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
                float halfHeight = AttachedCamera.orthographicSize;
                float halfWidth = halfHeight * AttachedCamera.aspect;
                x = ClampAxis(x, layout.MinimumX, layout.MaximumX, halfWidth);
                y = ClampAxis(y, layout.MinimumY, layout.MaximumY, halfHeight);
            }

            transform.position = new Vector3(x, y, transform.position.z);
        }

        private static float ClampAxis(float value, float min, float max, float halfExtent)
        {
            float lower = min + halfExtent;
            float upper = max - halfExtent;
            // The viewport is wider/taller than the map on this axis: no position keeps the
            // camera's edge inside the map, so just center on the map instead of clamping.
            if (lower > upper)
                return (min + max) * 0.5f;
            return Mathf.Clamp(value, lower, upper);
        }
    }
}
