using SantaRush.Interfaces;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SantaRush.Presentation.UI
{
    /// <summary>End-of-round screen: win/lose title, delivery stats, Restart and Main Menu buttons.</summary>
    [DisallowMultipleComponent]
    public sealed class ResultsScreenUI : MonoBehaviour
    {
        [Header("Text")]
        [SerializeField] private TMP_Text titleText;
        [Tooltip("Shows gifts delivered and time left.")]
        [SerializeField] private TMP_Text statsText;
        [SerializeField] private string winTitle = "CHRISTMAS SAVED!";
        [SerializeField] private string loseTitle = "OH NO! CHRISTMAS IS RUNNING LATE!";
        [Tooltip("{0} = delivered, {1} = required, {2} = time left (mm:ss).")]
        [SerializeField] private string statsFormat = "Gifts delivered: {0} / {1}\nTime left: {2}";

        [Header("Buttons")]
        [Tooltip("Restarts the round. Selected for keyboard/gamepad when shown.")]
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;

        [Header("Colors")]
        [SerializeField] private Color winTitleColor = new Color(1f, 0.85f, 0.3f, 1f);
        [SerializeField] private Color loseTitleColor = new Color(1f, 0.35f, 0.3f, 1f);
        [Tooltip("Optional graphic (panel background/banner) tinted by result.")]
        [SerializeField] private Graphic accentGraphic;
        [SerializeField] private Color winAccentColor = new Color(0.1f, 0.45f, 0.25f, 0.9f);
        [SerializeField] private Color loseAccentColor = new Color(0.45f, 0.1f, 0.12f, 0.9f);

        [Header("Animation (unscaled time)")]
        [SerializeField, Min(0.01f)] private float titlePopDuration = 0.45f;
        [SerializeField, Min(0f)] private float titlePopStartScale = 0.6f;

        private ISantaRushGame _game;
        private bool _selectPending;
        private float _popTime = float.MaxValue;
        private Vector3 _titleBaseScale = Vector3.one;

        private void Awake()
        {
            if (titleText != null) _titleBaseScale = titleText.rectTransform.localScale;
            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
            if (menuButton != null) menuButton.onClick.AddListener(OnMenuClicked);
        }

        private void OnDestroy()
        {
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
            _popTime = float.MaxValue;
            if (titleText != null) titleText.rectTransform.localScale = _titleBaseScale;
        }

        private void Bind(ISantaRushGame game)
        {
            Unbind();
            _game = game;
            if (_game == null) return;
            _game.GameEnded += OnGameEnded;
            _game.GameStateChanged += OnGameStateChanged;
            GameState state = _game.State;
            if (state.IsEnded())
                Show(state == GameState.Won ? GameResult.Won : GameResult.Lost, _game.Progress, _game.TimeRemaining);
        }

        private void Unbind()
        {
            if (_game == null) return;
            _game.GameEnded -= OnGameEnded;
            _game.GameStateChanged -= OnGameStateChanged;
            _game = null;
        }

        private void OnGameEnded(GameEndedEvent e) => Show(e.Result, e.Progress, e.TimeRemaining);

        private void OnGameStateChanged(GameStateChange change)
        {
            if (change.Current.IsEnded()) return;
            _selectPending = false;
            UIUtil.DeselectUnder(transform);
        }

        /// <summary>Fills in the results for the given outcome and selects the Restart button.</summary>
        public void Show(GameResult result, DeliveryProgress progress, float timeRemaining)
        {
            bool won = result == GameResult.Won;
            if (titleText != null)
            {
                titleText.text = won ? winTitle : loseTitle;
                titleText.color = won ? winTitleColor : loseTitleColor;
            }
            if (statsText != null)
                statsText.text = string.Format(statsFormat, progress.Delivered, progress.Required, UIUtil.Clock(timeRemaining));
            if (accentGraphic != null) accentGraphic.color = won ? winAccentColor : loseAccentColor;

            _popTime = 0f;
            _selectPending = true;
        }

        private void OnRestartClicked() => SantaRushServices.Game?.RestartGame();

        private void OnMenuClicked() => SantaRushServices.Game?.ReturnToMainMenu();

        private void Update()
        {
            if (titleText == null || _popTime >= titlePopDuration) return;
            _popTime += Time.unscaledDeltaTime;
            float s = Mathf.LerpUnclamped(titlePopStartScale, 1f, UIUtil.EaseOutBack(_popTime / titlePopDuration));
            titleText.rectTransform.localScale = _titleBaseScale * s;
        }

        private void LateUpdate()
        {
            if (_selectPending && UIUtil.Select(restartButton)) _selectPending = false;
        }
    }
}
