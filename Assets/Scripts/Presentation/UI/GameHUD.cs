using SantaRush.Interfaces;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SantaRush.Presentation.UI
{
    /// <summary>
    /// In-game HUD: countdown timer, gift counter + progress bar and boost meter.
    /// Purely displays what the game/boost events report.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameHUD : MonoBehaviour
    {
        [Header("Timer")]
        [Tooltip("Shows \"TIME: mm:ss\".")]
        [SerializeField] private TMP_Text timerText;
        [Tooltip("{0} = mm:ss.")]
        [SerializeField] private string timerFormat = "TIME: {0}";
        [SerializeField] private Color timerNormalColor = Color.white;
        [SerializeField] private Color timerWarningColor = new Color(1f, 0.22f, 0.18f, 1f);
        [Tooltip("Below this many seconds the timer turns red and pulses.")]
        [SerializeField, Min(0f)] private float warningThreshold = 15f;
        [Tooltip("Extra scale at the top of the warning pulse.")]
        [SerializeField, Min(0f)] private float warningPulseScale = 0.12f;
        [Tooltip("Warning pulse speed in radians per second.")]
        [SerializeField, Min(0f)] private float warningPulseSpeed = 6f;

        [Header("Gifts")]
        [Tooltip("Shows \"GIFTS: delivered / required\".")]
        [SerializeField] private TMP_Text giftsText;
        [Tooltip("{0} = delivered, {1} = required.")]
        [SerializeField] private string giftsFormat = "GIFTS: {0} / {1}";
        [Tooltip("Filled Image; fillAmount = DeliveryProgress.Normalized.")]
        [SerializeField] private Image progressFill;
        [Tooltip("How fast the progress bar catches up (fill units per second).")]
        [SerializeField, Min(0.01f)] private float progressFillSpeed = 2.5f;
        [Tooltip("Peak scale of the gift counter punch when a gift is delivered.")]
        [SerializeField, Min(1f)] private float punchScale = 1.35f;
        [SerializeField, Min(0.01f)] private float punchDuration = 0.35f;

        [Header("Boost")]
        [Tooltip("Filled Image; fillAmount = BoostState.Charge01.")]
        [SerializeField] private Image boostFill;
        [Tooltip("Shows BOOST / BOOSTING! / RECHARGING.")]
        [SerializeField] private TMP_Text boostLabel;
        [SerializeField] private string boostReadyText = "BOOST";
        [SerializeField] private string boostActiveText = "BOOSTING!";
        [SerializeField] private string boostRechargingText = "RECHARGING";
        [SerializeField] private Color boostReadyColor = new Color(1f, 0.84f, 0.25f, 1f);
        [SerializeField] private Color boostActiveColor = new Color(0.45f, 0.9f, 1f, 1f);
        [SerializeField] private Color boostCooldownColor = new Color(0.55f, 0.6f, 0.68f, 1f);

        private ISantaRushGame _game;
        private IBoostSource _boost;
        private GameState _state = GameState.MainMenu;
        private int _shownSeconds = int.MinValue;
        private bool _warning;
        private int _lastDelivered = -1;
        private float _progressTarget;
        private float _punchTime = float.MaxValue;
        private Vector3 _timerBaseScale = Vector3.one;
        private Vector3 _giftsBaseScale = Vector3.one;

        private void Awake()
        {
            if (timerText != null) _timerBaseScale = timerText.rectTransform.localScale;
            if (giftsText != null) _giftsBaseScale = giftsText.rectTransform.localScale;
        }

        private void OnEnable()
        {
            if (SantaRushServices.Game != null) Bind(SantaRushServices.Game);
            SantaRushServices.GameRegistered += Bind;

            if (SantaRushServices.Player != null) BindPlayer(SantaRushServices.Player);
            else ApplyBoost(new BoostState(false, 1f, 0f));
            SantaRushServices.PlayerRegistered += BindPlayer;
        }

        private void OnDisable()
        {
            SantaRushServices.GameRegistered -= Bind;
            SantaRushServices.PlayerRegistered -= BindPlayer;
            Unbind();
            UnbindBoost();
            if (timerText != null) timerText.rectTransform.localScale = _timerBaseScale;
            if (giftsText != null) giftsText.rectTransform.localScale = _giftsBaseScale;
            _punchTime = float.MaxValue;
        }

        // ---- Game binding ----

        private void Bind(ISantaRushGame game)
        {
            Unbind();
            _game = game;
            if (_game == null) return;
            _game.GameStateChanged += OnGameStateChanged;
            _game.TimerUpdated += OnTimerUpdated;
            _game.DeliveryProgressChanged += OnDeliveryProgressChanged;

            _state = _game.State;
            _shownSeconds = int.MinValue;
            ApplyTime(_game.TimeRemaining);
            _lastDelivered = -1;
            ApplyProgress(_game.Progress, false);
            if (progressFill != null) progressFill.fillAmount = _progressTarget;
        }

        private void Unbind()
        {
            if (_game == null) return;
            _game.GameStateChanged -= OnGameStateChanged;
            _game.TimerUpdated -= OnTimerUpdated;
            _game.DeliveryProgressChanged -= OnDeliveryProgressChanged;
            _game = null;
        }

        private void OnGameStateChanged(GameStateChange change) => _state = change.Current;

        private void OnTimerUpdated(TimerUpdate update) => ApplyTime(update.TimeRemaining);

        private void OnDeliveryProgressChanged(DeliveryProgress progress) => ApplyProgress(progress, true);

        // ---- Boost binding ----

        private void BindPlayer(IPlayerFlight player)
        {
            UnbindBoost();
            _boost = player as IBoostSource;
            if (_boost == null) return;
            _boost.BoostStateChanged += OnBoostStateChanged;
            ApplyBoost(_boost.Boost);
        }

        private void UnbindBoost()
        {
            if (_boost == null) return;
            _boost.BoostStateChanged -= OnBoostStateChanged;
            _boost = null;
        }

        private void OnBoostStateChanged(BoostState state) => ApplyBoost(state);

        // ---- Display ----

        private void ApplyTime(float timeRemaining)
        {
            int seconds = Mathf.CeilToInt(Mathf.Max(0f, timeRemaining));
            bool warning = timeRemaining < warningThreshold;
            if (seconds == _shownSeconds && warning == _warning) return;
            _warning = warning;
            _shownSeconds = seconds;
            if (timerText == null) return;
            timerText.text = string.Format(timerFormat, UIUtil.Clock(seconds));
            timerText.color = _warning ? timerWarningColor : timerNormalColor;
        }

        private void ApplyProgress(DeliveryProgress progress, bool animate)
        {
            if (giftsText != null) giftsText.text = string.Format(giftsFormat, progress.Delivered, progress.Required);
            if (animate && _lastDelivered >= 0 && progress.Delivered > _lastDelivered) _punchTime = 0f;
            _lastDelivered = progress.Delivered;
            _progressTarget = progress.Normalized;
            // Snap down on reset, animate up on delivery.
            if (progressFill != null && _progressTarget < progressFill.fillAmount) progressFill.fillAmount = _progressTarget;
        }

        private void ApplyBoost(BoostState boost)
        {
            string label;
            Color color;
            if (boost.IsBoosting) { label = boostActiveText; color = boostActiveColor; }
            else if (boost.IsReady) { label = boostReadyText; color = boostReadyColor; }
            else { label = boostRechargingText; color = boostCooldownColor; }

            if (boostFill != null)
            {
                boostFill.fillAmount = Mathf.Clamp01(boost.Charge01);
                boostFill.color = color;
            }
            if (boostLabel != null)
            {
                boostLabel.text = label;
                boostLabel.color = color;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (timerText != null)
            {
                float scale = 1f;
                if (_warning && _state == GameState.Playing)
                    scale += warningPulseScale * Mathf.Abs(Mathf.Sin(Time.unscaledTime * warningPulseSpeed));
                timerText.rectTransform.localScale = _timerBaseScale * scale;
            }

            if (giftsText != null && _punchTime < punchDuration)
            {
                _punchTime += dt;
                float k = 1f - Mathf.Clamp01(_punchTime / punchDuration);
                giftsText.rectTransform.localScale = _giftsBaseScale * (1f + (punchScale - 1f) * k * k);
            }

            if (progressFill != null && !Mathf.Approximately(progressFill.fillAmount, _progressTarget))
                progressFill.fillAmount = Mathf.MoveTowards(progressFill.fillAmount, _progressTarget, progressFillSpeed * dt);
        }
    }
}
