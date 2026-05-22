using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasGroup))]
public class MainMenuController : MonoBehaviour
{
    private const string DefaultAmbientClipPath = "Audio/UI/KillTheMonster_Menu_AmbienceLoop";
    private const string LoadingPanelName = "LoadingPanel";
    private const string LoadingIntroMessage = "PREPARING THE LAST STAND...";
    private const string LoadingGameMessage = "ENTERING THE ARENA...";
    private static bool skipMenuOnNextGameplayScene;

    [Header("Scene")]
    [SerializeField] private string gameplaySceneName = "Level_01";
    [SerializeField] private string gameplayScenePath = "Assets/Scenes/Level_01.unity";
    [SerializeField] private bool playIntroStoryCutscene = true;
    [SerializeField] private string introStorySceneName = "IntroStoryCutscene";
    [SerializeField] private string introStoryScenePath = "Assets/Scenes/IntroStoryCutscene.unity";

    [Header("Fade")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float fadeInDuration = 1.2f;
    [SerializeField] private float playFadeOutDuration = 0.35f;
    [SerializeField] private float loadingScreenHoldDuration = 0.75f;
    [SerializeField] private AnimationCurve fadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private GameObject loadingPanel;
    [SerializeField] private TextMeshProUGUI loadingStatusText;
    [SerializeField] private Image loadingProgressFill;

    [Header("Buttons")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button backButton;

    [Header("Options")]
    [SerializeField] private Slider masterVolumeSlider;

    [Header("Audio")]
    [SerializeField] private AudioSource ambientAudioSource;
    [SerializeField] private AudioClip ambientMusicClip;
    [SerializeField, Range(0f, 1f)] private float ambientMusicVolume = 0.88f;
    [SerializeField] private float ambientFadeInDuration = 0.55f;

    private bool isLoading;
    private Coroutine loadingAnimationRoutine;

    public static bool ConsumeSkipMenuOnNextGameplayScene()
    {
        if (!skipMenuOnNextGameplayScene)
        {
            return false;
        }

        skipMenuOnNextGameplayScene = false;
        return true;
    }

    public static void SkipNextGameplayMenu()
    {
        skipMenuOnNextGameplayScene = true;
    }

    public void Configure(
        string sceneName,
        string scenePath,
        CanvasGroup targetCanvasGroup,
        GameObject targetMainPanel,
        GameObject targetOptionsPanel,
        Button targetPlayButton,
        Button targetOptionsButton,
        Button targetQuitButton,
        Button targetBackButton,
        Slider targetMasterVolumeSlider,
        AudioSource targetAmbientAudioSource)
    {
        gameplaySceneName = sceneName;
        gameplayScenePath = scenePath;
        canvasGroup = targetCanvasGroup;
        mainPanel = targetMainPanel;
        optionsPanel = targetOptionsPanel;
        playButton = targetPlayButton;
        optionsButton = targetOptionsButton;
        quitButton = targetQuitButton;
        backButton = targetBackButton;
        masterVolumeSlider = targetMasterVolumeSlider;
        ambientAudioSource = targetAmbientAudioSource;

        BindButtons();

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.onValueChanged.RemoveListener(SetMasterVolume);
            masterVolumeSlider.value = AudioListener.volume;
            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }

        EnsureLoadingPanel();
        SetLoadingVisible(false);
        SetOptionsVisible(false);
    }

    private void Awake()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        EnsureAudibleMasterVolume();
        EnsureLoadingPanel();
        BindButtons();

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.onValueChanged.RemoveListener(SetMasterVolume);
            masterVolumeSlider.value = AudioListener.volume;
            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }

