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
        private InputAction peekAction;
        private InputAction droneAction;
        private InputAction interactAction;
        private InputAction fireAction;
        private InputAction breachItemAction;

        public Vector2 MoveInput { get; private set; }
        public Vector2 AimInput { get; private set; }
        public bool PeekHeld { get; private set; }
        public bool DroneActivatePressed { get; private set; }
        public bool InteractHeld { get; private set; }
        public bool FireHeld { get; private set; }
        public bool BreachItemPressed { get; private set; }

        private void Awake()
        {
            var map = actions.FindActionMap("Gameplay", throwIfNotFound: true);
            moveAction = map.FindAction("Move", throwIfNotFound: true);
            aimAction = map.FindAction("Aim", throwIfNotFound: true);
            peekAction = map.FindAction("Peek", throwIfNotFound: true);
            droneAction = map.FindAction("Drone", throwIfNotFound: true);
            interactAction = map.FindAction("Interact", throwIfNotFound: true);
            fireAction = map.FindAction("Fire", throwIfNotFound: true);
            breachItemAction = map.FindAction("BreachItem", throwIfNotFound: true);
        }

        private void OnEnable()
        {
            moveAction.Enable();
            aimAction.Enable();
            peekAction.Enable();
            droneAction.Enable();
            interactAction.Enable();
            fireAction.Enable();
            breachItemAction.Enable();
        }

        private void OnDisable()
        {
            moveAction.Disable();
            aimAction.Disable();
            peekAction.Disable();
            droneAction.Disable();
            interactAction.Disable();
            fireAction.Disable();
            breachItemAction.Disable();
        }

        private void Update()
        {
            MoveInput = moveAction.ReadValue<Vector2>();
            AimInput = aimAction.ReadValue<Vector2>();
            PeekHeld = peekAction.IsPressed();
            DroneActivatePressed = droneAction.WasPressedThisFrame();
            InteractHeld = interactAction.IsPressed();
            FireHeld = fireAction.IsPressed();
            BreachItemPressed = breachItemAction.WasPressedThisFrame();
        }
    }
}
