using System.Collections.Generic;
using SantaRush.Core;
using SantaRush.Interfaces;
using NUnit.Framework;
using UnityEngine;

namespace SantaRush.Tests.Gameplay
{
    [TestFixture]
    public class GameSessionTests
    {
        private static readonly Vector3 DeliveryPosition = new Vector3(2f, 3f, 4f);

        [Test]
        public void GameSettings_HaveContractDefaults()
        {
            var settings = new GameSettings();

            Assert.AreEqual(8, settings.totalHouses);
            Assert.AreEqual(6, settings.requiredDeliveries);
            Assert.AreEqual(90f, settings.timeLimitSeconds);
            Assert.AreEqual(1, settings.giftsPerHouse);
        }

        [Test]
        public void ConstructorStartsInMainMenuWithFullTimerAndGiftSupply()
        {
            var settings = new GameSettings();
            var session = new GameSession(settings);
            settings.totalHouses = 3;
            settings.timeLimitSeconds = 10f;

            Assert.AreEqual(GameState.MainMenu, session.State);
            Assert.AreEqual(90f, session.TimeRemaining);
            Assert.AreEqual(90f, session.TimeLimit);
            Assert.AreEqual(0f, session.ElapsedTime);
            Assert.AreEqual(0, session.Progress.Delivered);
            Assert.AreEqual(6, session.Progress.Required);
            Assert.AreEqual(8, session.Progress.TotalHouses);
            Assert.AreEqual(8, session.Progress.GiftsRemaining);
        }

        [Test]
        public void StartGameRaisesEventsInContractOrder()
        {
            var session = new GameSession(new GameSettings());
            var events = new List<string>();
            session.GameStateChanged += change => events.Add($"State:{change.Previous}>{change.Current}");
            session.TimerUpdated += update =>
            {
                Assert.AreEqual(90f, update.TimeRemaining);
                Assert.AreEqual(90f, update.TimeLimit);
                events.Add("Timer");
            };
            session.DeliveryProgressChanged += progress =>
            {
                Assert.AreEqual(0, progress.Delivered);
                events.Add("Progress");
            };
            session.GameStarted += () => events.Add("Started");

            session.StartGame();

            Assert.AreEqual("State:MainMenu>Playing|Timer|Progress|Started", string.Join("|", events));
            Assert.AreEqual(GameState.Playing, session.State);
        }

        [Test]
        public void StartGameIsIgnoredOutsideMainMenu()
        {
            var session = new GameSession(new GameSettings());
            session.StartGame();
            var eventCount = 0;
            session.GameStateChanged += _ => eventCount++;
            session.TimerUpdated += _ => eventCount++;
            session.DeliveryProgressChanged += _ => eventCount++;
            session.GameStarted += () => eventCount++;

            session.StartGame();

            Assert.AreEqual(GameState.Playing, session.State);
            Assert.AreEqual(0, eventCount);
        }

        [Test]
        public void TickUpdatesCountdownAndPayload()
        {
            var session = new GameSession(new GameSettings());
            var updates = new List<TimerUpdate>();
            session.TimerUpdated += updates.Add;
            session.StartGame();
            updates.Clear();

            session.Tick(12.5f);

            Assert.AreEqual(1, updates.Count);
            Assert.AreEqual(77.5f, updates[0].TimeRemaining, 0.0001f);
            Assert.AreEqual(90f, updates[0].TimeLimit);
            Assert.AreEqual(12.5f, session.ElapsedTime, 0.0001f);
            Assert.AreEqual(GameState.Playing, session.State);
        }

        [Test]
        public void TickIgnoresNonPositiveAndNonFiniteDeltas()
        {
            var session = new GameSession(new GameSettings());
            var updates = 0;
            session.TimerUpdated += _ => updates++;
            session.StartGame();
            updates = 0;

            session.Tick(0f);
            session.Tick(-1f);
            session.Tick(float.NaN);
            session.Tick(float.PositiveInfinity);
            session.Tick(float.NegativeInfinity);

            Assert.AreEqual(90f, session.TimeRemaining);
            Assert.AreEqual(0f, session.ElapsedTime);
            Assert.AreEqual(0, updates);
        }

