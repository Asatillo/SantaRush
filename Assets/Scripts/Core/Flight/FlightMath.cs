using System;

namespace SantaRush.Core
{
    public static class FlightMath
    {
        public static float ApproachSpeed(float current, float target, float acceleration, float deceleration, float brakeDeceleration, float deltaTime)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                return current;

            var opposing = current < 0f && target > 0f || current > 0f && target < 0f;
            var rate = opposing
                ? brakeDeceleration
                : target == 0f || Math.Abs(target) < Math.Abs(current)
                    ? deceleration
                    : acceleration;
            var maximumDelta = Math.Max(0f, rate) * deltaTime;
            var difference = target - current;
            if (Math.Abs(difference) <= maximumDelta)
                return target;
            return current + (difference > 0f ? maximumDelta : -maximumDelta);
        }

        public static (float Altitude, float VerticalVelocity) ClampAltitude(float altitude, float verticalVelocity, float minAltitude, float maxAltitude)
        {
            if (altitude <= minAltitude)
                return (minAltitude, verticalVelocity < 0f ? 0f : verticalVelocity);
            if (altitude >= maxAltitude)
                return (maxAltitude, verticalVelocity > 0f ? 0f : verticalVelocity);
            return (altitude, verticalVelocity);
        }
    }
}
