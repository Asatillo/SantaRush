using System;
using System.Collections.Generic;
using SantaRush.Core;
using SantaRush.Interfaces;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SantaRush.Gameplay
{
    /// <summary>Owned by A3. Scene host for GameSession; implements the public contract. See INTEGRATION_CONTRACT.md §7, §10.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour, ISantaRushGame, IDeliveryReceiver
    {
        [SerializeField] private GameSettings settings = new GameSettings();
        [SerializeField] private PlayerController player;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private List<HouseDeliveryPoint> houses = new List<HouseDeliveryPoint>();
        [SerializeField] private bool startInMainMenu = true;

        public GameSession Session { get; }
        public GameState State { get; }
        public float TimeRemaining { get; }
        public float TimeLimit { get; }
        public DeliveryProgress Progress { get; }

        public event Action GameStarted;
        public event Action<GameStateChange> GameStateChanged;
        public event Action<TimerUpdate> TimerUpdated;
        public event Action<DeliveryProgress> DeliveryProgressChanged;
        public event Action<GiftDeliveredEvent> GiftDelivered;
        public event Action<DeliveryRejectedEvent> DeliveryRejected;
        public event Action<GameEndedEvent> GameEnded;

        public DeliveryRejectionReason? TryDeliver(HouseDeliveryPoint point) { throw new NotImplementedException(); }

        public void StartGame() { throw new NotImplementedException(); }
        public void PauseGame() { throw new NotImplementedException(); }
        public void ResumeGame() { throw new NotImplementedException(); }
        public void TogglePause() { throw new NotImplementedException(); }
        public void RestartGame() { throw new NotImplementedException(); }
        public void ReturnToMainMenu() { throw new NotImplementedException(); }
    }
}
