using SantaRush.Interfaces;
using TMPro;
using UnityEngine;

namespace SantaRush.Presentation.UI
{
    /// <summary>
    /// Pop-in / fade-out toast for deliveries ("Gift delivered! 3 more to go!") and a subtle
    /// "Already delivered!" hint. A new message restarts the animation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeliveryNotification : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Label that shows the message.")]
        [SerializeField] private TMP_Text messageText;
        [Tooltip("Optional. Fades this group instead of the text alpha (never blocks raycasts).")]
        [SerializeField] private CanvasGroup canvasGroup;
        [Tooltip("Optional. Transform that is scaled for the pop. Defaults to the message text.")]
        [SerializeField] private RectTransform animatedRoot;

        [Header("Messages")]
        [Tooltip("Cycled on each delivery.")]
        [SerializeField] private string[] deliveredMessages = { "Gift delivered!", "Merry Christmas!" };
        [Tooltip("Second line, {0} = deliveries still required.")]
        [SerializeField] private string remainingFormat = "<size=70%>{0} more to go!</size>";
        [Tooltip("Second line when no deliveries remain (empty = none).")]
        [SerializeField] private string allDoneMessage = "<size=70%>That's all of them!</size>";
        [SerializeField] private string alreadyDeliveredMessage = "Already delivered!";
        [SerializeField] private Color deliveredColor = new Color(1f, 0.92f, 0.45f, 1f);
        [SerializeField] private Color rejectedColor = new Color(0.85f, 0.88f, 0.95f, 1f);

        [Header("Animation (unscaled time)")]
        [Tooltip("Total on-screen time of a delivery message (s).")]
        [SerializeField, Min(0.1f)] private float deliveredDuration = 1.5f;
        [Tooltip("Total on-screen time of the 'already delivered' hint (s).")]
        [SerializeField, Min(0.1f)] private float rejectedDuration = 0.9f;
        [SerializeField, Min(0.01f)] private float popDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.45f;
        [Tooltip("Scale the pop starts from.")]
        [SerializeField, Min(0f)] private float popStartScale = 0.4f;
        [Tooltip("Peak scale/alpha of the subtle 'already delivered' hint.")]
        [SerializeField, Min(0f)] private float rejectedScale = 0.75f;
        [SerializeField, Range(0f, 1f)] private float rejectedAlpha = 0.7f;

        private ISantaRushGame _game;
        private int _messageIndex;
        private bool _active;
        private bool _isRejection;
        private float _time;
        private float _duration;
        private float _peakScale = 1f;
        private float _peakAlpha = 1f;
        private Vector3 _baseScale = Vector3.one;

        private RectTransform Target => animatedRoot != null ? animatedRoot : (messageText != null ? messageText.rectTransform : null);

        private void Awake()
        {
            if (canvasGroup != null)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            RectTransform target = Target;
            if (target != null) _baseScale = target.localScale;
        }

        private void OnEnable()
        {
            Hide();
            if (SantaRushServices.Game != null) Bind(SantaRushServices.Game);
            SantaRushServices.GameRegistered += Bind;
        }

        private void OnDisable()
        {
            SantaRushServices.GameRegistered -= Bind;
            Unbind();
            Hide();
        }

        private void Bind(ISantaRushGame game)
        {
            Unbind();
            _game = game;
            if (_game == null) return;
            _game.GiftDelivered += OnGiftDelivered;
            _game.DeliveryRejected += OnDeliveryRejected;
            _game.GameStarted += OnGameStarted;
            _game.GameStateChanged += OnGameStateChanged;
        }

        private void Unbind()
        {
            if (_game == null) return;
            _game.GiftDelivered -= OnGiftDelivered;
            _game.DeliveryRejected -= OnDeliveryRejected;
            _game.GameStarted -= OnGameStarted;
            _game.GameStateChanged -= OnGameStateChanged;
            _game = null;
        }

        private void OnGameStarted()
        {
            _messageIndex = 0;
            Hide();
        }

        private void OnGameStateChanged(GameStateChange change)
        {
            if (change.Current == GameState.MainMenu) Hide();
        }

        private void OnGiftDelivered(GiftDeliveredEvent e)
        {
            string headline = deliveredMessages != null && deliveredMessages.Length > 0
                ? deliveredMessages[_messageIndex++ % deliveredMessages.Length]
                : string.Empty;
            int remaining = Mathf.Max(0, e.Progress.Required - e.Progress.Delivered);
            string second = remaining > 0 ? string.Format(remainingFormat, remaining) : allDoneMessage;
            string text = string.IsNullOrEmpty(second) ? headline : headline + "\n" + second;
            Show(text, deliveredColor, deliveredDuration, 1f, 1f, false);
        }

        private void OnDeliveryRejected(DeliveryRejectedEvent e)
        {
            if (e.Reason != DeliveryRejectionReason.AlreadyDelivered) return;
            // Don't stomp on a fresh delivery message.
            if (_active && !_isRejection && _time < _duration * 0.6f) return;
            Show(alreadyDeliveredMessage, rejectedColor, rejectedDuration, rejectedScale, rejectedAlpha, true);
        }

        /// <summary>Shows a message with the pop/fade animation, restarting any running one.</summary>
        public void Show(string text, Color color, float duration, float peakScale, float peakAlpha, bool isRejection)
        {
            if (messageText == null) return;
            messageText.text = text;
            messageText.color = color;
            _duration = Mathf.Max(0.1f, duration);
            _peakScale = peakScale;
            _peakAlpha = peakAlpha;
            _isRejection = isRejection;
            _time = 0f;
            _active = true;
            Animate();
        }

        /// <summary>Immediately hides the notification.</summary>
        public void Hide()
        {
            _active = false;
            SetAlpha(0f);
            RectTransform target = Target;
            if (target != null) target.localScale = _baseScale;
        }

        private void Update()
        {
            if (!_active) return;
            _time += Time.unscaledDeltaTime;
            if (_time >= _duration) { Hide(); return; }
            Animate();
        }

        private void Animate()
        {
            float pop = Mathf.Clamp01(_time / popDuration);
            float scale = Mathf.LerpUnclamped(popStartScale, 1f, UIUtil.EaseOutBack(pop)) * _peakScale;
            RectTransform target = Target;
            if (target != null) target.localScale = _baseScale * scale;

            float fadeStart = Mathf.Max(0f, _duration - fadeDuration);
            float alpha = _time <= fadeStart ? 1f : 1f - Mathf.Clamp01((_time - fadeStart) / fadeDuration);
            alpha *= Mathf.Clamp01(pop * 2f);
            SetAlpha(alpha * _peakAlpha);
        }

        private void SetAlpha(float alpha)
        {
            if (canvasGroup != null) canvasGroup.alpha = alpha;
            else if (messageText != null) messageText.alpha = alpha;
        }
    }
}
