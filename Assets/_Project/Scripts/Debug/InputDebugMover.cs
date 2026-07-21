using UnityEngine;
using AngleZero.Input;

namespace AngleZero.Debugging
{
    /// <summary>
    /// Step 1 verification only: proves the move/aim virtual sticks drive a transform
    /// independently (position from Move, facing from Aim). Not the real player controller.
    /// </summary>
    public class InputDebugMover : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private float moveSpeed = 4f;

        private void Update()
        {
            Vector2 move = input.MoveInput;
            transform.position += (Vector3)(move * moveSpeed * Time.deltaTime);

            Vector2 aim = input.AimInput;
            if (aim.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }
}
