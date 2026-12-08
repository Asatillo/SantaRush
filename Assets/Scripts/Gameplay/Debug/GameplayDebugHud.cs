using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Gameplay.DebugTools
{
    [DisallowMultipleComponent]
    public class GameplayDebugHud : MonoBehaviour
    {
        private ISantaRushGame game;
        private IBoostSource boostSource;
        private GameState state;
        private float timeRemaining;
        private DeliveryProgress progress;
        private BoostState boost;
        private string outcomePrompt;

        private void OnEnable()
        {
            SantaRushServices.GameRegistered += HandleGameRegistered;
            SantaRushServices.PlayerRegistered += HandlePlayerRegistered;
            HandleGameRegistered(SantaRushServices.Game);
            HandlePlayerRegistered(SantaRushServices.Player);
        }

        private void OnDisable()
        {
            SantaRushServices.GameRegistered -= HandleGameRegistered;
            SantaRushServices.PlayerRegistered -= HandlePlayerRegistered;
            UnbindGame();
            UnbindBoostSource();
        }

        private void OnGUI()
        {
            const int left = 16;
            const int top = 16;
            const int lineHeight = 24;
            var time = Mathf.CeilToInt(Mathf.Max(0f, timeRemaining));
            var message = !string.IsNullOrEmpty(outcomePrompt)
                ? outcomePrompt
                : state == GameState.Paused ? "Paused — Esc to resume / R to restart" : string.Empty;

            GUI.Label(new Rect(left, top, 420, lineHeight), $"State: {state}");
            GUI.Label(new Rect(left, top + lineHeight, 420, lineHeight), $"Timer: {time / 60:00}:{time % 60:00}");
            GUI.Label(new Rect(left, top + lineHeight * 2, 420, lineHeight), $"Deliveries: {progress.Delivered}/{progress.Required}");
            GUI.Label(new Rect(left, top + lineHeight * 3, 420, lineHeight), boostSource != null
                ? $"Boost: {boost.Charge01:P0} {(boost.IsReady ? "Ready" : boost.IsBoosting ? "Boosting" : $"Cooldown {boost.CooldownRemaining:0.0}s")}"
                : "Boost: unavailable");
            if (!string.IsNullOrEmpty(message))
                GUI.Label(new Rect(left, top + lineHeight * 4, 460, lineHeight), message);
            if (game == null)
                GUI.Label(new Rect(left, top + lineHeight * 5, 420, lineHeight), "Game service not registered");
        }

        private void HandleGameRegistered(ISantaRushGame value)
        {
            UnbindGame();
            game = value;
            if (game == null)
                return;

            state = game.State;
            timeRemaining = game.TimeRemaining;
            progress = game.Progress;
            game.GameStarted += HandleGameStarted;
            game.GameStateChanged += HandleGameStateChanged;
            game.TimerUpdated += HandleTimerUpdated;
            game.DeliveryProgressChanged += HandleProgressChanged;
            game.GameEnded += HandleGameEnded;
            if (state == GameState.Won)
                outcomePrompt = "Won — press R to restart / Esc pause";
            else if (state == GameState.Lost)
                outcomePrompt = "Lost — press R to restart / Esc pause";
            else
                outcomePrompt = string.Empty;
        }

        private void HandlePlayerRegistered(IPlayerFlight value)
        {
            UnbindBoostSource();
            boostSource = value as IBoostSource;
            if (boostSource == null)
                return;

            boost = boostSource.Boost;
            boostSource.BoostStateChanged += HandleBoostStateChanged;
        }

        private void HandleGameStarted()
        {
            state = GameState.Playing;
            outcomePrompt = string.Empty;
        }

        private void HandleGameStateChanged(GameStateChange change)
        {
            state = change.Current;
        }

        private void HandleGameEnded(GameEndedEvent ended)
        {
            outcomePrompt = ended.Result == GameResult.Won
                ? "Won — press R to restart / Esc pause"
                : "Lost — press R to restart / Esc pause";
        }

        private void HandleTimerUpdated(TimerUpdate update)
        {
            timeRemaining = update.TimeRemaining;
        }

        private void HandleProgressChanged(DeliveryProgress value)
        {
            progress = value;
        }

        private void HandleBoostStateChanged(BoostState value)
        {
            boost = value;
        }

        private void UnbindGame()
        {
            if (game == null)
                return;
            game.GameStarted -= HandleGameStarted;
            game.GameStateChanged -= HandleGameStateChanged;
            game.TimerUpdated -= HandleTimerUpdated;
            game.DeliveryProgressChanged -= HandleProgressChanged;
            game.GameEnded -= HandleGameEnded;
            game = null;
        }

        private void UnbindBoostSource()
        {
            if (boostSource == null)
                return;
            boostSource.BoostStateChanged -= HandleBoostStateChanged;
            boostSource = null;
        }
    }
}
