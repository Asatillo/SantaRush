using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SantaRush.Gameplay;
using SantaRush.Interfaces;
using SantaRush.Presentation.UI;
using SantaRush.Presentation.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SantaRush.Presentation.Tests.PlayMode
{
    /// <summary>
    /// End-to-end checks of Assets/Scenes/Main.unity: scene wiring, menu -> play -> deliveries -> win,
    /// restart, time-out loss, back to menu, and a flight/chase-camera smoke test.
    /// </summary>
    public class MainScenePlayModeTests
    {
        const string MainScenePath = "Assets/Scenes/Main.unity";
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // ------------------------------------------------------------------ setup

        readonly List<string> _logs = new List<string>();

        void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Log) _logs.Add($"[{type}] {message}");
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            _logs.Clear();
            Application.logMessageReceived += OnLog;
            yield return LoadMainScene();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Application.logMessageReceived -= OnLog;
            TestContext.WriteLine($"Non-info log messages: {_logs.Count}");
            foreach (string l in _logs) TestContext.WriteLine(l);
            var player = Object.FindFirstObjectByType<FlightInput>();
            if (player != null) player.ClearSimulatedInput();

            // Swap to an empty scene so the next test starts from a clean registry.
            Scene empty = SceneManager.CreateScene("PresentationTestsEmpty_" + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
            yield return null;
            SantaRushServices.Reset();
        }

        static IEnumerator LoadMainScene()
        {
#if UNITY_EDITOR
            AsyncOperation op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                MainScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            Assert.IsNotNull(op, "Could not load " + MainScenePath);
            yield return op;
            // Let Start() run and the UI settle for a couple of frames.
            yield return null;
            yield return null;
#else
            Assert.Ignore("Main scene tests load the scene through the editor.");
            yield break;
#endif
        }

        // ------------------------------------------------------------------ a. wiring

        [UnityTest]
        public IEnumerator A_SceneLoadsWiredInMainMenu()
        {
            var managers = Object.FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, managers.Length, "Exactly one GameManager expected");
            ISantaRushGame game = SantaRushServices.Game;
            Assert.IsNotNull(game, "GameManager not registered");
            Assert.AreSame(managers[0], game);
            Assert.AreEqual(GameState.MainMenu, game.State);

            Assert.IsNotNull(SantaRushServices.Player, "Player not registered");
            var playerGo = GameObject.FindWithTag("Player");
            Assert.IsNotNull(playerGo);
            Assert.AreSame(playerGo.transform, SantaRushServices.Player.Transform);

            var ids = SantaRushServices.DeliveryPoints.Select(p => p.HouseId).OrderBy(s => s).ToArray();
            CollectionAssert.AreEqual(Enumerable.Range(1, 8).Select(i => $"house_{i:00}").ToArray(), ids,
                "Registered delivery points: " + string.Join(", ", ids));
            Assert.AreEqual(8, game.Progress.TotalHouses);
            Assert.AreEqual(6, game.Progress.Required);

            var screens = Screens();
            Assert.Greater(Field<CanvasGroup>(screens, "mainMenu").alpha, 0.9f, "Main menu not visible");
            Assert.Less(Field<CanvasGroup>(screens, "hud").alpha, 0.1f, "HUD visible in main menu");
            Assert.Less(Field<CanvasGroup>(screens, "results").alpha, 0.1f, "Results visible in main menu");

#if UNITY_EDITOR
            var missing = new List<string>();
            foreach (GameObject go in AllSceneObjects())
            {
                int n = UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (n > 0) missing.Add($"{Path(go.transform)} ({n})");
            }
            Assert.IsEmpty(missing, "Objects with missing scripts:\n" + string.Join("\n", missing));
#endif

            yield return null;

            var nulls = new List<string>();
            RequireAll<ChaseCamera>(nulls, "target", "lookTarget");
            RequireAll<GameHUD>(nulls, "timerText", "giftsText", "progressFill", "boostFill", "boostLabel");
            RequireAll<MainMenuUI>(nulls, "titleText", "subtitleText", "playButton");
            RequireAll<ResultsScreenUI>(nulls, "titleText", "statsText", "restartButton", "menuButton");
            RequireAll<PausePanelUI>(nulls, "resumeButton", "restartButton", "menuButton");
            RequireAll<UIScreenController>(nulls, "mainMenu", "hud", "results", "pausePanel");
            RequireAll<DeliveryNotification>(nulls, "messageText");
            RequireAll<DeliveryEffects>(nulls, "burstPrefab", "giftPrefab", "beaconPrefab");
            RequireAll<SantaRush.Presentation.Audio.GameAudio>(nulls, "musicSource", "bellsSource", "sfxSource",
                "musicClip", "sleighBellsClip", "deliveryClip", "boostClip", "winClip", "loseClip", "uiClickClip");
            Assert.IsEmpty(nulls, "Null required references:\n" + string.Join("\n", nulls));

#if UNITY_EDITOR
            // Generic: any serialized object reference on a presentation component that points at a lost object.
            var broken = new List<string>();
            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Namespace == null || !mb.GetType().Namespace.StartsWith("SantaRush")) continue;
                var so = new UnityEditor.SerializedObject(mb);
                var it = so.GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != UnityEditor.SerializedPropertyType.ObjectReference) continue;
