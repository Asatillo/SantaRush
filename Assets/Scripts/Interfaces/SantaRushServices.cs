using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaRush.Interfaces
{
    /// <summary>
    /// Minimal service lookup so presentation code never needs a hard reference to gameplay
    /// MonoBehaviours. Gameplay registers in Awake/OnEnable and unregisters in OnDisable.
    /// Subscribe to the *Registered events if your component may wake up first.
    /// </summary>
    public static class SantaRushServices
    {
        private static readonly List<IDeliveryPoint> deliveryPoints = new List<IDeliveryPoint>();

        public static ISantaRushGame Game { get; private set; }
        public static IPlayerFlight Player { get; private set; }
        public static IReadOnlyList<IDeliveryPoint> DeliveryPoints => deliveryPoints;

        public static event Action<ISantaRushGame> GameRegistered;
        public static event Action<IPlayerFlight> PlayerRegistered;
        public static event Action<IDeliveryPoint> DeliveryPointRegistered;
        public static event Action<IDeliveryPoint> DeliveryPointUnregistered;

        public static void RegisterGame(ISantaRushGame game)
        {
            Game = game;
            if (game != null) GameRegistered?.Invoke(game);
        }

        public static void UnregisterGame(ISantaRushGame game)
        {
            if (ReferenceEquals(Game, game)) Game = null;
        }

        public static void RegisterPlayer(IPlayerFlight player)
        {
            Player = player;
            if (player != null) PlayerRegistered?.Invoke(player);
        }

        public static void UnregisterPlayer(IPlayerFlight player)
        {
            if (ReferenceEquals(Player, player)) Player = null;
        }

        public static void RegisterDeliveryPoint(IDeliveryPoint point)
        {
            if (point == null || deliveryPoints.Contains(point)) return;
            deliveryPoints.Add(point);
            DeliveryPointRegistered?.Invoke(point);
        }

        public static void UnregisterDeliveryPoint(IDeliveryPoint point)
        {
            if (deliveryPoints.Remove(point)) DeliveryPointUnregistered?.Invoke(point);
        }

        /// <summary>Clears all registrations (tests, domain-reload-disabled play mode).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Game = null;
            Player = null;
            deliveryPoints.Clear();
            GameRegistered = null;
            PlayerRegistered = null;
            DeliveryPointRegistered = null;
            DeliveryPointUnregistered = null;
        }
    }
}
