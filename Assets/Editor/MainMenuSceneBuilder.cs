using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MainMenuSceneBuilder
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameplayScenePath = "Assets/Scenes/Level_01.unity";
    private const string GeneratedSpriteFolder = "Assets/Sprites/UI";
    private const string MenuBackgroundSpritePath = "Assets/Sprites/UI/kill_the_monster_menu_background.png";
    private static bool buildInBackground;

    [MenuItem("Tools/Kill the Monster/Create Main Menu Scene")]
    public static void CreateMainMenuScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!Application.isBatchMode && !buildInBackground)
            {
                EditorUtility.DisplayDialog("Kill the Monster", "Stop Play Mode first, then run this menu command again.", "OK");
            }

            return;
        }

        if (!Application.isBatchMode && !buildInBackground && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EnsureFolder("Assets/Scenes");
        EnsureFolder("Assets/Sprites");
        EnsureFolder(GeneratedSpriteFolder);

        Sprite glowSprite = CreateRadialSprite("menu_radial_glow.png", false);
        Sprite vignetteSprite = CreateRadialSprite("menu_vignette.png", true);
        Sprite menuBackgroundSprite = LoadMenuBackgroundSprite();

        Scene previousActiveScene = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, buildInBackground ? NewSceneMode.Additive : NewSceneMode.Single);
        EditorSceneManager.SetActiveScene(scene);

        CreateCamera();
        CreateEventSystem();

        CanvasGroup canvasGroup;
        MainMenuController controller;
        HorrorMenuBackground backgroundAnimator;
        RectTransform canvasRect = CreateCanvas(out canvasGroup, out controller, out backgroundAnimator);

        RectTransform backgroundRoot = CreateRect("HorrorBackground", canvasRect);
        Stretch(backgroundRoot);

        Image baseBackground = AddImage(backgroundRoot, "CinematicBedroomBackground", menuBackgroundSprite, menuBackgroundSprite != null ? Color.white : new Color(0.015f, 0.012f, 0.014f, 1f));
        baseBackground.preserveAspect = false;
        baseBackground.raycastTarget = false;

        Image titleGlow = CreateSpriteLayer("TitleRedGlow", backgroundRoot, glowSprite, new Color(0.9f, 0f, 0f, 0.32f), new Vector2(1180f, 520f), new Vector2(0f, 215f));
        Image leftGlow = CreateSpriteLayer("LowerLeftRedFog", backgroundRoot, glowSprite, new Color(0.45f, 0f, 0f, 0.28f), new Vector2(780f, 620f), new Vector2(-620f, -330f));
        Image rightGlow = CreateSpriteLayer("RightEdgeRedFog", backgroundRoot, glowSprite, new Color(0.7f, 0f, 0f, 0.22f), new Vector2(560f, 900f), new Vector2(850f, 20f));
        Image vignette = CreateSpriteLayer("HeavyVignette", backgroundRoot, vignetteSprite, new Color(0f, 0f, 0f, 0.92f), new Vector2(2300f, 1300f), Vector2.zero);

        RectTransform scratchGroup = CreateRect("BloodScratchLines", backgroundRoot);
        Stretch(scratchGroup);
        CreateScratchLine(scratchGroup, "Scratch_A", new Vector2(-410f, 110f), 430f, 4f, -22f, 0.16f);
        CreateScratchLine(scratchGroup, "Scratch_B", new Vector2(-340f, 75f), 360f, 3f, -22f, 0.11f);
        CreateScratchLine(scratchGroup, "Scratch_C", new Vector2(510f, -190f), 520f, 4f, 18f, 0.13f);
        CreateScratchLine(scratchGroup, "Scratch_D", new Vector2(450f, -245f), 320f, 3f, 18f, 0.09f);

        RectTransform mainPanel = CreateRect("MainPanel", canvasRect);
        Stretch(mainPanel);

        TextMeshProUGUI title = CreateText("Title", mainPanel, "KILL THE MONSTER", 112f, new Color(0.86f, 0.78f, 0.7f, 1f), TextAlignmentOptions.Center, new Vector2(1280f, 160f), new Vector2(0f, 255f));
        title.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        title.characterSpacing = 8f;
        title.enableAutoSizing = true;
        title.fontSizeMin = 54f;
        title.fontSizeMax = 118f;
        Outline titleOutline = title.gameObject.AddComponent<Outline>();
        titleOutline.effectColor = new Color(0.45f, 0f, 0f, 0.8f);
        Shadow titleShadow = title.gameObject.AddComponent<Shadow>();
        titleShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        titleShadow.effectDistance = new Vector2(7f, -7f);
        title.gameObject.AddComponent<MenuTitlePulse>();

        TextMeshProUGUI subtitle = CreateText("Subtitle", mainPanel, "Survive the Night and Day", 28f, new Color(0.62f, 0.46f, 0.42f, 1f), TextAlignmentOptions.Center, new Vector2(900f, 50f), new Vector2(0f, 150f));
        subtitle.characterSpacing = 3f;

        RectTransform buttonStack = CreateRect("ButtonStack", mainPanel);
        buttonStack.anchorMin = new Vector2(0.5f, 0.5f);
        buttonStack.anchorMax = new Vector2(0.5f, 0.5f);
        buttonStack.pivot = new Vector2(0.5f, 0.5f);
        buttonStack.sizeDelta = new Vector2(380f, 270f);
        buttonStack.anchoredPosition = new Vector2(0f, -95f);

        VerticalLayoutGroup layoutGroup = buttonStack.gameObject.AddComponent<VerticalLayoutGroup>();
        layoutGroup.childAlignment = TextAnchor.MiddleCenter;
        layoutGroup.childControlHeight = false;
        layoutGroup.childControlWidth = false;
        layoutGroup.childForceExpandHeight = false;
        layoutGroup.childForceExpandWidth = false;
        layoutGroup.spacing = 18f;

        Button playButton = CreateMenuButton("PlayButton", "PLAY", buttonStack);
        Button optionsButton = CreateMenuButton("OptionsButton", "OPTIONS", buttonStack);
        Button quitButton = CreateMenuButton("QuitButton", "QUIT", buttonStack);

        GameObject optionsPanel = CreateOptionsPanel(canvasRect, out Button backButton, out Slider volumeSlider);
        optionsPanel.SetActive(false);

        AudioSource ambientAudio = canvasRect.gameObject.AddComponent<AudioSource>();
        ambientAudio.playOnAwake = false;
        ambientAudio.loop = true;
        ambientAudio.volume = 0.35f;

        backgroundAnimator.driftingLayers = new[]
        {
            titleGlow.rectTransform,
            leftGlow.rectTransform,
            rightGlow.rectTransform
        };
        backgroundAnimator.pulsingGraphics = new Graphic[]
        {
            titleGlow,
            leftGlow,
            rightGlow
        };

        SerializedObject controllerObject = new SerializedObject(controller);
        controllerObject.FindProperty("gameplaySceneName").stringValue = "Level_01";
        controllerObject.FindProperty("gameplayScenePath").stringValue = GameplayScenePath;
        controllerObject.FindProperty("canvasGroup").objectReferenceValue = canvasGroup;
        controllerObject.FindProperty("mainPanel").objectReferenceValue = mainPanel.gameObject;
        controllerObject.FindProperty("optionsPanel").objectReferenceValue = optionsPanel;
        controllerObject.FindProperty("playButton").objectReferenceValue = playButton;
        controllerObject.FindProperty("optionsButton").objectReferenceValue = optionsButton;
        controllerObject.FindProperty("quitButton").objectReferenceValue = quitButton;
        controllerObject.FindProperty("backButton").objectReferenceValue = backButton;
        controllerObject.FindProperty("masterVolumeSlider").objectReferenceValue = volumeSlider;
        controllerObject.FindProperty("ambientAudioSource").objectReferenceValue = ambientAudio;
        controllerObject.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        AddSceneToBuildSettings(MainMenuScenePath, true);
        AddSceneToBuildSettings(GameplayScenePath, false);
        SetPlayModeStartScene(MainMenuScenePath, true);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (buildInBackground)
        {
            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
            {
                EditorSceneManager.SetActiveScene(previousActiveScene);
            }

            EditorSceneManager.CloseScene(scene, true);
        }

        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);

        if (Application.isBatchMode)
        {
            Debug.Log("Kill the Monster main menu scene created and added to Build Settings.");
        }
        else if (!buildInBackground)
        {
            EditorUtility.DisplayDialog("Kill the Monster", "MainMenu scene created and added to Build Settings.", "OK");
        }
    }

    [MenuItem("Tools/Kill the Monster/Fix Menu Play Startup")]
    public static void FixMenuPlayStartup()
    {
        if (!File.Exists(MainMenuScenePath))
        {
            CreateMainMenuSceneInBackground();
            return;
        }

        AddSceneToBuildSettings(MainMenuScenePath, true);
        AddSceneToBuildSettings(GameplayScenePath, false);
        SetPlayModeStartScene(MainMenuScenePath, true);
        AssetDatabase.SaveAssets();

        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("Kill the Monster", "Play Mode will now start from MainMenu, and the Play button will load Level_01.", "OK");
        }
    }

    [InitializeOnLoadMethod]
    private static void RestoreMainMenuPlayModeStartScene()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EnsureMenuReadyForPlay(false);
                EnsureOpenMainMenuBackground();
            }
        };
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            EnsureMenuReadyForPlay(false);
            return;
        }

        if (state == PlayModeStateChange.ExitingEditMode)
        {
            if (File.Exists(MainMenuScenePath))
            {
                SetPlayModeStartScene(MainMenuScenePath, false);
                return;
            }

            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EnsureMenuReadyForPlay(true);
        }
    }

    private static void EnsureMenuReadyForPlay(bool logResult)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (!File.Exists(MainMenuScenePath))
        {
            CreateMainMenuSceneInBackground();
        }
        else
        {
            AddSceneToBuildSettings(MainMenuScenePath, true);
            AddSceneToBuildSettings(GameplayScenePath, false);
            SetPlayModeStartScene(MainMenuScenePath, logResult);
            AssetDatabase.SaveAssets();
        }
    }

    private static void EnsureOpenMainMenuBackground()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != MainMenuScenePath)
        {
            return;
        }

        Sprite menuBackgroundSprite = LoadMenuBackgroundSprite();
        if (menuBackgroundSprite == null)
        {
            return;
        }

        GameObject canvasObject = GameObject.Find("MainMenuCanvas");
        if (canvasObject == null)
        {
            return;
        }

        CanvasGroup canvasGroup = canvasObject.GetComponent<CanvasGroup>();
        if (canvasGroup != null && canvasGroup.alpha < 1f)
        {
            Undo.RecordObject(canvasGroup, "Show Main Menu Canvas");
            canvasGroup.alpha = 1f;
            EditorUtility.SetDirty(canvasGroup);
        }

        Transform backgroundRoot = canvasObject.transform.Find("HorrorBackground");
        if (backgroundRoot == null)
        {
            return;
        }

        Transform backgroundLayer = backgroundRoot.Find("CinematicBedroomBackground");
        if (backgroundLayer == null)
        {
            backgroundLayer = backgroundRoot.Find("PitchBlack");
        }

        if (backgroundLayer == null)
        {
            return;
        }

        Image image = backgroundLayer.GetComponent<Image>();
        if (image == null)
        {
            return;
        }

        Undo.RecordObject(backgroundLayer.gameObject, "Assign Main Menu Background");
        Undo.RecordObject(image, "Assign Main Menu Background");
        backgroundLayer.name = "CinematicBedroomBackground";
        image.sprite = menuBackgroundSprite;
        image.color = Color.white;
        image.preserveAspect = false;
        image.raycastTarget = false;
        EditorUtility.SetDirty(backgroundLayer.gameObject);
        EditorUtility.SetDirty(image);
        EditorSceneManager.MarkSceneDirty(activeScene);
    }

    private static void CreateMainMenuSceneInBackground()
    {
        bool wasBuildingInBackground = buildInBackground;

        try
        {
            buildInBackground = true;
            CreateMainMenuScene();
        }
        finally
        {
            buildInBackground = wasBuildingInBackground;
        }
    }

    private static RectTransform CreateCanvas(out CanvasGroup canvasGroup, out MainMenuController controller, out HorrorMenuBackground backgroundAnimator)
    {
        GameObject canvasObject = new GameObject("MainMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(MainMenuController), typeof(HorrorMenuBackground));
        RectTransform rectTransform = canvasObject.GetComponent<RectTransform>();

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGroup = canvasObject.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        controller = canvasObject.GetComponent<MainMenuController>();
        backgroundAnimator = canvasObject.GetComponent<HorrorMenuBackground>();

        return rectTransform;
    }

    private static void CreateCamera()
    {
        GameObject cameraObject = new GameObject("Main Menu Camera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.015f, 0.012f, 0.014f, 1f);
        camera.orthographic = true;
        camera.depth = -10f;
        cameraObject.AddComponent<AudioListener>();
    }

    private static void CreateEventSystem()
    {
        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));

#if ENABLE_INPUT_SYSTEM
        eventSystemObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        eventSystemObject.AddComponent<StandaloneInputModule>();
#endif
    }

    private static GameObject CreateOptionsPanel(RectTransform parent, out Button backButton, out Slider volumeSlider)
    {
        RectTransform panel = CreateRect("OptionsPanel", parent);
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(620f, 390f);
        panel.anchoredPosition = Vector2.zero;

        Image panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = new Color(0.025f, 0.02f, 0.022f, 0.94f);
        panel.gameObject.AddComponent<Outline>().effectColor = new Color(0.5f, 0f, 0f, 0.75f);

        CreateText("OptionsTitle", panel, "OPTIONS", 46f, new Color(0.88f, 0.74f, 0.66f, 1f), TextAlignmentOptions.Center, new Vector2(420f, 70f), new Vector2(0f, 120f));
        CreateText("VolumeLabel", panel, "MASTER VOLUME", 23f, new Color(0.62f, 0.46f, 0.42f, 1f), TextAlignmentOptions.Center, new Vector2(420f, 42f), new Vector2(0f, 35f));

        volumeSlider = CreateVolumeSlider(panel);
        backButton = CreateMenuButton("BackButton", "BACK", panel);
        ((RectTransform)backButton.transform).anchoredPosition = new Vector2(0f, -130f);

        return panel.gameObject;
    }

    private static Slider CreateVolumeSlider(Transform parent)
    {
        RectTransform sliderRect = CreateRect("MasterVolumeSlider", parent);
        sliderRect.anchorMin = new Vector2(0.5f, 0.5f);
        sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRect.pivot = new Vector2(0.5f, 0.5f);
        sliderRect.sizeDelta = new Vector2(430f, 36f);
        sliderRect.anchoredPosition = new Vector2(0f, -25f);

        Slider slider = sliderRect.gameObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = AudioListener.volume;
        slider.wholeNumbers = false;
        slider.direction = Slider.Direction.LeftToRight;

        RectTransform background = CreateRect("Background", sliderRect);
        Stretch(background);
        Image backgroundImage = background.gameObject.AddComponent<Image>();
        backgroundImage.color = new Color(0.08f, 0.06f, 0.06f, 1f);

        RectTransform fillArea = CreateRect("Fill Area", sliderRect);
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(14f, 0f);
        fillArea.offsetMax = new Vector2(-14f, 0f);

        RectTransform fill = CreateRect("Fill", fillArea);
        Stretch(fill);
        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = new Color(0.72f, 0f, 0f, 1f);

        RectTransform handleArea = CreateRect("Handle Slide Area", sliderRect);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);

        RectTransform handle = CreateRect("Handle", handleArea);
        handle.sizeDelta = new Vector2(28f, 42f);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color(0.94f, 0.18f, 0.12f, 1f);

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;

        return slider;
    }

    private static Button CreateMenuButton(string objectName, string labelText, Transform parent)
    {
        RectTransform buttonRect = CreateRect(objectName, parent);
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.sizeDelta = new Vector2(380f, 72f);

        Image image = buttonRect.gameObject.AddComponent<Image>();
        image.color = new Color(0.08f, 0.07f, 0.07f, 0.82f);

        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = image;

        Outline outline = buttonRect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0f, 0f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        buttonRect.gameObject.AddComponent<MenuButtonHoverEffect>();

        TextMeshProUGUI label = CreateText("Label", buttonRect, labelText, 31f, new Color(0.82f, 0.72f, 0.66f, 1f), TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);
        RectTransform labelRect = label.rectTransform;
        Stretch(labelRect);
        labelRect.offsetMin = new Vector2(10f, 0f);
        labelRect.offsetMax = new Vector2(-10f, 0f);
        label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        label.characterSpacing = 5f;
        label.raycastTarget = false;

        return button;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string content, float fontSize, Color color, TextAlignmentOptions alignment, Vector2 size, Vector2 anchoredPosition)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPosition;

        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.font = LoadDefaultFont();
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.enableWordWrapping = false;

        return text;
    }

    private static TMP_FontAsset LoadDefaultFont()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    private static Image AddImage(RectTransform parent, string name, Sprite sprite, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Stretch(rect);

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;

        return image;
    }

    private static Image CreateSpriteLayer(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 anchoredPosition)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPosition;

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;

        return image;
    }

    private static Sprite LoadMenuBackgroundSprite()
    {
        if (!File.Exists(MenuBackgroundSpritePath))
        {
            Debug.LogWarningFormat("Main menu background image not found: {0}", MenuBackgroundSpritePath);
            return null;
        }

        AssetDatabase.ImportAsset(MenuBackgroundSpritePath);

        TextureImporter importer = AssetImporter.GetAtPath(MenuBackgroundSpritePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(MenuBackgroundSpritePath);
    }

    private static void CreateScratchLine(Transform parent, string name, Vector2 anchoredPosition, float width, float height, float rotation, float alpha)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = anchoredPosition;
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.85f, 0f, 0f, alpha);
        image.raycastTarget = false;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Sprite CreateRadialSprite(string fileName, bool invert)
    {
        string path = GeneratedSpriteFolder + "/" + fileName;

        if (!File.Exists(path))
        {
            const int size = 256;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxDistance = center.magnitude;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center) / maxDistance;
                    float alpha = invert ? Mathf.SmoothStep(0f, 1f, distance) : Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f);
                    byte byteAlpha = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, byteAlpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath))
        {
            return;
        }

        string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
        string folder = Path.GetFileName(assetPath);

        if (!AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }

        AssetDatabase.CreateFolder(parent, folder);
    }

    private static void AddSceneToBuildSettings(string scenePath, bool first)
    {
        if (!File.Exists(scenePath))
        {
            Debug.LogWarningFormat("Scene not found, skipping Build Settings entry: {0}", scenePath);
            return;
        }

        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes
            .Where(scene => scene.path != scenePath)
            .ToList();

        EditorBuildSettingsScene newScene = new EditorBuildSettingsScene(scenePath, true);

        if (first)
        {
            scenes.Insert(0, newScene);
        }
        else
        {
            scenes.Add(newScene);
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void SetPlayModeStartScene(string scenePath, bool logResult)
    {
        if (!File.Exists(scenePath))
        {
            if (logResult)
            {
                Debug.LogWarningFormat("Cannot set Play Mode start scene because the scene does not exist: {0}", scenePath);
            }

            return;
        }

        SceneAsset sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);

        if (sceneAsset == null)
        {
            if (logResult)
            {
                Debug.LogWarningFormat("Cannot set Play Mode start scene because Unity could not load: {0}", scenePath);
            }

            return;
        }

        EditorSceneManager.playModeStartScene = sceneAsset;

        if (logResult)
        {
            Debug.LogFormat("Play Mode start scene set to {0}.", scenePath);
        }
    }
}
