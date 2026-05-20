using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public class Pause : MonoBehaviour
{
    private const string MainMenuSceneName = "MainMenu";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

    [Header("Scene References")]
    public GameObject pauseMenuPanel;

    [Header("Input")]
    [SerializeField] private KeyCode keyboardToggleKey = KeyCode.Escape;

    private bool paused;
    private Text toggleLabel;
    private Image toggleImage;
    private CanvasGroup pauseCanvasGroup;
    private FirstPersonController firstPersonController;
    private Font uiFont;

    private void Awake()
    {
        uiFont = GetUiFont();
        firstPersonController = FindFirstObjectByType<FirstPersonController>();
        ResolveToggleButton();
        BuildPauseMenu();
        SetPaused(false);
    }

    private void Update()
    {
        if (Input.GetKeyDown(keyboardToggleKey) || Input.GetKeyDown(KeyCode.P))
        {
            pausegame();
        }
    }

    public void pausegame()
    {
        SetPaused(!paused);
    }

    public void ResumeGame()
    {
        SetPaused(false);
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

#if UNITY_EDITOR
        if (!Application.isEditor)
        {
            SceneManager.LoadScene(MainMenuSceneName);
            return;
        }

        EditorSceneManager.LoadSceneInPlayMode(MainMenuScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(MainMenuSceneName);
#endif
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetPaused(bool pausedState)
    {
        paused = pausedState;
        Time.timeScale = paused ? 0f : 1f;
        AudioListener.pause = paused;

        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(paused);
            pauseMenuPanel.transform.SetAsLastSibling();
        }

        if (pauseCanvasGroup != null)
        {
            pauseCanvasGroup.alpha = paused ? 1f : 0f;
            pauseCanvasGroup.interactable = paused;
            pauseCanvasGroup.blocksRaycasts = paused;
        }

        UpdateToggleButton();

        if (paused)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            UIMaster uiMaster = FindFirstObjectByType<UIMaster>();
            if (uiMaster != null && uiMaster.IsShopOpen())
            {
                uiMaster.CloseShop();
            }

            RestoreGameplayCursor();
        }
    }

    private void RestoreGameplayCursor()
    {
        if (firstPersonController == null)
        {
            firstPersonController = FindFirstObjectByType<FirstPersonController>();
        }

        if (firstPersonController != null && firstPersonController.IsFirstPerson())
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void ResolveToggleButton()
    {
        GameObject buttonObject = GameObject.Find("Pause");
        if (buttonObject == null)
        {
            return;
        }

        toggleImage = buttonObject.GetComponent<Image>();
        toggleLabel = buttonObject.GetComponentInChildren<Text>(true);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-22f, -22f);
            rect.sizeDelta = new Vector2(132f, 42f);
        }

        if (toggleImage != null)
        {
            toggleImage.color = new Color(0.06f, 0.045f, 0.065f, 0.86f);
        }

        Outline outline = buttonObject.GetComponent<Outline>();
        if (outline == null)
        {
            outline = buttonObject.AddComponent<Outline>();
        }

        outline.effectColor = new Color(0.7f, 0.05f, 0.08f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);

        if (toggleLabel != null)
        {
            toggleLabel.font = uiFont;
            toggleLabel.fontSize = 18;
            toggleLabel.fontStyle = FontStyle.Bold;
            toggleLabel.alignment = TextAnchor.MiddleCenter;
            toggleLabel.color = new Color(0.95f, 0.9f, 0.82f, 1f);
            toggleLabel.raycastTarget = false;
        }
    }

    private void UpdateToggleButton()
    {
        if (toggleLabel != null)
        {
            toggleLabel.text = paused ? "PLAY" : "PAUSE";
        }

        if (toggleImage != null)
        {
            toggleImage.color = paused
                ? new Color(0.18f, 0.42f, 0.24f, 0.92f)
                : new Color(0.06f, 0.045f, 0.065f, 0.86f);
        }
    }

    private void BuildPauseMenu()
    {
        if (pauseMenuPanel == null)
        {
            pauseMenuPanel = GameObject.Find("PauseMenu");
        }

        if (pauseMenuPanel == null)
        {
            return;
        }

        RectTransform overlay = pauseMenuPanel.GetComponent<RectTransform>();
        if (overlay != null)
        {
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = Vector2.zero;
            overlay.offsetMax = Vector2.zero;
        }

        Image overlayImage = pauseMenuPanel.GetComponent<Image>();
        if (overlayImage == null)
        {
            overlayImage = pauseMenuPanel.AddComponent<Image>();
        }

        overlayImage.color = new Color(0.005f, 0.006f, 0.012f, 0.74f);
        overlayImage.raycastTarget = true;

        pauseCanvasGroup = pauseMenuPanel.GetComponent<CanvasGroup>();
        if (pauseCanvasGroup == null)
        {
            pauseCanvasGroup = pauseMenuPanel.AddComponent<CanvasGroup>();
        }

        ClearChildren(pauseMenuPanel.transform);
        CreatePauseCard(overlay);
    }

    private void CreatePauseCard(RectTransform overlay)
    {
        if (overlay == null)
        {
            return;
        }

        RectTransform card = CreateRect("PauseCard", overlay);
        card.anchorMin = new Vector2(0.5f, 0.5f);
        card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(460f, 430f);

        Image cardImage = card.gameObject.AddComponent<Image>();
        cardImage.color = new Color(0.035f, 0.03f, 0.048f, 0.96f);

        Outline cardOutline = card.gameObject.AddComponent<Outline>();
        cardOutline.effectColor = new Color(0.65f, 0.04f, 0.08f, 0.8f);
        cardOutline.effectDistance = new Vector2(3f, -3f);

        Text title = CreateText("PauseTitle", "PAUSED", card, 48, FontStyle.Bold, new Color(0.96f, 0.9f, 0.82f, 1f));
        RectTransform titleRect = (RectTransform)title.transform;
        titleRect.anchoredPosition = new Vector2(0f, 132f);
        titleRect.sizeDelta = new Vector2(360f, 70f);

        Text subtitle = CreateText("PauseSubtitle", "KILL THE MONSTER", card, 16, FontStyle.Bold, new Color(0.74f, 0.12f, 0.16f, 1f));
        RectTransform subtitleRect = (RectTransform)subtitle.transform;
        subtitleRect.anchoredPosition = new Vector2(0f, 88f);
        subtitleRect.sizeDelta = new Vector2(320f, 34f);

        CreateMenuButton("ResumeButton", "RESUME", card, new Vector2(0f, 25f), ResumeGame);
        CreateMenuButton("MainMenuButton", "MAIN MENU", card, new Vector2(0f, -48f), ReturnToMainMenu);
        CreateMenuButton("QuitButton", "QUIT", card, new Vector2(0f, -121f), QuitGame);

        Text footer = CreateText("PauseFooter", "ESC / P TO TOGGLE", card, 13, FontStyle.Bold, new Color(0.6f, 0.58f, 0.62f, 1f));
        RectTransform footerRect = (RectTransform)footer.transform;
        footerRect.anchoredPosition = new Vector2(0f, -177f);
        footerRect.sizeDelta = new Vector2(300f, 26f);
    }

    private Button CreateMenuButton(string name, string label, Transform parent, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.sizeDelta = new Vector2(292f, 54f);
        rect.anchoredPosition = position;

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.12f, 0.105f, 0.14f, 0.96f);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.12f, 0.105f, 0.14f, 0.96f);
        colors.highlightedColor = new Color(0.28f, 0.07f, 0.09f, 1f);
        colors.pressedColor = new Color(0.46f, 0.08f, 0.1f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.5f, 0.02f, 0.05f, 0.72f);
        outline.effectDistance = new Vector2(2f, -2f);

        Text text = CreateText("Label", label, rect, 18, FontStyle.Bold, new Color(0.96f, 0.9f, 0.82f, 1f));
        RectTransform textRect = (RectTransform)text.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        rect.gameObject.AddComponent<MenuButtonHoverEffect>();

        return button;
    }

    private Text CreateText(string name, string value, Transform parent, int size, FontStyle style, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.text = value;
        text.font = uiFont;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private RectTransform CreateRect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        return rect;
    }

    private void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Destroy(parent.GetChild(i).gameObject);
        }
    }

    private Font GetUiFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        if (font == null)
        {
            font = Font.CreateDynamicFontFromOSFont("Arial", 16);
        }

        return font;
    }
}
