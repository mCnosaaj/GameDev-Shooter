using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MainMenuRuntimeBootstrap
{
    private const string GameplaySceneName = "Level_01";
    private const string GameplayScenePath = "Assets/Scenes/Level_01.unity";
    private const string MenuBackgroundResourcePath = "UI/kill_the_monster_menu_background";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ShowForFirstScene()
    {
        TryShowMenu(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryShowMenu(scene);
    }

    private static void TryShowMenu(Scene scene)
    {
        if (scene.name != GameplaySceneName)
        {
            return;
        }

        if (MainMenuController.ConsumeSkipMenuOnNextGameplayScene())
        {
            ResumeGameplayCursor();
            return;
        }

        if (Object.FindFirstObjectByType<MainMenuController>() != null)
        {
            return;
        }

        CreateMenuOverlay();
    }

    private static void CreateMenuOverlay()
    {
        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        EnsureEventSystem();

        GameObject canvasObject = new GameObject("RuntimeMainMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(MainMenuController), typeof(HorrorMenuBackground));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        CanvasGroup canvasGroup = canvasObject.GetComponent<CanvasGroup>();

        RectTransform background = CreateRect("DarkHorrorBackground", canvasRect);
        Stretch(background);
        Image backgroundImage = background.gameObject.AddComponent<Image>();
        Sprite menuBackground = Resources.Load<Sprite>(MenuBackgroundResourcePath);
        if (menuBackground != null)
        {
            backgroundImage.sprite = menuBackground;
            backgroundImage.color = Color.white;
            backgroundImage.preserveAspect = false;
        }
        else
        {
            backgroundImage.color = new Color(0.01f, 0.008f, 0.01f, 0.96f);
        }

        backgroundImage.raycastTarget = false;

        Image topGlow = CreateImage("RedTitleGlow", background, new Color(0.55f, 0f, 0f, 0.28f), new Vector2(1180f, 260f), new Vector2(0f, 250f));
        Image lowerGlow = CreateImage("LowerRedFog", background, new Color(0.35f, 0f, 0f, 0.22f), new Vector2(960f, 300f), new Vector2(-340f, -350f));

        RectTransform mainPanel = CreateRect("MainPanel", canvasRect);
        Stretch(mainPanel);

        TextMeshProUGUI title = CreateText("Title", mainPanel, "KILL THE MONSTER", 106f, new Color(0.88f, 0.78f, 0.7f, 1f), new Vector2(1300f, 160f), new Vector2(0f, 255f));
        title.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        title.characterSpacing = 8f;
        title.enableAutoSizing = true;
        title.fontSizeMin = 54f;
        title.fontSizeMax = 112f;
        Outline titleOutline = title.gameObject.AddComponent<Outline>();
        titleOutline.effectColor = new Color(0.5f, 0f, 0f, 0.85f);
        titleOutline.effectDistance = new Vector2(3f, -3f);
        title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(8f, -8f);
        title.gameObject.AddComponent<MenuTitlePulse>();

        TextMeshProUGUI subtitle = CreateText("Subtitle", mainPanel, "Survive the Night and Day", 28f, new Color(0.62f, 0.46f, 0.42f, 1f), new Vector2(900f, 50f), new Vector2(0f, 150f));
        subtitle.characterSpacing = 3f;

        RectTransform buttonStack = CreateRect("ButtonStack", mainPanel);
        buttonStack.anchorMin = new Vector2(0.5f, 0.5f);
        buttonStack.anchorMax = new Vector2(0.5f, 0.5f);
        buttonStack.pivot = new Vector2(0.5f, 0.5f);
        buttonStack.sizeDelta = new Vector2(380f, 270f);
        buttonStack.anchoredPosition = new Vector2(0f, -95f);

        VerticalLayoutGroup stackLayout = buttonStack.gameObject.AddComponent<VerticalLayoutGroup>();
        stackLayout.childAlignment = TextAnchor.MiddleCenter;
        stackLayout.childControlHeight = false;
        stackLayout.childControlWidth = false;
        stackLayout.childForceExpandHeight = false;
        stackLayout.childForceExpandWidth = false;
        stackLayout.spacing = 18f;

        Button playButton = CreateButton("PlayButton", "PLAY", buttonStack);
        Button optionsButton = CreateButton("OptionsButton", "OPTIONS", buttonStack);
        Button quitButton = CreateButton("QuitButton", "QUIT", buttonStack);

        GameObject optionsPanel = CreateOptionsPanel(canvasRect, out Button backButton, out Slider volumeSlider);
        optionsPanel.SetActive(false);

        HorrorMenuBackground animator = canvasObject.GetComponent<HorrorMenuBackground>();
        animator.driftingLayers = new[] { topGlow.rectTransform, lowerGlow.rectTransform };
        animator.pulsingGraphics = new Graphic[] { topGlow, lowerGlow };

        MainMenuController controller = canvasObject.GetComponent<MainMenuController>();
        controller.Configure(GameplaySceneName, GameplayScenePath, canvasGroup, mainPanel.gameObject, optionsPanel, playButton, optionsButton, quitButton, backButton, volumeSlider, null);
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
        panelImage.color = new Color(0.025f, 0.02f, 0.022f, 0.96f);
        panel.gameObject.AddComponent<Outline>().effectColor = new Color(0.5f, 0f, 0f, 0.75f);

        CreateText("OptionsTitle", panel, "OPTIONS", 46f, new Color(0.88f, 0.74f, 0.66f, 1f), new Vector2(420f, 70f), new Vector2(0f, 120f));
        CreateText("VolumeLabel", panel, "MASTER VOLUME", 23f, new Color(0.62f, 0.46f, 0.42f, 1f), new Vector2(420f, 42f), new Vector2(0f, 35f));

        volumeSlider = CreateVolumeSlider(panel);
        backButton = CreateButton("BackButton", "BACK", panel);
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

        RectTransform background = CreateRect("Background", sliderRect);
        Stretch(background);
        background.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.06f, 0.06f, 1f);

        RectTransform fillArea = CreateRect("Fill Area", sliderRect);
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(14f, 0f);
        fillArea.offsetMax = new Vector2(-14f, 0f);

        RectTransform fill = CreateRect("Fill", fillArea);
        Stretch(fill);
        fill.gameObject.AddComponent<Image>().color = new Color(0.72f, 0f, 0f, 1f);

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

    private static Button CreateButton(string name, string label, Transform parent)
    {
        RectTransform buttonRect = CreateRect(name, parent);
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.sizeDelta = new Vector2(380f, 72f);

        Image image = buttonRect.gameObject.AddComponent<Image>();
        image.color = new Color(0.08f, 0.07f, 0.07f, 0.86f);

        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = image;

        Outline outline = buttonRect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0f, 0f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        buttonRect.gameObject.AddComponent<MenuButtonHoverEffect>();

        TextMeshProUGUI text = CreateText("Label", buttonRect, label, 31f, new Color(0.82f, 0.72f, 0.66f, 1f), Vector2.zero, Vector2.zero);
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(10f, 0f);
        text.rectTransform.offsetMax = new Vector2(-10f, 0f);
        text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        text.characterSpacing = 5f;
        text.raycastTarget = false;

        return button;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string content, float fontSize, Color color, Vector2 size, Vector2 position)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;

        return text;
    }

    private static Image CreateImage(string name, Transform parent, Color color, Vector2 size, Vector2 position)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        return image;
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

    private static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null)
        {
            return;
        }

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        eventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        eventSystem.AddComponent<StandaloneInputModule>();
#endif
    }

    private static void ResumeGameplayCursor()
    {
        Time.timeScale = 1f;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }
}
