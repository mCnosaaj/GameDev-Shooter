using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SceneTransitionOverlay : MonoBehaviour
{
    private const string OverlayName = "SceneTransitionOverlay";
    private const int MaxSampleRate = 22050;

    private static SceneTransitionOverlay instance;

    // Core UI
    private CanvasGroup canvasGroup;
    private TextMeshProUGUI statusText;
    private TextMeshProUGUI subtitleText;
    private Image progressFill;

    // Arena atmosphere
    private Image vignetteImage;
    private Image alertFlashImage;
    private Image leftEye;
    private Image rightEye;
    private RectTransform eyeContainer;

    // Arena sparks
    private RectTransform[] sparkRects;
    private Image[] sparkImages;
    private float[] sparkPosY;
    private float[] sparkSpeed;

    // Audio
    private AudioSource droneSource;
    private AudioSource heartbeatSource;
    private AudioSource alertSource;
    private static AudioClip cachedDrone;
    private static AudioClip cachedHeartbeat;
    private static AudioClip cachedThud;

    // State
    private Coroutine fadeRoutine;
    private string holdUntilSceneName;
    private string baseMessage = "PREPARING THE ARENA...";
    private float lifetime;
    private float nextAlertTime;
    private float nextMessageTime;
    private int messageIndex;
    private float glitchCooldown;
    private bool isVisible;

    private static readonly string[] ArenaMessages =
    {
        "CHECKING AMMO RESERVES",
        "LOCKING ARENA GATES",
        "TRACKING MONSTER MOVEMENT",
        "CALIBRATING WEAPON SIGHTS",
        "RAISING FIELD LIGHTS",
        "SYNCING SURVIVAL HUD",
        "SCANNING SPAWN ZONES",
        "LOADING COMBAT AUDIO",
        "READY YOUR LAST STAND",
        "KILL THE MONSTER. SURVIVE.",
    };

    // ─── Public API ───────────────────────────────────────────────

    public static void Show(string message, string holdUntilScene = "")
    {
        SceneTransitionOverlay overlay = GetOrCreate();
        overlay.holdUntilSceneName = holdUntilScene;
        overlay.Activate(message);
    }

    public static void SetMessage(string message)
    {
        if (instance == null) return;
        instance.baseMessage = message;
        if (instance.statusText != null)
            instance.statusText.text = message;
    }

    public static void SetProgress(float progress)
    {
        if (instance != null && instance.progressFill != null)
            instance.progressFill.fillAmount = Mathf.Clamp01(progress);
    }

    public static IEnumerator FadeOutAndDestroy(float duration)
    {
        if (instance == null) yield break;
        yield return instance.FadeOut(duration);
    }

    // ─── Lifecycle ────────────────────────────────────────────────

    private static SceneTransitionOverlay GetOrCreate()
    {
        if (instance != null) return instance;
        GameObject obj = new GameObject(OverlayName, typeof(RectTransform));
        DontDestroyOnLoad(obj);
        instance = obj.AddComponent<SceneTransitionOverlay>();
        instance.BuildUI();
        return instance;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        StopAudio();
    }

    private void Update()
    {
        if (!isVisible) return;
        lifetime += Time.unscaledDeltaTime;
        AnimateVignette();
        AnimateEyes();
        AnimateSparks();
        AnimateText();
        TriggerArenaAlert();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!string.IsNullOrWhiteSpace(holdUntilSceneName) && scene.name == holdUntilSceneName) return;
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeOut(0.2f));
    }

    // ─── Activation ───────────────────────────────────────────────

    private void Activate(string message)
    {
        if (fadeRoutine != null) { StopCoroutine(fadeRoutine); fadeRoutine = null; }

        gameObject.SetActive(true);
        isVisible = true;
        lifetime = 0f;
        nextAlertTime = Random.Range(3.5f, 6.5f);
        nextMessageTime = 2.8f;
        messageIndex = 0;
        glitchCooldown = 0.5f;
        baseMessage = message;

        if (statusText != null) statusText.text = message;
        if (progressFill != null) progressFill.fillAmount = 0f;
        if (subtitleText != null)
        {
            Color c = subtitleText.color;
            c.a = 0f;
            subtitleText.color = c;
            subtitleText.text = "";
        }

        canvasGroup.alpha = 1f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;

        StartAudio();
        ResetSparks();
    }

    // ─── Animation ────────────────────────────────────────────────

    private void AnimateVignette()
    {
        if (vignetteImage == null) return;
        float pulse = (Mathf.Sin(lifetime * 1.3f) + 1f) * 0.5f;
        Color c = vignetteImage.color;
        c.a = Mathf.Lerp(0.48f, 0.82f, pulse);
        vignetteImage.color = c;
    }

    private void AnimateEyes()
    {
        if (leftEye == null || rightEye == null) return;

        float blink = (Mathf.Sin(lifetime * 2.4f) + 1f) * 0.5f;
        float alpha = Mathf.Lerp(0.2f, 1f, blink);
        Color lc = leftEye.color;  lc.a = alpha;  leftEye.color = lc;
        Color rc = rightEye.color; rc.a = alpha; rightEye.color = rc;

        if (eyeContainer != null)
        {
            float sway = Mathf.Sin(lifetime * 0.45f) * 18f;
            float bob  = Mathf.Sin(lifetime * 0.72f) * 10f;
            eyeContainer.anchoredPosition = new Vector2(sway, 148f + bob);
        }
    }

    private void AnimateSparks()
    {
        if (sparkRects == null) return;
        for (int i = 0; i < sparkRects.Length; i++)
        {
            if (sparkRects[i] == null) continue;
            sparkPosY[i] -= sparkSpeed[i] * Time.unscaledDeltaTime;
            Vector2 pos = sparkRects[i].anchoredPosition;
            pos.y = sparkPosY[i];
            sparkRects[i].anchoredPosition = pos;

            if (sparkPosY[i] < -640f) ResetSpark(i);

            Color c = sparkImages[i].color;
            c.a = 0.34f + Mathf.Sin(lifetime * 2.1f + i * 1.9f) * 0.18f;
            sparkImages[i].color = c;
        }
    }

    private void ResetSpark(int i)
    {
        float x = Random.Range(-960f, 960f);
        sparkPosY[i] = Random.Range(530f, 590f);
        sparkSpeed[i] = Random.Range(45f, 135f);
        if (sparkRects[i] != null)
        {
            sparkRects[i].anchoredPosition = new Vector2(x, sparkPosY[i]);
            sparkRects[i].sizeDelta = new Vector2(sparkRects[i].sizeDelta.x, Random.Range(35f, 135f));
        }
    }

    private void ResetSparks()
    {
        if (sparkRects == null) return;
        for (int i = 0; i < sparkRects.Length; i++)
        {
            sparkPosY[i] = Random.Range(-300f, 560f);
            sparkSpeed[i] = Random.Range(45f, 135f);
            if (sparkRects[i] != null)
                sparkRects[i].anchoredPosition = new Vector2(sparkRects[i].anchoredPosition.x, sparkPosY[i]);
        }
    }

    private void AnimateText()
    {
        if (statusText == null) return;

        Color tc = statusText.color;
        tc.a = Mathf.Lerp(0.62f, 1f, (Mathf.Sin(lifetime * 3.8f) + 1f) * 0.5f);
        statusText.color = tc;

        glitchCooldown -= Time.unscaledDeltaTime;
        if (glitchCooldown <= 0f)
        {
            glitchCooldown = Random.Range(0.12f, 0.55f);
            if (Random.value < 0.3f)
                StartCoroutine(GlitchTextBriefly());
        }

        if (lifetime > nextMessageTime && subtitleText != null)
        {
            nextMessageTime = lifetime + Random.Range(3f, 5.5f);
            messageIndex = (messageIndex + 1) % ArenaMessages.Length;
            StartCoroutine(FadeSubtitle(ArenaMessages[messageIndex]));
        }
    }

    private IEnumerator GlitchTextBriefly()
    {
        if (statusText == null || string.IsNullOrEmpty(baseMessage)) yield break;
        char[] chars = baseMessage.ToCharArray();
        int idx = Random.Range(0, chars.Length);
        chars[idx] = (char)Random.Range(33, 127);
        statusText.text = new string(chars);
        yield return new WaitForSecondsRealtime(Random.Range(0.03f, 0.1f));
        if (statusText != null) statusText.text = baseMessage;
    }

    private IEnumerator FadeSubtitle(string text)
    {
        if (subtitleText == null) yield break;

        float elapsed = 0f;
        Color c = subtitleText.color;
        while (elapsed < 0.28f)
        {
            elapsed += Time.unscaledDeltaTime;
            c.a = Mathf.Lerp(c.a, 0f, elapsed / 0.28f);
            subtitleText.color = c;
            yield return null;
        }

        subtitleText.text = text;
        elapsed = 0f;
        while (elapsed < 0.45f)
        {
            elapsed += Time.unscaledDeltaTime;
            c.a = Mathf.Lerp(0f, 0.88f, elapsed / 0.45f);
            subtitleText.color = c;
            yield return null;
        }
        c.a = 0.88f;
        subtitleText.color = c;
    }

    private void TriggerArenaAlert()
    {
        if (lifetime < nextAlertTime) return;
        nextAlertTime = lifetime + Random.Range(5.5f, 11f);
        StartCoroutine(ArenaAlertPulse());
    }

    private IEnumerator ArenaAlertPulse()
    {
        if (alertSource != null && !alertSource.isPlaying)
        {
            alertSource.volume = 0.36f;
            alertSource.Play();
        }

        if (alertFlashImage != null)
        {
            Color c = alertFlashImage.color;
            c.a = 0.42f;
            alertFlashImage.color = c;
            yield return new WaitForSecondsRealtime(0.055f);

            float elapsed = 0f;
            while (elapsed < 0.2f)
            {
                elapsed += Time.unscaledDeltaTime;
                c.a = Mathf.Lerp(0.42f, 0.05f, elapsed / 0.2f);
                alertFlashImage.color = c;
                yield return null;
            }
            c.a = 0.05f;
            alertFlashImage.color = c;
        }
    }

    private IEnumerator FadeOut(float duration)
    {
        isVisible = false;
        StopAudio();

        if (canvasGroup == null) { Destroy(gameObject); yield break; }

        float startAlpha = canvasGroup.alpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t * t * (3f - 2f * t));
            yield return null;
        }

        canvasGroup.alpha = 0f;
        Destroy(gameObject);
    }

    // ─── Audio ────────────────────────────────────────────────────

    private void StartAudio()
    {
        if (droneSource != null)
        {
            if (cachedDrone == null) cachedDrone = BuildDroneClip();
            droneSource.clip = cachedDrone;
            droneSource.volume = 0.36f;
            droneSource.Play();
        }

        if (heartbeatSource != null)
        {
            if (cachedHeartbeat == null) cachedHeartbeat = BuildHeartbeatClip();
            heartbeatSource.clip = cachedHeartbeat;
            heartbeatSource.volume = 0.26f;
            heartbeatSource.Play();
        }
    }

    private void StopAudio()
    {
        if (droneSource != null && droneSource.isPlaying) droneSource.Stop();
        if (heartbeatSource != null && heartbeatSource.isPlaying) heartbeatSource.Stop();
        if (alertSource != null && alertSource.isPlaying) alertSource.Stop();
    }

    private static AudioClip BuildDroneClip()
    {
        int sr = GetSampleRate();
        int count = Mathf.CeilToInt(sr * 9f);
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float pulse = 0.55f + Mathf.Sin(Mathf.PI * 2f * 0.28f * t) * 0.24f;
            float low   = Mathf.Sin(Mathf.PI * 2f * 44f   * t) * 0.50f;
            float det   = Mathf.Sin(Mathf.PI * 2f * 44.7f * t) * 0.32f;
            float grit  = Mathf.Sin(Mathf.PI * 2f * 118f  * t) * 0.06f;
            data[i] = Mathf.Clamp((low + det + grit) * pulse, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("LoadingDrone", count, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildHeartbeatClip()
    {
        int sr = GetSampleRate();
        int count = Mathf.CeilToInt(sr * 2.6f);
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t    = i / (float)sr;
            float tMod = t % 1.3f;
            float beatA = Mathf.Exp(-Mathf.Pow(tMod - 0.06f, 2f) * 380f);
            float beatB = Mathf.Exp(-Mathf.Pow(tMod - 0.24f, 2f) * 480f) * 0.7f;
            float tone  = Mathf.Sin(Mathf.PI * 2f * 68f  * t) * 0.50f
                        + Mathf.Sin(Mathf.PI * 2f * 112f * t) * 0.18f;
            data[i] = Mathf.Clamp((beatA + beatB) * tone * 0.88f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("LoadingHeartbeat", count, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildThudClip()
    {
        int sr = GetSampleRate();
        int count = Mathf.CeilToInt(sr * 0.7f);
        float[] data = new float[count];
        float noise = 0f;
        for (int i = 0; i < count; i++)
        {
            float t     = i / (float)sr;
            noise       = Mathf.Lerp(noise, Random.Range(-1f, 1f), 0.08f);
            float decay = Mathf.Exp(-t * 8.5f);
            float low   = Mathf.Sin(Mathf.PI * 2f * 52f * t) * 0.70f;
            float sub   = Mathf.Sin(Mathf.PI * 2f * 26f * t) * 0.50f;
            data[i] = Mathf.Clamp((low + sub + noise * 0.28f) * decay, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("LoadingThud", count, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static int GetSampleRate()
    {
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : MaxSampleRate;
        return Mathf.Clamp(rate, 11025, MaxSampleRate);
    }

    // ─── UI Construction ──────────────────────────────────────────

    private void BuildUI()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9000;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();
        canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;

        RectTransform root = GetComponent<RectTransform>();
        StretchFull(root);

        // Layer 1 - dark arena background
        Image bg = NewImage("ArenaBG", root, new Color(0.003f, 0.005f, 0.006f, 1f));
        StretchFull(bg.rectTransform);

        // Layer 2 - red arena alert flash
        alertFlashImage = NewImage("ArenaAlertFlash", root, new Color(0.7f, 0.04f, 0f, 0.05f));
        StretchFull(alertFlashImage.rectTransform);

        // Layer 3 - animated arena sparks
        BuildArenaSparks(root, 24);

        // Layer 4 - cinematic letterbox bars
        Image tBar = NewImage("TopBar", root, Color.black);
        tBar.rectTransform.anchorMin = new Vector2(0f, 1f);
        tBar.rectTransform.anchorMax = new Vector2(1f, 1f);
        tBar.rectTransform.pivot     = new Vector2(0.5f, 1f);
        tBar.rectTransform.sizeDelta = new Vector2(0f, 90f);
        tBar.rectTransform.anchoredPosition = Vector2.zero;

        Image bBar = NewImage("BottomBar", root, Color.black);
        bBar.rectTransform.anchorMin = new Vector2(0f, 0f);
        bBar.rectTransform.anchorMax = new Vector2(1f, 0f);
        bBar.rectTransform.pivot     = new Vector2(0.5f, 0f);
        bBar.rectTransform.sizeDelta = new Vector2(0f, 90f);
        bBar.rectTransform.anchoredPosition = Vector2.zero;

        // Layer 5 - red arena vignette
        vignetteImage = NewImage("Vignette", root, new Color(0.32f, 0.015f, 0.006f, 0.58f));
        StretchFull(vignetteImage.rectTransform);

        // Layer 6 - glowing monster eyes
        BuildArenaHeader(root);
        BuildEyes(root);

        // Layer 7 - rotating arena status line
        RectTransform subRect = NewRect("Subtitle", root);
        subRect.anchorMin = new Vector2(0.5f, 0.5f);
        subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot     = new Vector2(0.5f, 0.5f);
        subRect.sizeDelta = new Vector2(1100f, 56f);
        subRect.anchoredPosition = new Vector2(0f, 80f);

        subtitleText = subRect.gameObject.AddComponent<TextMeshProUGUI>();
        subtitleText.text           = "";
        subtitleText.alignment      = TextAlignmentOptions.Center;
        subtitleText.fontSize       = 27f;
        subtitleText.fontStyle      = FontStyles.Italic;
        subtitleText.color          = new Color(0.95f, 0.36f, 0.12f, 0f);
        subtitleText.raycastTarget  = false;

        // Layer 8 - main loading status
        RectTransform txtRect = NewRect("StatusText", root);
        txtRect.anchorMin = new Vector2(0.5f, 0.5f);
        txtRect.anchorMax = new Vector2(0.5f, 0.5f);
        txtRect.pivot     = new Vector2(0.5f, 0.5f);
        txtRect.sizeDelta = new Vector2(900f, 110f);
        txtRect.anchoredPosition = new Vector2(0f, -6f);

        statusText = txtRect.gameObject.AddComponent<TextMeshProUGUI>();
        statusText.text             = "PREPARING THE ARENA...";
        statusText.alignment        = TextAlignmentOptions.Center;
        statusText.fontSize         = 50f;
        statusText.fontStyle        = FontStyles.Bold | FontStyles.UpperCase;
        statusText.characterSpacing = 0f;
        statusText.enableAutoSizing = true;
        statusText.fontSizeMin      = 32f;
        statusText.fontSizeMax      = 54f;
        statusText.color            = new Color(0.9f, 0.84f, 0.76f, 1f);
        statusText.raycastTarget    = false;

        Outline outline = txtRect.gameObject.AddComponent<Outline>();
        outline.effectColor    = new Color(0.72f, 0.04f, 0.02f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        // Layer 9 - combat progress bar with border frame
        RectTransform barBorder = NewRect("BarBorder", root);
        barBorder.anchorMin = new Vector2(0.5f, 0.5f);
        barBorder.anchorMax = new Vector2(0.5f, 0.5f);
        barBorder.pivot     = new Vector2(0.5f, 0.5f);
        barBorder.sizeDelta = new Vector2(646f, 16f);
        barBorder.anchoredPosition = new Vector2(0f, -72f);
        Image borderImg = barBorder.gameObject.AddComponent<Image>();
        borderImg.color        = new Color(0.62f, 0.09f, 0.02f, 0.85f);
        borderImg.raycastTarget = false;

        RectTransform barRoot = NewRect("ProgressBar", root);
        barRoot.anchorMin = new Vector2(0.5f, 0.5f);
        barRoot.anchorMax = new Vector2(0.5f, 0.5f);
        barRoot.pivot     = new Vector2(0.5f, 0.5f);
        barRoot.sizeDelta = new Vector2(640f, 12f);
        barRoot.anchoredPosition = new Vector2(0f, -72f);

        Image barBg = barRoot.gameObject.AddComponent<Image>();
        barBg.color        = new Color(0.035f, 0.045f, 0.045f, 1f);
        barBg.raycastTarget = false;

        RectTransform fillRect = NewRect("Fill", barRoot);
        StretchFull(fillRect);

        progressFill = fillRect.gameObject.AddComponent<Image>();
        progressFill.color       = new Color(0.9f, 0.16f, 0.035f, 1f);
        progressFill.type        = Image.Type.Filled;
        progressFill.fillMethod  = Image.FillMethod.Horizontal;
        progressFill.fillOrigin  = 0;
        progressFill.fillAmount  = 0f;
        progressFill.raycastTarget = false;

        // Audio sources
        droneSource     = AddAudioSource();
        heartbeatSource = AddAudioSource();
        alertSource     = AddAudioSource();

        if (cachedThud == null) cachedThud = BuildThudClip();
        alertSource.clip = cachedThud;
        alertSource.loop = false;
    }

    private void BuildArenaHeader(RectTransform root)
    {
        RectTransform titleRect = NewRect("GameTitle", root);
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(980f, 72f);
        titleRect.anchoredPosition = new Vector2(0f, 254f);

        TextMeshProUGUI gameTitleText = titleRect.gameObject.AddComponent<TextMeshProUGUI>();
        gameTitleText.text = "THE LAST STAND";
        gameTitleText.alignment = TextAlignmentOptions.Center;
        gameTitleText.fontSize = 46f;
        gameTitleText.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        gameTitleText.characterSpacing = 0f;
        gameTitleText.enableAutoSizing = true;
        gameTitleText.fontSizeMin = 30f;
        gameTitleText.fontSizeMax = 50f;
        gameTitleText.color = new Color(0.92f, 0.86f, 0.76f, 1f);
        gameTitleText.raycastTarget = false;

        Outline titleOutline = titleRect.gameObject.AddComponent<Outline>();
        titleOutline.effectColor = new Color(0.45f, 0.02f, 0.01f, 0.9f);
        titleOutline.effectDistance = new Vector2(3f, -3f);

        RectTransform objectiveRect = NewRect("ArenaObjective", root);
        objectiveRect.anchorMin = new Vector2(0.5f, 0.5f);
        objectiveRect.anchorMax = new Vector2(0.5f, 0.5f);
        objectiveRect.pivot = new Vector2(0.5f, 0.5f);
        objectiveRect.sizeDelta = new Vector2(980f, 42f);
        objectiveRect.anchoredPosition = new Vector2(0f, 204f);

        TextMeshProUGUI objectiveText = objectiveRect.gameObject.AddComponent<TextMeshProUGUI>();
        objectiveText.text = "KILL THE MONSTER. SURVIVE THE ARENA.";
        objectiveText.alignment = TextAlignmentOptions.Center;
        objectiveText.fontSize = 22f;
        objectiveText.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        objectiveText.characterSpacing = 0f;
        objectiveText.enableAutoSizing = true;
        objectiveText.fontSizeMin = 16f;
        objectiveText.fontSizeMax = 24f;
        objectiveText.color = new Color(0.94f, 0.32f, 0.1f, 0.92f);
        objectiveText.raycastTarget = false;
    }

    private void BuildArenaSparks(RectTransform root, int count)
    {
        sparkRects  = new RectTransform[count];
        sparkImages = new Image[count];
        sparkPosY   = new float[count];
        sparkSpeed  = new float[count];

        for (int i = 0; i < count; i++)
        {
            RectTransform spark = NewRect("ArenaSpark" + i, root);
            float x = Random.Range(-960f, 960f);
            float y = Random.Range(-300f, 560f);
            float w = Random.Range(2f, 5f);
            float h = Random.Range(32f, 128f);

            spark.anchorMin = new Vector2(0.5f, 0.5f);
            spark.anchorMax = new Vector2(0.5f, 0.5f);
            spark.pivot     = new Vector2(0.5f, 1f);
            spark.sizeDelta = new Vector2(w, h);
            spark.anchoredPosition = new Vector2(x, y);

            Image img = spark.gameObject.AddComponent<Image>();
            img.color        = new Color(0.96f, 0.18f, 0.03f, 0.48f);
            img.raycastTarget = false;

            sparkRects[i]  = spark;
            sparkImages[i] = img;
            sparkPosY[i]   = y;
            sparkSpeed[i]  = Random.Range(45f, 135f);
        }
    }

    private void BuildEyes(RectTransform root)
    {
        eyeContainer = NewRect("Eyes", root);
        eyeContainer.anchorMin = new Vector2(0.5f, 0.5f);
        eyeContainer.anchorMax = new Vector2(0.5f, 0.5f);
        eyeContainer.pivot     = new Vector2(0.5f, 0.5f);
        eyeContainer.sizeDelta = new Vector2(160f, 60f);
        eyeContainer.anchoredPosition = new Vector2(0f, 148f);

        // Eye sockets (red ellipses)
        leftEye = NewImage("LeftEye", eyeContainer, new Color(0.96f, 0.04f, 0.02f, 0.9f));
        SetRect(leftEye.rectTransform, new Vector2(-34f, 0f), new Vector2(22f, 13f));

        rightEye = NewImage("RightEye", eyeContainer, new Color(0.96f, 0.04f, 0.02f, 0.9f));
        SetRect(rightEye.rectTransform, new Vector2(34f, 0f), new Vector2(22f, 13f));

        // Bright inner pupils
        Image lPupil = NewImage("LeftPupil", eyeContainer, new Color(1f, 0.62f, 0.5f, 0.95f));
        SetRect(lPupil.rectTransform, new Vector2(-34f, 0f), new Vector2(7f, 7f));

        Image rPupil = NewImage("RightPupil", eyeContainer, new Color(1f, 0.62f, 0.5f, 0.95f));
        SetRect(rPupil.rectTransform, new Vector2(34f, 0f), new Vector2(7f, 7f));
    }

    // ─── Helpers ──────────────────────────────────────────────────

    private AudioSource AddAudioSource()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend       = 0f;
        src.ignoreListenerPause = true;
        src.playOnAwake        = false;
        return src;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return rect;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        RectTransform rect = NewRect(name, parent);
        Image img = rect.gameObject.AddComponent<Image>();
        img.color        = color;
        img.raycastTarget = false;
        return img;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin  = Vector2.zero;
        rect.anchorMax  = Vector2.one;
        rect.offsetMin  = Vector2.zero;
        rect.offsetMax  = Vector2.zero;
    }

    private static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin        = new Vector2(0.5f, 0.5f);
        rect.anchorMax        = new Vector2(0.5f, 0.5f);
        rect.pivot            = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta        = size;
    }
}
