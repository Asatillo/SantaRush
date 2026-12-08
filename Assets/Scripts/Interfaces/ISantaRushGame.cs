using System;

namespace SantaRush.Interfaces
{
    /// <summary>
    /// Read-only view of the running game plus its events. This is the surface the
    /// presentation layer (HUD, menus, audio, VFX) should depend on.
    /// </summary>
    public interface IGameEvents
    {
        GameState State { get; }
        float TimeRemaining { get; }
        float TimeLimit { get; }
        DeliveryProgress Progress { get; }

        /// <summary>A new round has begun (after reset, state is Playing).</summary>
        event Action GameStarted;
        event Action<GameStateChange> GameStateChanged;
        event Action<TimerUpdate> TimerUpdated;
        event Action<DeliveryProgress> DeliveryProgressChanged;
        event Action<GiftDeliveredEvent> GiftDelivered;
        event Action<DeliveryRejectedEvent> DeliveryRejected;
        event Action<GameEndedEvent> GameEnded;
    }

    /// <summary>Commands the UI may issue (menu buttons, pause screen, end screen).</summary>
    public interface IGameCommands
    {
        /// <summary>Start a fresh round from MainMenu, Won or Lost.</summary>
        void StartGame();
        void PauseGame();
        void ResumeGame();
        void TogglePause();
        /// <summary>Reset everything (timer, houses, gifts, player) and start a new round.</summary>
        void RestartGame();
        /// <summary>Reset everything and go to MainMenu.</summary>
        void ReturnToMainMenu();
    }

    /// <summary>Full game API implemented by the gameplay GameManager.</summary>
    public interface ISantaRushGame : IGameEvents, IGameCommands
    {
    }
}
