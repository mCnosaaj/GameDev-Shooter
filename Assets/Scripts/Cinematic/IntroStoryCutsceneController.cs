using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[DisallowMultipleComponent]
[DefaultExecutionOrder(-10000)]
public sealed class IntroStoryCutsceneController : MonoBehaviour
{
    private const string IntroSceneName = "IntroStoryCutscene";
    private const string DefaultGameplaySceneName = "Level_01";
    private const string DefaultGameplayScenePath = "Assets/Scenes/Level_01.unity";

    private static string gameplaySceneName = DefaultGameplaySceneName;
    private static string gameplayScenePath = DefaultGameplayScenePath;

    [Header("Timing")]
    [SerializeField] private float fadeDuration = 1f;
    [SerializeField] private float minimumDurationBeforeSkip = 1.25f;

    [Header("Camera")]
    [SerializeField] private float subtleShakeAmount = 0.045f;
    [SerializeField] private float cameraHeight = 0.75f;

    [Header("Audio")]
    [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float heartbeatVolume = 0.32f;
    [SerializeField, Range(0f, 1f)] private float whisperVolume = 0.22f;
    [SerializeField, Range(0f, 1f)] private float growlVolume = 0.26f;

    private readonly List<Shot> shots = new List<Shot>();
    private readonly List<SubtitleCue> subtitles = new List<SubtitleCue>();
    private readonly List<BehaviourState> disabledBehaviours = new List<BehaviourState>();
    private readonly List<CanvasState> hiddenCanvases = new List<CanvasState>();
    private readonly List<CameraState> gameplayCameras = new List<CameraState>();
    private readonly List<AudioSourceState> pausedAudioSources = new List<AudioSourceState>();
    private readonly List<GameObject> runtimeObjects = new List<GameObject>();

    private PlayableDirector director;
    private TimelineAsset timeline;
    private Camera cinematicCamera;
    private AudioListener cinematicListener;
    private Canvas overlayCanvas;
    private Image fadeImage;
    private RectTransform topBar;
    private RectTransform bottomBar;
    private Text subtitleText;
    private AudioSource ambienceSource;
    private AudioSource heartbeatSource;
    private AudioSource whisperSource;
    private AudioSource growlSource;
    private Transform playerTransform;
    private Rigidbody playerRigidbody;
    private GameObject liveCinemachineCamera;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private bool isPlaying;
    private bool skipRequested;
    private bool isLoadingGameplay;
    private float introStartTime;
    private float sequenceDuration;

    public static void SetGameplayTarget(string sceneName, string scenePath)
    {
        gameplaySceneName = string.IsNullOrWhiteSpace(sceneName) ? DefaultGameplaySceneName : sceneName;
        gameplayScenePath = string.IsNullOrWhiteSpace(scenePath) ? DefaultGameplayScenePath : scenePath;
    }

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
        if (scene.name != IntroSceneName || FindFirstObjectByType<IntroStoryCutsceneController>() != null)
        {
            return;
        }

        GameObject controller = new GameObject("IntroStoryCutsceneController");
        controller.AddComponent<IntroStoryCutsceneController>();
    }

    private void Awake()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    private void Start()
    {
        StartCoroutine(PlayIntroRoutine());
    }

    private void Update()
    {
        if (!isPlaying || Time.unscaledTime - introStartTime < minimumDurationBeforeSkip)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
        {
            skipRequested = true;
            Debug.Log("Intro story cutscene skipped by player.", this);
        }
    }

    private IEnumerator PlayIntroRoutine()
    {
        RebindSceneReferences();

        if (playerTransform == null)
        {
            Debug.LogWarning("Intro story cutscene could not find the Player object. Loading gameplay scene directly.", this);
            LoadGameplayScene();
            yield break;
        }

        isPlaying = true;
        introStartTime = Time.unscaledTime;
        BuildOverlay();
        BuildCinematicCamera();
        BuildShotList();
        BuildTimeline();
        BuildAtmosphere();
        CreateCinemachineRig();
        PrepareSceneForCutscene();

        if (director != null)
        {
            director.time = 0d;
            director.Play();
        }

        StartAudio();
        SetBarsVisible(true);
        UpdateCutsceneCamera(0f);
        yield return FadeTo(0f, fadeDuration);

        float elapsed = 0f;
        while (elapsed < sequenceDuration && !skipRequested)
        {
            elapsed += Time.unscaledDeltaTime;
            UpdateCutsceneCamera(elapsed);
            UpdateAtmosphere(elapsed);
            UpdateSubtitle(elapsed);
            yield return null;
        }

        yield return FadeTo(1f, fadeDuration);
        StopAudio();
        if (director != null)
        {
            director.Stop();
        }

        RestoreSceneAfterCutscene();
        isPlaying = false;
        LoadGameplayScene();
    }

