using System;
using UnityEngine;

namespace SantaRush.Interfaces
{
    /// <summary>Boost information for HUD/camera/VFX.</summary>
    public interface IBoostSource
    {
        BoostState Boost { get; }
        event Action<BoostState> BoostStateChanged;
    }

    /// <summary>Read-only flight telemetry for the camera rig, sleigh visuals and audio.</summary>
    public interface IPlayerFlight : IBoostSource
    {
        Transform Transform { get; }
        Vector3 Velocity { get; }
        /// <summary>Horizontal speed in m/s.</summary>
        float Speed { get; }
        /// <summary>Speed relative to the non-boosted max speed (can exceed 1 while boosting).</summary>
        float NormalizedSpeed { get; }
        /// <summary>World Y of the player.</summary>
        float Altitude { get; }
        /// <summary>Current visual bank (roll) angle in degrees, positive = banking right.</summary>
        float BankAngle { get; }
        /// <summary>False outside of Playing; input is ignored while disabled.</summary>
        bool ControlsEnabled { get; }
    }

    /// <summary>Marker for objects that can deliver gifts when entering a delivery trigger (Santa's sleigh).</summary>
    public interface IGiftCarrier
    {
    }
}
