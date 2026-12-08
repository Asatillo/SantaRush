using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Presentation.Audio
{
    /// <summary>
    /// 2D game audio: looping music (ducked on results), speed-driven sleigh bells while playing,
    /// and one-shots for delivery, boost start, win/lose and UI clicks. Reacts to events only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameAudio : MonoBehaviour
    {
        /// <summary>The active GameAudio (set in OnEnable, cleared in OnDisable).</summary>
        public static GameAudio Instance { get; private set; }

        [Header("Sources (created at Awake if empty)")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource bellsSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("Clips")]
        [SerializeField] private AudioClip musicClip;
        [SerializeField] private AudioClip sleighBellsClip;
        [SerializeField] private AudioClip deliveryClip;
        [SerializeField] private AudioClip boostClip;
        [SerializeField] private AudioClip winClip;
        [SerializeField] private AudioClip loseClip;
        [SerializeField] private AudioClip uiClickClip;

        [Header("Music")]
        [Tooltip("Music volume during menu and gameplay.")]
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.45f;
        [Tooltip("Music volume multiplier on the results screen.")]
        [SerializeField, Range(0f, 1f)] private float resultsMusicDuck = 0.6f;
        [Tooltip("Music fade speed (volume units per second, unscaled).")]
        [SerializeField, Min(0.01f)] private float musicFadeSpeed = 0.5f;

        [Header("Sleigh Bells")]
        [Tooltip("Bells volume at NormalizedSpeed 0 while playing.")]
        [SerializeField, Range(0f, 1f)] private float bellsMinVolume = 0.1f;
        [Tooltip("Bells volume at NormalizedSpeed >= 1 while playing.")]
        [SerializeField, Range(0f, 1f)] private float bellsMaxVolume = 0.5f;
        [SerializeField, Range(0.1f, 3f)] private float bellsMinPitch = 0.9f;
        [SerializeField, Range(0.1f, 3f)] private float bellsMaxPitch = 1.15f;
        [Tooltip("Bells fade speed (volume units per second, unscaled).")]
        [SerializeField, Min(0.01f)] private float bellsFadeSpeed = 1.5f;

        [Header("One-shot Volumes")]
        [SerializeField, Range(0f, 1f)] private float deliveryVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float boostVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float winVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float loseVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float uiClickVolume = 0.5f;
        [Tooltip("Play the delivery sound in 3D at the house instead of 2D.")]
        [SerializeField] private bool deliveryAtPosition;

        private ISantaRushGame _game;
        private IPlayerFlight _player;
        private IBoostSource _boost;
        private GameState _state = GameState.MainMenu;
        private bool _wasBoosting;

        private void Awake()
        {
            musicSource = EnsureSource(musicSource, true);
            bellsSource = EnsureSource(bellsSource, true);
            sfxSource = EnsureSource(sfxSource, false);

            musicSource.clip = musicClip;
            musicSource.volume = musicVolume;
            if (musicClip != null) musicSource.Play();

            bellsSource.clip = sleighBellsClip;
            bellsSource.volume = 0f;
            bellsSource.pitch = bellsMinPitch;
            if (sleighBellsClip != null) bellsSource.Play();
        }

        private AudioSource EnsureSource(AudioSource source, bool loop)
        {
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        private void OnEnable()
        {
            Instance = this;
            if (SantaRushServices.Game != null) Bind(SantaRushServices.Game);
            SantaRushServices.GameRegistered += Bind;
            if (SantaRushServices.Player != null) BindPlayer(SantaRushServices.Player);
            SantaRushServices.PlayerRegistered += BindPlayer;
        }

        private void OnDisable()
        {
            SantaRushServices.GameRegistered -= Bind;
            SantaRushServices.PlayerRegistered -= BindPlayer;
            Unbind();
            UnbindPlayer();
            if (Instance == this) Instance = null;
        }

        // ---- Game binding ----

        private void Bind(ISantaRushGame game)
        {
            Unbind();
            _game = game;
            if (_game == null) return;
            _game.GameStateChanged += OnGameStateChanged;
            _game.GiftDelivered += OnGiftDelivered;
            _game.GameEnded += OnGameEnded;
            _state = _game.State;
        }

        private void Unbind()
        {
            if (_game == null) return;
            _game.GameStateChanged -= OnGameStateChanged;
            _game.GiftDelivered -= OnGiftDelivered;
            _game.GameEnded -= OnGameEnded;
            _game = null;
        }

        private void OnGameStateChanged(GameStateChange change) => _state = change.Current;

        private void OnGiftDelivered(GiftDeliveredEvent e)
        {
            if (deliveryClip == null) return;
            if (deliveryAtPosition) AudioSource.PlayClipAtPoint(deliveryClip, e.Position, deliveryVolume);
            else PlayOneShot(deliveryClip, deliveryVolume);
        }

        private void OnGameEnded(GameEndedEvent e)
        {
            if (e.Result == GameResult.Won) PlayOneShot(winClip, winVolume);
            else PlayOneShot(loseClip, loseVolume);
        }

        // ---- Player / boost binding ----

        private void BindPlayer(IPlayerFlight player)
        {
            UnbindPlayer();
            _player = player;
            _boost = player as IBoostSource;
            if (_boost == null) return;
            _boost.BoostStateChanged += OnBoostStateChanged;
            _wasBoosting = _boost.Boost.IsBoosting;
        }

        private void UnbindPlayer()
        {
            if (_boost != null) _boost.BoostStateChanged -= OnBoostStateChanged;
            _boost = null;
            _player = null;
            _wasBoosting = false;
        }

        private void OnBoostStateChanged(BoostState state)
        {
            if (state.IsBoosting && !_wasBoosting) PlayOneShot(boostClip, boostVolume);
            _wasBoosting = state.IsBoosting;
        }

        // ---- Public API ----

        /// <summary>Plays the UI click sound (used by UIButtonFeedback).</summary>
        public void PlayUIClick() => PlayOneShot(uiClickClip, uiClickVolume);

        /// <summary>Plays a 2D one-shot on the SFX source.</summary>
        public void PlayOneShot(AudioClip clip, float volume)
        {
            if (clip == null || sfxSource == null) return;
            sfxSource.PlayOneShot(clip, volume);
        }

        // ---- Fades ----

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (musicSource != null)
            {
                float target = musicVolume * (_state.IsEnded() ? resultsMusicDuck : 1f);
                musicSource.volume = Mathf.MoveTowards(musicSource.volume, target, musicFadeSpeed * dt);
            }

            if (bellsSource != null)
            {
                bool flying = _state == GameState.Playing && IsAlive(_player);
                float speed01 = flying ? Mathf.Clamp01(_player.NormalizedSpeed) : 0f;
                float target = flying ? Mathf.Lerp(bellsMinVolume, bellsMaxVolume, speed01) : 0f;
                bellsSource.volume = Mathf.MoveTowards(bellsSource.volume, target, bellsFadeSpeed * dt);
                if (flying) bellsSource.pitch = Mathf.Lerp(bellsMinPitch, bellsMaxPitch, speed01);
            }
        }

        private static bool IsAlive(object o) => o != null && !(o is Object uo && uo == null);
    }
}
