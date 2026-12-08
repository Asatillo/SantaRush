using SantaRush.Interfaces;

namespace SantaRush.Core
{
    public sealed class BoostMeter
    {
        private readonly float duration;
        private readonly float rechargeTime;
        private readonly float cooldownDuration;
        private float charge = 1f;
        private float cooldownRemaining;
        private bool isBoosting;
        private bool requireRelease;

        public BoostMeter(FlightSettings settings)
        {
            settings = settings ?? new FlightSettings();
            duration = settings.boostDuration > 0f ? settings.boostDuration : 0.01f;
            rechargeTime = settings.boostRechargeTime > 0f ? settings.boostRechargeTime : 0.01f;
            cooldownDuration = settings.boostCooldown > 0f ? settings.boostCooldown : 0f;
        }

        public BoostState State => new BoostState(isBoosting, charge, cooldownRemaining);

        public bool Tick(float deltaTime, bool wantBoost)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                return false;

            if (!wantBoost)
                requireRelease = false;

            var wasBoosting = isBoosting;
            var wasReady = State.IsReady;

            if (isBoosting)
            {
                if (!wantBoost)
                {
                    EndBoost(false);
                }
                else
                {
                    charge = MathUtil.Clamp01(charge - deltaTime / duration);
                    if (charge <= 0f)
                        EndBoost(true);
                }
            }
            else if (cooldownRemaining > 0f)
            {
                cooldownRemaining = MathUtil.Max(0f, cooldownRemaining - deltaTime);
            }
            else if (wantBoost && !requireRelease && charge > 0f)
            {
                isBoosting = true;
                charge = MathUtil.Clamp01(charge - deltaTime / duration);
                if (charge <= 0f)
                    EndBoost(true);
            }
            else
            {
                charge = MathUtil.Clamp01(charge + deltaTime / rechargeTime);
            }

            var state = State;
            return wasBoosting != state.IsBoosting || wasReady != state.IsReady;
        }

        public void Reset()
        {
            charge = 1f;
            cooldownRemaining = 0f;
            isBoosting = false;
            requireRelease = false;
        }

        private void EndBoost(bool stillHeld)
        {
            isBoosting = false;
            cooldownRemaining = cooldownDuration;
            requireRelease = stillHeld;
        }

        private static class MathUtil
        {
            public static float Clamp01(float value)
            {
                if (value < 0f)
                    return 0f;
                if (value > 1f)
                    return 1f;
                return value;
            }

            public static float Max(float left, float right) => left > right ? left : right;
        }
    }
}