        [Test]
        public void TimeoutRaisesTimerThenLostThenGameEndedExactlyOnce()
        {
            var session = new GameSession(new GameSettings());
            session.StartGame();
            var events = new List<string>();
            var endedCount = 0;
            session.TimerUpdated += update =>
            {
                Assert.AreEqual(0f, update.TimeRemaining);
                Assert.AreEqual(GameState.Lost, session.State);
                events.Add("Timer:0");
            };
            session.GameStateChanged += change => events.Add($"State:{change.Previous}>{change.Current}");
            session.GameEnded += ended =>
            {
                endedCount++;
                Assert.AreEqual(GameResult.Lost, ended.Result);
                Assert.AreEqual(0f, ended.TimeRemaining);
                Assert.AreEqual(90f, ended.ElapsedTime);
                events.Add("Ended:Lost");
            };

            session.Tick(100f);
            session.Tick(1f);

            Assert.AreEqual("Timer:0|State:Playing>Lost|Ended:Lost", string.Join("|", events));
            Assert.AreEqual(1, endedCount);
            Assert.AreEqual(GameState.Lost, session.State);
            Assert.AreEqual(0f, session.TimeRemaining);
            Assert.AreEqual(90f, session.ElapsedTime);
        }

        [Test]
        public void SixthDeliveryWinsWithOrderedEventsAndUpdatedState()
        {
            var session = CreateSession(new GameSettings(), 8);
            session.StartGame();
            for (var i = 1; i <= 5; i++)
                Assert.IsNull(session.TryDeliver(HouseId(i), DeliveryPosition));

            var events = new List<string>();
            session.GiftDelivered += delivered =>
            {
                Assert.AreEqual(6, delivered.Progress.Delivered);
                Assert.AreEqual(2, delivered.Progress.GiftsRemaining);
                Assert.AreEqual(90f, delivered.TimeRemaining);
                Assert.AreEqual(GameState.Won, session.State);
                events.Add("GiftDelivered");
            };
            session.DeliveryProgressChanged += progress =>
            {
                Assert.AreEqual(6, progress.Delivered);
                events.Add("Progress");
            };
            session.GameStateChanged += change => events.Add($"State:{change.Previous}>{change.Current}");
            session.GameEnded += ended =>
            {
                Assert.AreEqual(GameResult.Won, ended.Result);
                Assert.AreEqual(6, ended.Progress.Delivered);
                events.Add("Ended:Won");
            };

            Assert.IsNull(session.TryDeliver(HouseId(6), DeliveryPosition));

            Assert.AreEqual("GiftDelivered|Progress|State:Playing>Won|Ended:Won", string.Join("|", events));
            Assert.AreEqual(GameState.Won, session.State);
            Assert.IsTrue(session.IsDelivered(HouseId(6)));
        }

        [Test]
        public void DeliveryCallbackRunsBeforeGiftDeliveredEvent()
        {
            var session = CreateSession(new GameSettings(), 8);
            session.StartGame();
            var events = new List<string>();
            session.GiftDelivered += _ =>
            {
                Assert.IsTrue(session.IsDelivered(HouseId(1)));
                Assert.AreEqual(1, session.Progress.Delivered);
                events.Add("GiftDelivered");
            };

            var reason = session.TryDeliver(HouseId(1), DeliveryPosition, () => events.Add("Accepted"));

            Assert.IsNull(reason);
            Assert.AreEqual("Accepted|GiftDelivered", string.Join("|", events));
        }

        [Test]
        public void DeliveryAfterWinIsGameNotRunningWithoutRejectionEvent()
        {
            var session = CreateSession(new GameSettings(), 8);
            session.StartGame();
            for (var i = 1; i <= 6; i++)
                session.TryDeliver(HouseId(i), DeliveryPosition);
            var rejectedCount = 0;
            session.DeliveryRejected += _ => rejectedCount++;

            var reason = session.TryDeliver(HouseId(7), DeliveryPosition);

            Assert.AreEqual(DeliveryRejectionReason.GameNotRunning, reason);
            Assert.AreEqual(0, rejectedCount);
        }

        [Test]
        public void DuplicateDeliveryIsRejectedWithoutChangingProgress()
        {
            var session = CreateSession(new GameSettings(), 8);
            session.StartGame();
            Assert.IsNull(session.TryDeliver(HouseId(1), DeliveryPosition));
            DeliveryRejectedEvent rejected = default;
            var rejectedCount = 0;
            session.DeliveryRejected += value =>
            {
                rejected = value;
                rejectedCount++;
            };

            var reason = session.TryDeliver(HouseId(1), DeliveryPosition);

            Assert.AreEqual(DeliveryRejectionReason.AlreadyDelivered, reason);
            Assert.AreEqual(1, rejectedCount);
            Assert.AreEqual(DeliveryRejectionReason.AlreadyDelivered, rejected.Reason);
            Assert.AreEqual(1, session.Progress.Delivered);
            Assert.AreEqual(7, session.Progress.GiftsRemaining);
        }

