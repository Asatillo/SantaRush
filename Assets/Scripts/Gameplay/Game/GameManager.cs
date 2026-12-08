using System;
using System.Collections.Generic;
using SantaRush.Core;
using SantaRush.Interfaces;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SantaRush.Gameplay
{
    /// <summary>Owned by A3. Scene host for GameSession; implements the public contract. See INTEGRATION_CONTRACT.md §7, §10.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour, ISantaRushGame, IDeliveryReceiver
    {
        [SerializeField] private GameSettings settings = new GameSettings();
        [SerializeField] private PlayerController player;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private List<HouseDeliveryPoint> houses = new List<HouseDeliveryPoint>();
        [SerializeField] private bool startInMainMenu = true;
        private GameSession session;
        private InputAction confirmAction;
        private InputAction pauseAction;
        private InputAction restartAction;

        public GameSession Session => session;
        public GameState State => session != null ? session.State : GameState.MainMenu;
        public float TimeRemaining => session != null ? session.TimeRemaining : settings != null ? settings.timeLimitSeconds : 0f;
        public float TimeLimit => session != null ? session.TimeLimit : settings != null ? settings.timeLimitSeconds : 0f;
        public DeliveryProgress Progress => session != null ? session.Progress : default;

        public event Action GameStarted;
        public event Action<GameStateChange> GameStateChanged;
        public event Action<TimerUpdate> TimerUpdated;
        public event Action<DeliveryProgress> DeliveryProgressChanged;
        public event Action<GiftDeliveredEvent> GiftDelivered;
        public event Action<DeliveryRejectedEvent> DeliveryRejected;
        public event Action<GameEndedEvent> GameEnded;

        private void Awake()
        {
            settings = settings ?? new GameSettings();
            session = new GameSession(settings.Clone());
            SubscribeToSession();

            if (player == null)
            {
                var tagLookupFailed = false;
                try
                {
                    var playerObject = GameObject.FindWithTag("Player");
                    if (playerObject != null)
                        player = playerObject.GetComponent<PlayerController>();
                }
                catch (UnityException)
                {
                    Debug.LogWarning("The Player tag is unavailable; assign the PlayerController reference.", this);
                    tagLookupFailed = true;
                }
                if (player == null && !tagLookupFailed)
                    Debug.LogWarning("No PlayerController was found; assign the Player reference.", this);
            }

            if (houses == null)
                houses = new List<HouseDeliveryPoint>();
            if (houses.Count == 0)
                houses = new List<HouseDeliveryPoint>(FindObjectsByType<HouseDeliveryPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));

            var houseIds = new List<string>(houses.Count);
            foreach (var house in houses)
                houseIds.Add(house != null ? house.HouseId : null);

            var ignoredIds = session.SetHouses(houseIds);
            var validHouseCount = houseIds.Count - ignoredIds.Count;
            foreach (var house in houses)
            {
                if (house != null)
                    house.Receiver = this;
            }
            foreach (var ignoredId in ignoredIds)
                Debug.LogError($"Ignoring invalid or duplicate house ID '{ignoredId ?? "<null>"}'.", this);

            if (validHouseCount != settings.totalHouses)
                Debug.LogWarning($"Configured for {settings.totalHouses} houses but found {validHouseCount} valid house IDs.", this);
            if (session.Progress.Required != settings.requiredDeliveries)
                Debug.LogWarning($"Required deliveries were clamped from {settings.requiredDeliveries} to {session.Progress.Required}.", this);

            FindInputActions();
            SantaRushServices.RegisterGame(this);
        }

        private void Start()
        {
            if (!startInMainMenu)
                StartGame();
            else if (player != null)
                player.SetControlsEnabled(false);
        }

        private void OnEnable()
        {
            confirmAction?.Enable();
            pauseAction?.Enable();
            restartAction?.Enable();
        }

        private void OnDisable()
        {
            confirmAction?.Disable();
            pauseAction?.Disable();
            restartAction?.Disable();
        }

        private void Update()
        {
            if (session == null)
                return;

            if (State == GameState.MainMenu && confirmAction != null && confirmAction.WasPressedThisFrame())
                StartGame();
            if ((State == GameState.Playing || State == GameState.Paused) && pauseAction != null && pauseAction.WasPressedThisFrame())
                TogglePause();
            if ((State == GameState.Paused || State.IsEnded()) && restartAction != null && restartAction.WasPressedThisFrame())
                RestartGame();

            session.Tick(Time.deltaTime);
        }

        public DeliveryRejectionReason? TryDeliver(HouseDeliveryPoint point)
        {
            if (point == null)
                return DeliveryRejectionReason.UnknownHouse;
            if (session == null)
                return DeliveryRejectionReason.GameNotRunning;
            return session.TryDeliver(point.HouseId, point.DeliveryPosition, point.MarkDelivered);
        }

        public void StartGame() => session?.StartGame();
        public void PauseGame() => session?.PauseGame();
        public void ResumeGame() => session?.ResumeGame();
        public void TogglePause() => session?.TogglePause();
        public void RestartGame() => session?.RestartGame();
        public void ReturnToMainMenu() => session?.ReturnToMainMenu();

        private void FindInputActions()
        {
            if (inputActions == null)
            {
                Debug.LogWarning("No InputActionAsset assigned; Confirm, Pause, and Restart actions are unavailable.", this);
                return;
            }

            confirmAction = inputActions.FindAction("Flight/Confirm", false);
            pauseAction = inputActions.FindAction("Flight/Pause", false);
            restartAction = inputActions.FindAction("Flight/Restart", false);

            var missing = new List<string>();
            if (confirmAction == null)
                missing.Add("Flight/Confirm");
            if (pauseAction == null)
                missing.Add("Flight/Pause");
            if (restartAction == null)
                missing.Add("Flight/Restart");
            if (missing.Count > 0)
                Debug.LogWarning($"Missing input actions: {string.Join(", ", missing)}.", this);
        }

        private void SubscribeToSession()
        {
            session.GameStarted += HandleGameStarted;
            session.GameStateChanged += HandleGameStateChanged;
            session.TimerUpdated += HandleTimerUpdated;
            session.DeliveryProgressChanged += HandleDeliveryProgressChanged;
            session.GiftDelivered += HandleGiftDelivered;
            session.DeliveryRejected += HandleDeliveryRejected;
            session.GameEnded += HandleGameEnded;
            session.RoundReset += HandleRoundReset;
        }

        private void HandleGameStarted() => GameStarted?.Invoke();

        private void HandleGameStateChanged(GameStateChange change)
        {
            Time.timeScale = change.Current == GameState.Paused ? 0f : 1f;
            if (player != null)
                player.SetControlsEnabled(change.Current == GameState.Playing);
            GameStateChanged?.Invoke(change);
        }

        private void HandleTimerUpdated(TimerUpdate update) => TimerUpdated?.Invoke(update);
        private void HandleDeliveryProgressChanged(DeliveryProgress progress) => DeliveryProgressChanged?.Invoke(progress);
        private void HandleGiftDelivered(GiftDeliveredEvent delivered) => GiftDelivered?.Invoke(delivered);
        private void HandleDeliveryRejected(DeliveryRejectedEvent rejected) => DeliveryRejected?.Invoke(rejected);
        private void HandleGameEnded(GameEndedEvent ended) => GameEnded?.Invoke(ended);

        private void HandleRoundReset()
        {
            foreach (var house in houses)
            {
                if (house != null)
                    house.ResetDelivery();
            }
            if (player != null)
                player.ResetToSpawn();
            Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            SantaRushServices.UnregisterGame(this);
            Time.timeScale = 1f;
        }
    }
}