        SetLoadingVisible(false);
        SetOptionsVisible(false);
    }

    private void OnEnable()
    {
        ShowMenuCursor();
    }

    private void Start()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            StartCoroutine(FadeCanvas(0f, 1f, fadeInDuration));
        }

        PlayAmbientMusic();
    }

    private void OnDestroy()
    {
        UnbindButtons();

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.onValueChanged.RemoveListener(SetMasterVolume);
        }
    }

    public void PlayGame()
    {
        if (isLoading)
        {
            return;
        }

        StartCoroutine(PlayGameRoutine());
    }

    public void ShowOptions()
    {
        SetOptionsVisible(true);
    }

    public void HideOptions()
    {
        SetOptionsVisible(false);
    }

    public void SetMasterVolume(float volume)
    {
        AudioListener.volume = Mathf.Clamp01(volume);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private IEnumerator PlayGameRoutine()
    {
        isLoading = true;
        SetLoadingVisible(true);
        SceneTransitionOverlay.Show(
            playIntroStoryCutscene ? LoadingIntroMessage : LoadingGameMessage,
            playIntroStoryCutscene ? introStorySceneName : string.Empty);

        if (loadingScreenHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(loadingScreenHoldDuration);
        }

        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            yield return FadeCanvas(canvasGroup.alpha, 0f, playFadeOutDuration);
        }

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        Time.timeScale = 1f;
        skipMenuOnNextGameplayScene = true;
        IntroStoryCutsceneController.SetGameplayTarget(gameplaySceneName, gameplayScenePath);

        if (playIntroStoryCutscene && CanLoadScene(introStorySceneName, introStoryScenePath))
        {
            yield return LoadSceneAsyncRoutine(introStorySceneName, introStoryScenePath, LoadingIntroMessage);
            yield break;
        }

        if (playIntroStoryCutscene)
        {
            Debug.LogWarningFormat(this, "Intro story scene '{0}' is missing. Loading gameplay directly.", introStorySceneName);
        }

        SceneTransitionOverlay.Show(LoadingGameMessage);
        if (CanLoadScene(gameplaySceneName, gameplayScenePath))
        {
            yield return LoadSceneAsyncRoutine(gameplaySceneName, gameplayScenePath, LoadingGameMessage);
            yield break;
        }

        Debug.LogErrorFormat(this, "Gameplay scene '{0}' is missing from Build Settings and could not be loaded from '{1}'.", gameplaySceneName, gameplayScenePath);
        skipMenuOnNextGameplayScene = false;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        isLoading = false;
        SetLoadingVisible(false);
        yield return SceneTransitionOverlay.FadeOutAndDestroy(0.15f);
        ShowMenuCursor();
    }

    private bool CanLoadScene(string sceneName, string scenePath)
    {
        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            return true;
        }

#if UNITY_EDITOR
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
        {
            return true;
        }
#endif

        return false;
    }

    private IEnumerator LoadSceneAsyncRoutine(string sceneName, string scenePath, string message)
    {
        SceneTransitionOverlay.SetMessage(message);
        SceneTransitionOverlay.SetProgress(0f);

        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
            if (operation == null)
            {
                yield break;
            }

            operation.allowSceneActivation = false;

            while (operation.progress < 0.9f)
            {
                float progress = Mathf.Clamp01(operation.progress / 0.9f);
                SceneTransitionOverlay.SetProgress(progress);
                if (loadingProgressFill != null)
                {
                    loadingProgressFill.fillAmount = progress;
                }

                yield return null;
            }

            SceneTransitionOverlay.SetProgress(1f);
            if (loadingProgressFill != null)
            {
                loadingProgressFill.fillAmount = 1f;
            }

            yield return null;
            operation.allowSceneActivation = true;

            while (!operation.isDone)
            {
                yield return null;
            }

            yield break;
        }

#if UNITY_EDITOR
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
        {
            SceneTransitionOverlay.SetProgress(1f);
            yield return null;
            EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
        }
#else
        yield break;
