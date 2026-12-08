using System.Collections;
using System.Collections.Generic;
using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Presentation.VFX
{
    /// <summary>
    /// Presentation-only delivery feedback:
    /// - pooled burst ParticleSystem at <see cref="GiftDeliveredEvent.Position"/> on GiftDelivered;
    /// - pooled present prop that drops from the sleigh's gift-drop point to the roof, spins, then shrinks away;
    /// - a bobbing/rotating rooftop beacon over every undelivered house (hidden while delivered).
    /// Place on a static scene object (e.g. "VFX"). Spawned objects live under a separate unparented container.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeliveryEffects : MonoBehaviour
    {
        [Header("Burst")]
        [Tooltip("One-shot burst played at the delivery position (see ParticleFactory.ConfigureDeliveryBurst).")]
        public ParticleSystem burstPrefab;
        [Tooltip("Maximum burst instances kept in the pool. The oldest is reused when all are busy.")]
        [Min(1)] public int burstPoolSize = 4;
        [Tooltip("World offset added to the delivery position for the burst (m).")]
        public Vector3 burstOffset = new Vector3(0f, 0.5f, 0f);

        [Header("Gift drop")]
        [Tooltip("Small present prop dropped onto the roof. Optional. Colliders on it are disabled.")]
        public GameObject giftPrefab;
        [Tooltip("Maximum gift props kept in the pool.")]
        [Min(1)] public int giftPoolSize = 4;
        [Tooltip("Drop start point (the player's Attach_GiftDrop). If empty, searched by name under the player, else event position + up * fallbackDropHeight.")]
        public Transform giftDropPoint;
        [Tooltip("Child name searched under the player when giftDropPoint is empty.")]
        public string giftDropPointName = "Attach_GiftDrop";
        [Tooltip("Height above the delivery position used when no drop point is found (m).")]
        public float fallbackDropHeight = 3f;
        [Tooltip("Seconds from release to landing.")]
        [Min(0.05f)] public float giftFallDuration = 0.6f;
        [Tooltip("Seconds the gift takes to shrink away after landing.")]
        [Min(0.01f)] public float giftShrinkDuration = 0.25f;
        [Tooltip("Spin speed while falling (deg/s).")]
        public float giftSpinSpeed = 540f;
        [Tooltip("Uniform scale multiplier applied to the gift prefab's own scale.")]
        [Min(0.01f)] public float giftScale = 1f;

        [Header("Rooftop beacons")]
        [Tooltip("Beacon prefab placed over every undelivered house. Optional.")]
        public GameObject beaconPrefab;
        [Tooltip("Offset from IDeliveryPoint.DeliveryPosition (m).")]
        public Vector3 beaconOffset = new Vector3(0f, 2f, 0f);
        [Tooltip("Vertical bob amplitude (m).")]
        [Min(0f)] public float beaconBobAmplitude = 0.35f;
        [Tooltip("Bob cycles per second.")]
        [Min(0f)] public float beaconBobFrequency = 0.6f;
        [Tooltip("Rotation speed around world up (deg/s).")]
        public float beaconSpinSpeed = 45f;
        [Tooltip("Hide beacons in MainMenu / Won / Lost (only show while Playing or Paused).")]
        public bool beaconsOnlyDuringRound;

        sealed class Gift
        {
            public Transform transform;
            public Vector3 baseScale;
            public Coroutine routine;
        }

        sealed class Beacon
        {
            public GameObject go;
            public float phase;
            public bool delivered;
        }

        readonly List<ParticleSystem> _bursts = new List<ParticleSystem>();
        readonly List<Gift> _gifts = new List<Gift>();
        readonly Dictionary<IDeliveryPoint, Beacon> _beacons = new Dictionary<IDeliveryPoint, Beacon>(ReferenceComparer.Instance);
        readonly List<IDeliveryPoint> _scratch = new List<IDeliveryPoint>();

        Transform _container;
        ISantaRushGame _game;
        int _nextBurst;
        int _nextGift;
        Transform _cachedPlayerRoot;
        Transform _cachedDropPoint;

        void Awake()
        {
            _container = new GameObject("DeliveryEffects_Runtime").transform;
        }

        void OnDestroy()
        {
            if (_container != null) Destroy(_container.gameObject);
        }

        void OnEnable()
        {
            if (SantaRushServices.Game != null) Bind(SantaRushServices.Game);
            SantaRushServices.GameRegistered += Bind;

            SantaRushServices.DeliveryPointRegistered += AddBeacon;
            SantaRushServices.DeliveryPointUnregistered += RemoveBeacon;
            var points = SantaRushServices.DeliveryPoints;
            for (int i = 0; i < points.Count; i++) AddBeacon(points[i]);
        }

        void OnDisable()
        {
            SantaRushServices.GameRegistered -= Bind;
            SantaRushServices.DeliveryPointRegistered -= AddBeacon;
            SantaRushServices.DeliveryPointUnregistered -= RemoveBeacon;
            Unbind();

            _scratch.Clear();
            _scratch.AddRange(_beacons.Keys);
            for (int i = 0; i < _scratch.Count; i++) RemoveBeacon(_scratch[i]);
            _scratch.Clear();

            StopAllCoroutines();
            for (int i = 0; i < _gifts.Count; i++)
            {
                _gifts[i].routine = null;
                if (_gifts[i].transform != null) _gifts[i].transform.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ binding

        void Bind(ISantaRushGame game)
        {
            Unbind();
            _game = game;
            if (_game == null) return;
            _game.GiftDelivered += OnGiftDelivered;
        }

        void Unbind()
        {
            if (_game == null) return;
            _game.GiftDelivered -= OnGiftDelivered;
            _game = null;
        }

        void OnGiftDelivered(GiftDeliveredEvent e)
        {
            PlayBurst(e.Position + burstOffset);
            DropGift(e.Position);
        }

        // ------------------------------------------------------------------ burst

        /// <summary>Plays a pooled burst at a world position.</summary>
        public void PlayBurst(Vector3 position)
        {
            if (burstPrefab == null || _container == null) return;

            ParticleSystem ps = null;
            for (int i = 0; i < _bursts.Count; i++)
            {
                if (_bursts[i] != null && !_bursts[i].IsAlive(true)) { ps = _bursts[i]; break; }
            }
            if (ps == null)
            {
                _bursts.RemoveAll(b => b == null);
                if (_bursts.Count < burstPoolSize)
                {
                    ps = Instantiate(burstPrefab, position, Quaternion.identity, _container);
                    var main = ps.main;
                    main.stopAction = ParticleSystemStopAction.None;
                    _bursts.Add(ps);
                }
                else
                {
                    _nextBurst %= _bursts.Count;
                    ps = _bursts[_nextBurst++];
                }
            }

            ps.transform.SetPositionAndRotation(position, Quaternion.identity);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }

        // ------------------------------------------------------------------ gift drop

        /// <summary>Drops a pooled gift prop from the drop point onto a world position.</summary>
        public void DropGift(Vector3 landPosition)
        {
            if (giftPrefab == null || _container == null || !isActiveAndEnabled) return;

            Gift gift = null;
            for (int i = 0; i < _gifts.Count; i++)
            {
                if (_gifts[i].transform != null && _gifts[i].routine == null) { gift = _gifts[i]; break; }
            }
            if (gift == null)
            {
                _gifts.RemoveAll(g => g.transform == null);
                if (_gifts.Count < giftPoolSize)
                {
                    GameObject go = Instantiate(giftPrefab, _container);
                    foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
                    gift = new Gift { transform = go.transform, baseScale = go.transform.localScale };
                    _gifts.Add(gift);
                }
                else
                {
                    _nextGift %= _gifts.Count;
                    gift = _gifts[_nextGift++];
                    if (gift.routine != null) StopCoroutine(gift.routine);
                }
            }

            Vector3 start = ResolveDropStart(landPosition);
            gift.routine = StartCoroutine(GiftRoutine(gift, start, landPosition));
        }

        Vector3 ResolveDropStart(Vector3 landPosition)
        {
            if (giftDropPoint != null) return giftDropPoint.position;

            IPlayerFlight player = SantaRushServices.Player;
            Transform root = IsAlive(player) ? player.Transform : null;
            if (root != null)
            {
                if (root != _cachedPlayerRoot || _cachedDropPoint == null)
                {
                    _cachedPlayerRoot = root;
                    _cachedDropPoint = FindDeep(root, giftDropPointName);
                }
                if (_cachedDropPoint != null) return _cachedDropPoint.position;
            }
            return landPosition + Vector3.up * fallbackDropHeight;
        }

        IEnumerator GiftRoutine(Gift gift, Vector3 start, Vector3 end)
        {
            Transform t = gift.transform;
            Vector3 scale = gift.baseScale * giftScale;
            Vector3 axis = Random.onUnitSphere;
            Quaternion rot = Random.rotationUniform;
            t.SetPositionAndRotation(start, rot);
            t.localScale = scale;
            t.gameObject.SetActive(true);

            float elapsed = 0f;
            while (elapsed < giftFallDuration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / giftFallDuration);
                Vector3 p = Vector3.Lerp(start, end, k);
                p.y = Mathf.Lerp(start.y, end.y, k * k); // accelerate like gravity
                rot = Quaternion.AngleAxis(giftSpinSpeed * Time.deltaTime, axis) * rot;
                if (t == null) yield break;
                t.SetPositionAndRotation(p, rot);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < giftShrinkDuration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / giftShrinkDuration);
                rot = Quaternion.AngleAxis(giftSpinSpeed * 0.5f * Time.deltaTime, Vector3.up) * rot;
                if (t == null) yield break;
                t.rotation = rot;
                t.localScale = scale * (1f - k * k);
                yield return null;
            }

            t.gameObject.SetActive(false);
            t.localScale = gift.baseScale;
            gift.routine = null;
        }

        // ------------------------------------------------------------------ beacons

        void AddBeacon(IDeliveryPoint point)
        {
            if (beaconPrefab == null || _container == null || !IsAlive(point) || _beacons.ContainsKey(point)) return;

            GameObject go = Instantiate(beaconPrefab, point.DeliveryPosition + beaconOffset, Quaternion.identity, _container);
            go.name = $"Beacon_{point.HouseId}";
            var beacon = new Beacon { go = go, phase = Random.value * Mathf.PI * 2f, delivered = point.IsDelivered };
            _beacons.Add(point, beacon);
            point.DeliveredStateChanged += OnDeliveredStateChanged;
            go.SetActive(ShouldShow(beacon));
        }

        void RemoveBeacon(IDeliveryPoint point)
        {
            if (point == null || !_beacons.TryGetValue(point, out Beacon beacon)) return;
            point.DeliveredStateChanged -= OnDeliveredStateChanged;
            _beacons.Remove(point);
            if (beacon.go != null) Destroy(beacon.go);
        }

        void OnDeliveredStateChanged(IDeliveryPoint point)
        {
            if (point != null && _beacons.TryGetValue(point, out Beacon beacon))
                beacon.delivered = point.IsDelivered;
        }

        bool ShouldShow(Beacon beacon)
        {
            if (beacon.delivered) return false;
            if (!beaconsOnlyDuringRound || !IsAlive(_game)) return true;
            GameState s = _game.State;
            return s == GameState.Playing || s == GameState.Paused;
        }

        void Update()
        {
            if (_beacons.Count == 0) return;
            float t = Time.time;
            Quaternion spin = Quaternion.Euler(0f, t * beaconSpinSpeed, 0f);

            foreach (var pair in _beacons)
            {
                Beacon b = pair.Value;
                if (b.go == null) continue;
                bool show = ShouldShow(b);
                if (b.go.activeSelf != show) b.go.SetActive(show);
                if (!show || !IsAlive(pair.Key)) continue;

                float bob = Mathf.Sin(t * beaconBobFrequency * Mathf.PI * 2f + b.phase) * beaconBobAmplitude;
                b.go.transform.SetPositionAndRotation(
                    pair.Key.DeliveryPosition + beaconOffset + Vector3.up * bob,
                    spin * Quaternion.Euler(0f, b.phase * Mathf.Rad2Deg, 0f));
            }
        }

        // ------------------------------------------------------------------ utils

        static bool IsAlive(object o) => o is UnityEngine.Object uo ? uo != null : o != null;

        static Transform FindDeep(Transform root, string childName)
        {
            if (string.IsNullOrEmpty(childName)) return null;
            if (root.name == childName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), childName);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Identity comparer so destroyed Unity objects never collide as dictionary keys.</summary>
        sealed class ReferenceComparer : IEqualityComparer<IDeliveryPoint>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public bool Equals(IDeliveryPoint a, IDeliveryPoint b) => ReferenceEquals(a, b);
            public int GetHashCode(IDeliveryPoint p) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(p);
        }
    }
}