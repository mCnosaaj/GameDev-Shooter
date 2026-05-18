using System.Collections;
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
    private static bool skipMenuOnNextGameplayScene;

    [Header("Scene")]
    [SerializeField] private string gameplaySceneName = "Level_01";
    [SerializeField] private string gameplayScenePath = "Assets/Scenes/Level_01.unity";

    [Header("Fade")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float fadeInDuration = 1.2f;
    [SerializeField] private float playFadeOutDuration = 0.35f;
    [SerializeField] private AnimationCurve fadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject optionsPanel;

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

        SetOptionsVisible(false);
    }

    private void Awake()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        EnsureAudibleMasterVolume();
        BindButtons();

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.onValueChanged.RemoveListener(SetMasterVolume);
            masterVolumeSlider.value = AudioListener.volume;
            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }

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

        if (Application.CanStreamedLevelBeLoaded(gameplaySceneName))
        {
            SceneManager.LoadScene(gameplaySceneName);
            yield break;
        }

#if UNITY_EDITOR
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(gameplayScenePath) != null)
        {
            EditorSceneManager.LoadSceneInPlayMode(gameplayScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield break;
        }
#endif

        Debug.LogErrorFormat(this, "Gameplay scene '{0}' is missing from Build Settings and could not be loaded from '{1}'.", gameplaySceneName, gameplayScenePath);
        skipMenuOnNextGameplayScene = false;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        isLoading = false;
        ShowMenuCursor();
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
        if (mainPanel != null)
        {
            mainPanel.SetActive(!visible);
        }

        if (optionsPanel != null)
        {
            optionsPanel.SetActive(visible);
        }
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
