using SantaRush.Interfaces;
using UnityEngine;
using UnityEngine.UI;

namespace SantaRush.Presentation.UI
{
    /// <summary>Pause overlay buttons: Resume, Restart, Main Menu.</summary>
    [DisallowMultipleComponent]
    public sealed class PausePanelUI : MonoBehaviour
    {
        [Tooltip("Resumes the round. Selected for keyboard/gamepad when paused.")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;

        private ISantaRushGame _game;
        private bool _selectPending;

        private void Awake()
        {
            if (resumeButton != null) resumeButton.onClick.AddListener(OnResumeClicked);
            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
            if (menuButton != null) menuButton.onClick.AddListener(OnMenuClicked);
        }

        private void OnDestroy()
        {
            if (resumeButton != null) resumeButton.onClick.RemoveListener(OnResumeClicked);
            if (restartButton != null) restartButton.onClick.RemoveListener(OnRestartClicked);
            if (menuButton != null) menuButton.onClick.RemoveListener(OnMenuClicked);
        }

        private void OnEnable()
        {
            if (SantaRushServices.Game != null) Bind(SantaRushServices.Game);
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
            _selectPending = _game.State == GameState.Paused;
        }

        private void Unbind()
        {
            if (_game == null) return;
            _game.GameStateChanged -= OnGameStateChanged;
            _game = null;
        }

        private void OnGameStateChanged(GameStateChange change)
        {
            _selectPending = change.Current == GameState.Paused;
            if (!_selectPending) UIUtil.DeselectUnder(transform);
        }

        private void OnResumeClicked() => SantaRushServices.Game?.ResumeGame();

        private void OnRestartClicked() => SantaRushServices.Game?.RestartGame();

        private void OnMenuClicked() => SantaRushServices.Game?.ReturnToMainMenu();

        private void LateUpdate()
        {
            if (_selectPending && UIUtil.Select(resumeButton)) _selectPending = false;
        }
    }
}