#pragma warning disable CS0618
                    if (it.objectReferenceValue == null && it.objectReferenceInstanceIDValue != 0)
#pragma warning restore CS0618
                        broken.Add($"{mb.GetType().Name} on {Path(mb.transform)}: {it.propertyPath}");
                }
            }
            Assert.IsEmpty(broken, "Broken (missing) references:\n" + string.Join("\n", broken));
#endif
        }

        // ------------------------------------------------------------------ b-d. full round flow

        [UnityTest]
        public IEnumerator B_To_D_PlayDeliverWinRestartLoseMenu()
        {
            ISantaRushGame game = SantaRushServices.Game;
            Assert.IsNotNull(game);
            var screens = Screens();
            var hud = Single<GameHUD>();
            var results = Single<ResultsScreenUI>();
            var menu = Single<MainMenuUI>();
            var notification = Single<DeliveryNotification>();
            var effects = Single<DeliveryEffects>();
            TMP_Text timerText = Field<TMP_Text>(hud, "timerText");
            TMP_Text giftsText = Field<TMP_Text>(hud, "giftsText");
            TMP_Text titleText = Field<TMP_Text>(results, "titleText");
            CanvasGroup hudGroup = Field<CanvasGroup>(screens, "hud");
            CanvasGroup resultsGroup = Field<CanvasGroup>(screens, "results");
            CanvasGroup menuGroup = Field<CanvasGroup>(screens, "mainMenu");

            var delivered = new List<GiftDeliveredEvent>();
            var ended = new List<GameEndedEvent>();
            game.GiftDelivered += e => delivered.Add(e);
            game.GameEnded += e => ended.Add(e);

            // ---- b. PLAY
            Field<Button>(menu, "playButton").onClick.Invoke();
            Assert.AreEqual(GameState.Playing, game.State);
            yield return WaitRealtime(0.6f);
            Assert.Greater(hudGroup.alpha, 0.9f, "HUD not visible after Play");
            Assert.Less(menuGroup.alpha, 0.1f, "Main menu still visible after Play");
            StringAssert.StartsWith("TIME: 01:", timerText.text);
            Assert.AreEqual("GIFTS: 0 / 6", giftsText.text);

            // ---- c. six deliveries
            Transform beaconRoot = BeaconContainer();
            var houses = Object.FindObjectsByType<HouseDeliveryPoint>(FindObjectsSortMode.None)
                .OrderBy(h => h.HouseId).ToList();
            Assert.AreEqual(8, houses.Count);
            foreach (var h in houses)
                Assert.IsTrue(Beacon(beaconRoot, h.HouseId).activeSelf, $"Beacon {h.HouseId} hidden before delivery");

            var playerBody = SantaRushServices.Player.Transform.GetComponent<Rigidbody>();
            Vector3 outside = playerBody.position;
            for (int i = 0; i < 6; i++)
            {
                HouseDeliveryPoint house = houses[i];
                yield return Teleport(playerBody, house.DeliveryTrigger.bounds.center);
                yield return null; // let Update-driven presentation react

                Assert.AreEqual(i + 1, delivered.Count, $"GiftDelivered did not fire for {house.HouseId}");
                Assert.AreEqual(house.HouseId, delivered[i].HouseId);
                Assert.AreEqual($"GIFTS: {i + 1} / 6", giftsText.text);
                Assert.IsFalse(string.IsNullOrWhiteSpace(Field<TMP_Text>(notification, "messageText").text),
                    "Delivery notification has no text");
                Assert.Greater(NotificationAlpha(notification), 0.01f, "Delivery notification not visible");
                var bursts = Field<List<ParticleSystem>>(effects, "_bursts");
                Assert.IsTrue(bursts.Any(b => b != null && b.gameObject.activeInHierarchy && b.isPlaying),
                    "No delivery burst playing");
                Assert.IsFalse(Beacon(beaconRoot, house.HouseId).activeSelf, $"Beacon {house.HouseId} still shown");

                if (i < 5)
                {
                    Assert.AreEqual(GameState.Playing, game.State);
                    yield return Teleport(playerBody, outside);
                }
            }

            Assert.AreEqual(GameState.Won, game.State);
            Assert.AreEqual(1, ended.Count);
            Assert.AreEqual(GameResult.Won, ended[0].Result);
            yield return WaitRealtime(0.6f);
            Assert.Greater(resultsGroup.alpha, 0.9f, "Results screen not visible after win");
            Assert.Less(hudGroup.alpha, 0.1f, "HUD still visible after win");
            Assert.AreEqual("CHRISTMAS SAVED!", titleText.text);

            // ---- d. Restart
            Field<Button>(results, "restartButton").onClick.Invoke();
            Assert.AreEqual(GameState.Playing, game.State);
            yield return WaitRealtime(0.6f);
            Assert.AreEqual("GIFTS: 0 / 6", giftsText.text);
            Assert.Greater(game.TimeRemaining, game.TimeLimit - 2f, "Timer not reset");
            StringAssert.StartsWith("TIME: 01:", timerText.text);
            Assert.Greater(hudGroup.alpha, 0.9f);
            Assert.Less(resultsGroup.alpha, 0.1f);
            foreach (var h in houses)
                Assert.IsTrue(Beacon(beaconRoot, h.HouseId).activeSelf, $"Beacon {h.HouseId} not restored after restart");

            // ---- d. lose by time-out (90 s at 20x ~ 4.5 s real)
            Time.timeScale = 20f;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (game.State == GameState.Playing && Time.realtimeSinceStartup < deadline) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(GameState.Lost, game.State, "Round did not time out");
            Assert.AreEqual(2, ended.Count);
            Assert.AreEqual(GameResult.Lost, ended[1].Result);
            yield return WaitRealtime(0.6f);
            Assert.Greater(resultsGroup.alpha, 0.9f, "Results screen not visible after loss");
            Assert.AreEqual("OH NO! CHRISTMAS IS RUNNING LATE!", titleText.text);
            StringAssert.StartsWith("TIME: 00:00", timerText.text);

            // ---- d. Menu
            Field<Button>(results, "menuButton").onClick.Invoke();
            Assert.AreEqual(GameState.MainMenu, game.State);
            yield return WaitRealtime(0.6f);
            Assert.Greater(menuGroup.alpha, 0.9f, "Main menu not visible after Menu");
            Assert.Less(resultsGroup.alpha, 0.1f);
            Assert.Less(hudGroup.alpha, 0.1f);
        }

        // ------------------------------------------------------------------ e. flight smoke

        [UnityTest]
        public IEnumerator E_FlightForwardChaseCameraFollows()
        {
            ISantaRushGame game = SantaRushServices.Game;
            Field<Button>(Single<MainMenuUI>(), "playButton").onClick.Invoke();
            Assert.AreEqual(GameState.Playing, game.State);
            yield return null;

            Transform player = SantaRushServices.Player.Transform;
            var input = player.GetComponent<FlightInput>();
            var cam = Single<ChaseCamera>().transform;
            Vector3 start = player.position;

            input.SetSimulatedInput(new Vector2(0f, 1f), 0f, false);
            float end = Time.time + 2f;
            var failures = new List<string>();
            while (Time.time < end)
            {
                yield return null;
                if (cam.position.y <= player.position.y) failures.Add($"t={Time.time:F2} camera below player");
                if (!CameraClear(cam.position, player)) failures.Add($"t={Time.time:F2} camera inside collider at {cam.position}");
            }
            input.ClearSimulatedInput();

            Vector3 moved = player.position - start;
            Assert.Greater(moved.z, 10f, $"Player did not fly forward (+Z): moved {moved}");
            Assert.Less(Mathf.Abs(moved.x), 2f, $"Player drifted sideways: {moved}");
            Assert.Greater(SantaRushServices.Player.Speed, 10f);
            Assert.Less(cam.position.z, player.position.z, "Camera not behind the player");
            Assert.Greater(cam.position.y, player.position.y, "Camera not above the player");
            Assert.IsTrue(CameraClear(cam.position, player), "Camera inside a collider");
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(10)));
            float dist = Vector3.Distance(cam.position, player.position);
            Assert.That(dist, Is.InRange(5f, 30f), "Chase distance out of range");
        }

        // ------------------------------------------------------------------ helpers

        static IEnumerator Teleport(Rigidbody body, Vector3 position)
        {
            body.position = position;
            body.transform.position = position;
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
        }

        static IEnumerator WaitRealtime(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        static bool CameraClear(Vector3 pos, Transform player)
        {
            foreach (Collider c in Physics.OverlapSphere(pos, 0.2f, ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(player.root)) return false;
            return true;
        }

        static float NotificationAlpha(DeliveryNotification n)
        {
            var group = Field<CanvasGroup>(n, "canvasGroup");
            return group != null ? group.alpha : Field<TMP_Text>(n, "messageText").alpha;
        }

        static Transform BeaconContainer()
        {
            var root = GameObject.Find("DeliveryEffects_Runtime");
            Assert.IsNotNull(root, "DeliveryEffects_Runtime container not found");
            return root.transform;
        }

        static GameObject Beacon(Transform container, string houseId)
        {
            Transform t = container.Find("Beacon_" + houseId);
            Assert.IsNotNull(t, "Beacon not found for " + houseId);
            return t.gameObject;
        }

        static UIScreenController Screens() => Single<UIScreenController>();

        static T Single<T>() where T : Object
        {
            var all = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, all.Length, $"Expected exactly one {typeof(T).Name}, found {all.Length}");
            return all[0];
        }

        static T Field<T>(object target, string name)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, Fields);
                if (f != null) return (T)f.GetValue(target);
            }
            Assert.Fail($"Field {target.GetType().Name}.{name} not found");
            return default;
        }

        static void RequireAll<T>(List<string> nulls, params string[] fields) where T : Component
        {
            var all = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all.Length == 0) { nulls.Add($"no {typeof(T).Name} in scene"); return; }
            foreach (T c in all)
            foreach (string f in fields)
            {
                object v = Field<object>(c, f);
                if (v == null || (v is Object o && o == null)) nulls.Add($"{typeof(T).Name}.{f} on {Path(c.transform)}");
            }
        }

        static IEnumerable<GameObject> AllSceneObjects()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (GameObject root in s.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    yield return t.gameObject;
            }
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