#endif
    }

    private IEnumerator FadeCanvas(float from, float to, float duration)
    {
        if (canvasGroup == null)
        {
            yield break;
        }

        if (duration <= 0f)
        {
            canvasGroup.alpha = to;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float curvedT = fadeCurve != null ? fadeCurve.Evaluate(t) : t;
            canvasGroup.alpha = Mathf.Lerp(from, to, curvedT);
            yield return null;
        }

        canvasGroup.alpha = to;
    }

    private void PlayAmbientMusic()
    {
        if (ambientAudioSource == null)
        {
            ambientAudioSource = GetComponent<AudioSource>();
        }

        if (ambientAudioSource == null)
        {
            ambientAudioSource = gameObject.AddComponent<AudioSource>();
        }

        if (ambientMusicClip == null)
        {
            ambientMusicClip = Resources.Load<AudioClip>(DefaultAmbientClipPath);
        }

        if (ambientMusicClip == null)
        {
            Debug.LogWarningFormat(this, "Main menu ambience clip not found at Resources/{0}.", DefaultAmbientClipPath);
            return;
        }

        ambientAudioSource.clip = ambientMusicClip;
        ambientAudioSource.loop = true;
        ambientAudioSource.playOnAwake = false;
        ambientAudioSource.spatialBlend = 0f;
        ambientAudioSource.ignoreListenerPause = true;
        ambientAudioSource.priority = 16;
        ambientAudioSource.volume = 0f;

        if (!ambientAudioSource.isPlaying)
        {
            ambientAudioSource.Play();
        }

        StartCoroutine(FadeAmbientMusic());
    }

    private IEnumerator FadeAmbientMusic()
    {
        if (ambientAudioSource == null)
        {
            yield break;
        }

        if (ambientFadeInDuration <= 0f)
        {
            ambientAudioSource.volume = ambientMusicVolume;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < ambientFadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / ambientFadeInDuration);
            ambientAudioSource.volume = Mathf.Lerp(0f, ambientMusicVolume, t);
            yield return null;
        }

        ambientAudioSource.volume = ambientMusicVolume;
    }

    private void EnsureAudibleMasterVolume()
    {
        if (AudioListener.volume <= 0.01f)
        {
            AudioListener.volume = 1f;
        }
    }

    private void SetOptionsVisible(bool visible)
    {
        bool loadingVisible = loadingPanel != null && loadingPanel.activeSelf;

        if (mainPanel != null)
        {
            mainPanel.SetActive(!visible && !loadingVisible);
        }

        if (optionsPanel != null)
        {
            optionsPanel.SetActive(visible && !loadingVisible);
        }
    }

    private void SetLoadingVisible(bool visible)
    {
        EnsureLoadingPanel();

        if (loadingPanel == null)
        {
            return;
        }

        loadingPanel.transform.SetAsLastSibling();
        loadingPanel.SetActive(visible);

        if (mainPanel != null)
        {
            mainPanel.SetActive(!visible);
        }

        if (optionsPanel != null && visible)
        {
            optionsPanel.SetActive(false);
        }

        if (visible)
        {
            if (loadingStatusText != null)
            {
                loadingStatusText.text = playIntroStoryCutscene ? LoadingIntroMessage : LoadingGameMessage;
            }

            if (loadingAnimationRoutine == null)
            {
                loadingAnimationRoutine = StartCoroutine(AnimateLoadingPanel());
            }
        }
        else if (loadingAnimationRoutine != null)
        {
            StopCoroutine(loadingAnimationRoutine);
            loadingAnimationRoutine = null;

            if (loadingProgressFill != null)
            {
                loadingProgressFill.fillAmount = 0f;
            }
        }
    }

    private void EnsureLoadingPanel()
    {
        if (loadingPanel != null)
        {
            return;
        }

        Transform existingPanel = transform.Find(LoadingPanelName);
        if (existingPanel != null)
        {
            loadingPanel = existingPanel.gameObject;
            loadingStatusText = loadingPanel.GetComponentInChildren<TextMeshProUGUI>(true);
            loadingProgressFill = FindLoadingProgressFill(loadingPanel.transform);
            return;
        }

        RectTransform panelRect = CreateRect(LoadingPanelName, transform);
        Stretch(panelRect);
        panelRect.SetAsLastSibling();

        Image panelImage = panelRect.gameObject.AddComponent<Image>();
        panelImage.color = new Color(0.004f, 0.006f, 0.007f, 0.94f);
        panelImage.raycastTarget = true;

        RectTransform textRect = CreateRect("ReloadText", panelRect);
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.sizeDelta = new Vector2(900f, 120f);
        textRect.anchoredPosition = new Vector2(0f, 12f);

        loadingStatusText = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        loadingStatusText.text = LoadingIntroMessage;
        loadingStatusText.alignment = TextAlignmentOptions.Center;
        loadingStatusText.fontSize = 52f;
        loadingStatusText.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        loadingStatusText.characterSpacing = 7f;
        loadingStatusText.enableAutoSizing = true;
        loadingStatusText.fontSizeMin = 34f;
        loadingStatusText.fontSizeMax = 56f;
        loadingStatusText.color = new Color(0.9f, 0.84f, 0.76f, 1f);
        loadingStatusText.raycastTarget = false;

        Outline textOutline = textRect.gameObject.AddComponent<Outline>();
        textOutline.effectColor = new Color(0.72f, 0.04f, 0.02f, 0.85f);
        textOutline.effectDistance = new Vector2(2f, -2f);

        RectTransform barRoot = CreateRect("ReloadProgressBar", panelRect);
        barRoot.anchorMin = new Vector2(0.5f, 0.5f);
        barRoot.anchorMax = new Vector2(0.5f, 0.5f);
        barRoot.pivot = new Vector2(0.5f, 0.5f);
        barRoot.sizeDelta = new Vector2(420f, 8f);
        barRoot.anchoredPosition = new Vector2(0f, -64f);

        Image barBackground = barRoot.gameObject.AddComponent<Image>();
        barBackground.color = new Color(0.04f, 0.055f, 0.055f, 0.95f);
        barBackground.raycastTarget = false;

        RectTransform fillRect = CreateRect("Fill", barRoot);
        Stretch(fillRect);

        loadingProgressFill = fillRect.gameObject.AddComponent<Image>();
        loadingProgressFill.color = new Color(0.86f, 0.12f, 0.035f, 1f);
        loadingProgressFill.type = Image.Type.Filled;
        loadingProgressFill.fillMethod = Image.FillMethod.Horizontal;
        loadingProgressFill.fillOrigin = 0;
        loadingProgressFill.fillAmount = 0f;
        loadingProgressFill.raycastTarget = false;

        loadingPanel = panelRect.gameObject;
        loadingPanel.SetActive(false);
    }

    private IEnumerator AnimateLoadingPanel()
    {
        while (loadingPanel != null && loadingPanel.activeSelf)
        {
            float time = Time.unscaledTime;

            if (loadingProgressFill != null)
            {
                loadingProgressFill.fillAmount = Mathf.Lerp(0.18f, 0.96f, Mathf.PingPong(time * 0.72f, 1f));
            }

            if (loadingStatusText != null)
            {
                Color color = loadingStatusText.color;
                color.a = Mathf.Lerp(0.72f, 1f, (Mathf.Sin(time * 3f) + 1f) * 0.5f);
                loadingStatusText.color = color;
            }

            yield return null;
        }

        loadingAnimationRoutine = null;
    }

    private static Image FindLoadingProgressFill(Transform root)
    {
        foreach (Image image in root.GetComponentsInChildren<Image>(true))
        {
            if (image.name == "Fill")
            {
                return image;
            }
        }

        return null;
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

    private void ShowMenuCursor()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    private void BindButtons()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveListener(PlayGame);
            playButton.onClick.AddListener(PlayGame);
        }

        if (optionsButton != null)
        {
            optionsButton.onClick.RemoveListener(ShowOptions);
            optionsButton.onClick.AddListener(ShowOptions);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveListener(QuitGame);
            quitButton.onClick.AddListener(QuitGame);
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HideOptions);
            backButton.onClick.AddListener(HideOptions);
        }
    }

    private void UnbindButtons()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveListener(PlayGame);
        }

        if (optionsButton != null)
        {
            optionsButton.onClick.RemoveListener(ShowOptions);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveListener(QuitGame);
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HideOptions);
        }
    }
}