        [Test]
        public void UnknownHouseIsRejectedAndRaisesEvent()
        {
            var session = CreateSession(new GameSettings(), 2);
            session.StartGame();
            DeliveryRejectedEvent rejected = default;
            session.DeliveryRejected += value => rejected = value;

            var reason = session.TryDeliver("missing", DeliveryPosition);

            Assert.AreEqual(DeliveryRejectionReason.UnknownHouse, reason);
            Assert.AreEqual("missing", rejected.HouseId);
            Assert.AreEqual(DeliveryRejectionReason.UnknownHouse, rejected.Reason);
        }

        [Test]
        public void ZeroGiftSupplyCanRejectAnUndeliveredHouse()
        {
            var settings = new GameSettings { totalHouses = 4, requiredDeliveries = 2, giftsPerHouse = 0 };
            var session = CreateSession(settings, 4);
            session.StartGame();
            DeliveryRejectedEvent rejected = default;
            session.DeliveryRejected += value => rejected = value;

            var reason = session.TryDeliver(HouseId(1), DeliveryPosition);

            Assert.AreEqual(DeliveryRejectionReason.NoGiftsRemaining, reason);
            Assert.AreEqual(DeliveryRejectionReason.NoGiftsRemaining, rejected.Reason);
            Assert.AreEqual(0, session.Progress.GiftsRemaining);
            Assert.AreEqual(0, session.Progress.Delivered);
        }

        [Test]
        public void PauseBlocksTimerAndRejectsDeliveryUntilResumed()
        {
            var session = CreateSession(new GameSettings(), 8);
            session.StartGame();
            var stateChanges = new List<GameStateChange>();
            session.GameStateChanged += stateChanges.Add;
            DeliveryRejectedEvent rejected = default;
            session.DeliveryRejected += value => rejected = value;

            session.PauseGame();
            session.Tick(10f);
            var reason = session.TryDeliver(HouseId(1), DeliveryPosition);

            Assert.AreEqual(GameState.Paused, session.State);
            Assert.AreEqual(90f, session.TimeRemaining);
            Assert.AreEqual(0f, session.ElapsedTime);
            Assert.AreEqual(DeliveryRejectionReason.GameNotRunning, reason);
            Assert.AreEqual(DeliveryRejectionReason.GameNotRunning, rejected.Reason);

            session.ResumeGame();
            session.Tick(10f);

            Assert.AreEqual(GameState.Playing, session.State);
            Assert.AreEqual(80f, session.TimeRemaining);
            Assert.AreEqual(2, stateChanges.Count);
            Assert.AreEqual(GameState.Paused, stateChanges[0].Current);
            Assert.AreEqual(GameState.Playing, stateChanges[1].Current);
        }

        [Test]
        public void RestartFromPlayingPausedWonAndLostResetsRoundInOrder()
        {
            foreach (var startingState in new[] { GameState.Playing, GameState.Paused, GameState.Won, GameState.Lost })
            {
                var session = CreateSession(new GameSettings(), 8);
                session.StartGame();
                if (startingState == GameState.Paused)
                {
                    session.TryDeliver(HouseId(1), DeliveryPosition);
                    session.PauseGame();
                }
                else if (startingState == GameState.Won)
                {
                    for (var i = 1; i <= 6; i++)
                        session.TryDeliver(HouseId(i), DeliveryPosition);
                }
                else if (startingState == GameState.Lost)
                {
                    session.TryDeliver(HouseId(1), DeliveryPosition);
                    session.Tick(90f);
                }
                else
                {
                    session.TryDeliver(HouseId(1), DeliveryPosition);
                    session.Tick(7f);
                }

                var previousState = session.State;
                Assert.AreEqual(startingState, previousState);
                var events = new List<string>();
                session.RoundReset += () =>
                {
                    Assert.AreEqual(GameState.Playing, session.State);
                    events.Add("RoundReset");
                };
                session.GameStateChanged += change => events.Add($"State:{change.Previous}>{change.Current}");
                session.TimerUpdated += update =>
                {
                    Assert.AreEqual(90f, update.TimeRemaining);
                    events.Add("Timer");
                };
                session.DeliveryProgressChanged += progress =>
                {
                    Assert.AreEqual(0, progress.Delivered);
                    events.Add("Progress");
                };
                session.GameStarted += () => events.Add("Started");

                session.RestartGame();

                Assert.AreEqual($"RoundReset|State:{startingState}>Playing|Timer|Progress|Started", string.Join("|", events));
                Assert.AreEqual(GameState.Playing, session.State);
                Assert.AreEqual(90f, session.TimeRemaining);
                Assert.AreEqual(0f, session.ElapsedTime);
                Assert.AreEqual(0, session.Progress.Delivered);
                Assert.AreEqual(8, session.Progress.GiftsRemaining);
                Assert.IsFalse(session.IsDelivered(HouseId(1)));
            }
        }

