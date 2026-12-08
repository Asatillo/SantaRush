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
        private GUIStyle hudTextStyle;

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

            var rowCount = 4 + (string.IsNullOrEmpty(message) ? 0 : 1) + (game == null ? 1 : 0);
            var previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(left - 8, top - 8, 492, rowCount * lineHeight + 16), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (hudTextStyle == null)
            {
                hudTextStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold
                };
                hudTextStyle.normal.textColor = Color.white;
            }

            var row = 0;
            GUI.Label(new Rect(left, top + lineHeight * row++, 460, lineHeight), $"State: {state}", hudTextStyle);
            GUI.Label(new Rect(left, top + lineHeight * row++, 460, lineHeight), $"Timer: {time / 60:00}:{time % 60:00}", hudTextStyle);
            GUI.Label(new Rect(left, top + lineHeight * row++, 460, lineHeight), $"Deliveries: {progress.Delivered}/{progress.Required}", hudTextStyle);
            GUI.Label(new Rect(left, top + lineHeight * row++, 460, lineHeight), boostSource != null
                ? $"Boost: {boost.Charge01:P0} {(boost.IsReady ? "Ready" : boost.IsBoosting ? "Boosting" : $"Cooldown {boost.CooldownRemaining:0.0}s")}"
                : "Boost: unavailable", hudTextStyle);
            if (!string.IsNullOrEmpty(message))
                GUI.Label(new Rect(left, top + lineHeight * row++, 460, lineHeight), message, hudTextStyle);
            if (game == null)
                GUI.Label(new Rect(left, top + lineHeight * row, 460, lineHeight), "Game service not registered", hudTextStyle);

            GUI.color = previousColor;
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
                outcomePrompt = "Won — press R to play again";
            else if (state == GameState.Lost)
                outcomePrompt = "Lost — press R to try again";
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
                ? "Won — press R to play again"
                : "Lost — press R to try again";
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
