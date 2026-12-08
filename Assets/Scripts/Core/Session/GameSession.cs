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
        private readonly GameSettings settings;
        private readonly int configuredTotalHouses;
        private readonly int configuredRequiredDeliveries;
        private readonly int giftsPerHouse;
        private readonly float timeLimit;
        private readonly HashSet<string> houseIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> deliveredHouseIds = new HashSet<string>(StringComparer.Ordinal);
        private GameState state = GameState.MainMenu;
        private int totalHouses;
        private int requiredDeliveries;
        private int totalGifts;
        private int giftsRemaining;
        private float timeRemaining;
        private float elapsedTime;
        private bool roundEnded;

        public GameSession(GameSettings settings)
        {
            this.settings = settings == null ? new GameSettings() : settings.Clone();
            configuredTotalHouses = Math.Max(1, this.settings.totalHouses);
            configuredRequiredDeliveries = this.settings.requiredDeliveries;
            giftsPerHouse = Math.Max(0, this.settings.giftsPerHouse);
            timeLimit = this.settings.timeLimitSeconds;
            totalHouses = configuredTotalHouses;
            requiredDeliveries = ClampRequired(configuredRequiredDeliveries, totalHouses);
            totalGifts = totalHouses * giftsPerHouse;
            giftsRemaining = totalGifts;
            timeRemaining = timeLimit;
        }

        public GameSettings Settings => settings.Clone();
        public GameState State => state;
        public float TimeRemaining => timeRemaining;
        public float TimeLimit => timeLimit;
        public float ElapsedTime => elapsedTime;
        public DeliveryProgress Progress => CreateProgress();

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
        public IReadOnlyList<string> SetHouses(IEnumerable<string> houseIds)
        {
            var ignored = new List<string>();
            this.houseIds.Clear();
            deliveredHouseIds.Clear();

            if (houseIds != null)
            {
                foreach (var houseId in houseIds)
                {
                    if (string.IsNullOrWhiteSpace(houseId) || !this.houseIds.Add(houseId))
                        ignored.Add(houseId);
                }
            }

            totalHouses = this.houseIds.Count > 0 ? this.houseIds.Count : configuredTotalHouses;
            requiredDeliveries = ClampRequired(configuredRequiredDeliveries, totalHouses);
            totalGifts = totalHouses * giftsPerHouse;
            giftsRemaining = totalGifts;
            return ignored;
        }

        public bool IsDelivered(string houseId) => deliveredHouseIds.Contains(houseId);

        /// <summary>
        /// Attempts a delivery. Returns null on success, otherwise the rejection reason (DeliveryRejected is raised).
        /// On success <paramref name="onAccepted"/> runs before any event so the house can mark itself delivered first.
        /// </summary>
        public DeliveryRejectionReason? TryDeliver(string houseId, Vector3 position, Action onAccepted = null)
        {
            if (state != GameState.Playing)
            {
                if (state == GameState.Paused)
                    DeliveryRejected?.Invoke(new DeliveryRejectedEvent(houseId, position, DeliveryRejectionReason.GameNotRunning));
                return DeliveryRejectionReason.GameNotRunning;
            }

            if (string.IsNullOrWhiteSpace(houseId) || !houseIds.Contains(houseId))
                return Reject(houseId, position, DeliveryRejectionReason.UnknownHouse);

            if (deliveredHouseIds.Contains(houseId))
                return Reject(houseId, position, DeliveryRejectionReason.AlreadyDelivered);

            if (giftsRemaining <= 0)
                return Reject(houseId, position, DeliveryRejectionReason.NoGiftsRemaining);

            deliveredHouseIds.Add(houseId);
            var previousState = state;
            var deliveredCount = deliveredHouseIds.Count;
            giftsRemaining--;
            var won = deliveredCount >= requiredDeliveries && !roundEnded;
            if (won)
            {
                state = GameState.Won;
                roundEnded = true;
            }

            onAccepted?.Invoke();
            var progress = CreateProgress();
            GiftDelivered?.Invoke(new GiftDeliveredEvent(houseId, position, progress, timeRemaining));
            DeliveryProgressChanged?.Invoke(progress);
            if (won)
            {
                GameStateChanged?.Invoke(new GameStateChange(previousState, GameState.Won));
                GameEnded?.Invoke(new GameEndedEvent(GameResult.Won, progress, timeRemaining, elapsedTime));
            }
            return null;
        }

        /// <summary>Advances the countdown while Playing. Negative/NaN deltas are ignored.</summary>
        public void Tick(float deltaTime)
        {
            if (state != GameState.Playing || deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                return;

            var consumed = Math.Min(deltaTime, Math.Max(0f, timeRemaining));
            timeRemaining = Math.Max(0f, timeRemaining - deltaTime);
            elapsedTime += consumed;
            var timedOut = timeRemaining <= 0f && !roundEnded;
            var previousState = state;
            if (timedOut)
            {
                state = GameState.Lost;
                roundEnded = true;
            }

            TimerUpdated?.Invoke(new TimerUpdate(timeRemaining, timeLimit));
            if (timedOut)
            {
                var progress = CreateProgress();
                GameStateChanged?.Invoke(new GameStateChange(previousState, GameState.Lost));
                GameEnded?.Invoke(new GameEndedEvent(GameResult.Lost, progress, timeRemaining, elapsedTime));
            }
        }

        public void StartGame()
        {
            if (state != GameState.MainMenu)
                return;

            ResetRoundData();
            var previousState = state;
            state = GameState.Playing;
            GameStateChanged?.Invoke(new GameStateChange(previousState, state));
            TimerUpdated?.Invoke(new TimerUpdate(timeRemaining, timeLimit));
            DeliveryProgressChanged?.Invoke(CreateProgress());
            GameStarted?.Invoke();
        }

        public void PauseGame()
        {
            if (state != GameState.Playing)
                return;

            var previousState = state;
            state = GameState.Paused;
            GameStateChanged?.Invoke(new GameStateChange(previousState, state));
        }

        public void ResumeGame()
        {
            if (state != GameState.Paused)
                return;

            var previousState = state;
            state = GameState.Playing;
            GameStateChanged?.Invoke(new GameStateChange(previousState, state));
        }

        public void TogglePause()
        {
            if (state == GameState.Playing)
                PauseGame();
            else if (state == GameState.Paused)
                ResumeGame();
        }

        public void RestartGame()
        {
            if (state == GameState.MainMenu)
            {
                StartGame();
                return;
            }

            if (state != GameState.Playing && state != GameState.Paused && !state.IsEnded())
                return;

            var previousState = state;
            ResetRoundData();
            state = GameState.Playing;
            RoundReset?.Invoke();
            GameStateChanged?.Invoke(new GameStateChange(previousState, state));
            TimerUpdated?.Invoke(new TimerUpdate(timeRemaining, timeLimit));
            DeliveryProgressChanged?.Invoke(CreateProgress());
            GameStarted?.Invoke();
        }

        public void ReturnToMainMenu()
        {
            if (state == GameState.MainMenu)
                return;

            var previousState = state;
            ResetRoundData();
            state = GameState.MainMenu;
            RoundReset?.Invoke();
            GameStateChanged?.Invoke(new GameStateChange(previousState, state));
            TimerUpdated?.Invoke(new TimerUpdate(timeRemaining, timeLimit));
            DeliveryProgressChanged?.Invoke(CreateProgress());
        }

        private DeliveryRejectionReason Reject(string houseId, Vector3 position, DeliveryRejectionReason reason)
        {
            DeliveryRejected?.Invoke(new DeliveryRejectedEvent(houseId, position, reason));
            return reason;
        }

        private void ResetRoundData()
        {
            deliveredHouseIds.Clear();
            giftsRemaining = totalGifts;
            timeRemaining = timeLimit;
            elapsedTime = 0f;
            roundEnded = false;
        }

        private DeliveryProgress CreateProgress()
        {
            return new DeliveryProgress(deliveredHouseIds.Count, requiredDeliveries, totalHouses, giftsRemaining);
        }

        private static int ClampRequired(int required, int houses)
        {
            return Math.Min(Math.Max(1, required), Math.Max(1, houses));
        }
    }
}
