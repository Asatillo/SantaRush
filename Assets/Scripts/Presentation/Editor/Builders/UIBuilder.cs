using System.Collections.Generic;
using System.IO;
using SantaRush.Presentation.Audio;
using SantaRush.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SantaRush.Presentation.Editor.Builders
{
    /// <summary>
    /// Authors the scene's audio object (GameAudio + sources) and the full UI canvas
    /// (main menu, HUD, pause, results, delivery toast, EventSystem) and wires every
    /// Presentation.UI / Presentation.Audio component through SerializedObject.
    /// Safe to run repeatedly: assets are loaded-or-created, scene children are rebuilt.
    /// </summary>
    public static class UIBuilder
    {
        // ---- Asset paths ----
        private const string FontsDir = BuildUtil.UIDir + "/Fonts";
        private const string GeneratedDir = BuildUtil.UIDir + "/Generated";
        private const string DisplayTtfPath = FontsDir + "/LuckiestGuy-Regular.ttf";
        private const string DisplayFontAssetPath = FontsDir + "/LuckiestGuy SDF.asset";
        private const string TitlePresetPath = FontsDir + "/LuckiestGuy SDF - Title.mat";
        private const string HudPresetPath = FontsDir + "/LuckiestGuy SDF - HUD.mat";
        private const string LegacyFontAssetPath = FontsDir + "/LegacyRuntime SDF.asset";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string LiberationSansPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";
        private const string TmpEssentialsFile = "TMP Essential Resources.unitypackage";
        private const string SdfShaderName = "TextMeshPro/Distance Field";
        private const string MobileSdfShaderName = "TextMeshPro/Mobile/Distance Field";

        private const string MusicPath = BuildUtil.AudioDir + "/Music/Music_WinteryLoop.wav";
        private const string BellsPath = BuildUtil.AudioDir + "/SFX/SleighBells_Loop.wav";
        private const string DeliveryPath = BuildUtil.AudioDir + "/SFX/Delivery.ogg";
        private const string BoostPath = BuildUtil.AudioDir + "/SFX/Boost_Whoosh.wav";
        private const string WinPath = BuildUtil.AudioDir + "/SFX/Win.ogg";
        private const string LosePath = BuildUtil.AudioDir + "/SFX/Lose.ogg";
        private const string ClickPath = BuildUtil.AudioDir + "/UI/UI_Click.ogg";

        private const string PreloadCharacters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\u00B7\u2022";

        // ---- Palette ----
        private static readonly Color Navy = new Color(0.03f, 0.07f, 0.20f, 0.80f);
        private static readonly Color NavyDeep = new Color(0.01f, 0.02f, 0.08f, 0.95f);
        private static readonly Color PanelColor = new Color(0.05f, 0.10f, 0.26f, 0.78f);
        private static readonly Color WindowColor = new Color(0.06f, 0.12f, 0.30f, 0.96f);
        private static readonly Color Dim = new Color(0f, 0f, 0.04f, 0.62f);
        private static readonly Color BarBack = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color Red = new Color(0.86f, 0.12f, 0.15f, 1f);
        private static readonly Color Green = new Color(0.16f, 0.62f, 0.32f, 1f);
        private static readonly Color Blue = new Color(0.16f, 0.28f, 0.52f, 1f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.30f, 1f);
        private static readonly Color Snow = new Color(0.92f, 0.96f, 1f, 1f);
        private static readonly Color OutlineRed = new Color(0.45f, 0.03f, 0.06f, 1f);
        private static readonly Color OutlineDark = new Color(0.02f, 0.04f, 0.12f, 1f);

        private sealed class Fonts
        {
            public TMP_FontAsset Display;
            public TMP_FontAsset Body;
            public Material TitlePreset;
            public Material HudPreset;
        }

        private sealed class Sprites
        {
            public Sprite Rounded;
            public Sprite White;
            public Sprite Gradient;
        }

        // =====================================================================
        // Audio
        // =====================================================================

        /// <summary>Adds GameAudio to <paramref name="audio"/> with Music/SleighBells/SFX child sources and all clips.</summary>
        public static void BuildAudio(Transform audio)
        {
            if (audio == null) { Debug.LogError("[UIBuilder] BuildAudio: audio root is null."); return; }

            ClearChildren(audio, "Music", "SleighBells", "SFX");
            AudioSource music = NewSource(audio, "Music", true);
            AudioSource bells = NewSource(audio, "SleighBells", true);
            AudioSource sfx = NewSource(audio, "SFX", false);

            GameAudio gameAudio = audio.GetComponent<GameAudio>();
            if (gameAudio == null) gameAudio = audio.gameObject.AddComponent<GameAudio>();

            Wire(gameAudio,
                ("musicSource", music),
                ("bellsSource", bells),
                ("sfxSource", sfx),
                ("musicClip", Clip(MusicPath)),
                ("sleighBellsClip", Clip(BellsPath)),
                ("deliveryClip", Clip(DeliveryPath)),
                ("boostClip", Clip(BoostPath)),
                ("winClip", Clip(WinPath)),
                ("loseClip", Clip(LosePath)),
                ("uiClickClip", Clip(ClickPath)));
        }

        private static AudioSource NewSource(Transform parent, string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        private static AudioClip Clip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"[UIBuilder] Missing audio clip: {path}");
            return clip;
        }

        // =====================================================================
        // UI
        // =====================================================================

        /// <summary>Builds Canvas (+ all screens) and EventSystem under <paramref name="ui"/>.</summary>
        public static void BuildUI(Transform ui)
        {
            if (ui == null) { Debug.LogError("[UIBuilder] BuildUI: ui root is null."); return; }

            Fonts fonts = PrepareFonts();
            Sprites sprites = PrepareSprites();

            ClearChildren(ui, "Canvas", "EventSystem");

            // Canvas
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = UILayer;
            canvasGo.transform.SetParent(ui, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvasGo.transform;

            CanvasGroup mainMenu = BuildMainMenu(root, fonts, sprites);
            CanvasGroup hud = BuildHud(root, fonts, sprites, out CanvasGroup pausePanel);
            CanvasGroup results = BuildResults(root, fonts, sprites);

            var screens = canvasGo.AddComponent<UIScreenController>();
            Wire(screens,
                ("mainMenu", mainMenu),
                ("hud", hud),
                ("results", results),
                ("pausePanel", pausePanel));

            // EventSystem (contract section 9: EventSystem + InputSystemUIInputModule)
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.transform.SetParent(ui, false);
                esGo.AddComponent<EventSystem>();
                var module = esGo.AddComponent<InputSystemUIInputModule>();
                WireInputModule(module);
            }
        }

        /// <summary>
        /// Points the UI input module at the project's UI action map (persistent InputActionReference
        /// sub-assets of the .inputactions file). Falls back to the Input System defaults.
        /// </summary>
        private static void WireInputModule(InputSystemUIInputModule module)
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            var refs = new Dictionary<string, InputActionReference>();
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(InputActionsPath))
            {
                if (sub is InputActionReference reference && reference.action != null &&
                    reference.action.actionMap != null && reference.action.actionMap.name == "UI")
                    refs[reference.action.name] = reference;
            }

            if (asset == null || !refs.ContainsKey("Point") || !refs.ContainsKey("Navigate") || !refs.ContainsKey("Submit"))
            {
                Debug.LogWarning($"[UIBuilder] UI action map not found in {InputActionsPath}; using Input System default UI actions.");
                module.AssignDefaultActions();
                return;
            }

            module.actionsAsset = asset;
            module.point = Ref(refs, "Point");
            module.leftClick = Ref(refs, "Click");
            module.rightClick = Ref(refs, "RightClick");
            module.middleClick = Ref(refs, "MiddleClick");
            module.scrollWheel = Ref(refs, "ScrollWheel");
            module.move = Ref(refs, "Navigate");
            module.submit = Ref(refs, "Submit");
            module.cancel = Ref(refs, "Cancel");
            module.trackedDevicePosition = Ref(refs, "TrackedDevicePosition");
            module.trackedDeviceOrientation = Ref(refs, "TrackedDeviceOrientation");
            EditorUtility.SetDirty(module);
        }

        private static InputActionReference Ref(Dictionary<string, InputActionReference> refs, string name) =>
            refs.TryGetValue(name, out InputActionReference r) ? r : null;

        // ---- Main menu ----

        private static CanvasGroup BuildMainMenu(Transform root, Fonts fonts, Sprites sprites)
        {
            RectTransform screen = ScreenRoot("MainMenu", root, true);
            AddImage(screen.gameObject, null, Navy, false);
            RectTransform gradient = NewRect("Gradient", screen);
            Stretch(gradient);
            AddImage(gradient.gameObject, sprites.Gradient, NavyDeep, false);

            TextMeshProUGUI title = Label("Title", screen, "SANTA'S CHRISTMAS RUSH", 120f, Color.white, fonts.Display, fonts.TitlePreset);
            Place(title.rectTransform, Center, new Vector2(0f, 240f), new Vector2(1760f, 220f));
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(Color.white, Color.white, Gold, Gold);

            TextMeshProUGUI subtitle = Label("Subtitle", screen, "Christmas is coming. Time is running out!", 44f, Snow, fonts.Display, fonts.HudPreset);
            Place(subtitle.rectTransform, Center, new Vector2(0f, 95f), new Vector2(1500f, 80f));

            Button play = MakeButton("PlayButton", screen, "PLAY", new Vector2(0f, -70f), new Vector2(460f, 124f), Red, 68f, fonts, sprites);
            Button quit = MakeButton("QuitButton", screen, "QUIT", new Vector2(0f, -210f), new Vector2(300f, 84f), Blue, 42f, fonts, sprites);

            TextMeshProUGUI hint = Label("ControlsHint", screen,
                "WASD steer  \u00B7  Space/Ctrl up/down  \u00B7  Shift boost  \u00B7  Esc pause", 30f,
                new Color(0.85f, 0.9f, 1f, 0.85f), fonts.Body, null);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1700f, 50f));

            var menu = screen.gameObject.AddComponent<MainMenuUI>();
            Wire(menu,
                ("titleText", title),
                ("subtitleText", subtitle),
                ("playButton", play),
                ("quitButton", quit));
            return screen.GetComponent<CanvasGroup>();
        }

        // ---- HUD (+ delivery toast + pause panel) ----

        private static CanvasGroup BuildHud(Transform root, Fonts fonts, Sprites sprites, out CanvasGroup pauseGroup)
        {
            RectTransform screen = ScreenRoot("GameplayHUD", root, false);

            // Timer (top-left)
            RectTransform timerPanel = NewRect("TimerPanel", screen);
            Place(timerPanel, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(400f, 104f), new Vector2(0f, 1f));
            AddImage(timerPanel.gameObject, sprites.Rounded, PanelColor, true);
            TextMeshProUGUI timer = Label("TimerText", timerPanel, "TIME: 01:30", 58f, Color.white, fonts.Display, fonts.HudPreset);
            Stretch(timer.rectTransform, 16f, 8f, 16f, 8f);

            // Gifts (top-right)
            RectTransform giftsPanel = NewRect("GiftsPanel", screen);
            Place(giftsPanel, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(440f, 150f), new Vector2(1f, 1f));
            AddImage(giftsPanel.gameObject, sprites.Rounded, PanelColor, true);
            TextMeshProUGUI gifts = Label("GiftsText", giftsPanel, "GIFTS: 0 / 6", 54f, Color.white, fonts.Display, fonts.HudPreset);
            Anchor(gifts.rectTransform, new Vector2(0f, 0.38f), new Vector2(1f, 1f));
            Image progressFill = Bar("ProgressBar", "ProgressFill", giftsPanel, new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.32f),
                new Color(0.35f, 0.88f, 0.42f, 1f), 0f, sprites);

            // Boost (bottom-centre)
            RectTransform boostPanel = NewRect("BoostPanel", screen);
            Place(boostPanel, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(540f, 116f), new Vector2(0.5f, 0f));
            AddImage(boostPanel.gameObject, sprites.Rounded, PanelColor, true);
            TextMeshProUGUI boostLabel = Label("BoostLabel", boostPanel, "BOOST", 42f, Gold, fonts.Display, fonts.HudPreset);
            Anchor(boostLabel.rectTransform, new Vector2(0f, 0.42f), new Vector2(1f, 1f));
            Image boostFill = Bar("BoostBar", "BoostFill", boostPanel, new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.38f),
                Gold, 1f, sprites);

            // Delivery toast (centre-top)
            RectTransform toast = NewRect("DeliveryNotification", screen);
            Place(toast, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1300f, 220f));
            var toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            SetGroup(toastGroup, false);
            TextMeshProUGUI message = Label("Message", toast, "Gift delivered!", 76f, Gold, fonts.Display, fonts.TitlePreset);
            Stretch(message.rectTransform);
            var notification = toast.gameObject.AddComponent<DeliveryNotification>();
            Wire(notification,
                ("messageText", message),
                ("canvasGroup", toastGroup),
                ("animatedRoot", toast));

            // Pause panel (inside HUD, drawn last)
            RectTransform pause = NewRect("PausePanel", screen);
            Stretch(pause);
            pauseGroup = pause.gameObject.AddComponent<CanvasGroup>();
            SetGroup(pauseGroup, false);
            AddImage(pause.gameObject, null, Dim, true);
            RectTransform window = NewRect("Window", pause);
            Place(window, Center, Vector2.zero, new Vector2(660f, 600f));
            AddImage(window.gameObject, sprites.Rounded, WindowColor, true);
            TextMeshProUGUI pausedTitle = Label("Title", window, "PAUSED", 96f, Color.white, fonts.Display, fonts.TitlePreset);
            Place(pausedTitle.rectTransform, Center, new Vector2(0f, 200f), new Vector2(600f, 130f));
            Button resume = MakeButton("ResumeButton", window, "RESUME", new Vector2(0f, 55f), new Vector2(440f, 100f), Red, 50f, fonts, sprites);
            Button pauseRestart = MakeButton("RestartButton", window, "RESTART", new Vector2(0f, -70f), new Vector2(440f, 100f), Green, 50f, fonts, sprites);
            Button pauseMenu = MakeButton("MenuButton", window, "MENU", new Vector2(0f, -195f), new Vector2(440f, 100f), Blue, 50f, fonts, sprites);
            var pausePanelUI = pause.gameObject.AddComponent<PausePanelUI>();
            Wire(pausePanelUI,
                ("resumeButton", resume),
                ("restartButton", pauseRestart),
                ("menuButton", pauseMenu));

            var hud = screen.gameObject.AddComponent<GameHUD>();
            Wire(hud,
                ("timerText", timer),
                ("giftsText", gifts),
                ("progressFill", progressFill),
                ("boostFill", boostFill),
                ("boostLabel", boostLabel));
            return screen.GetComponent<CanvasGroup>();
        }

        // ---- Results ----

        private static CanvasGroup BuildResults(Transform root, Fonts fonts, Sprites sprites)
        {
            RectTransform screen = ScreenRoot("ResultsScreen", root, false);
            AddImage(screen.gameObject, null, Dim, true);

            RectTransform window = NewRect("Window", screen);
            Place(window, Center, Vector2.zero, new Vector2(1360f, 660f));
            Image accent = AddImage(window.gameObject, sprites.Rounded, new Color(0.1f, 0.45f, 0.25f, 0.9f), true);

            TextMeshProUGUI title = Label("Title", window, "CHRISTMAS SAVED!", 96f, Gold, fonts.Display, fonts.TitlePreset);
            Place(title.rectTransform, Center, new Vector2(0f, 175f), new Vector2(1240f, 240f));
            title.enableAutoSizing = true;
            title.fontSizeMin = 48f;
            title.fontSizeMax = 100f;

            TextMeshProUGUI stats = Label("Stats", window, "Gifts delivered: 6 / 6\nTime left: 00:23", 50f, Color.white, fonts.Display, fonts.HudPreset);
            Place(stats.rectTransform, Center, new Vector2(0f, -15f), new Vector2(1100f, 150f));

            Button restart = MakeButton("RestartButton", window, "RESTART", new Vector2(-210f, -210f), new Vector2(380f, 104f), Red, 52f, fonts, sprites);
            Button menu = MakeButton("MenuButton", window, "MENU", new Vector2(210f, -210f), new Vector2(380f, 104f), Blue, 52f, fonts, sprites);

            var resultsUI = screen.gameObject.AddComponent<ResultsScreenUI>();
            Wire(resultsUI,
                ("titleText", title),
                ("statsText", stats),
                ("restartButton", restart),
                ("menuButton", menu),
                ("accentGraphic", accent));
            return screen.GetComponent<CanvasGroup>();
        }

        // =====================================================================
        // Widgets
        // =====================================================================

        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static int UILayer => Mathf.Max(0, LayerMask.NameToLayer("UI"));

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UILayer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Full-screen screen root with a CanvasGroup.</summary>
        private static RectTransform ScreenRoot(string name, Transform parent, bool visible)
        {
            RectTransform rt = NewRect(name, parent);
            Stretch(rt);
            SetGroup(rt.gameObject.AddComponent<CanvasGroup>(), visible);
            return rt;
        }

        private static void SetGroup(CanvasGroup group, bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        private static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = Center;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void Anchor(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = Center;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot ?? Center;
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
        }

        private static Image AddImage(GameObject go, Sprite sprite, Color color, bool raycast)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = raycast;
            if (sprite != null && sprite.border.sqrMagnitude > 0f)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 0.4f; // rounder corners
            }
            return image;
        }

        /// <summary>Background + horizontally filled foreground. Returns the fill Image.</summary>
        private static Image Bar(string name, string fillName, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Color fillColor, float fill, Sprites sprites)
        {
            RectTransform back = NewRect(name, parent);
            Anchor(back, anchorMin, anchorMax);
            AddImage(back.gameObject, sprites.White, BarBack, false);

            RectTransform front = NewRect(fillName, back);
            Stretch(front, 4f, 4f, 4f, 4f);
            Image image = AddImage(front.gameObject, sprites.White, fillColor, false);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.fillAmount = fill;
            return image;
        }

        private static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color,
            TMP_FontAsset font, Material preset, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            RectTransform rt = NewRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = preset != null ? preset : font.material;
            }
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button MakeButton(string name, Transform parent, string label, Vector2 position, Vector2 size,
            Color color, float fontSize, Fonts fonts, Sprites sprites)
        {
            RectTransform rt = NewRect(name, parent);
            Place(rt, Center, position, size);
            Image image = AddImage(rt.gameObject, sprites.Rounded, color, true);

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            TextMeshProUGUI text = Label("Label", rt, label, fontSize, Color.white, fonts.Display, fonts.HudPreset);
            Stretch(text.rectTransform, 12f, 6f, 12f, 6f);

            rt.gameObject.AddComponent<UIButtonFeedback>();
            return button;
        }

        // =====================================================================
        // Fonts (TMP essentials, festive dynamic SDF, material presets)
        // =====================================================================

        private static Fonts PrepareFonts()
        {
            BuildUtil.EnsureFolder(FontsDir);
            EnsureTmpEssentials();

            var fonts = new Fonts();
            TMP_FontAsset liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LiberationSansPath);
            if (!SdfShaderAvailable())
            {
                Debug.LogWarning("[UIBuilder] TextMesh Pro shaders not found (TMP Essential Resources still importing?). " +
                                 "Texts are created without a font; run the build again once the import has finished.");
                fonts.Display = fonts.Body = liberation;
                return fonts;
            }

            TMP_FontAsset festive = LoadOrCreateFontAsset(DisplayTtfPath, DisplayFontAssetPath, "LuckiestGuy SDF");
            if (festive == null && liberation == null)
                festive = LoadOrCreateFontAsset(null, LegacyFontAssetPath, "LegacyRuntime SDF");

            fonts.Display = festive != null ? festive : liberation;
            fonts.Body = liberation != null ? liberation : fonts.Display;

            if (festive != null && liberation != null)
            {
                // Glyphs missing from the display font (e.g. the middle dot) fall back to LiberationSans.
                festive.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!festive.fallbackFontAssetTable.Contains(liberation))
                {
                    festive.fallbackFontAssetTable.Add(liberation);
                    EditorUtility.SetDirty(festive);
                }
            }

            if (fonts.Display != null)
            {
                fonts.TitlePreset = Preset(fonts.Display, TitlePresetPath, OutlineRed, 0.22f, 0.75f);
                fonts.HudPreset = Preset(fonts.Display, HudPresetPath, OutlineDark, 0.14f, 0.55f);
            }
            AssetDatabase.SaveAssets();
            return fonts;
        }

        private static bool SdfShaderAvailable() =>
            Shader.Find(SdfShaderName) != null || Shader.Find(MobileSdfShaderName) != null;

        /// <summary>Imports TMP Essential Resources from the uGUI package if the project doesn't have them yet.</summary>
        private static void EnsureTmpEssentials()
        {
            if (File.Exists(TmpSettingsPath)) return;

            string package = FindTmpEssentialsPackage();
            if (package == null)
            {
                Debug.LogWarning("[UIBuilder] TMP Essential Resources package not found. Import it via Window > TextMeshPro > Import TMP Essential Resources.");
                return;
            }
            Debug.Log($"[UIBuilder] Importing TMP Essential Resources from {package}");
            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh();
        }

        private static string FindTmpEssentialsPackage()
        {
            var roots = new List<string>();
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            if (info != null && !string.IsNullOrEmpty(info.resolvedPath)) roots.Add(info.resolvedPath);
            roots.Add(Path.GetFullPath("Packages/com.unity.ugui"));

            foreach (string root in roots)
            {
                string direct = Path.Combine(root, "Package Resources", TmpEssentialsFile);
                if (File.Exists(direct)) return direct;
                if (!Directory.Exists(root)) continue;
                string[] found = Directory.GetFiles(root, TmpEssentialsFile, SearchOption.AllDirectories);
                if (found.Length > 0) return found[0];
            }
            return null;
        }

        /// <summary>Loads the font asset at <paramref name="assetPath"/> or creates a dynamic SDF asset from the TTF.</summary>
        private static TMP_FontAsset LoadOrCreateFontAsset(string ttfPath, string assetPath, string assetName)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            Font font;
            if (ttfPath != null)
            {
                AssetDatabase.ImportAsset(ttfPath);
                font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            }
            else font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (font == null)
            {
                Debug.LogWarning($"[UIBuilder] Font not found: {ttfPath ?? "LegacyRuntime.ttf"}");
                return null;
            }

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font);
            if (asset == null)
            {
                Debug.LogWarning($"[UIBuilder] Could not create a TMP font asset from {font.name}.");
                return null;
            }
            asset.name = assetName;
            asset.TryAddCharacters(PreloadCharacters);

            AssetDatabase.CreateAsset(asset, assetPath);
            if (asset.material != null)
            {
                asset.material.name = assetName + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }
            if (asset.atlasTextures != null)
            {
                for (int i = 0; i < asset.atlasTextures.Length; i++)
                {
                    Texture2D atlas = asset.atlasTextures[i];
                    if (atlas == null || AssetDatabase.Contains(atlas)) continue;
                    atlas.name = assetName + " Atlas" + (i > 0 ? " " + i : string.Empty);
                    AssetDatabase.AddObjectToAsset(atlas, asset);
                }
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(assetPath);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        }

        /// <summary>
        /// Material preset (outline + drop underlay) sharing the font atlas, saved as an asset so
        /// texts never instance materials at runtime.
        /// </summary>
        private static Material Preset(TMP_FontAsset font, string path, Color outline, float outlineWidth, float underlayOffset)
        {
            if (font.material == null) return null;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(font.material);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = font.material.shader;
                mat.CopyPropertiesFromMaterial(font.material);
            }
            mat.name = Path.GetFileNameWithoutExtension(path);
            mat.SetTexture("_MainTex", font.atlasTexture);

            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            SetFloat(mat, "_OutlineWidth", outlineWidth);
            SetColor(mat, "_OutlineColor", outline);
            SetFloat(mat, "_FaceDilate", outlineWidth * 0.5f);

            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            SetColor(mat, "_UnderlayColor", new Color(0f, 0f, 0f, 0.55f));
            SetFloat(mat, "_UnderlayOffsetX", underlayOffset);
            SetFloat(mat, "_UnderlayOffsetY", -underlayOffset);
            SetFloat(mat, "_UnderlayDilate", outlineWidth);
            SetFloat(mat, "_UnderlaySoftness", 0.25f);

            ShaderUtilities.UpdateShaderRatios(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetFloat(Material m, string name, float value) { if (m.HasProperty(name)) m.SetFloat(name, value); }
        private static void SetColor(Material m, string name, Color value) { if (m.HasProperty(name)) m.SetColor(name, value); }

        // =====================================================================
        // Generated sprites
        // =====================================================================

        private static Sprites PrepareSprites()
        {
            var sprites = new Sprites
            {
                Rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                White = GeneratedSprite("UI_White.png", 4, 4, 0f),
                Gradient = GeneratedSprite("UI_VerticalGradient.png", 4, 128, 0.15f),
            };
            if (sprites.Rounded == null) sprites.Rounded = sprites.White;
            return sprites;
        }

        /// <summary>
        /// White sprite whose alpha goes from <paramref name="topAlpha"/> (top) to 1 (bottom).
        /// topAlpha = 0 with height 4 is effectively a solid white sprite (alpha forced to 1).
        /// </summary>
        private static Sprite GeneratedSprite(string fileName, int width, int height, float topAlpha)
        {
            BuildUtil.EnsureFolder(GeneratedDir);
            string path = GeneratedDir + "/" + fileName;
            bool solid = topAlpha <= 0f;

            if (!File.Exists(path))
            {
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                var pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                {
                    float t = height > 1 ? (float)y / (height - 1) : 0f; // 0 = bottom row
                    float a = solid ? 1f : Mathf.Lerp(1f, topAlpha, t);
                    for (int x = 0; x < width; x++) pixels[y * width + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        /// <summary>Assigns object references to (private) serialized fields; logs if a field name doesn't exist.</summary>
        private static void Wire(Object target, params (string field, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach ((string field, Object value) in refs)
            {
                SerializedProperty property = so.FindProperty(field);
                if (property == null)
                {
                    Debug.LogError($"[UIBuilder] {target.GetType().Name} has no serialized field '{field}'.");
                    continue;
                }
                property.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ClearChildren(Transform parent, params string[] names)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (System.Array.IndexOf(names, child.name) >= 0) Object.DestroyImmediate(child.gameObject);
            }
        }
    }
}
