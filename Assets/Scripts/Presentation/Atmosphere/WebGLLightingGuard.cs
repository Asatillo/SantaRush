using UnityEngine;

namespace SantaRush.Presentation.Atmosphere
{
    /// <summary>
    /// WebGL player only: disables realtime shadows and cookies on every light. URP 17.3 on WebGL fails all
    /// Lit draws when a shadow sampler is bound (see mailbox A?B #005/#008); desktop keeps its moon shadows.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class WebGLLightingGuard : MonoBehaviour
    {
        private void Awake()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer) return;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                l.shadows = LightShadows.None;
                l.cookie = null;
            }
        }
    }
}
