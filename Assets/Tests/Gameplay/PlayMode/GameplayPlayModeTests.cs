using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SantaRush.Core;
using SantaRush.Gameplay;
using SantaRush.Interfaces;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SantaRush.Tests.Gameplay.PlayMode
{
    public class GameplayPlayModeTests
    {
        private readonly List<GameObject> createdObjects = new List<GameObject>();
        private readonly List<Object> createdAssets = new List<Object>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SantaRushServices.Reset();
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var gameObject in createdObjects)
            {
                if (gameObject != null)
                    Object.Destroy(gameObject);
            }
            foreach (var asset in createdAssets)
            {
                if (asset != null)
                    Object.Destroy(asset);
            }
            createdObjects.Clear();
            createdAssets.Clear();
            Time.timeScale = 1f;
            yield return null;
            SantaRushServices.Reset();
        }

        [UnityTest]
        public IEnumerator CarrierEntryDeliversOnceAndReentryIsRejected()
        {
            var fixture = CreateFixture(2, 2, false, 90f);
            yield return null;
            var deliveredCount = 0;
            var rejectionReasons = new List<DeliveryRejectionReason>();
            fixture.Game.GiftDelivered += _ => deliveredCount++;
            fixture.Game.DeliveryRejected += value => rejectionReasons.Add(value.Reason);

            yield return MoveIntoHouse(fixture.PlayerBody, fixture.Houses[0]);
            Assert.AreEqual(1, fixture.Game.Progress.Delivered);
            Assert.AreEqual(1, deliveredCount);
            Assert.IsTrue(fixture.Houses[0].IsDelivered);

            yield return MoveOutsideHouse(fixture.PlayerBody, fixture.Houses[0]);
            yield return MoveIntoHouse(fixture.PlayerBody, fixture.Houses[0]);

            Assert.AreEqual(1, fixture.Game.Progress.Delivered);
            Assert.AreEqual(1, deliveredCount);
            CollectionAssert.AreEqual(new[] { DeliveryRejectionReason.AlreadyDelivered }, rejectionReasons);
        }

        [UnityTest]
        public IEnumerator MainMenuEntryDoesNotDeliver()
        {
            var fixture = CreateFixture(1, 1, true, 90f);
            yield return null;
            var rejectedCount = 0;
            fixture.Game.DeliveryRejected += _ => rejectedCount++;

            yield return MoveIntoHouse(fixture.PlayerBody, fixture.Houses[0]);

            Assert.AreEqual(GameState.MainMenu, fixture.Game.State);
            Assert.AreEqual(0, fixture.Game.Progress.Delivered);
            Assert.AreEqual(0, rejectedCount);
            Assert.IsFalse(fixture.Houses[0].IsDelivered);
        }

        [UnityTest]
        public IEnumerator SixDeliveriesWinAndDisablePlayerControls()
        {
            var fixture = CreateFixture(6, 6, false, 90f);
            yield return null;

            foreach (var house in fixture.Houses)
                yield return MoveIntoHouse(fixture.PlayerBody, house);

            Assert.AreEqual(GameState.Won, fixture.Game.State);
            Assert.AreEqual(6, fixture.Game.Progress.Delivered);
            Assert.IsFalse(fixture.Player.ControlsEnabled);
        }

        [UnityTest]
        public IEnumerator TimerExpiryEndsRoundAsLost()
        {
            var fixture = CreateFixture(1, 1, false, 1f);
            yield return new WaitForSeconds(1.2f);

            Assert.AreEqual(GameState.Lost, fixture.Game.State);
            Assert.AreEqual(0f, fixture.Game.TimeRemaining);
        }

        [UnityTest]
        public IEnumerator RestartAfterWinResetsHousesPlayerAndTimer()
        {
            var fixture = CreateFixture(6, 6, false, 90f);
            yield return null;
            foreach (var house in fixture.Houses)
                yield return MoveIntoHouse(fixture.PlayerBody, house);
            Assert.AreEqual(GameState.Won, fixture.Game.State);

            fixture.PlayerBody.linearVelocity = new Vector3(5f, 4f, 3f);
            fixture.Game.RestartGame();

            Assert.AreEqual(GameState.Playing, fixture.Game.State);
            Assert.AreEqual(90f, fixture.Game.TimeRemaining);
            Assert.AreEqual(0, fixture.Game.Progress.Delivered);
            Assert.IsTrue(fixture.PlayerBody.linearVelocity.sqrMagnitude < 0.0001f);
            Assert.AreEqual(fixture.Player.SpawnPose.position, fixture.PlayerBody.position);
            foreach (var house in fixture.Houses)
                Assert.IsFalse(house.IsDelivered);
        }

        [UnityTest]
        public IEnumerator SimulatedForwardAndBoostInputDriveSpeed()
        {
            var player = CreatePlayer(new Vector3(0f, 20f, 0f));
            player.Controller.SetControlsEnabled(true);
            player.Input.SetSimulatedInput(Vector2.up, 0f, false);
            yield return FixedSteps(75);

            Assert.Greater(player.Controller.Speed, 0f);
            Assert.LessOrEqual(player.Controller.Speed, player.Controller.Settings.maxSpeed + 0.1f);

            player.Input.SetSimulatedInput(Vector2.up, 0f, true);
            yield return FixedSteps(40);

            Assert.Greater(player.Controller.Speed, player.Controller.Settings.maxSpeed);
        }

        [UnityTest]
        public IEnumerator SimulatedUpInputRespectsMaximumAltitude()
        {
            var player = CreatePlayer(new Vector3(0f, 20f, 0f));
            player.Controller.SetControlsEnabled(true);
            player.Input.SetSimulatedInput(Vector2.zero, 1f, false);
            yield return FixedSteps(240);

            Assert.LessOrEqual(player.Controller.Altitude, player.Controller.Settings.maxAltitude + 0.1f);
        }

        [UnityTest]
        public IEnumerator SimulatedDownInputRespectsMinimumAltitude()
        {
            var player = CreatePlayer(new Vector3(0f, 20f, 0f));
            player.Controller.SetControlsEnabled(true);
            player.Input.SetSimulatedInput(Vector2.zero, -1f, false);
            yield return FixedSteps(150);

            Assert.GreaterOrEqual(player.Controller.Altitude, player.Controller.Settings.minAltitude - 0.1f);
        }

        [UnityTest]
        public IEnumerator TurningBanksRightAndDisabledControlsGlideToHover()
        {
            var player = CreatePlayer(new Vector3(0f, 20f, 0f));
            player.Controller.SetControlsEnabled(true);
            player.Input.SetSimulatedInput(Vector2.right, 0f, false);
            yield return FixedSteps(20);
            Assert.Greater(player.Controller.BankAngle, 0f);

            player.Input.SetSimulatedInput(Vector2.up, 0f, false);
            yield return FixedSteps(75);
            Assert.Greater(player.Controller.Speed, 0f);

            player.Controller.SetControlsEnabled(false);
            yield return FixedSteps(110);
            Assert.AreEqual(0f, player.Controller.Speed, 0.1f);
        }

        [UnityTest]
        public IEnumerator GrayboxSceneHasRegisteredHousesPlayerAndActiveGame()
        {
            yield return SceneManager.LoadSceneAsync("Gameplay_Graybox", LoadSceneMode.Single);
            yield return null;

            var houses = Object.FindObjectsByType<HouseDeliveryPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var ids = new HashSet<string>();
            Assert.AreEqual(8, houses.Length);
            foreach (var house in houses)
            {
                Assert.IsTrue(ids.Add(house.HouseId));
                Assert.IsTrue(house.DeliveryTrigger.isTrigger);
                var chimneyTop = house.transform.Find("Chimney").GetComponent<Renderer>().bounds.max.y;
                Assert.GreaterOrEqual(house.DeliveryTrigger.bounds.min.y, chimneyTop + 1f - 0.05f);
            }

            var playerObject = GameObject.FindWithTag("Player");
            Assert.IsNotNull(playerObject);
            Assert.AreSame(playerObject.GetComponent<PlayerController>(), SantaRushServices.Player);
            var manager = Object.FindFirstObjectByType<GameManager>();
            Assert.IsNotNull(manager);
            Assert.AreEqual(GameState.Playing, manager.State);
        }

        private Fixture CreateFixture(int houseCount, int required, bool startInMainMenu, float timeLimit)
        {
            var player = CreatePlayer(new Vector3(0f, 20f, -25f));
            var houses = new List<HouseDeliveryPoint>();
            for (var i = 0; i < houseCount; i++)
                houses.Add(CreateHouse($"test-house-{i + 1}", new Vector3(i * 16f, 20f, 0f)));

            var actions = CreateInputActions();
            var managerObject = new GameObject("GameManager");
            managerObject.SetActive(false);
            createdObjects.Add(managerObject);
            var manager = managerObject.AddComponent<GameManager>();
            SetPrivateField(manager, "settings", new GameSettings
            {
                totalHouses = houseCount,
                requiredDeliveries = required,
                timeLimitSeconds = timeLimit,
                giftsPerHouse = 1
            });
            SetPrivateField(manager, "player", player.Controller);
            SetPrivateField(manager, "inputActions", actions);
            SetPrivateField(manager, "houses", houses);
            SetPrivateField(manager, "startInMainMenu", startInMainMenu);
            managerObject.SetActive(true);

            return new Fixture(manager, player, houses);
        }

        private HouseDeliveryPoint CreateHouse(string id, Vector3 position)
        {
            var root = new GameObject(id);
            root.transform.position = position;
            createdObjects.Add(root);
            var house = root.AddComponent<HouseDeliveryPoint>();

            var zone = new GameObject("DeliveryZone");
            zone.transform.SetParent(root.transform, false);
            var collider = zone.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(10f, 10f, 10f);
            zone.AddComponent<DeliveryTrigger>();

            var point = new GameObject("DeliveryPoint").transform;
            point.SetParent(root.transform, false);
            house.Configure(id, collider, point);
            return house;
        }

        private PlayerObjects CreatePlayer(Vector3 position)
        {
            var root = new GameObject("Player");
            root.tag = "Player";
            root.transform.position = position;
            createdObjects.Add(root);

            var body = root.AddComponent<Rigidbody>();
            body.useGravity = false;
            var collider = root.AddComponent<CapsuleCollider>();
            collider.radius = 0.5f;
            collider.height = 1f;
            var input = root.AddComponent<FlightInput>();
            var controller = root.AddComponent<PlayerController>();
            return new PlayerObjects(root, body, input, controller);
        }

        private InputActionAsset CreateInputActions()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            createdAssets.Add(asset);
            var flight = asset.AddActionMap("Flight");
            flight.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            flight.AddAction("Vertical", InputActionType.Value, expectedControlLayout: "Axis");
            flight.AddAction("Boost", InputActionType.Button);
            flight.AddAction("Confirm", InputActionType.Button);
            flight.AddAction("Pause", InputActionType.Button);
            flight.AddAction("Restart", InputActionType.Button);
            return asset;
        }

        private static IEnumerator MoveIntoHouse(Rigidbody body, HouseDeliveryPoint house)
        {
            body.position = house.DeliveryPosition;
            Physics.SyncTransforms();
            yield return FixedSteps(3);
        }

        private static IEnumerator MoveOutsideHouse(Rigidbody body, HouseDeliveryPoint house)
        {
            body.position = house.DeliveryPosition + Vector3.back * 20f;
            Physics.SyncTransforms();
            yield return FixedSteps(3);
        }

        private static IEnumerator FixedSteps(int count)
        {
            for (var i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        private static void SetPrivateField<T>(object target, string fieldName, T value)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Private field '{fieldName}' was not found.");
            field.SetValue(target, value);
        }

        private sealed class Fixture
        {
            public Fixture(GameManager game, PlayerObjects player, List<HouseDeliveryPoint> houses)
            {
                Game = game;
                Player = player.Controller;
                PlayerBody = player.Body;
                Houses = houses;
            }

            public GameManager Game { get; }
            public PlayerController Player { get; }
            public Rigidbody PlayerBody { get; }
            public List<HouseDeliveryPoint> Houses { get; }
        }

        private sealed class PlayerObjects
        {
            public PlayerObjects(GameObject gameObject, Rigidbody body, FlightInput input, PlayerController controller)
            {
                GameObject = gameObject;
                Body = body;
                Input = input;
                Controller = controller;
            }

            public GameObject GameObject { get; }
            public Rigidbody Body { get; }
            public FlightInput Input { get; }
            public PlayerController Controller { get; }
        }
    }
}
