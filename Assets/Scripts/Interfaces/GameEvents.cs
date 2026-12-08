namespace SantaRush.Interfaces
{
    public enum GameResult
    {
        Won = 0,
        Lost = 1,
    }

    /// <summary>Old and new state of a state transition.</summary>
    public readonly struct GameStateChange
    {
        public GameStateChange(GameState previous, GameState current)
        {
            Previous = previous;
            Current = current;
        }

        public GameState Previous { get; }
        public GameState Current { get; }

        public override string ToString() => $"{Previous} -> {Current}";
    }

    /// <summary>Countdown tick. Raised every frame while playing and on reset.</summary>
    public readonly struct TimerUpdate
    {
        public TimerUpdate(float timeRemaining, float timeLimit)
        {
            TimeRemaining = timeRemaining;
            TimeLimit = timeLimit;
        }

        /// <summary>Seconds left, never negative.</summary>
        public float TimeRemaining { get; }
        /// <summary>Round length in seconds.</summary>
        public float TimeLimit { get; }
        /// <summary>TimeRemaining / TimeLimit (1 = full, 0 = expired).</summary>
        public float Normalized => TimeLimit <= 0f ? 0f : TimeRemaining / TimeLimit;
    }

    /// <summary>Final result of a round. Raised exactly once per round.</summary>
    public readonly struct GameEndedEvent
    {
        public GameEndedEvent(GameResult result, DeliveryProgress progress, float timeRemaining, float elapsedTime)
        {
            Result = result;
            Progress = progress;
            TimeRemaining = timeRemaining;
            ElapsedTime = elapsedTime;
        }

        public GameResult Result { get; }
        public DeliveryProgress Progress { get; }
        public float TimeRemaining { get; }
        public float ElapsedTime { get; }
    }

    /// <summary>Boost state for HUD meters, camera FOV kicks, trails and SFX.</summary>
    public readonly struct BoostState
    {
        public BoostState(bool isBoosting, float charge01, float cooldownRemaining)
        {
            IsBoosting = isBoosting;
            Charge01 = charge01;
            CooldownRemaining = cooldownRemaining;
        }

        /// <summary>True while the boost is active.</summary>
        public bool IsBoosting { get; }
        /// <summary>Boost fuel 0..1 (1 = full).</summary>
        public float Charge01 { get; }
        /// <summary>Seconds until boost can be used again (0 = ready).</summary>
        public float CooldownRemaining { get; }
        public bool IsReady => !IsBoosting && CooldownRemaining <= 0f && Charge01 > 0f;
    }
}
