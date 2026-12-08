using System;
using System.Collections.Generic;
using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Core
{
    /// <summary>
    /// Engine-independent round state machine: state, countdown, delivery tracking, win/lose.
    /// Owned by A3. GameManager wraps it; tests drive it directly. Event order: see INTEGRATION_CONTRACT.md §6.
    /// </summary>
    public sealed class GameSession : ISantaRushGame
    {
        public GameSession(GameSettings settings) { throw new NotImplementedException(); }

        public GameSettings Settings { get; }
        public GameState State { get; }
        public float TimeRemaining { get; }
        public float TimeLimit { get; }
        public float ElapsedTime { get; }
        public DeliveryProgress Progress { get; }

        public event Action GameStarted;
        public event Action<GameStateChange> GameStateChanged;
        public event Action<TimerUpdate> TimerUpdated;
        public event Action<DeliveryProgress> DeliveryProgressChanged;
        public event Action<GiftDeliveredEvent> GiftDelivered;
        public event Action<DeliveryRejectedEvent> DeliveryRejected;
        public event Action<GameEndedEvent> GameEnded;

        /// <summary>Raised by RestartGame/ReturnToMainMenu after internal state is cleared and before any state-change event, so the scene can reset houses and the player.</summary>
        public event Action RoundReset;

        /// <summary>Replaces the set of known house IDs (clears deliveries). Returns IDs that were duplicated or empty (ignored).</summary>
        public IReadOnlyList<string> SetHouses(IEnumerable<string> houseIds) { throw new NotImplementedException(); }

        public bool IsDelivered(string houseId) { throw new NotImplementedException(); }

        /// <summary>
        /// Attempts a delivery. Returns null on success, otherwise the rejection reason (DeliveryRejected is raised).
        /// On success <paramref name="onAccepted"/> runs before any event so the house can mark itself delivered first.
        /// </summary>
        public DeliveryRejectionReason? TryDeliver(string houseId, Vector3 position, Action onAccepted = null) { throw new NotImplementedException(); }

        /// <summary>Advances the countdown while Playing. Negative/NaN deltas are ignored.</summary>
        public void Tick(float deltaTime) { throw new NotImplementedException(); }

        public void StartGame() { throw new NotImplementedException(); }
        public void PauseGame() { throw new NotImplementedException(); }
        public void ResumeGame() { throw new NotImplementedException(); }
        public void TogglePause() { throw new NotImplementedException(); }
        public void RestartGame() { throw new NotImplementedException(); }
        public void ReturnToMainMenu() { throw new NotImplementedException(); }
    }
}
