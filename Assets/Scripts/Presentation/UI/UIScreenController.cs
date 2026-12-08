using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Presentation.UI
{
    /// <summary>
    /// Shows the right screen for the current <see cref="GameState"/> by fading CanvasGroups.
    /// MainMenu -> main menu, Playing -> HUD, Paused -> HUD + pause panel, Won/Lost -> results.
    /// Screens stay active (only alpha/interactable change) so their scripts keep receiving events.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIScreenController : MonoBehaviour
    {
        [Header("Screens")]
        [Tooltip("Main menu screen, visible in MainMenu.")]
        [SerializeField] private CanvasGroup mainMenu;
        [Tooltip("In-game HUD, visible in Playing and Paused.")]
        [SerializeField] private CanvasGroup hud;
        [Tooltip("Results screen, visible in Won and Lost.")]
        [SerializeField] private CanvasGroup results;
        [Tooltip("Pause overlay, visible in Paused.")]
        [SerializeField] private CanvasGroup pausePanel;

        [Header("Fading")]
        [Tooltip("Fade duration in seconds (unscaled time, works while paused).")]
        [SerializeField, Min(0f)] private float fadeDuration = 0.25f;

        private const int MainMenuIndex = 0, HudIndex = 1, ResultsIndex = 2, PauseIndex = 3;

        private CanvasGroup[] _groups;
        private readonly float[] _targets = new float[4];
        private ISantaRushGame _game;

        /// <summary>The state the screens currently reflect.</summary>
        public GameState ShownState { get; private set; } = GameState.MainMenu;

        private void Awake()
        {
            _groups = new[] { mainMenu, hud, results, pausePanel };
        }

        private void OnEnable()
        {
            if (SantaRushServices.Game != null) Bind(SantaRushServices.Game);
            else ShowState(GameState.MainMenu, true);
            SantaRushServices.GameRegistered += Bind;
        }

        private void OnDisable()
        {
            SantaRushServices.GameRegistered -= Bind;
            Unbind();
        }

        private void Bind(ISantaRushGame game)
        {
            Unbind();
            _game = game;
            if (_game == null) return;
            _game.GameStateChanged += OnGameStateChanged;
            ShowState(_game.State, true);
        }

        private void Unbind()
        {
            if (_game == null) return;
            _game.GameStateChanged -= OnGameStateChanged;
            _game = null;
        }

        private void OnGameStateChanged(GameStateChange change) => ShowState(change.Current, false);

        /// <summary>Shows the screens for <paramref name="state"/>; <paramref name="instant"/> skips the fade.</summary>
        public void ShowState(GameState state, bool instant)
        {
            ShownState = state;
            SetTarget(MainMenuIndex, state == GameState.MainMenu, instant);
            SetTarget(HudIndex, state == GameState.Playing || state == GameState.Paused, instant);
            SetTarget(ResultsIndex, state.IsEnded(), instant);
            SetTarget(PauseIndex, state == GameState.Paused, instant);
        }

        private void SetTarget(int index, bool visible, bool instant)
        {
            float target = visible ? 1f : 0f;
            _targets[index] = target;
            CanvasGroup group = _groups != null ? _groups[index] : null;
            if (group == null) return;
            group.interactable = visible;
            group.blocksRaycasts = visible;
            if (instant || fadeDuration <= 0f) group.alpha = target;
        }

        private void Update()
        {
            if (_groups == null) return;
            float step = fadeDuration > 0f ? Time.unscaledDeltaTime / fadeDuration : 1f;
            for (int i = 0; i < _groups.Length; i++)
            {
                CanvasGroup group = _groups[i];
                if (group == null || Mathf.Approximately(group.alpha, _targets[i])) continue;
                group.alpha = Mathf.MoveTowards(group.alpha, _targets[i], step);
            }
        }
    }
}
