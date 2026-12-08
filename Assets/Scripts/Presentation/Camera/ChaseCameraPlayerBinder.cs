using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Presentation
{
    /// <summary>Points the ChaseCamera at the registered gameplay player and drives the boost FOV kick.</summary>
    [RequireComponent(typeof(ChaseCamera))]
    public class ChaseCameraPlayerBinder : MonoBehaviour
    {
        [Tooltip("Child of the player root used as the look target, if present.")]
        public string lookTargetPath = "PlayerVisual/Attach_CameraTarget";

        private ChaseCamera _camera;
        private IBoostSource _boost;

        private void Awake() => _camera = GetComponent<ChaseCamera>();

        private void OnEnable()
        {
            if (SantaRushServices.Player != null) Bind(SantaRushServices.Player);
            SantaRushServices.PlayerRegistered += Bind;
        }

        private void OnDisable()
        {
            SantaRushServices.PlayerRegistered -= Bind;
            Unbind();
        }

        private void Bind(IPlayerFlight player)
        {
            Unbind();
            if (player == null || player.Transform == null) return;
            _camera.target = player.Transform;
            var look = player.Transform.Find(lookTargetPath);
            _camera.lookTarget = look != null ? look : player.Transform;
            _boost = player;
            _boost.BoostStateChanged += OnBoost;
            OnBoost(_boost.Boost);
            _camera.SnapToTarget();
        }

        private void Unbind()
        {
            if (_boost != null) _boost.BoostStateChanged -= OnBoost;
            _boost = null;
        }

        private void OnBoost(BoostState state) => _camera.SetBoost(state.IsBoosting);
    }
}