    private void RebindSceneReferences()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        playerTransform = player != null ? player.transform : null;
        playerRigidbody = player != null ? player.GetComponent<Rigidbody>() : null;
    }

    private void PrepareSceneForCutscene()
    {
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        CacheAndDisableGameplayBehaviours();
        CacheAndPauseExistingAudio();
        CacheAndHideGameplayCanvases();
        SwitchToCinematicCamera(true);
    }

    private void RestoreSceneAfterCutscene()
    {
        RestoreGameplayCanvases();
        RestorePausedAudio();
        RestoreGameplayBehaviours();
        SwitchToCinematicCamera(false);
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void BuildTimeline()
    {
        director = GetComponent<PlayableDirector>();
        if (director == null)
        {
            director = gameObject.AddComponent<PlayableDirector>();
        }

        // Runtime Timeline keeps this beginner-friendly: the scene contains the
        // real room, while this script creates the cinematic track at play time.
        timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        timeline.name = "Runtime_IntroStory_Timeline";

        GameObject activeWindow = CreateRuntimeObject("TimelineActiveWindow");
        ActivationTrack activeTrack = timeline.CreateTrack<ActivationTrack>(null, "Intro Story Active Window");
        TimelineClip activeClip = activeTrack.CreateDefaultClip();
        activeClip.start = 0d;
        activeClip.duration = Math.Max(1d, sequenceDuration);

        director.playableAsset = timeline;
        director.timeUpdateMode = DirectorUpdateMode.GameTime;
        director.extrapolationMode = DirectorWrapMode.None;
        director.SetGenericBinding(activeTrack, activeWindow);
    }

    private void BuildCinematicCamera()
    {
        GameObject cameraObject = CreateRuntimeObject("IntroStory_CinematicCamera");
        cinematicCamera = cameraObject.AddComponent<Camera>();
        cinematicCamera.enabled = false;
        cinematicCamera.fieldOfView = 48f;
        cinematicCamera.nearClipPlane = 0.03f;
        cinematicCamera.farClipPlane = 220f;
        cinematicCamera.depth = 200f;
        cinematicCamera.depthTextureMode |= DepthTextureMode.Depth;
        SetMember(cinematicCamera, "usePhysicalProperties", true);
        SetMember(cinematicCamera, "focalLength", 58f);
        SetMember(cinematicCamera, "aperture", 2.2f);
        SetMember(cinematicCamera, "focusDistance", 3.6f);

        Camera referenceCamera = Camera.main;
        if (referenceCamera != null)
        {
            cinematicCamera.cullingMask = referenceCamera.cullingMask;
            cinematicCamera.clearFlags = referenceCamera.clearFlags;
            cinematicCamera.backgroundColor = referenceCamera.backgroundColor;
        }

        cinematicListener = cameraObject.AddComponent<AudioListener>();
        cinematicListener.enabled = false;
        cameraObject.SetActive(false);
    }

    private void BuildOverlay()
    {
        GameObject canvasObject = CreateRuntimeObject("IntroStory_CinematicOverlay");
        overlayCanvas = canvasObject.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 5000;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();
        RectTransform root = canvasObject.GetComponent<RectTransform>();

        fadeImage = CreateOverlayImage("Fade", root, new Color(0f, 0f, 0.02f, 1f));
        Stretch(fadeImage.rectTransform);

        Image vignette = CreateOverlayImage("BlueBlackVignette", root, new Color(0.01f, 0.01f, 0.05f, 0.16f));
        Stretch(vignette.rectTransform);

        topBar = CreateOverlayImage("TopBlackBar", root, Color.black).rectTransform;
        bottomBar = CreateOverlayImage("BottomBlackBar", root, Color.black).rectTransform;
        Anchor(topBar, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 118f), new Vector2(0.5f, 1f));
        Anchor(bottomBar, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 118f), new Vector2(0.5f, 0f));

        subtitleText = CreateOverlayText("Subtitle", root, "", 30, new Color(0.86f, 0.8f, 0.74f, 0f));
        Anchor(subtitleText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(1120f, 76f), new Vector2(0.5f, 0f));
        AddTextShadow(subtitleText);

        fadeImage.transform.SetAsLastSibling();
    }

    private void BuildShotList()
    {
        shots.Clear();
        subtitles.Clear();

        Vector3 player = playerTransform.position;
        Vector3 playerForward = playerTransform.forward.sqrMagnitude > 0.01f ? playerTransform.forward : Vector3.forward;
        Vector3 playerFocus = player + Vector3.up * 0.72f;
        Vector3 floorFocus = player + playerForward * 4.5f;
        floorFocus.y = Mathf.Max(0.04f, player.y + 0.04f);

        Vector3 furniture = FindLargeFurniturePoint(player + new Vector3(0f, 1.6f, 8f));
        Vector3 toy = FindToyPoint(player + new Vector3(-3f, 0.45f, 3f));
        Vector3 enemy = FindEnemyOrSpawnPoint(player + playerForward * 9f + Vector3.up * 0.8f);
        Vector3 eyes = enemy + Vector3.up * 0.62f;

        CreateMonsterEyes(eyes);
        CreateShadowEnemy(enemy + new Vector3(0.55f, -0.2f, 0.2f), 1f);
        CreateShadowEnemy(enemy + new Vector3(-0.75f, -0.22f, 0.8f), 0.82f);

        AddShot("Fade In: Giant Room",
            player + new Vector3(-6.2f, cameraHeight, -7.2f),
            player + new Vector3(3.6f, cameraHeight * 0.82f, -4.7f),
            floorFocus + new Vector3(-2.5f, 0f, 0f),
            floorFocus + new Vector3(2f, 0.05f, 1.2f),
            4.2f, 52f);

        AddShot("Furniture Scale",
            furniture + new Vector3(-5.5f, 2.2f, -6.4f),
            furniture + new Vector3(-2.3f, 1.18f, -2.8f),
            furniture,
            furniture + Vector3.up * 0.6f,
            4.2f, 46f);

        AddShot("Abandoned Toys",
            toy + new Vector3(3f, 0.72f, -2.7f),
            toy + new Vector3(-1.6f, 0.48f, 1.7f),
            toy,
            toy + Vector3.up * 0.25f,
            3.6f, 42f);

        AddShot("Monster Eyes",
            eyes + new Vector3(-3.7f, 1.12f, -4.9f),
            eyes + new Vector3(-1.25f, 0.78f, -2.05f),
            eyes,
            eyes,
            4.1f, 36f);

        AddShot("Enemies Lurking",
            enemy + new Vector3(4.4f, 1.1f, -5.6f),
            enemy + new Vector3(1.75f, 0.84f, -2.3f),
            enemy + Vector3.up * 0.25f,
            enemy + Vector3.up * 0.48f,
            4.2f, 44f);

        AddShot("Reveal Player",
            playerFocus + new Vector3(-5.3f, 1.0f, -5.8f),
            playerFocus + new Vector3(-1.35f, 0.72f, -1.6f),
            playerFocus,
            playerFocus + Vector3.up * 0.08f,
            4.7f, 43f);

        AddShot("Ready To Survive",
            playerFocus + new Vector3(1.7f, 0.66f, -2.35f),
            playerFocus + new Vector3(0.15f, 0.62f, -1.1f),
            playerFocus,
            playerFocus,
            3.4f, 39f);

        sequenceDuration = 0f;
        foreach (Shot shot in shots)
        {
            sequenceDuration = Mathf.Max(sequenceDuration, shot.startTime + shot.duration);
        }

        subtitles.Add(new SubtitleCue(1.1f, 4.9f, "The room was never empty."));
        subtitles.Add(new SubtitleCue(5.2f, 8.9f, "Every shadow became too large."));
        subtitles.Add(new SubtitleCue(9.3f, 12.9f, "The toys stopped pretending."));
        subtitles.Add(new SubtitleCue(13.4f, 17.5f, "Something is watching from the dark."));
        subtitles.Add(new SubtitleCue(18.2f, 22.8f, "You are small. You are trapped."));
        subtitles.Add(new SubtitleCue(23.4f, 28.0f, "Find a weapon. Survive."));

        Debug.Log($"Intro Story Cutscene built {shots.Count} camera shots in the copied toy-room environment.", this);
    }

    private void AddShot(string name, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float duration, float fov)
    {
        float start = shots.Count == 0 ? 0f : shots[shots.Count - 1].startTime + shots[shots.Count - 1].duration;
        shots.Add(new Shot(name, start, Mathf.Max(0.1f, duration), from, to, lookFrom, lookTo, fov));
    }

    private void BuildAtmosphere()
    {
        CreateDustAndFog();
        CreateMoonlight();
        TryCreateDepthOfFieldVolume();

        ambienceSource = gameObject.AddComponent<AudioSource>();
        ambienceSource.clip = CreateDroneClip("IntroStory_Ambience", 7.5f, 46f, 0.6f);
        ambienceSource.loop = true;
        ambienceSource.playOnAwake = false;
        ambienceSource.spatialBlend = 0f;
        ambienceSource.ignoreListenerPause = true;

        heartbeatSource = gameObject.AddComponent<AudioSource>();
        heartbeatSource.clip = CreateHeartbeatClip("IntroStory_Heartbeat", 2.4f);
        heartbeatSource.loop = true;
        heartbeatSource.playOnAwake = false;
        heartbeatSource.spatialBlend = 0f;
        heartbeatSource.ignoreListenerPause = true;

        whisperSource = gameObject.AddComponent<AudioSource>();
        whisperSource.clip = CreateWhisperClip("IntroStory_Whispers", 5.2f);
        whisperSource.loop = true;
        whisperSource.playOnAwake = false;
        whisperSource.spatialBlend = 0f;
        whisperSource.ignoreListenerPause = true;

        growlSource = gameObject.AddComponent<AudioSource>();
        growlSource.clip = CreateGrowlClip("IntroStory_MonsterGrowl", 6.8f);
        growlSource.loop = true;
        growlSource.playOnAwake = false;
        growlSource.spatialBlend = 0f;
        growlSource.ignoreListenerPause = true;
    }

    private void CreateCinemachineRig()
    {
        Type brainType = FindType("Unity.Cinemachine.CinemachineBrain", "Cinemachine.CinemachineBrain");
        Type cameraType = FindType("Unity.Cinemachine.CinemachineCamera", "Cinemachine.CinemachineVirtualCamera");

        if (brainType == null || cameraType == null || cinematicCamera == null)
        {
            Debug.LogWarning("Cinemachine is not resolved yet. The intro still plays with the scripted cinematic camera until Unity finishes importing the package.", this);
            return;
        }

        if (cinematicCamera.GetComponent(brainType) == null)
        {
            cinematicCamera.gameObject.AddComponent(brainType);
        }

        liveCinemachineCamera = CreateCinemachineCamera("CM_Live_IntroStory", cameraType, 100);
        foreach (Shot shot in shots)
        {
            GameObject marker = CreateCinemachineCamera("CM_" + shot.name.Replace(" ", "_").Replace(":", string.Empty), cameraType, 0);
            marker.transform.SetPositionAndRotation(shot.from, LookAtRotation(shot.from, shot.lookFrom));
            Behaviour markerBehaviour = marker.GetComponent(cameraType) as Behaviour;
            if (markerBehaviour != null)
            {
                markerBehaviour.enabled = false;
            }
        }

        Debug.Log("Intro Story Cutscene created reusable Cinemachine cameras.", this);
    }

    private GameObject CreateCinemachineCamera(string objectName, Type cameraType, int priority)
    {
        GameObject obj = CreateRuntimeObject(objectName);
        Component cameraComponent = obj.AddComponent(cameraType);
        SetCinemachinePriority(cameraComponent, priority);
        return obj;
    }

    private void UpdateCutsceneCamera(float elapsed)
    {
        if (shots.Count == 0 || cinematicCamera == null)
        {
            return;
        }

        Shot shot = shots[shots.Count - 1];
        for (int i = 0; i < shots.Count; i++)
        {
            float end = shots[i].startTime + shots[i].duration;
            if (elapsed >= shots[i].startTime && elapsed <= end)
            {
                shot = shots[i];
                break;
            }
        }

        float localTime = Mathf.Clamp01((elapsed - shot.startTime) / shot.duration);
        float t = localTime * localTime * (3f - 2f * localTime);
        Vector3 position = Vector3.Lerp(shot.from, shot.to, t);
        Vector3 focus = Vector3.Lerp(shot.lookFrom, shot.lookTo, t);

        float shakeStrength = subtleShakeAmount * Mathf.InverseLerp(0f, 8f, elapsed);
        float shakeX = Mathf.Sin(Time.unscaledTime * 18.7f) * Mathf.Sin(Time.unscaledTime * 6.1f) * shakeStrength;
        float shakeY = Mathf.PerlinNoise(Time.unscaledTime * 12.5f, 0.71f) * shakeStrength * 0.7f;

        Quaternion rotation = LookAtRotation(position, focus);
        position += rotation * new Vector3(shakeX, shakeY, 0f);

        cinematicCamera.fieldOfView = Mathf.Lerp(cinematicCamera.fieldOfView, shot.fov, Time.unscaledDeltaTime * 3.4f);
        cinematicCamera.transform.SetPositionAndRotation(position, rotation);

        if (liveCinemachineCamera != null)
        {
            liveCinemachineCamera.transform.SetPositionAndRotation(position, rotation);
        }
    }

    private void UpdateAtmosphere(float elapsed)
    {
        foreach (Light light in GetComponentsInChildren<Light>(true))
        {
            if (light == null)
            {
                continue;
            }

            if (light.name.Contains("MonsterEye"))
            {
                float pulse = 0.5f + Mathf.Sin(elapsed * 2.8f) * 0.5f;
                light.intensity = Mathf.Lerp(0.85f, 2.4f, pulse);
            }
            else if (light.name.Contains("Moonlight"))
            {
                float flicker = Mathf.PerlinNoise(elapsed * 3.8f, 0.43f);
                light.intensity = Mathf.Lerp(0.72f, 1.22f, flicker);
            }
        }
    }

    private void UpdateSubtitle(float elapsed)
    {
        if (subtitleText == null)
        {
            return;
        }

        SubtitleCue activeCue = default;
        bool hasCue = false;
        foreach (SubtitleCue cue in subtitles)
        {
            if (elapsed >= cue.start && elapsed <= cue.end)
            {
                activeCue = cue;
                hasCue = true;
                break;
            }
        }

        if (!hasCue)
        {
            Color hidden = subtitleText.color;
            hidden.a = Mathf.Lerp(hidden.a, 0f, Time.unscaledDeltaTime * 8f);
            subtitleText.color = hidden;
            return;
        }

        subtitleText.text = activeCue.text;
        float inAlpha = Mathf.InverseLerp(activeCue.start, activeCue.start + 0.45f, elapsed);
        float outAlpha = 1f - Mathf.InverseLerp(activeCue.end - 0.45f, activeCue.end, elapsed);
        Color color = subtitleText.color;
        color.a = Mathf.Clamp01(Mathf.Min(inAlpha, outAlpha));
        subtitleText.color = color;
    }

    private void CacheAndDisableGameplayBehaviours()
    {
        disabledBehaviours.Clear();
        GameObject player = playerTransform != null ? playerTransform.gameObject : null;

        DisableBehaviour(player != null ? player.GetComponent<InputHandler>() : null);
        DisableBehaviour(player != null ? player.GetComponent<PlayerMovement>() : null);
        DisableBehaviour(player != null ? player.GetComponent<FirstPersonController>() : null);
        DisableBehaviour(player != null ? player.GetComponent<PlayerInventory>() : null);
        DisableBehaviour(player != null ? player.GetComponent<AbilitySystem>() : null);
        DisableBehaviour(player != null ? player.GetComponent<PlayerFootstepAudio>() : null);
        DisableBehaviour(player != null ? player.GetComponent<PlayerProgression>() : null);
        DisableBehaviour(player != null ? player.GetComponentInChildren<PlayerShooting>(true) : null);
        DisableBehaviour(player != null ? player.GetComponentInChildren<GrenadeThrower>(true) : null);
        DisableBehaviour(player != null ? player.GetComponentInChildren<KnifeSwing>(true) : null);
        DisableBehaviour(FindFirstObjectByType<UIMaster>(FindObjectsInactive.Include));
        DisableBehaviour(FindFirstObjectByType<Pause>(FindObjectsInactive.Include));
        DisableBehaviour(FindFirstObjectByType<GameOverManager>(FindObjectsInactive.Include));
        DisableBehaviour(FindFirstObjectByType<EnemyManager>(FindObjectsInactive.Include));
        DisableBehaviour(FindFirstObjectByType<PowerUpManager>(FindObjectsInactive.Include));
        DisableBehaviour(FindFirstObjectByType<WeaponUpgradeManager>(FindObjectsInactive.Include));
        DisableBehaviour(FindFirstObjectByType<CombatAudioDirector>(FindObjectsInactive.Include));

        foreach (WeaponSpawner weaponSpawner in FindObjectsByType<WeaponSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            DisableBehaviour(weaponSpawner);
        }

        foreach (EnemyMovement enemyMovement in FindObjectsByType<EnemyMovement>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            DisableBehaviour(enemyMovement);
        }

        foreach (EnemyAttack enemyAttack in FindObjectsByType<EnemyAttack>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            DisableBehaviour(enemyAttack);
        }

        if (playerRigidbody != null)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
        }
    }

    private void CacheAndPauseExistingAudio()
    {
        pausedAudioSources.Clear();
        foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (source == null || source == ambienceSource || source == heartbeatSource || source == whisperSource || source == growlSource)
            {
                continue;
            }

            pausedAudioSources.Add(new AudioSourceState(source, source.isPlaying, source.volume));
            if (source.isPlaying)
            {
                source.Pause();
            }
        }
    }

    private void RestorePausedAudio()
    {
        foreach (AudioSourceState state in pausedAudioSources)
        {
            if (state.source == null)
            {
                continue;
            }

            state.source.volume = state.volume;
            if (state.wasPlaying && !state.source.isPlaying)
            {
                state.source.UnPause();
            }
        }

        pausedAudioSources.Clear();
    }

    private void DisableBehaviour(MonoBehaviour behaviour)
    {
        if (behaviour == null || behaviour == this)
        {
            return;
        }

        disabledBehaviours.Add(new BehaviourState(behaviour, behaviour.enabled));
        behaviour.enabled = false;
    }

    private void RestoreGameplayBehaviours()
    {
        for (int i = disabledBehaviours.Count - 1; i >= 0; i--)
        {
            BehaviourState state = disabledBehaviours[i];
            if (state.behaviour != null)
            {
                state.behaviour.enabled = state.wasEnabled;
            }
        }

        disabledBehaviours.Clear();
    }

    private void CacheAndHideGameplayCanvases()
    {
        hiddenCanvases.Clear();
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (canvas == null || canvas == overlayCanvas)
            {
                continue;
            }

            hiddenCanvases.Add(new CanvasState(canvas, canvas.enabled));
            canvas.enabled = false;
        }
    }

    private void RestoreGameplayCanvases()
    {
        foreach (CanvasState state in hiddenCanvases)
        {
            if (state.canvas != null)
            {
                state.canvas.enabled = state.wasEnabled;
            }
        }

        hiddenCanvases.Clear();
    }

    private void SwitchToCinematicCamera(bool active)
    {
        if (cinematicCamera == null)
        {
            return;
        }

        if (active)
        {
            gameplayCameras.Clear();
            foreach (Camera camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (camera == null || camera == cinematicCamera)
                {
                    continue;
                }

                AudioListener listener = camera.GetComponent<AudioListener>();
                gameplayCameras.Add(new CameraState(camera, camera.enabled, camera.gameObject.activeSelf, listener, listener != null && listener.enabled));
                camera.enabled = false;
                if (listener != null)
                {
                    listener.enabled = false;
                }
            }

            cinematicCamera.gameObject.SetActive(true);
            cinematicCamera.enabled = true;
            if (cinematicListener != null)
            {
                cinematicListener.enabled = true;
            }

            return;
        }

        if (cinematicListener != null)
        {
            cinematicListener.enabled = false;
        }

        cinematicCamera.enabled = false;
        cinematicCamera.gameObject.SetActive(false);

        foreach (CameraState state in gameplayCameras)
        {
            if (state.camera != null)
            {
                state.camera.gameObject.SetActive(state.wasActive);
                state.camera.enabled = state.wasEnabled;
            }

            if (state.listener != null)
            {
                state.listener.enabled = state.listenerWasEnabled;
            }
        }

        gameplayCameras.Clear();
    }

    private IEnumerator FadeTo(float targetAlpha, float duration)
    {
        if (fadeImage == null)
        {
            yield break;
        }

        float start = fadeImage.color.a;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            Color color = fadeImage.color;
            color.a = Mathf.Lerp(start, targetAlpha, t * t * (3f - 2f * t));
            fadeImage.color = color;
            yield return null;
        }

        Color finalColor = fadeImage.color;
        finalColor.a = targetAlpha;
        fadeImage.color = finalColor;
    }

    private void SetBarsVisible(bool visible)
    {
        if (topBar != null) topBar.gameObject.SetActive(visible);
        if (bottomBar != null) bottomBar.gameObject.SetActive(visible);
    }

    private void StartAudio()
    {
        if (ambienceSource != null)
        {
            ambienceSource.volume = ambienceVolume;
            ambienceSource.Play();
        }

        if (heartbeatSource != null)
        {
            heartbeatSource.volume = heartbeatVolume;
            heartbeatSource.Play();
        }

        if (whisperSource != null)
        {
            whisperSource.volume = whisperVolume;
            whisperSource.Play();
        }

        if (growlSource != null)
        {
            growlSource.volume = growlVolume;
            growlSource.Play();
        }
    }

    private void StopAudio()
    {
        if (ambienceSource != null) ambienceSource.Stop();
        if (heartbeatSource != null) heartbeatSource.Stop();
        if (whisperSource != null) whisperSource.Stop();
        if (growlSource != null) growlSource.Stop();
    }

    private void LoadGameplayScene()
    {
        if (isLoadingGameplay)
        {
            return;
        }

        isLoadingGameplay = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        MainMenuController.SkipNextGameplayMenu();

        if (Application.CanStreamedLevelBeLoaded(gameplaySceneName))
        {
            SceneManager.LoadScene(gameplaySceneName);
            return;
        }

#if UNITY_EDITOR
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(gameplayScenePath) != null)
        {
            EditorSceneManager.LoadSceneInPlayMode(gameplayScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif

        Debug.LogErrorFormat(this, "Intro story could not load gameplay scene '{0}' from '{1}'.", gameplaySceneName, gameplayScenePath);
    }

    private void CreateDustAndFog()
    {
        GameObject dustObject = CreateRuntimeObject("IntroStory_FogAndDust");
        dustObject.transform.position = playerTransform.position + Vector3.up * 0.8f;
        ParticleSystem particles = dustObject.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = particles.main;
        main.duration = 9f;
        main.loop = true;
        main.startLifetime = 7f;
        main.startSpeed = 0.2f;
        main.startSize = 0.055f;
        main.startColor = new Color(0.3f, 0.36f, 0.78f, 0.24f);
        main.maxParticles = 340;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 42f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(18f, 2.6f, 18f);

        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.01f, 0.09f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        particles.Play();
    }

    private void CreateMoonlight()
    {
        GameObject lightObject = CreateRuntimeObject("IntroStory_BluePurpleMoonlight");
        lightObject.transform.position = playerTransform.position + new Vector3(-5.2f, 5.2f, -6.3f);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 18f;
        light.intensity = 1.05f;
        light.color = new Color(0.26f, 0.31f, 0.86f, 1f);
        light.shadows = LightShadows.Soft;
    }

    private void CreateMonsterEyes(Vector3 position)
    {
        GameObject root = CreateRuntimeObject("IntroStory_GlowingMonsterEyes");
        root.transform.position = position;

        Material eyeMaterial = CreateEmissiveMaterial(new Color(0.9f, 0.02f, 0.01f, 1f), new Color(2.1f, 0.02f, 0.01f, 1f));
        CreateEye(root.transform, new Vector3(-0.13f, 0f, 0f), eyeMaterial);
        CreateEye(root.transform, new Vector3(0.13f, 0f, 0f), eyeMaterial);

        Light redLight = root.AddComponent<Light>();
        redLight.name = "MonsterEyeRedAccent";
        redLight.type = LightType.Point;
        redLight.range = 3f;
        redLight.intensity = 1.6f;
        redLight.color = new Color(1f, 0.02f, 0.01f, 1f);
        redLight.shadows = LightShadows.Soft;
    }

    private void CreateEye(Transform parent, Vector3 localPosition, Material material)
    {
        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eye.name = "MonsterEyeGlow";
        eye.transform.SetParent(parent, false);
        eye.transform.localPosition = localPosition;
        eye.transform.localScale = Vector3.one * 0.085f;

        Collider collider = eye.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
        }

        Renderer renderer = eye.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
        }

        runtimeObjects.Add(eye);
    }

    private void CreateShadowEnemy(Vector3 position, float scale)
    {
        GameObject root = CreateRuntimeObject("IntroStory_ShadowEnemy");
        root.transform.position = position;

        Material shadow = CreateEmissiveMaterial(new Color(0.01f, 0.006f, 0.012f, 0.82f), new Color(0.04f, 0f, 0f, 1f));

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "ShadowBody";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.42f * scale, 0f);
        body.transform.localScale = new Vector3(0.36f, 0.62f, 0.36f) * scale;
        Collider bodyCollider = body.GetComponent<Collider>();
        if (bodyCollider != null) bodyCollider.enabled = false;
        Renderer bodyRenderer = body.GetComponent<Renderer>();
        if (bodyRenderer != null) bodyRenderer.sharedMaterial = shadow;
        runtimeObjects.Add(body);

        CreateMonsterEyes(position + Vector3.up * (0.95f * scale));
    }

    private void TryCreateDepthOfFieldVolume()
    {
        Type volumeType = FindType("UnityEngine.Rendering.Volume");
        Type profileType = FindType("UnityEngine.Rendering.VolumeProfile");
        if (volumeType == null || profileType == null)
        {
            return;
        }

        GameObject volumeObject = CreateRuntimeObject("IntroStory_DepthOfFieldVolume");
        Component volume = volumeObject.AddComponent(volumeType);
        SetMember(volume, "isGlobal", true);
        SetMember(volume, "priority", 80f);

        ScriptableObject profile = ScriptableObject.CreateInstance(profileType);
        SetMember(volume, "sharedProfile", profile);

        Type depthOfFieldType = FindType("UnityEngine.Rendering.Universal.DepthOfField", "UnityEngine.Rendering.HighDefinition.DepthOfField");
        if (depthOfFieldType == null)
        {
            Debug.Log("Intro Story Cutscene created a post-processing volume. Depth of field override will activate if the current render pipeline supports it.", this);
            return;
        }

        MethodInfo addMethod = profileType.GetMethod("Add", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(Type), typeof(bool) }, null);
        object depthOfField = addMethod != null ? addMethod.Invoke(profile, new object[] { depthOfFieldType, true }) : null;
        if (depthOfField == null)
        {
            return;
        }

        SetMember(depthOfField, "active", true);
        Type dofModeType = FindType("UnityEngine.Rendering.Universal.DepthOfFieldMode");
        if (dofModeType != null)
        {
            object mode = Enum.IsDefined(dofModeType, "Bokeh")
                ? Enum.Parse(dofModeType, "Bokeh")
                : Enum.Parse(dofModeType, "Gaussian");
            SetVolumeParameter(depthOfField, "mode", mode);
        }

        SetVolumeParameter(depthOfField, "focusDistance", 3.6f);
        SetVolumeParameter(depthOfField, "aperture", 2.4f);
        SetVolumeParameter(depthOfField, "focalLength", 62f);
        SetVolumeParameter(depthOfField, "intensity", 0.38f);
    }

    private Vector3 FindLargeFurniturePoint(Vector3 fallback)
    {
        Renderer best = null;
        float bestScore = 0f;
        foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (ShouldIgnoreSceneRenderer(renderer))
            {
                continue;
            }

            Bounds bounds = renderer.bounds;
            if (bounds.size.y < 0.8f || bounds.size.x * bounds.size.z < 0.45f)
            {
                continue;
            }

            float score = bounds.size.y * bounds.size.magnitude;
            if (score > bestScore)
            {
                bestScore = score;
                best = renderer;
            }
        }

        return best != null ? best.bounds.center : fallback;
    }

    private Vector3 FindToyPoint(Vector3 fallback)
    {
        Renderer best = null;
        float bestScore = float.MaxValue;
        foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (ShouldIgnoreSceneRenderer(renderer))
            {
                continue;
            }

            string lowerName = renderer.name.ToLowerInvariant();
            bool toyLike = lowerName.Contains("toy") || lowerName.Contains("car") || lowerName.Contains("house") || lowerName.Contains("ball") || lowerName.Contains("spring") || lowerName.Contains("block");
            float distance = Vector3.Distance(renderer.bounds.center, playerTransform.position);
            float size = renderer.bounds.size.magnitude;
            if (!toyLike && (size > 3.8f || distance > 18f))
            {
                continue;
            }

            float score = distance + size * 0.4f - (toyLike ? 8f : 0f);
            if (score < bestScore)
            {
                bestScore = score;
                best = renderer;
            }
        }

        return best != null ? best.bounds.center : fallback;
    }

    private Vector3 FindEnemyOrSpawnPoint(Vector3 fallback)
    {
        EnemyHealth nearestEnemy = null;
        float nearestDistance = float.MaxValue;
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (enemy == null)
            {
                continue;
            }

            float distance = Vector3.Distance(enemy.transform.position, playerTransform.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestEnemy = enemy;
            }
        }

        if (nearestEnemy != null)
        {
            return nearestEnemy.transform.position + Vector3.up * 0.5f;
        }

        foreach (Transform transformInScene in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string lowerName = transformInScene.name.ToLowerInvariant();
            if (lowerName.Contains("zom") || lowerName.Contains("enemy") || lowerName.Contains("spawn"))
            {
                return transformInScene.position + Vector3.up * 0.75f;
            }
        }

        return fallback;
    }

    private bool ShouldIgnoreSceneRenderer(Renderer renderer)
    {
        if (renderer == null)
        {
            return true;
        }

        Transform root = renderer.transform.root;
        if (playerTransform != null && root == playerTransform.root)
        {
            return true;
        }

        string lowerName = renderer.name.ToLowerInvariant();
        return renderer.GetComponentInParent<Canvas>() != null
            || renderer.GetComponentInParent<WeaponPickup>() != null
            || renderer.GetComponentInParent<EnemyHealth>() != null
            || lowerName.Contains("floor")
            || lowerName.Contains("hud")
            || lowerName.Contains("ui");
    }

    private GameObject CreateRuntimeObject(string objectName)
    {
        GameObject obj = new GameObject(objectName);
        obj.transform.SetParent(transform, false);
        runtimeObjects.Add(obj);
        return obj;
    }

    private Image CreateOverlayImage(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        Image image = obj.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text CreateOverlayText(string name, Transform parent, string text, int fontSize, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        Text label = obj.AddComponent<Text>();
        label.text = text;
        label.font = GetUiFont();
        label.fontSize = fontSize;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.raycastTarget = false;
        return label;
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

    private static void AddTextShadow(Text text)
    {
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        shadow.effectDistance = new Vector2(2f, -2f);
    }

    private static Quaternion LookAtRotation(Vector3 position, Vector3 focus)
    {
        Vector3 direction = focus - position;
        if (direction.sqrMagnitude < 0.001f)
        {
            direction = Vector3.forward;
        }

        return Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    private static Material CreateEmissiveMaterial(Color color, Color emission)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null)
        {
            shader = Shader.Find("Universal Render Pipeline/Lit");
        }

        Material material = shader != null ? new Material(shader) : new Material(Shader.Find("Sprites/Default"));
        material.color = color;
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        return material;
    }

    private static AudioClip CreateDroneClip(string clipName, float length, float baseFrequency, float volume)
    {
        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * length);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float slowPulse = 0.55f + Mathf.Sin(2f * Mathf.PI * 0.31f * t) * 0.22f;
            float low = Mathf.Sin(2f * Mathf.PI * baseFrequency * t) * 0.55f;
            float detuned = Mathf.Sin(2f * Mathf.PI * (baseFrequency * 1.012f) * t) * 0.34f;
            float grit = Mathf.Sin(2f * Mathf.PI * (baseFrequency * 2.68f) * t) * 0.08f;
            samples[i] = Mathf.Clamp((low + detuned + grit) * slowPulse * volume, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateHeartbeatClip(string clipName, float length)
    {
        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * length);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float beatA = Mathf.Exp(-Mathf.Pow((t % 1.2f) - 0.05f, 2f) * 420f);
            float beatB = Mathf.Exp(-Mathf.Pow((t % 1.2f) - 0.22f, 2f) * 520f) * 0.72f;
            float tone = Mathf.Sin(2f * Mathf.PI * 72f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 118f * t) * 0.2f;
            samples[i] = Mathf.Clamp((beatA + beatB) * tone * 0.85f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateWhisperClip(string clipName, float length)
    {
        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * length);
        float[] samples = new float[sampleCount];
        float noise = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            noise = Mathf.Lerp(noise, UnityEngine.Random.Range(-1f, 1f), 0.035f);
            float breath = Mathf.Sin(2f * Mathf.PI * 0.58f * t) * 0.5f + 0.5f;
            float hiss = Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.06f;
            samples[i] = Mathf.Clamp((noise * 0.16f + hiss) * breath, -0.4f, 0.4f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateGrowlClip(string clipName, float length)
    {
        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * length);
        float[] samples = new float[sampleCount];
        float noise = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            noise = Mathf.Lerp(noise, UnityEngine.Random.Range(-1f, 1f), 0.025f);
            float swell = Mathf.Clamp01(Mathf.Sin(2f * Mathf.PI * 0.18f * t) * 0.5f + 0.5f);
            float low = Mathf.Sin(2f * Mathf.PI * 38f * t) * 0.48f;
            float chest = Mathf.Sin(2f * Mathf.PI * 61f * t + Mathf.Sin(t * 5.2f)) * 0.24f;
            samples[i] = Mathf.Clamp((low + chest + noise * 0.18f) * swell * 0.78f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static Font GetUiFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        return font != null ? font : Font.CreateDynamicFontFromOSFont("Arial", 16);
    }

    private static Type FindType(params string[] typeNames)
    {
        foreach (string typeName in typeNames)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(typeName);
                if (type != null)
                {
                    return type;
                }
            }
        }

        return null;
    }

    private static void SetMember(object target, string memberName, object value)
    {
        if (target == null)
        {
            return;
        }

        Type type = target.GetType();
        PropertyInfo property = type.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (property != null && property.CanWrite)
        {
            property.SetValue(target, value);
            return;
        }

        FieldInfo field = type.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field != null)
        {
            field.SetValue(target, value);
        }
    }

    private static void SetVolumeParameter(object volumeComponent, string fieldName, object value)
    {
        if (volumeComponent == null)
        {
            return;
        }

        FieldInfo parameterField = volumeComponent.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        object parameter = parameterField != null ? parameterField.GetValue(volumeComponent) : null;
        if (parameter == null)
        {
            return;
        }

        PropertyInfo valueProperty = parameter.GetType().GetProperty("value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (valueProperty == null || !valueProperty.CanWrite)
        {
            return;
        }

        object convertedValue = value;
        if (value != null && !valueProperty.PropertyType.IsInstanceOfType(value))
        {
            convertedValue = Convert.ChangeType(value, valueProperty.PropertyType);
        }

        valueProperty.SetValue(parameter, convertedValue);
        SetMember(parameter, "overrideState", true);
    }

    private static void SetCinemachinePriority(Component virtualCamera, int priority)
    {
        if (virtualCamera == null)
        {
            return;
        }

        Type type = virtualCamera.GetType();
        PropertyInfo priorityProperty = type.GetProperty("Priority", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (priorityProperty != null && priorityProperty.CanWrite && priorityProperty.PropertyType == typeof(int))
        {
            priorityProperty.SetValue(virtualCamera, priority);
            return;
        }

        FieldInfo priorityField = type.GetField("m_Priority", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (priorityField != null && priorityField.FieldType == typeof(int))
        {
            priorityField.SetValue(virtualCamera, priority);
        }
    }

    private void OnDestroy()
    {
        StopAudio();
        if (isPlaying && !isLoadingGameplay)
        {
            RestoreSceneAfterCutscene();
        }
    }

    private struct Shot
    {
        public readonly string name;
        public readonly float startTime;
        public readonly float duration;
        public readonly Vector3 from;
        public readonly Vector3 to;
        public readonly Vector3 lookFrom;
        public readonly Vector3 lookTo;
        public readonly float fov;

        public Shot(string name, float startTime, float duration, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float fov)
        {
            this.name = name;
            this.startTime = startTime;
            this.duration = duration;
            this.from = from;
            this.to = to;
            this.lookFrom = lookFrom;
            this.lookTo = lookTo;
            this.fov = fov;
        }
    }

    private struct SubtitleCue
    {
        public readonly float start;
        public readonly float end;
        public readonly string text;

        public SubtitleCue(float start, float end, string text)
        {
            this.start = start;
            this.end = end;
            this.text = text;
        }
    }

    private struct BehaviourState
    {
        public readonly MonoBehaviour behaviour;
        public readonly bool wasEnabled;

        public BehaviourState(MonoBehaviour behaviour, bool wasEnabled)
        {
            this.behaviour = behaviour;
            this.wasEnabled = wasEnabled;
        }
    }

    private struct CanvasState
    {
        public readonly Canvas canvas;
        public readonly bool wasEnabled;

        public CanvasState(Canvas canvas, bool wasEnabled)
        {
            this.canvas = canvas;
            this.wasEnabled = wasEnabled;
        }
    }

    private struct CameraState
    {
        public readonly Camera camera;
        public readonly bool wasEnabled;
        public readonly bool wasActive;
        public readonly AudioListener listener;
        public readonly bool listenerWasEnabled;

        public CameraState(Camera camera, bool wasEnabled, bool wasActive, AudioListener listener, bool listenerWasEnabled)
        {
            this.camera = camera;
            this.wasEnabled = wasEnabled;
            this.wasActive = wasActive;
            this.listener = listener;
            this.listenerWasEnabled = listenerWasEnabled;
        }
    }

    private struct AudioSourceState
    {
        public readonly AudioSource source;
        public readonly bool wasPlaying;
        public readonly float volume;

        public AudioSourceState(AudioSource source, bool wasPlaying, float volume)
        {
            this.source = source;
            this.wasPlaying = wasPlaying;
            this.volume = volume;
        }
    }
}
