using NUnit.Framework;
using SantaRush.Interfaces;

namespace SantaRush.Tests.Gameplay
{
    public class InterfacesTests
    {
        [Test]
        public void DeliveryProgress_Normalized_IsClamped()
        {
            Assert.AreEqual(0.5f, new DeliveryProgress(3, 6, 8, 5).Normalized, 1e-5f);
            Assert.AreEqual(1f, new DeliveryProgress(9, 6, 8, 0).Normalized, 1e-5f);
            Assert.AreEqual(1f, new DeliveryProgress(0, 0, 8, 8).Normalized, 1e-5f);
        }

        [TestCase(GameState.Won, true)]
        [TestCase(GameState.Lost, true)]
        [TestCase(GameState.Playing, false)]
        [TestCase(GameState.Paused, false)]
        [TestCase(GameState.MainMenu, false)]
        public void GameState_IsEnded(GameState state, bool expected)
        {
            Assert.AreEqual(expected, state.IsEnded());
        }

        [Test]
        public void TimerUpdate_Normalized()
        {
            Assert.AreEqual(0.25f, new TimerUpdate(22.5f, 90f).Normalized, 1e-5f);
            Assert.AreEqual(0f, new TimerUpdate(5f, 0f).Normalized, 1e-5f);
        }
    }
}
