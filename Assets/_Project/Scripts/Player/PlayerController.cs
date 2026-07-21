using UnityEngine;
using AngleZero.Input;

namespace AngleZero.Player
{
    /// <summary>
    /// Twin-stick movement: position follows Move, facing follows Aim. The two are
    /// read independently every frame so moving and aiming never influence each other.
    /// </summary>
    public class PlayerController : MonoBehaviour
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
