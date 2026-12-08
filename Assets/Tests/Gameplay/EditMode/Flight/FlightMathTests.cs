using SantaRush.Core;
using NUnit.Framework;

namespace SantaRush.Tests.Gameplay
{
    [TestFixture]
    public class FlightMathTests
    {
        [Test]
        public void ApproachSpeedUsesAccelerationDecelerationAndBrakingRates()
        {
            Assert.AreEqual(7f, FlightMath.ApproachSpeed(0f, 20f, 14f, 10f, 24f, 0.5f), 0.0001f);
            Assert.AreEqual(5f, FlightMath.ApproachSpeed(10f, 0f, 14f, 10f, 24f, 0.5f), 0.0001f);
            Assert.AreEqual(-2f, FlightMath.ApproachSpeed(10f, -8f, 14f, 10f, 24f, 0.5f), 0.0001f);
            Assert.AreEqual(5f, FlightMath.ApproachSpeed(10f, 5f, 14f, 10f, 24f, 0.5f), 0.0001f);
        }

        [Test]
        public void ApproachSpeedNeverOvershootsItsTarget()
        {
            var speed = 0f;
            for (var i = 0; i < 200; i++)
            {
                speed = FlightMath.ApproachSpeed(speed, 1f, 0.5f, 0.5f, 1f, 0.01f);
                Assert.LessOrEqual(speed, 1f);
            }

            Assert.AreEqual(1f, speed, 0.0001f);
        }

        [Test]
        public void ClampAltitudeStopsOutwardVelocityAtBothLimits()
        {
            var below = FlightMath.ClampAltitude(3f, -2f, 6f, 60f);
            var above = FlightMath.ClampAltitude(65f, 2f, 6f, 60f);
            var movingInwardAtMinimum = FlightMath.ClampAltitude(4f, 2f, 6f, 60f);
            var movingInwardAtMaximum = FlightMath.ClampAltitude(62f, -2f, 6f, 60f);

            Assert.AreEqual(6f, below.Altitude);
            Assert.AreEqual(0f, below.VerticalVelocity);
            Assert.AreEqual(60f, above.Altitude);
            Assert.AreEqual(0f, above.VerticalVelocity);
            Assert.AreEqual(6f, movingInwardAtMinimum.Altitude);
            Assert.AreEqual(2f, movingInwardAtMinimum.VerticalVelocity);
            Assert.AreEqual(60f, movingInwardAtMaximum.Altitude);
            Assert.AreEqual(-2f, movingInwardAtMaximum.VerticalVelocity);
        }
    }

    [TestFixture]
    public class BoostMeterTests
    {
        [Test]
        public void BoostDrainsAtConfiguredRate()
        {
            var meter = new BoostMeter(new FlightSettings());

            Assert.IsTrue(meter.Tick(1f, true));

            Assert.IsTrue(meter.State.IsBoosting);
            Assert.IsFalse(meter.State.IsReady);
            Assert.AreEqual(0.6f, meter.State.Charge01, 0.0001f);
        }

        [Test]
        public void ReleasingBoostStartsCooldownThenRecharge()
        {
            var meter = new BoostMeter(new FlightSettings());
            meter.Tick(0.5f, true);

            Assert.IsTrue(meter.Tick(0.1f, false));
            Assert.IsFalse(meter.State.IsBoosting);
            Assert.AreEqual(0.8f, meter.State.Charge01, 0.0001f);
            Assert.AreEqual(1.5f, meter.State.CooldownRemaining, 0.0001f);

            Assert.IsTrue(meter.Tick(1.5f, false));
            Assert.IsTrue(meter.State.IsReady);
            Assert.AreEqual(0f, meter.State.CooldownRemaining);

            meter.Tick(1f, false);
            Assert.AreEqual(1f, meter.State.Charge01);
        }

        [Test]
        public void EmptyChargeStopsBoostAndStartsCooldown()
        {
            var meter = new BoostMeter(new FlightSettings());

            Assert.IsTrue(meter.Tick(3f, true));

            Assert.IsFalse(meter.State.IsBoosting);
            Assert.AreEqual(0f, meter.State.Charge01);
            Assert.AreEqual(1.5f, meter.State.CooldownRemaining, 0.0001f);
        }

        [Test]
        public void HoldingAfterDrainRechargesUntilReleasedAndPressedAgain()
        {
            var meter = new BoostMeter(new FlightSettings());
            meter.Tick(3f, true);
            meter.Tick(1.5f, true);
            meter.Tick(4f, true);

            Assert.IsFalse(meter.State.IsBoosting);
            Assert.AreEqual(1f, meter.State.Charge01, 0.0001f);

            meter.Tick(0.01f, false);
            meter.Tick(0.1f, true);

            Assert.IsTrue(meter.State.IsBoosting);
        }

        [Test]
        public void ReleasingEarlyThenPressingAfterCooldownStartsBoost()
        {
            var meter = new BoostMeter(new FlightSettings());
            meter.Tick(0.5f, true);
            meter.Tick(0.1f, false);
            meter.Tick(1.5f, false);

            Assert.IsTrue(meter.Tick(0.1f, true));
            Assert.IsTrue(meter.State.IsBoosting);
        }

        [Test]
        public void ReleasingForOneTickAllowsBoostToRestartDuringCooldown()
        {
            var meter = new BoostMeter(new FlightSettings());
            meter.Tick(0.5f, true);
            meter.Tick(0.1f, false);

            meter.Tick(1.5f, true);
            meter.Tick(0.1f, true);

            Assert.IsTrue(meter.State.IsBoosting);
        }

        [Test]
        public void TickReportsBoostAndReadyTransitions()
        {
            var meter = new BoostMeter(new FlightSettings());

            Assert.IsFalse(meter.Tick(0.1f, false));
            Assert.IsTrue(meter.Tick(0.1f, true));
            Assert.IsFalse(meter.Tick(0.1f, true));
            Assert.IsTrue(meter.Tick(0.1f, false));
            Assert.IsTrue(meter.Tick(1.5f, false));
        }

        [Test]
        public void ResetRestoresFullChargeWithoutCooldown()
        {
            var meter = new BoostMeter(new FlightSettings());
            meter.Tick(3f, true);

            meter.Reset();

            Assert.IsFalse(meter.State.IsBoosting);
            Assert.IsTrue(meter.State.IsReady);
            Assert.AreEqual(1f, meter.State.Charge01);
            Assert.AreEqual(0f, meter.State.CooldownRemaining);
        }
    }
}
