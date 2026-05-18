using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GameOverManager : MonoBehaviour
{
    [Header("Player")]
    public PlayerHealth playerHealth;

    [Header("Scenes")]
    public string mainMenuSceneName = "MainMenu";
    public string mainMenuScenePath = "Assets/Scenes/MainMenu.unity";

    [Header("UI")]
    public Text warningText;
    public GameOverScreenController gameOverScreen;

    private Animator anim;
    private bool isGameOver;

    void Awake()
    {
        anim = GetComponent<Animator>();

        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
        }
    }

    void Update()
    {
        if (playerHealth != null && playerHealth.currentHealth <= 0 && !isGameOver)
        {
            ShowGameOver();
        }
    }

    public void ShowWarning(float enemyDistance)
    {
        if (warningText != null)
        {
            warningText.text = string.Format("! {0} m", Mathf.RoundToInt(enemyDistance));
        }
        
        if (anim != null && anim.isActiveAndEnabled)
        {
            anim.SetTrigger("Warning");
        }
    }

    public void ShowGameOver()
    {
        if (isGameOver)
        {
            return;
        }

        isGameOver = true;

        if (anim != null && anim.isActiveAndEnabled)
        {
            anim.SetTrigger("GameOver");
        }

        if (gameOverScreen == null)
        {
            gameOverScreen = FindFirstObjectByType<GameOverScreenController>(FindObjectsInactive.Include);
        }

        if (gameOverScreen == null)
        {
            gameOverScreen = CreateDefaultGameOverScreen();
        }

        gameOverScreen.Show(SceneManager.GetActiveScene().name, mainMenuSceneName, mainMenuScenePath);
    }

    private GameOverScreenController CreateDefaultGameOverScreen()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("GameOverCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(GameOverScreenController));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 700;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        CanvasGroup canvasGroup = canvasObject.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;

        RectTransform background = CreateRect("DarkHorrorBackground", canvasRect);
        Stretch(background);
        Image backgroundImage = background.gameObject.AddComponent<Image>();
        backgroundImage.color = new Color(0.005f, 0.004f, 0.004f, 0.94f);

        CreateImage("TopBloodHaze", background, new Color(0.65f, 0f, 0f, 0.28f), new Vector2(1500f, 120f), new Vector2(0f, 370f));
        CreateImage("BottomBloodHaze", background, new Color(0.42f, 0f, 0f, 0.22f), new Vector2(1350f, 160f), new Vector2(0f, -380f));
        CreateScratchLine(background, "ScratchA", new Vector2(-420f, 170f), 520f, 5f, -18f, 0.18f);
        CreateScratchLine(background, "ScratchB", new Vector2(-355f, 122f), 380f, 4f, -18f, 0.12f);
        CreateScratchLine(background, "ScratchC", new Vector2(475f, -185f), 460f, 5f, 16f, 0.13f);

        RectTransform panel = CreateRect("GameOverPanel", canvasRect);
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(720f, 520f);
        panel.anchoredPosition = Vector2.zero;

        Image panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = new Color(0.025f, 0.018f, 0.018f, 0.9f);
        Outline panelOutline = panel.gameObject.AddComponent<Outline>();
        panelOutline.effectColor = new Color(0.45f, 0f, 0f, 0.75f);
        panelOutline.effectDistance = new Vector2(2f, -2f);

        TextMeshProUGUI title = CreateText("Title", panel, "YOU DIED", 92f, new Color(0.95f, 0.08f, 0.04f, 1f), new Vector2(620f, 120f), new Vector2(0f, 150f));
        title.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        title.characterSpacing = 12f;
        title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(7f, -7f);
        title.gameObject.AddComponent<MenuTitlePulse>();

        TextMeshProUGUI subtitle = CreateText("Subtitle", panel, "THE MONSTER TOOK YOU", 24f, new Color(0.68f, 0.5f, 0.44f, 1f), new Vector2(540f, 44f), new Vector2(0f, 70f));
        subtitle.characterSpacing = 6f;

        RectTransform buttonStack = CreateRect("ButtonStack", panel);
        buttonStack.anchorMin = new Vector2(0.5f, 0.5f);
        buttonStack.anchorMax = new Vector2(0.5f, 0.5f);
        buttonStack.pivot = new Vector2(0.5f, 0.5f);
        buttonStack.sizeDelta = new Vector2(400f, 250f);
        buttonStack.anchoredPosition = new Vector2(0f, -105f);

        VerticalLayoutGroup layoutGroup = buttonStack.gameObject.AddComponent<VerticalLayoutGroup>();
        layoutGroup.childAlignment = TextAnchor.MiddleCenter;
        layoutGroup.childControlHeight = false;
        layoutGroup.childControlWidth = false;
        layoutGroup.childForceExpandHeight = false;
        layoutGroup.childForceExpandWidth = false;
        layoutGroup.spacing = 18f;

        Button retryButton = CreateButton("RetryButton", "RETRY", buttonStack);
        Button mainMenuButton = CreateButton("MainMenuButton", "MAIN MENU", buttonStack);
        Button quitButton = CreateButton("QuitButton", "QUIT", buttonStack);

        GameOverScreenController controller = canvasObject.GetComponent<GameOverScreenController>();
        controller.Configure(canvasGroup, retryButton, mainMenuButton, quitButton);
        canvasObject.SetActive(false);
        return controller;
    }

    private static Button CreateButton(string name, string label, Transform parent)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(400f, 68f);

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.08f, 0.07f, 0.07f, 0.88f);

        Button button = rect.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = image;

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.5f, 0f, 0f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        rect.gameObject.AddComponent<MenuButtonHoverEffect>();

        TextMeshProUGUI text = CreateText("Label", rect, label, 30f, new Color(0.84f, 0.72f, 0.66f, 1f), Vector2.zero, Vector2.zero);
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(12f, 0f);
        text.rectTransform.offsetMax = new Vector2(-12f, 0f);
        text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        text.characterSpacing = 5f;
        text.raycastTarget = false;

        return button;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string content, float fontSize, Color color, Vector2 size, Vector2 anchoredPosition)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPosition;

        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;

        return text;
    }

    private static Image CreateImage(string name, Transform parent, Color color, Vector2 size, Vector2 anchoredPosition)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPosition;

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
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
        image.color = new Color(0.9f, 0f, 0f, alpha);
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

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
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
