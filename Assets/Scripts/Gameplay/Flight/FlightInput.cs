using UnityEngine;
using UnityEngine.InputSystem;

namespace SantaRush.Gameplay
{
    /// <summary>Owned by A1. Reads the "Flight" action map (Move, Vertical, Boost).</summary>
    [DisallowMultipleComponent]
    public class FlightInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset inputActions;

        public Vector2 Move { get; }
        public float Vertical { get; }
        public bool BoostHeld { get; }
    }
}
