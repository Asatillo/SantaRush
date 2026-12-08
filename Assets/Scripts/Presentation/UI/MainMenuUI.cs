using SantaRush.Interfaces;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SantaRush.Presentation.UI
{
    /// <summary>Main menu: title/subtitle, Play and Quit buttons, gentle title animation.</summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuUI : MonoBehaviour
    {
        [Header("Text")]
        [Tooltip("Big title label.")]
        [SerializeField] private TMP_Text titleText;
        [Tooltip("Tagline under the title.")]
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private string titleString = "SANTA'S CHRISTMAS RUSH";
        [SerializeField] private string subtitleString = "Christmas is coming. Time is running out!";

        [Header("Buttons")]
        [Tooltip("Starts the game. Selected for keyboard/gamepad when the menu is shown.")]
        [SerializeField] private Button playButton;
        [Tooltip("Optional. Quits the application.")]
        [SerializeField] private Button quitButton;

        [Header("Title Animation (unscaled time)")]
        [Tooltip("Vertical bob amplitude in UI units.")]
        [SerializeField, Min(0f)] private float bobAmplitude = 8f;
        [Tooltip("Bob speed in radians per second.")]
        [SerializeField, Min(0f)] private float bobSpeed = 1.6f;
        [Tooltip("Scale pulse amount (0.03 = +/-3%).")]
        [SerializeField, Min(0f)] private float pulseAmount = 0.03f;
        [Tooltip("Pulse speed in radians per second.")]
        [SerializeField, Min(0f)] private float pulseSpeed = 2.2f;

        private ISantaRushGame _game;
        private RectTransform _titleRect;
        private Vector2 _titleBasePos;
        private Vector3 _titleBaseScale = Vector3.one;
        private bool _selectPending;

        private void Awake()
        {
            if (titleText != null)
            {
                if (!string.IsNullOrEmpty(titleString)) titleText.text = titleString;
                _titleRect = titleText.rectTransform;
                _titleBasePos = _titleRect.anchoredPosition;
                _titleBaseScale = _titleRect.localScale;
            }
            if (subtitleText != null && !string.IsNullOrEmpty(subtitleString)) subtitleText.text = subtitleString;
            if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
        }

        private void OnDestroy()
        {
            if (playButton != null) playButton.onClick.RemoveListener(OnPlayClicked);
            if (quitButton != null) quitButton.onClick.RemoveListener(OnQuitClicked);
        }

        private void OnEnable()
        {
            _selectPending = true; // no game yet => menu is shown
            if (SantaRushServices.Game != null) Bind(SantaRushServices.Game);
            SantaRushServices.GameRegistered += Bind;
        }

        private void OnDisable()
        {
            SantaRushServices.GameRegistered -= Bind;
            Unbind();
            if (_titleRect != null)
            {
                _titleRect.anchoredPosition = _titleBasePos;
                _titleRect.localScale = _titleBaseScale;
            }
        }

        private void Bind(ISantaRushGame game)
        {
            Unbind();
            _game = game;
            if (_game == null) return;
            _game.GameStateChanged += OnGameStateChanged;
            _selectPending = _game.State == GameState.MainMenu;
        }

        private void Unbind()
        {
            if (_game == null) return;
            _game.GameStateChanged -= OnGameStateChanged;
            _game = null;
        }

        private void OnGameStateChanged(GameStateChange change)
        {
            _selectPending = change.Current == GameState.MainMenu;
            if (!_selectPending) UIUtil.DeselectUnder(transform);
        }

        private void OnPlayClicked() => SantaRushServices.Game?.StartGame();

        private void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Update()
        {
            if (_titleRect == null) return;
            float t = Time.unscaledTime;
            _titleRect.anchoredPosition = _titleBasePos + new Vector2(0f, Mathf.Sin(t * bobSpeed) * bobAmplitude);
            _titleRect.localScale = _titleBaseScale * (1f + Mathf.Sin(t * pulseSpeed) * pulseAmount);
        }

        private void LateUpdate()
        {
            if (_selectPending && UIUtil.Select(playButton)) _selectPending = false;
        }
    }
}
