using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SantaRush.Presentation.UI
{
    /// <summary>Small shared helpers for the UI scripts (formatting, easing, gamepad selection).</summary>
    internal static class UIUtil
    {
        /// <summary>Formats seconds as mm:ss, rounding up so "00:00" only shows at true zero.</summary>
        public static string Clock(float seconds) => Clock(Mathf.CeilToInt(Mathf.Max(0f, seconds)));

        public static string Clock(int totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
        }

        /// <summary>Ease-out with a small overshoot, x in 0..1.</summary>
        public static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float t = Mathf.Clamp01(x) - 1f;
            return 1f + c3 * t * t * t + c1 * t * t;
        }

        /// <summary>Selects the selectable for keyboard/gamepad navigation. Returns false if not possible yet.</summary>
        public static bool Select(Selectable selectable)
        {
            EventSystem es = EventSystem.current;
            if (es == null || selectable == null || !selectable.isActiveAndEnabled) return false;
            es.SetSelectedGameObject(selectable.gameObject);
            return true;
        }

        /// <summary>Clears the current selection if it lives under <paramref name="root"/>.</summary>
        public static void DeselectUnder(Transform root)
        {
            EventSystem es = EventSystem.current;
            if (es == null || root == null) return;
            GameObject selected = es.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(root)) es.SetSelectedGameObject(null);
        }
    }
}
