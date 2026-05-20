using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameplayHUDManager : MonoBehaviour
{
    private const string GameplaySceneName = "Level_01";
    private const string ObjectiveText = "Objective: Survive, shoot enemies, and earn score.";

    private static GameplayHUDManager instance;

    private Canvas hudCanvas;
    private Font uiFont;
    private Text objectiveText;
    private Text waveText;
    private Text enemiesText;
    private Text healthText;
    private Text healthStatusText;
    private Text shopHintText;
    private Text shopMessageText;
    private Text countdownText;
    private CanvasGroup countdownGroup;
    private RectTransform healthPanel;
    private Image healthFillImage;

    private EnemyManager enemyManager;
    private PlayerHealth playerHealth;
    private PlayerShooting playerShooting;
    private WeaponUpgradeManager upgradeManager;
    private float shopMessageTimer;
    private float rebindCooldown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreateForScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreateForScene(scene);
    }

    private static void TryCreateForScene(Scene scene)
    {
        if (scene.name != GameplaySceneName || Object.FindFirstObjectByType<GameplayHUDManager>() != null)
        {
            return;
        }

        GameObject managerObject = new GameObject("GameplayHUDManager");
        managerObject.AddComponent<GameplayHUDManager>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        uiFont = GetUiFont();
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Start()
    {
        RebindSceneReferences();
        EnsureEventSystem();
        BuildHUD();
        StyleExistingHUD();
        AttachAtmosphereHelpers();
        StartCoroutine(StartCountdownRoutine());
    }

    private void Update()
    {
        if (enemyManager == null || playerHealth == null || playerShooting == null)
        {
            rebindCooldown -= Time.deltaTime;
            if (rebindCooldown <= 0f)
            {
                rebindCooldown = 1f;
                RebindSceneReferences();
            }
        }

        if (waveText != null && enemyManager != null)
        {
            waveText.text = $"Wave {Mathf.Max(1, enemyManager.CurrentWave)}";
        }

        if (enemiesText != null && enemyManager != null)
        {
            enemiesText.text = $"Enemies Left: {Mathf.Max(0, enemyManager.EnemiesLeft)}";
        }

        UpdateHealthHud();

        if (shopMessageText != null && shopMessageTimer > 0f)
        {
            shopMessageTimer -= Time.unscaledDeltaTime;
            Color color = shopMessageText.color;
            color.a = Mathf.Clamp01(shopMessageTimer);
            shopMessageText.color = color;
        }
    }

    public static void ShowShopMessage(string message)
    {
        if (instance == null)
        {
            Debug.Log(message);
            return;
        }

        instance.ShowShopMessageInternal(message);
    }

    private void ShowShopMessageInternal(string message)
    {
        if (shopMessageText == null)
        {
            return;
        }

        shopMessageText.text = message;
        shopMessageTimer = 2.2f;
        Color color = shopMessageText.color;
        color.a = 1f;
        shopMessageText.color = color;
    }

    private void RebindSceneReferences()
    {
        enemyManager = Object.FindFirstObjectByType<EnemyManager>();
        playerHealth = Object.FindFirstObjectByType<PlayerHealth>();
        playerShooting = Object.FindFirstObjectByType<PlayerShooting>(FindObjectsInactive.Include);
        upgradeManager = Object.FindFirstObjectByType<WeaponUpgradeManager>(FindObjectsInactive.Include);
    }

    private void BuildHUD()
    {
        hudCanvas = CreateCanvas();
        RectTransform root = hudCanvas.GetComponent<RectTransform>();

        objectiveText = CreateText("ObjectiveText", root, ObjectiveText, 22, TextAnchor.MiddleLeft, new Color(0.92f, 0.9f, 0.86f, 1f));
        Anchor(objectiveText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(620f, 42f), new Vector2(0f, 1f));
        AddTextShadow(objectiveText, new Color(0f, 0f, 0f, 0.85f));

        waveText = CreateText("WaveText", root, "Wave 1", 24, TextAnchor.MiddleLeft, new Color(0.92f, 0.2f, 0.16f, 1f));
        Anchor(waveText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -78f), new Vector2(250f, 36f), new Vector2(0f, 1f));
        AddTextShadow(waveText, Color.black);

        enemiesText = CreateText("EnemiesLeftText", root, "Enemies Left: 0", 19, TextAnchor.MiddleLeft, new Color(0.76f, 0.72f, 0.68f, 1f));
        Anchor(enemiesText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -113f), new Vector2(300f, 32f), new Vector2(0f, 1f));
        AddTextShadow(enemiesText, Color.black);

        BuildHealthHud(root);

        shopHintText = CreateText("ShopHintText", root, "SHOP: Press U for cursor", 17, TextAnchor.MiddleRight, new Color(0.75f, 0.7f, 0.66f, 1f));
        Anchor(shopHintText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -76f), new Vector2(250f, 30f), new Vector2(1f, 1f));
        AddTextShadow(shopHintText, Color.black);

        shopMessageText = CreateText("ShopMessageText", root, "", 18, TextAnchor.MiddleRight, new Color(1f, 0.38f, 0.22f, 0f));
        Anchor(shopMessageText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, -150f), new Vector2(420f, 44f), new Vector2(1f, 0.5f));
        AddTextShadow(shopMessageText, Color.black);

        RectTransform countdownOverlay = CreateRect("CountdownOverlay", root);
        Stretch(countdownOverlay);
        countdownGroup = countdownOverlay.gameObject.AddComponent<CanvasGroup>();
        countdownGroup.alpha = 0f;
        countdownGroup.interactable = false;
        countdownGroup.blocksRaycasts = false;

        Image countdownShade = countdownOverlay.gameObject.AddComponent<Image>();
        countdownShade.color = new Color(0f, 0f, 0.02f, 0.36f);
        countdownShade.raycastTarget = false;

        countdownText = CreateText("CountdownText", countdownOverlay, "", 94, TextAnchor.MiddleCenter, new Color(0.95f, 0.88f, 0.78f, 1f));
        Stretch(countdownText.rectTransform);
        countdownText.fontStyle = FontStyle.Bold;
        AddTextOutline(countdownText, new Color(0.65f, 0f, 0f, 0.9f));
    }

    private void StyleExistingHUD()
    {
        StyleScore();
        StyleAmmo();
        StyleHealthSlider();
        StyleShop();
    }

    private void StyleScore()
    {
        ScoreManager scoreManager = Object.FindFirstObjectByType<ScoreManager>();
        Text scoreText = scoreManager != null ? scoreManager.GetComponent<Text>() : null;
        if (scoreText == null)
        {
            return;
        }

        RectTransform rect = scoreText.rectTransform;
        Anchor(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(420f, 48f), new Vector2(0.5f, 1f));
        scoreText.font = uiFont;
        scoreText.fontSize = 28;
        scoreText.fontStyle = FontStyle.Bold;
        scoreText.alignment = TextAnchor.MiddleCenter;
        scoreText.color = new Color(0.95f, 0.92f, 0.86f, 1f);
        AddTextShadow(scoreText, Color.black);
    }

    private void StyleAmmo()
    {
        if (playerShooting == null || playerShooting.ammoText == null)
        {
            return;
        }

        Text ammoText = playerShooting.ammoText;
        RectTransform rect = ammoText.rectTransform;
        Anchor(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(220f, 34f), new Vector2(0.5f, 0f));
        ammoText.font = uiFont;
        ammoText.fontSize = 21;
        ammoText.fontStyle = FontStyle.Bold;
        ammoText.alignment = TextAnchor.MiddleCenter;
        ammoText.color = new Color(0.94f, 0.9f, 0.84f, 1f);
        AddTextShadow(ammoText, Color.black);
    }

    private void StyleHealthSlider()
    {
        HideLegacyHeartIcon();

        if (playerHealth == null || playerHealth.healthSlider == null)
        {
            return;
        }

        RectTransform rect = playerHealth.healthSlider.GetComponent<RectTransform>();
        if (rect != null)
        {
            if (healthPanel != null)
            {
                rect.SetParent(healthPanel, false);
            }

            Anchor(rect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 18f), new Vector2(-32f, 16f), new Vector2(0f, 0f));
        }

        playerHealth.healthSlider.minValue = 0f;
        playerHealth.healthSlider.maxValue = playerHealth.startingHealth;
        playerHealth.healthSlider.value = playerHealth.currentHealth;

        Image[] images = playerHealth.healthSlider.GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
        {
            if (image.name.ToLowerInvariant().Contains("fill"))
            {
                image.color = new Color(0.9f, 0.05f, 0.06f, 0.98f);
                healthFillImage = image;
            }
            else if (image.name.ToLowerInvariant().Contains("background"))
            {
                image.color = new Color(0.02f, 0.018f, 0.025f, 0.95f);
            }
        }
    }

    private void BuildHealthHud(RectTransform root)
    {
        healthPanel = CreateRect("LifePanel", root);
        Anchor(healthPanel, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(330f, 84f), new Vector2(0f, 0f));

        Image panelImage = healthPanel.gameObject.AddComponent<Image>();
        panelImage.color = new Color(0.015f, 0.014f, 0.02f, 0.78f);
        panelImage.raycastTarget = false;
        AddOutline(healthPanel.gameObject, new Color(0.48f, 0.02f, 0.04f, 0.78f), new Vector2(2f, -2f));

        RectTransform accent = CreateRect("LifeAccent", healthPanel);
        Anchor(accent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), new Vector2(0f, 4f), new Vector2(0f, 1f));
        Image accentImage = accent.gameObject.AddComponent<Image>();
        accentImage.color = new Color(0.85f, 0.04f, 0.05f, 0.95f);
        accentImage.raycastTarget = false;

        Text lifeLabel = CreateText("LifeLabel", healthPanel, "LIFE", 15, TextAnchor.MiddleLeft, new Color(0.9f, 0.12f, 0.1f, 1f));
        Anchor(lifeLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -17f), new Vector2(90f, 24f), new Vector2(0f, 1f));
        lifeLabel.fontStyle = FontStyle.Bold;
        AddTextShadow(lifeLabel, Color.black);

        healthText = CreateText("HealthValueText", healthPanel, "100 / 100", 22, TextAnchor.MiddleRight, new Color(0.96f, 0.9f, 0.82f, 1f));
        Anchor(healthText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -18f), new Vector2(180f, 28f), new Vector2(1f, 1f));
        healthText.fontStyle = FontStyle.Bold;
        AddTextShadow(healthText, Color.black);

        healthStatusText = CreateText("LifeStatusText", healthPanel, "STABLE", 13, TextAnchor.MiddleLeft, new Color(0.72f, 0.68f, 0.62f, 1f));
        Anchor(healthStatusText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 4f), new Vector2(180f, 20f), new Vector2(0f, 0f));
        AddTextShadow(healthStatusText, Color.black);
    }

    private void UpdateHealthHud()
    {
        if (playerHealth == null)
        {
            return;
        }

        int current = Mathf.Max(0, playerHealth.currentHealth);
        int max = Mathf.Max(1, playerHealth.startingHealth);
        float percent = Mathf.Clamp01(current / (float)max);

        if (healthText != null)
        {
            healthText.text = $"{current} / {max}";
            healthText.color = percent <= 0.25f ? new Color(1f, 0.32f, 0.22f, 1f) : new Color(0.96f, 0.9f, 0.82f, 1f);
        }

        if (healthStatusText != null)
        {
            healthStatusText.text = percent <= 0.25f ? "CRITICAL" : percent <= 0.55f ? "WOUNDED" : "STABLE";
            healthStatusText.color = percent <= 0.25f ? new Color(1f, 0.12f, 0.08f, 1f) : percent <= 0.55f ? new Color(1f, 0.55f, 0.18f, 1f) : new Color(0.72f, 0.68f, 0.62f, 1f);
        }

        if (healthFillImage != null)
        {
            healthFillImage.color = Color.Lerp(new Color(0.95f, 0.04f, 0.04f, 1f), new Color(0.85f, 0.08f, 0.08f, 1f), percent);
        }
    }

    private void HideLegacyHeartIcon()
    {
        RectTransform[] rects = Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (RectTransform rect in rects)
        {
            if (rect != null && rect.name == "Heart")
            {
                rect.gameObject.SetActive(false);
            }
        }
    }

    private void StyleShop()
    {
        if (upgradeManager == null)
        {
            return;
        }

        RectTransform panel = FindShopPanel();
        if (panel == null)
        {
            return;
        }

        panel.anchorMin = new Vector2(1f, 0.5f);
        panel.anchorMax = new Vector2(1f, 0.5f);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.sizeDelta = new Vector2(170f, 230f);
        panel.anchoredPosition = new Vector2(-28f, 0f);

        Image panelImage = panel.GetComponent<Image>();
        if (panelImage == null)
        {
            panelImage = panel.gameObject.AddComponent<Image>();
        }

        panelImage.color = new Color(0.025f, 0.024f, 0.035f, 0.78f);
        panelImage.raycastTarget = true;
        AddOutline(panel.gameObject, new Color(0.42f, 0f, 0.04f, 0.64f), new Vector2(2f, -2f));

        UIPanelAnimator animator = panel.GetComponent<UIPanelAnimator>();
        if (animator != null)
        {
            animator.hiddenPositionOffset = new Vector2(230f, 0f);
            animator.SetVisiblePosition(panel.anchoredPosition, true);
        }

        EnsureShopTitle(panel);
        StyleShopButton(upgradeManager.dmgButton, new Vector2(0f, 42f));
        StyleShopButton(upgradeManager.rateButton, new Vector2(0f, -18f));
        StyleShopButton(upgradeManager.magButton, new Vector2(0f, -78f));
    }

    private RectTransform FindShopPanel()
    {
        GameObject namedPanel = GameObject.Find("UpgradePanel");
        if (namedPanel != null)
        {
            RectTransform namedRect = namedPanel.GetComponent<RectTransform>();
            if (namedRect != null)
            {
                return namedRect;
            }
        }

        if (upgradeManager != null)
        {
            RectTransform managerRect = upgradeManager.GetComponent<RectTransform>();
            if (managerRect != null)
            {
                return managerRect;
            }
        }

        UIPanelAnimator animator = Object.FindFirstObjectByType<UIPanelAnimator>(FindObjectsInactive.Include);
        return animator != null ? animator.GetComponent<RectTransform>() : null;
    }

    private void EnsureShopTitle(RectTransform panel)
    {
        Transform existing = panel.Find("RuntimeShopTitle");
        Text title = existing != null ? existing.GetComponent<Text>() : null;
        if (title == null)
        {
            title = CreateText("RuntimeShopTitle", panel, "UPGRADES", 16, TextAnchor.MiddleCenter, new Color(0.93f, 0.86f, 0.78f, 1f));
        }

        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(150f, 28f), new Vector2(0.5f, 1f));
        title.fontStyle = FontStyle.Bold;
        AddTextShadow(title, Color.black);
    }

    private void StyleShopButton(Button button, Vector2 position)
    {
        if (button == null)
        {
            return;
        }

        RectTransform rect = button.GetComponent<RectTransform>();
        Anchor(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(140f, 48f), new Vector2(0.5f, 0.5f));

        Image image = button.GetComponent<Image>();
        if (image == null)
        {
            image = button.gameObject.AddComponent<Image>();
        }

        image.color = new Color(0.1f, 0.095f, 0.13f, 0.95f);
        AddOutline(button.gameObject, new Color(0.5f, 0.04f, 0.08f, 0.65f), new Vector2(1.5f, -1.5f));

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.1f, 0.095f, 0.13f, 0.95f);
        colors.highlightedColor = new Color(0.24f, 0.08f, 0.1f, 1f);
        colors.pressedColor = new Color(0.48f, 0.08f, 0.08f, 1f);
        colors.disabledColor = new Color(0.07f, 0.065f, 0.075f, 0.72f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        Text label = button.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.font = uiFont;
            label.fontSize = 15;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.95f, 0.9f, 0.84f, 1f);
            label.lineSpacing = 0.82f;
            label.raycastTarget = false;
        }
    }

    private IEnumerator StartCountdownRoutine()
    {
        while (Object.FindFirstObjectByType<MainMenuController>() != null)
        {
            yield return null;
        }

        Time.timeScale = 0f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (countdownGroup != null)
        {
            countdownGroup.alpha = 1f;
        }

        string[] steps = { "3", "2", "1", "START" };
        foreach (string step in steps)
        {
            if (countdownText != null)
            {
                countdownText.text = step;
                countdownText.rectTransform.localScale = Vector3.one * 1.12f;
            }

            float timer = 0f;
            while (timer < 0.72f)
            {
                timer += Time.unscaledDeltaTime;
                if (countdownText != null)
                {
                    countdownText.rectTransform.localScale = Vector3.Lerp(Vector3.one * 1.12f, Vector3.one, timer / 0.72f);
                }

                yield return null;
            }
        }

        if (countdownGroup != null)
        {
            countdownGroup.alpha = 0f;
        }

        Time.timeScale = 1f;
        RestoreGameplayCursor();
    }

    private void RestoreGameplayCursor()
    {
        FirstPersonController controller = Object.FindFirstObjectByType<FirstPersonController>();
        if (controller != null && controller.IsFirstPerson())
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void AttachAtmosphereHelpers()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null && player.GetComponent<PlayerFootstepAudio>() == null)
        {
            player.AddComponent<PlayerFootstepAudio>();
        }

        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        int added = 0;
        foreach (Light sceneLight in lights)
        {
            if (sceneLight == null || sceneLight.type == LightType.Directional || sceneLight.GetComponent<ScaryLightFlicker>() != null)
            {
                continue;
            }

            sceneLight.gameObject.AddComponent<ScaryLightFlicker>();
            added++;
            if (added >= 4)
            {
                break;
            }
        }
    }

    private Canvas CreateCanvas()
    {
        GameObject canvasObject = new GameObject("GameplayRuntimeHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    private Text CreateText(string name, Transform parent, string value, int size, TextAnchor alignment, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.text = value;
        text.font = uiFont;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return rect;
    }

    private static void Anchor(RectTransform rect, Vector2 min, Vector2 max, Vector2 anchoredPosition, Vector2 size, Vector2 pivot)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void AddTextShadow(Text text, Color color)
    {
        Shadow shadow = text.GetComponent<Shadow>();
        if (shadow == null)
        {
            shadow = text.gameObject.AddComponent<Shadow>();
        }

        shadow.effectColor = color;
        shadow.effectDistance = new Vector2(2f, -2f);
    }

    private void AddTextOutline(Text text, Color color)
    {
        Outline outline = text.GetComponent<Outline>();
        if (outline == null)
        {
            outline = text.gameObject.AddComponent<Outline>();
        }

        outline.effectColor = color;
        outline.effectDistance = new Vector2(3f, -3f);
    }

    private void AddOutline(GameObject target, Color color, Vector2 distance)
    {
        Outline outline = target.GetComponent<Outline>();
        if (outline == null)
        {
            outline = target.AddComponent<Outline>();
        }

        outline.effectColor = color;
        outline.effectDistance = distance;
    }

    private Font GetUiFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        return font != null ? font : Font.CreateDynamicFontFromOSFont("Arial", 16);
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
}
