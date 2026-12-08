using System;
using SantaRush.Presentation.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SantaRush.Presentation.UI
{
    /// <summary>
    /// Juice for a Button: scales up while hovered or selected (mouse and gamepad), dips while
    /// pressed, and plays the UI click through <see cref="GameAudio"/> when clicked.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UIButtonFeedback : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
        ISelectHandler, IDeselectHandler
    {
        /// <summary>Raised whenever any button with this component is clicked.</summary>
        public static event Action AnyButtonClicked;

        [Tooltip("Optional. Transform to scale. Defaults to this RectTransform.")]
        [SerializeField] private RectTransform target;
        [Tooltip("Scale while hovered or selected.")]
        [SerializeField, Min(0f)] private float highlightScale = 1.08f;
        [Tooltip("Scale while the pointer is held down.")]
        [SerializeField, Min(0f)] private float pressedScale = 0.95f;
        [Tooltip("Exponential sharpness of the scale animation (unscaled time).")]
        [SerializeField, Min(0f)] private float sharpness = 14f;
        [Tooltip("Play GameAudio's UI click on click.")]
        [SerializeField] private bool playClickSound = true;

        private Button _button;
        private Vector3 _baseScale = Vector3.one;
        private bool _hovered, _selected, _pressed;

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (target == null) target = transform as RectTransform;
            if (target != null) _baseScale = target.localScale;
            if (_button != null) _button.onClick.AddListener(OnClicked);
        }

        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(OnClicked);
        }

        private void OnDisable()
        {
            _hovered = _selected = _pressed = false;
            if (target != null) target.localScale = _baseScale;
        }

        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; _pressed = false; }
        public void OnPointerDown(PointerEventData eventData) => _pressed = true;
        public void OnPointerUp(PointerEventData eventData) => _pressed = false;
        public void OnSelect(BaseEventData eventData) => _selected = true;
        public void OnDeselect(BaseEventData eventData) => _selected = false;

        private void OnClicked()
        {
            if (playClickSound)
            {
                GameAudio sfx = GameAudio.Instance;
                if (sfx != null) sfx.PlayUIClick();
            }
            AnyButtonClicked?.Invoke();
        }

        private void Update()
        {
            if (target == null) return;
            bool interactable = _button == null || _button.IsInteractable();
            float goal = 1f;
            if (interactable)
            {
                if (_pressed) goal = pressedScale;
                else if (_hovered || _selected) goal = highlightScale;
            }
            float k = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            target.localScale = Vector3.Lerp(target.localScale, _baseScale * goal, k);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AnyButtonClicked = null;
    }
}
