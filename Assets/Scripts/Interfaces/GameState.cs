namespace SantaRush.Interfaces
{
    /// <summary>High-level state of a Santa's Christmas Rush round.</summary>
    public enum GameState
    {
        MainMenu = 0,
        Playing = 1,
        Paused = 2,
        Won = 3,
        Lost = 4,
    }

    public static class GameStateExtensions
    {
        public static bool IsEnded(this GameState state) => state == GameState.Won || state == GameState.Lost;
    }
}
