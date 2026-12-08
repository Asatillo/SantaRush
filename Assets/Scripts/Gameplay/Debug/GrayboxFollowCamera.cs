using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Gameplay.DebugTools
{
    [DisallowMultipleComponent]
    public class GrayboxFollowCamera : MonoBehaviour
    {
        [SerializeField] private float distance = 16f;
        [SerializeField] private float height = 8f;
        [SerializeField] private float lookHeight = 2f;
        [SerializeField] private float responsiveness = 5f;

        private IPlayerFlight player;

        private void OnEnable()
        {
            SantaRushServices.PlayerRegistered += HandlePlayerRegistered;
            HandlePlayerRegistered(SantaRushServices.Player);
        }

        private void OnDisable()
        {
            SantaRushServices.PlayerRegistered -= HandlePlayerRegistered;
            player = null;
        }

        private void LateUpdate()
        {
            if (!IsAlive(player))
                return;

            var target = player.Transform;
            if (target == null)
                return;

            var desiredPosition = target.position - target.forward * distance + Vector3.up * height;
            var blend = 1f - Mathf.Exp(-responsiveness * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, blend);
            var lookTarget = target.position + Vector3.up * lookHeight;
            var desiredRotation = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, blend);
        }

        private void HandlePlayerRegistered(IPlayerFlight value)
        {
            player = IsAlive(value) ? value : null;
        }

        private static bool IsAlive(IPlayerFlight value)
        {
            if (value == null)
                return false;
            return !(value is Object unityObject) || unityObject != null;
        }
    }
}