        [Test]
        public void RestartFromMainMenuBehavesLikeStartGame()
        {
            var session = new GameSession(new GameSettings());
            var events = new List<string>();
            var roundResetCount = 0;
            session.RoundReset += () => roundResetCount++;
            session.GameStateChanged += change => events.Add($"State:{change.Previous}>{change.Current}");
            session.TimerUpdated += _ => events.Add("Timer");
            session.DeliveryProgressChanged += _ => events.Add("Progress");
            session.GameStarted += () => events.Add("Started");

            session.RestartGame();

            Assert.AreEqual("State:MainMenu>Playing|Timer|Progress|Started", string.Join("|", events));
            Assert.AreEqual(0, roundResetCount);
        }

        [Test]
        public void ReturnToMainMenuResetsRoundAndIsNoOpInMainMenu()
        {
            var session = CreateSession(new GameSettings(), 8);
            session.StartGame();
            session.TryDeliver(HouseId(1), DeliveryPosition);
            session.PauseGame();
            var events = new List<string>();
            session.RoundReset += () => events.Add("RoundReset");
            session.GameStateChanged += change => events.Add($"State:{change.Previous}>{change.Current}");
            session.TimerUpdated += update =>
            {
                Assert.AreEqual(90f, update.TimeRemaining);
                events.Add("Timer");
            };
            session.DeliveryProgressChanged += progress =>
            {
                Assert.AreEqual(0, progress.Delivered);
                events.Add("Progress");
            };

            session.ReturnToMainMenu();
            var eventCount = events.Count;
            session.ReturnToMainMenu();

            Assert.AreEqual("RoundReset|State:Paused>MainMenu|Timer|Progress", string.Join("|", events));
            Assert.AreEqual(eventCount, events.Count);
            Assert.AreEqual(GameState.MainMenu, session.State);
            Assert.AreEqual(90f, session.TimeRemaining);
            Assert.AreEqual(0f, session.ElapsedTime);
            Assert.AreEqual(8, session.Progress.GiftsRemaining);
            Assert.IsFalse(session.IsDelivered(HouseId(1)));
        }

        [Test]
        public void SetHousesIgnoresInvalidIdsClampsRequirementAndClearsDeliveries()
        {
            var settings = new GameSettings { totalHouses = 8, requiredDeliveries = 6, giftsPerHouse = 3 };
            var session = new GameSession(settings);

            var ignored = session.SetHouses(new[] { "alpha", "", "beta", "alpha", null, "   " });

            Assert.AreEqual(4, ignored.Count);
            Assert.AreEqual("", ignored[0]);
            Assert.AreEqual("alpha", ignored[1]);
            Assert.IsNull(ignored[2]);
            Assert.AreEqual("   ", ignored[3]);
            Assert.AreEqual(2, session.Progress.TotalHouses);
            Assert.AreEqual(2, session.Progress.Required);
            Assert.AreEqual(6, session.Progress.GiftsRemaining);

            session.StartGame();
            Assert.IsNull(session.TryDeliver("alpha", DeliveryPosition));
            var ignoredReplacement = session.SetHouses(new[] { "gamma" });

            Assert.AreEqual(0, ignoredReplacement.Count);
            Assert.IsFalse(session.IsDelivered("alpha"));
            Assert.AreEqual(0, session.Progress.Delivered);
            Assert.AreEqual(1, session.Progress.TotalHouses);
            Assert.AreEqual(1, session.Progress.Required);
            Assert.AreEqual(3, session.Progress.GiftsRemaining);
        }

        [Test]
        public void RequiredDeliveryCountIsClampedToAtLeastOne()
        {
            var session = new GameSession(new GameSettings { totalHouses = 8, requiredDeliveries = 0 });

            Assert.AreEqual(1, session.Progress.Required);
        }

        private static GameSession CreateSession(GameSettings settings, int houseCount)
        {
            var session = new GameSession(settings);
            session.SetHouses(HouseIds(houseCount));
            return session;
        }

        private static string[] HouseIds(int count)
        {
            var ids = new string[count];
            for (var i = 0; i < count; i++)
                ids[i] = HouseId(i + 1);
            return ids;
        }

        private static string HouseId(int number) => "house-" + number;
    }
}
