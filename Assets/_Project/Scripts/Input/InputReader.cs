using UnityEngine;
using UnityEngine.InputSystem;

namespace AngleZero.Input
{
    /// <summary>
    /// Thin wrapper around the generated input actions. Gameplay/rendering code reads
    /// Move/Aim through this component instead of touching the Input System directly,
    /// so input can be swapped (touch sticks, gamepad, replay) without touching game logic.
    /// </summary>
    public class InputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;

        private InputAction moveAction;
        private InputAction aimAction;

        public Vector2 MoveInput { get; private set; }
        public Vector2 AimInput { get; private set; }

        private void Awake()
        {
            var map = actions.FindActionMap("Gameplay", throwIfNotFound: true);
            moveAction = map.FindAction("Move", throwIfNotFound: true);
            aimAction = map.FindAction("Aim", throwIfNotFound: true);
        }

        private void OnEnable()
        {
            moveAction.Enable();
            aimAction.Enable();
        }

        private void OnDisable()
        {
            moveAction.Disable();
            aimAction.Disable();
        }

        private void Update()
        {
            MoveInput = moveAction.ReadValue<Vector2>();
            AimInput = aimAction.ReadValue<Vector2>();
        }
    }
}
