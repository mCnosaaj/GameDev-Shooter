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
public class GameOverScreenController : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private float fadeInDuration = 0.65f;
    [SerializeField] private AnimationCurve fadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private string retrySceneName;
    private string mainMenuSceneName = "MainMenu";
    private string mainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private Coroutine fadeRoutine;

    private void Awake()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        BindButtons();
    }

    private void OnDestroy()
    {
        UnbindButtons();
    }

    public void Configure(CanvasGroup targetCanvasGroup, Button targetRetryButton, Button targetMainMenuButton, Button targetQuitButton)
    {
        canvasGroup = targetCanvasGroup;
        retryButton = targetRetryButton;
        mainMenuButton = targetMainMenuButton;
        quitButton = targetQuitButton;
        BindButtons();
    }

    public void Show(string targetRetrySceneName, string targetMainMenuSceneName, string targetMainMenuScenePath)
    {
        retrySceneName = string.IsNullOrWhiteSpace(targetRetrySceneName) ? SceneManager.GetActiveScene().name : targetRetrySceneName;
        mainMenuSceneName = string.IsNullOrWhiteSpace(targetMainMenuSceneName) ? "MainMenu" : targetMainMenuSceneName;
        mainMenuScenePath = string.IsNullOrWhiteSpace(targetMainMenuScenePath) ? "Assets/Scenes/MainMenu.unity" : targetMainMenuScenePath;

        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        gameObject.SetActive(true);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;
        }

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }

        fadeRoutine = StartCoroutine(FadeIn());
    }

    public void Retry()
    {
        Time.timeScale = 1f;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        MainMenuController.SkipNextGameplayMenu();
        SceneManager.LoadScene(retrySceneName);
    }

    public void MainMenu()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            SceneManager.LoadScene(mainMenuSceneName);
            return;
        }

#if UNITY_EDITOR
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(mainMenuScenePath) != null)
        {
            EditorSceneManager.LoadSceneInPlayMode(mainMenuScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif

        Debug.LogWarningFormat(this, "Main menu scene '{0}' is not available. Reloading gameplay and showing the runtime menu overlay instead.", mainMenuSceneName);
        SceneManager.LoadScene(retrySceneName);
    }

    public void Quit()
    {
        Time.timeScale = 1f;

#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private IEnumerator FadeIn()
    {
        if (canvasGroup == null)
        {
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeInDuration);
            float curvedT = fadeCurve != null ? fadeCurve.Evaluate(t) : t;
            canvasGroup.alpha = Mathf.Lerp(0f, 1f, curvedT);
            yield return null;
        }

        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
    }

    private void BindButtons()
    {
        if (retryButton != null)
        {
            retryButton.onClick.RemoveListener(Retry);
            retryButton.onClick.AddListener(Retry);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(MainMenu);
            mainMenuButton.onClick.AddListener(MainMenu);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveListener(Quit);
            quitButton.onClick.AddListener(Quit);
        }
    }

    private void UnbindButtons()
    {
        if (retryButton != null)
        {
            retryButton.onClick.RemoveListener(Retry);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(MainMenu);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveListener(Quit);
        }
    }
}
