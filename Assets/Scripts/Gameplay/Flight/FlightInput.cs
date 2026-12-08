using UnityEngine;
using UnityEngine.InputSystem;

namespace SantaRush.Gameplay
{
    /// <summary>Owned by A1. Reads the "Flight" action map (Move, Vertical, Boost).</summary>
    [DisallowMultipleComponent]
    public class FlightInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset inputActions;

        private InputAction moveAction;
        private InputAction verticalAction;
        private InputAction boostAction;
        private bool hasSimulatedInput;
        private Vector2 simulatedMove;
        private float simulatedVertical;
        private bool simulatedBoost;

        public Vector2 Move
        {
            get
            {
                if (hasSimulatedInput)
                    return simulatedMove;
                if (inputActions != null)
                    return moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;

                var keyboard = Keyboard.current;
                if (keyboard == null)
                    return Vector2.zero;
                return new Vector2(
                    (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                    (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
            }
        }

        public float Vertical
        {
            get
            {
                if (hasSimulatedInput)
                    return simulatedVertical;
                if (inputActions != null)
                    return verticalAction != null ? verticalAction.ReadValue<float>() : 0f;

                var keyboard = Keyboard.current;
                if (keyboard == null)
                    return 0f;
                return (keyboard.spaceKey.isPressed ? 1f : 0f) - (keyboard.leftCtrlKey.isPressed ? 1f : 0f);
            }
        }

        public bool BoostHeld
        {
            get
            {
                if (hasSimulatedInput)
                    return simulatedBoost;
                if (inputActions != null)
                    return boostAction != null && boostAction.IsPressed();

                var keyboard = Keyboard.current;
                return keyboard != null && keyboard.leftShiftKey.isPressed;
            }
        }

        private void Awake()
        {
            FindActions();
        }

        private void OnEnable()
        {
            FindActions();
            moveAction?.Enable();
            verticalAction?.Enable();
            boostAction?.Enable();
        }

        private void OnDisable()
        {
            moveAction?.Disable();
            verticalAction?.Disable();
            boostAction?.Disable();
        }

        public void SetSimulatedInput(Vector2 move, float vertical, bool boost)
        {
            hasSimulatedInput = true;
            simulatedMove = move;
            simulatedVertical = vertical;
            simulatedBoost = boost;
        }

        public void ClearSimulatedInput()
        {
            hasSimulatedInput = false;
            simulatedMove = Vector2.zero;
            simulatedVertical = 0f;
            simulatedBoost = false;
        }

        private void FindActions()
        {
            if (inputActions == null)
                return;

            moveAction = inputActions.FindAction("Flight/Move", false);
            verticalAction = inputActions.FindAction("Flight/Vertical", false);
            boostAction = inputActions.FindAction("Flight/Boost", false);
        }
    }
}
