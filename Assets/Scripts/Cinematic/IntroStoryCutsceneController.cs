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
    private const int MaxProceduralAudioSampleRate = 22050;

    private static string gameplaySceneName = DefaultGameplaySceneName;
    private static string gameplayScenePath = DefaultGameplayScenePath;
    private static AudioClip cachedAmbienceClip;
    private static AudioClip cachedHeartbeatClip;
    private static AudioClip cachedWhisperClip;
    private static AudioClip cachedGrowlClip;

    [Header("Timing")]
    [SerializeField] private float fadeDuration = 1f;
    [SerializeField] private float minimumDurationBeforeSkip = 1.25f;

    [Header("Camera")]
    [SerializeField] private float subtleShakeAmount = 0.045f;
    [SerializeField] private float actionShakeAmount = 0.18f;
    [SerializeField] private float shotTransitionDuration = 0.42f;
    [SerializeField] private float cameraHeight = 0.75f;

    [Header("Trailer Presentation")]
    [SerializeField] private bool enableRuntimeTrailerEnhancements = true;
    [SerializeField] private float titleCardDuration = 3.6f;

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
    private readonly List<AudioListenerState> mutedAudioListeners = new List<AudioListenerState>();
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
    private CanvasGroup titleCardGroup;
    private Text titleCardText;
    private AudioSource ambienceSource;
    private AudioSource heartbeatSource;
    private AudioSource whisperSource;
    private AudioSource growlSource;
    private Transform playerTransform;
    private Rigidbody playerRigidbody;
    private Transform cinematicWeaponRoot;
    private Transform cinematicMuzzlePoint;
    private Transform enemyTargetTransform;
    private Vector3 enemyOriginalPosition;
    private Quaternion enemyOriginalRotation;
    private bool enemyOriginalCaptured;
    private Vector3 enemyFocusPoint;
    private Vector3 weaponFocusPoint;
    private Light muzzleFlashLight;
    private Light actionKeyLight;
    private Light monsterRevealLight;
    private ParticleSystem cinematicMuzzleFlash;
    private ParticleSystem cinematicMuzzleSmoke;
    private ParticleSystem cinematicImpactSparks;
    private GameObject liveCinemachineCamera;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private bool isPlaying;
    private bool skipRequested;
    private bool isLoadingGameplay;
    private bool renderSettingsCaptured;
    private bool previousFog;
    private Color previousFogColor;
    private FogMode previousFogMode;
    private float previousFogDensity;
    private Color previousAmbientLight;
    private float previousAmbientIntensity;
    private float introStartTime;
    private float sequenceDuration;
    private float actionStartTime = -1f;
    private float chaseStartTime = -1f;
    private float titleStartTime = -1f;
    private int triggeredActionPulse = -1;
    private float actionImpulse;
    private float enemyHitImpulse;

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
        SceneTransitionOverlay.SetMessage("ROLLING THE LAST STAND...");

        if (playerTransform == null)
        {
            Debug.LogWarning("Intro story cutscene could not find the Player object. Loading gameplay scene directly.", this);
            SceneTransitionOverlay.SetMessage("ENTERING THE ARENA...");
            LoadGameplayScene();
            yield break;
        }

        isPlaying = true;
        introStartTime = Time.unscaledTime;
        BuildOverlay();
        BuildCinematicCamera();
        PrepareSceneForCutscene();
        BuildShotList();
        BuildTimeline();
        BuildAtmosphere();
        CreateCinemachineRig();

        if (director != null)
        {
            director.time = 0d;
            director.Play();
        }

        StartAudio();
        SetBarsVisible(true);
        UpdateCutsceneCamera(0f);
        SceneTransitionOverlay.SetProgress(1f);
        yield return SceneTransitionOverlay.FadeOutAndDestroy(0.2f);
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
        RestoreCinematicRuntimeState();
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
        BuildTitleCardOverlay(root);
    }

    private void BuildTitleCardOverlay(RectTransform root)
    {
        GameObject titleRoot = new GameObject("IntroStory_FinalTitleCard", typeof(RectTransform));
        runtimeObjects.Add(titleRoot);
        RectTransform titleRect = titleRoot.GetComponent<RectTransform>();
        titleRect.SetParent(root, false);
        titleRect.localScale = Vector3.one;
        Stretch(titleRect);

        titleCardGroup = titleRoot.AddComponent<CanvasGroup>();
        titleCardGroup.alpha = 0f;
        titleCardGroup.interactable = false;
        titleCardGroup.blocksRaycasts = false;

        Image background = titleRoot.AddComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = false;

        titleCardText = CreateOverlayText("Title", titleRect, "THE LAST STAND", 78, new Color(0.92f, 0.86f, 0.78f, 1f));
        Anchor(titleCardText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(1220f, 110f), new Vector2(0.5f, 0.5f));
        titleCardText.fontStyle = FontStyle.Bold;
        AddTextShadow(titleCardText);

        Text titleCardSubtitleText = CreateOverlayText("Subtitle", titleRect, "Kill the Monster. Survive the Arena.", 30, new Color(0.78f, 0.16f, 0.1f, 1f));
        Anchor(titleCardSubtitleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -58f), new Vector2(1060f, 70f), new Vector2(0.5f, 0.5f));
        titleCardSubtitleText.fontStyle = FontStyle.Bold;
        AddTextShadow(titleCardSubtitleText);

        titleRect.SetAsLastSibling();
    }

    private void BuildShotList()
    {
        shots.Clear();
        subtitles.Clear();
        triggeredActionPulse = -1;
        actionImpulse = 0f;
        enemyHitImpulse = 0f;
        actionStartTime = -1f;
        chaseStartTime = -1f;
        titleStartTime = -1f;

        Vector3 player = playerTransform.position;
        Vector3 playerForward = playerTransform.forward.sqrMagnitude > 0.01f ? playerTransform.forward : Vector3.forward;
        Vector3 playerRight = playerTransform.right.sqrMagnitude > 0.01f ? playerTransform.right : Vector3.right;
        float lowCameraHeight = Mathf.Max(0.35f, cameraHeight);
        Vector3 playerFocus = player + Vector3.up * 0.72f;
        Vector3 floorFocus = player + playerForward * 4.5f;
        floorFocus.y = Mathf.Max(0.04f, player.y + 0.04f);

        Vector3 furniture = FindLargeFurniturePoint(player + new Vector3(0f, 1.6f, 8f));
        Vector3 arenaDetail = FindToyPoint(player + new Vector3(-3f, 0.45f, 3f));
        Vector3 enemy = FindEnemyOrSpawnPoint(player + playerForward * 9f + Vector3.up * 0.8f);
        enemyTargetTransform = FindEnemyTargetTransform();
        if (enemyTargetTransform != null)
        {
            enemy = enemyTargetTransform.position + Vector3.up * 0.52f;
            enemyOriginalPosition = enemyTargetTransform.position;
            enemyOriginalRotation = enemyTargetTransform.rotation;
            enemyOriginalCaptured = true;
        }

        enemyFocusPoint = enemy + Vector3.up * 0.62f;
        CreateCinematicWeaponRig(player, playerForward, playerRight);
        weaponFocusPoint = cinematicMuzzlePoint != null
            ? cinematicMuzzlePoint.position
            : player + Vector3.up * 1.08f + playerForward * 0.95f + playerRight * 0.34f;

        CreateMonsterEyes(enemyFocusPoint);
        CreateShadowEnemy(enemy + new Vector3(0.55f, -0.2f, 0.2f), 1f);
        CreateShadowEnemy(enemy + new Vector3(-0.75f, -0.22f, 0.8f), 0.82f);
        CreateActionLighting(enemyFocusPoint);
        CreateCinematicActionEffects();

        AddShot("Opening Establishing Arena",
            player - playerForward * 11.5f - playerRight * 6.8f + Vector3.up * 3.1f,
            player - playerForward * 7.5f - playerRight * 2.7f + Vector3.up * 1.85f,
            furniture + Vector3.up * 0.28f,
            floorFocus + playerRight * 1.8f + Vector3.up * 0.15f,
            4.8f, 54f);

        AddShot("Low Fog Arena Track",
            arenaDetail + playerRight * 3.4f - playerForward * 3.7f + Vector3.up * lowCameraHeight,
            arenaDetail - playerRight * 1.6f + playerForward * 1.5f + Vector3.up * (lowCameraHeight * 0.76f),
            arenaDetail,
            playerFocus + playerForward * 2.2f,
            3.8f, 44f);

        AddShot("Weapon Reveal",
            weaponFocusPoint - playerForward * 1.15f - playerRight * 0.34f + Vector3.up * 0.22f,
            weaponFocusPoint - playerForward * 0.46f + playerRight * 0.12f + Vector3.up * 0.08f,
            weaponFocusPoint + playerForward * 0.5f,
            weaponFocusPoint + playerForward * 1.2f,
            3.7f, 38f);

        AddShot("Monster Reveal Push",
            enemyFocusPoint - playerForward * 5.8f - playerRight * 2.6f + Vector3.up * 1.1f,
            enemyFocusPoint - playerForward * 2.3f - playerRight * 0.8f + Vector3.up * 0.58f,
            enemyFocusPoint,
            enemyFocusPoint + Vector3.up * 0.12f,
            4.2f, 34f);

        AddShot("Breath Before Contact",
            weaponFocusPoint - playerForward * 0.25f + playerRight * 0.42f + Vector3.up * 0.05f,
            weaponFocusPoint + playerForward * 0.22f + playerRight * 0.22f + Vector3.up * 0.03f,
            enemyFocusPoint,
            enemyFocusPoint,
            3.0f, 42f);

        actionStartTime = AddShot("First Contact Fire",
            weaponFocusPoint - playerForward * 0.28f + playerRight * 0.1f + Vector3.up * 0.12f,
            weaponFocusPoint + playerForward * 0.18f - playerRight * 0.08f + Vector3.up * 0.06f,
            enemyFocusPoint,
            enemyFocusPoint + Vector3.up * 0.05f,
            3.15f, 39f).startTime;

        AddShot("Monster Hit Reaction",
            enemyFocusPoint + playerRight * 2.8f - playerForward * 3.2f + Vector3.up * 1.0f,
            enemyFocusPoint + playerRight * 1.2f - playerForward * 1.8f + Vector3.up * 0.64f,
            enemyFocusPoint,
            enemyFocusPoint + Vector3.up * 0.26f,
            2.7f, 36f);

        chaseStartTime = AddShot("Survival Chase",
            playerFocus + playerForward * 3.6f + playerRight * 1.8f + Vector3.up * 0.52f,
            playerFocus - playerForward * 1.3f - playerRight * 0.7f + Vector3.up * 0.36f,
            enemyFocusPoint,
            playerFocus,
            3.35f, 48f).startTime;

        titleStartTime = AddShot("Final Title Card",
            playerFocus - playerForward * 2.4f + playerRight * 0.4f + Vector3.up * 0.45f,
            playerFocus - playerForward * 2.2f + Vector3.up * 0.45f,
            playerFocus,
            playerFocus,
            titleCardDuration,
            45f).startTime;

        sequenceDuration = 0f;
        foreach (Shot shot in shots)
        {
            sequenceDuration = Mathf.Max(sequenceDuration, shot.startTime + shot.duration);
        }

        subtitles.Add(new SubtitleCue(1.0f, 4.6f, "The arena went quiet."));
        subtitles.Add(new SubtitleCue(5.4f, 8.3f, "Every corner learned to breathe."));
        subtitles.Add(new SubtitleCue(9.0f, 12.1f, "One weapon. One chance."));
        subtitles.Add(new SubtitleCue(13.1f, 16.8f, "It was already hunting you."));
        subtitles.Add(new SubtitleCue(18.2f, 21.0f, "Hold the line."));
        subtitles.Add(new SubtitleCue(22.8f, 26.2f, "Run when the dark runs back."));

        Debug.Log($"Intro Story Cutscene built {shots.Count} AAA-style trailer shots with runtime-only enhancements.", this);
    }

    private Shot AddShot(string name, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float duration, float fov)
    {
        float start = shots.Count == 0 ? 0f : shots[shots.Count - 1].startTime + shots[shots.Count - 1].duration;
        Shot shot = new Shot(name, start, Mathf.Max(0.1f, duration), from, to, lookFrom, lookTo, fov);
        shots.Add(shot);
        return shot;
    }

    private Transform FindEnemyTargetTransform()
    {
        EnemyHealth bestEnemy = null;
        float bestScore = float.MaxValue;
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (enemy == null || playerTransform == null || enemy.transform.root == playerTransform.root)
            {
                continue;
            }

            float distance = Vector3.Distance(enemy.transform.position, playerTransform.position);
            bool hasMovement = enemy.GetComponent<EnemyMovement>() != null;
            float score = distance - (hasMovement ? 80f : 0f);
            if (score < bestScore)
            {
                bestScore = score;
                bestEnemy = enemy;
            }
        }

        return bestEnemy != null ? bestEnemy.transform : null;
    }

    private void CreateCinematicWeaponRig(Vector3 player, Vector3 forward, Vector3 right)
    {
        if (!enableRuntimeTrailerEnhancements)
        {
            return;
        }

        GameObject source = ResolveTrailerWeaponSource();
        if (source == null)
        {
            return;
        }

        GameObject rig = CreateRuntimeObject("IntroStory_CinematicWeaponRig");
        rig.transform.SetPositionAndRotation(
            player + Vector3.up * 1.05f + forward * 0.62f + right * 0.32f,
            Quaternion.LookRotation(forward, Vector3.up));

        GameObject model = Instantiate(source, rig.transform);
        model.name = "CinematicWeaponModel";
        model.SetActive(true);

        bool sourceBelongsToPlayer = playerTransform != null && source.transform.root == playerTransform.root;
        if (sourceBelongsToPlayer)
        {
            model.transform.localPosition = source.transform.localPosition;
            model.transform.localRotation = source.transform.localRotation;
            model.transform.localScale = source.transform.localScale;
        }
        else
        {
            model.transform.localPosition = new Vector3(0.04f, -0.2f, 0.42f);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
        }

        runtimeObjects.Add(model);
        cinematicWeaponRoot = rig.transform;
        PrepareCinematicWeaponModel(model);
        cinematicMuzzlePoint = FindOrCreateCinematicMuzzle(model.transform, forward);
    }

    private GameObject ResolveTrailerWeaponSource()
    {
        PlayerInventory inventory = playerTransform != null ? playerTransform.GetComponent<PlayerInventory>() : null;
        if (inventory != null && inventory.slots != null)
        {
            GameObject rifle = ResolveTrailerWeaponFromSlot(inventory, WeaponType.Rifle);
            if (rifle != null)
            {
                return rifle;
            }

            GameObject gun = ResolveTrailerWeaponFromSlot(inventory, WeaponType.Gun);
            if (gun != null)
            {
                return gun;
            }
        }

        PlayerShooting shooting = playerTransform != null ? playerTransform.GetComponentInChildren<PlayerShooting>(true) : null;
        if (shooting != null && shooting.weaponDefinition != null)
        {
            if (shooting.weaponDefinition.fpsModelPrefab != null)
            {
                return shooting.weaponDefinition.fpsModelPrefab;
            }

            if (shooting.weaponDefinition.weaponPrefab != null)
            {
                return shooting.weaponDefinition.weaponPrefab;
            }
        }

        return null;
    }

    private GameObject ResolveTrailerWeaponFromSlot(PlayerInventory inventory, WeaponType type)
    {
        if (inventory == null || inventory.slots == null)
        {
            return null;
        }

        foreach (WeaponSlot slot in inventory.slots)
        {
            if (slot == null || slot.type != type)
            {
                continue;
            }

            if (slot.activeModel != null)
            {
                return slot.activeModel;
            }

            if (slot.weaponDefinition != null && slot.weaponDefinition.fpsModelPrefab != null)
            {
                return slot.weaponDefinition.fpsModelPrefab;
            }

            if (slot.weaponDefinition != null && slot.weaponDefinition.weaponPrefab != null)
            {
                return slot.weaponDefinition.weaponPrefab;
            }

            if (slot.weaponPrefab != null)
            {
                return slot.weaponPrefab;
            }
        }

        return null;
    }

    private void PrepareCinematicWeaponModel(GameObject model)
    {
        if (model == null)
        {
            return;
        }

        foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.SetActive(true);
        }

        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        foreach (MonoBehaviour behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
        {
            behaviour.enabled = false;
        }

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = true;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }
    }

    private Transform FindOrCreateCinematicMuzzle(Transform modelRoot, Vector3 fallbackForward)
    {
        if (modelRoot == null)
        {
            return null;
        }

        string[] names = { "FPMuzzlePoint", "GunBarrelEnd", "MuzzlePoint", "Muzzle", "BarrelTip", "FirePoint" };
        foreach (string candidateName in names)
        {
            foreach (Transform child in modelRoot.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Equals(candidateName, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
        }

        foreach (Transform child in modelRoot.GetComponentsInChildren<Transform>(true))
        {
            string lowerName = child.name.ToLowerInvariant();
            if (lowerName.Contains("muzzle") || lowerName.Contains("barrel") || lowerName.Contains("firepoint") || lowerName.Contains("tip"))
            {
                return child;
            }
        }

        GameObject muzzle = CreateRuntimeObject("IntroStory_CinematicMuzzlePoint");
        muzzle.transform.SetParent(modelRoot, true);
        muzzle.transform.position = EstimateWeaponMuzzlePosition(modelRoot, fallbackForward);
        muzzle.transform.rotation = Quaternion.LookRotation(fallbackForward.sqrMagnitude > 0.001f ? fallbackForward.normalized : modelRoot.forward, Vector3.up);
        return muzzle.transform;
    }

    private Vector3 EstimateWeaponMuzzlePosition(Transform modelRoot, Vector3 fallbackForward)
    {
        Vector3 forward = fallbackForward.sqrMagnitude > 0.001f ? fallbackForward.normalized : modelRoot.forward;
        Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            return modelRoot.position + forward * 0.85f;
        }

        Vector3 bestPoint = modelRoot.position + forward * 0.85f;
        float bestProjection = float.NegativeInfinity;
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null)
            {
                continue;
            }

            Bounds bounds = renderer.bounds;
            Vector3[] corners =
            {
                new Vector3(bounds.min.x, bounds.min.y, bounds.min.z),
                new Vector3(bounds.min.x, bounds.min.y, bounds.max.z),
                new Vector3(bounds.min.x, bounds.max.y, bounds.min.z),
                new Vector3(bounds.min.x, bounds.max.y, bounds.max.z),
                new Vector3(bounds.max.x, bounds.min.y, bounds.min.z),
                new Vector3(bounds.max.x, bounds.min.y, bounds.max.z),
                new Vector3(bounds.max.x, bounds.max.y, bounds.min.z),
                new Vector3(bounds.max.x, bounds.max.y, bounds.max.z)
            };

            foreach (Vector3 corner in corners)
            {
                float projection = Vector3.Dot(corner, forward);
                if (projection > bestProjection)
                {
                    bestProjection = projection;
                    bestPoint = corner;
                }
            }
        }

        return bestPoint + forward * 0.035f;
    }

    private void CreateActionLighting(Vector3 enemyFocus)
    {
        if (!enableRuntimeTrailerEnhancements)
        {
            return;
        }

        GameObject actionLightObject = CreateRuntimeObject("IntroStory_ActionKeyLight");
        actionLightObject.transform.position = enemyFocus + new Vector3(0f, 2.0f, -1.4f);
        actionKeyLight = actionLightObject.AddComponent<Light>();
        actionKeyLight.type = LightType.Point;
        actionKeyLight.range = 12f;
        actionKeyLight.intensity = 0.65f;
        actionKeyLight.color = new Color(0.95f, 0.22f, 0.08f, 1f);
        actionKeyLight.shadows = LightShadows.Soft;

        GameObject monsterLightObject = CreateRuntimeObject("IntroStory_MonsterRevealLight");
        monsterLightObject.transform.position = enemyFocus + Vector3.up * 0.25f;
        monsterRevealLight = monsterLightObject.AddComponent<Light>();
        monsterRevealLight.type = LightType.Point;
        monsterRevealLight.range = 4.6f;
        monsterRevealLight.intensity = 0.35f;
        monsterRevealLight.color = new Color(0.72f, 0.02f, 0.01f, 1f);
        monsterRevealLight.shadows = LightShadows.Soft;
    }

    private void CreateCinematicActionEffects()
    {
        if (!enableRuntimeTrailerEnhancements)
        {
            return;
        }

        Transform muzzle = cinematicMuzzlePoint;
        if (muzzle == null)
        {
            return;
        }

        GameObject lightObject = CreateRuntimeObject("IntroStory_CinematicMuzzleFlashLight");
        lightObject.transform.SetParent(muzzle, false);
        lightObject.transform.localPosition = Vector3.zero;
        muzzleFlashLight = lightObject.AddComponent<Light>();
        muzzleFlashLight.type = LightType.Point;
        muzzleFlashLight.range = 5.8f;
        muzzleFlashLight.intensity = 0f;
        muzzleFlashLight.color = new Color(1f, 0.58f, 0.18f, 1f);
        muzzleFlashLight.shadows = LightShadows.Soft;

        cinematicMuzzleFlash = CreateParticleBurst("IntroStory_CinematicMuzzleFlash", muzzle, new Color(1f, 0.66f, 0.22f, 1f), 0.075f, 0.075f, 2.8f, 0.18f, 14, ParticleSystemShapeType.Cone);
        cinematicMuzzleSmoke = CreateParticleBurst("IntroStory_CinematicMuzzleSmoke", muzzle, new Color(0.46f, 0.43f, 0.38f, 0.55f), 0.24f, 0.32f, 0.82f, 0.1f, 9, ParticleSystemShapeType.Cone);

        GameObject impactRoot = CreateRuntimeObject("IntroStory_CinematicImpactSparks");
        impactRoot.transform.position = enemyFocusPoint;
        cinematicImpactSparks = CreateParticleBurst("ImpactBurst", impactRoot.transform, new Color(1f, 0.36f, 0.08f, 1f), 0.16f, 0.24f, 2.6f, 0.07f, 22, ParticleSystemShapeType.Hemisphere);
    }

    private ParticleSystem CreateParticleBurst(string objectName, Transform parent, Color color, float duration, float lifetime, float speed, float size, short burstCount, ParticleSystemShapeType shapeType)
    {
        GameObject obj = CreateRuntimeObject(objectName);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localRotation = Quaternion.identity;

        ParticleSystem particles = obj.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = duration;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, burstCount) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = shapeType;
        shape.angle = shapeType == ParticleSystemShapeType.Cone ? 13f : 25f;
        shape.radius = shapeType == ParticleSystemShapeType.Cone ? 0.025f : 0.16f;

        return particles;
    }

    private void BuildAtmosphere()
    {
        ApplyCinematicRenderSettings();
        CreateDustAndFog();
        CreateMoonlight();
        TryCreateDepthOfFieldVolume();

        ambienceSource = gameObject.AddComponent<AudioSource>();
        if (cachedAmbienceClip == null)
        {
            cachedAmbienceClip = CreateDroneClip("IntroStory_Ambience", 7.5f, 46f, 0.6f);
        }

        ambienceSource.clip = cachedAmbienceClip;
        ambienceSource.loop = true;
        ambienceSource.playOnAwake = false;
        ambienceSource.spatialBlend = 0f;
        ambienceSource.ignoreListenerPause = true;

        heartbeatSource = gameObject.AddComponent<AudioSource>();
        if (cachedHeartbeatClip == null)
        {
            cachedHeartbeatClip = CreateHeartbeatClip("IntroStory_Heartbeat", 2.4f);
        }

        heartbeatSource.clip = cachedHeartbeatClip;
        heartbeatSource.loop = true;
        heartbeatSource.playOnAwake = false;
        heartbeatSource.spatialBlend = 0f;
        heartbeatSource.ignoreListenerPause = true;

        whisperSource = gameObject.AddComponent<AudioSource>();
        if (cachedWhisperClip == null)
        {
            cachedWhisperClip = CreateWhisperClip("IntroStory_Whispers", 5.2f);
        }

        whisperSource.clip = cachedWhisperClip;
        whisperSource.loop = true;
        whisperSource.playOnAwake = false;
        whisperSource.spatialBlend = 0f;
        whisperSource.ignoreListenerPause = true;

        growlSource = gameObject.AddComponent<AudioSource>();
        if (cachedGrowlClip == null)
        {
            cachedGrowlClip = CreateGrowlClip("IntroStory_MonsterGrowl", 6.8f);
        }

        growlSource.clip = cachedGrowlClip;
        growlSource.loop = true;
        growlSource.playOnAwake = false;
        growlSource.spatialBlend = 0f;
        growlSource.ignoreListenerPause = true;
    }

    private void ApplyCinematicRenderSettings()
    {
        if (!enableRuntimeTrailerEnhancements || renderSettingsCaptured)
        {
            return;
        }

        previousFog = RenderSettings.fog;
        previousFogColor = RenderSettings.fogColor;
        previousFogMode = RenderSettings.fogMode;
        previousFogDensity = RenderSettings.fogDensity;
        previousAmbientLight = RenderSettings.ambientLight;
        previousAmbientIntensity = RenderSettings.ambientIntensity;
        renderSettingsCaptured = true;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.038f;
        RenderSettings.fogColor = new Color(0.025f, 0.028f, 0.035f, 1f);
        RenderSettings.ambientLight = new Color(0.035f, 0.038f, 0.048f, 1f);
        RenderSettings.ambientIntensity = 0.36f;
    }

    private void RestoreCinematicRuntimeState()
    {
        if (renderSettingsCaptured)
        {
            RenderSettings.fog = previousFog;
            RenderSettings.fogColor = previousFogColor;
            RenderSettings.fogMode = previousFogMode;
            RenderSettings.fogDensity = previousFogDensity;
            RenderSettings.ambientLight = previousAmbientLight;
            RenderSettings.ambientIntensity = previousAmbientIntensity;
            renderSettingsCaptured = false;
        }

        if (enemyOriginalCaptured && enemyTargetTransform != null)
        {
            enemyTargetTransform.SetPositionAndRotation(enemyOriginalPosition, enemyOriginalRotation);
        }

        enemyOriginalCaptured = false;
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

        int shotIndex = GetActiveShotIndex(elapsed);
        Shot shot = shots[shotIndex];

        float localTime = Mathf.Clamp01((elapsed - shot.startTime) / shot.duration);
        float t = localTime * localTime * (3f - 2f * localTime);
        Vector3 position = Vector3.Lerp(shot.from, shot.to, t);
        Vector3 focus = Vector3.Lerp(shot.lookFrom, shot.lookTo, t);
        float targetFov = shot.fov;

        if (shotIndex > 0 && shotTransitionDuration > 0f && elapsed < shot.startTime + shotTransitionDuration)
        {
            Shot previous = shots[shotIndex - 1];
            float blend = Mathf.Clamp01((elapsed - shot.startTime) / shotTransitionDuration);
            blend = blend * blend * (3f - 2f * blend);
            position = Vector3.Lerp(previous.to, position, blend);
            focus = Vector3.Lerp(previous.lookTo, focus, blend);
            targetFov = Mathf.Lerp(previous.fov, shot.fov, blend);
        }

        float shakeStrength = subtleShakeAmount * Mathf.InverseLerp(0f, 8f, elapsed) + GetActionShake(elapsed);
        float shakeX = Mathf.Sin(Time.unscaledTime * 18.7f) * Mathf.Sin(Time.unscaledTime * 6.1f) * shakeStrength;
        float shakeY = Mathf.PerlinNoise(Time.unscaledTime * 12.5f, 0.71f) * shakeStrength * 0.7f;

        Quaternion rotation = LookAtRotation(position, focus);
        position += rotation * new Vector3(shakeX, shakeY, 0f);

        cinematicCamera.fieldOfView = Mathf.Lerp(cinematicCamera.fieldOfView, targetFov, Time.unscaledDeltaTime * 3.4f);
        cinematicCamera.transform.SetPositionAndRotation(position, rotation);

        if (liveCinemachineCamera != null)
        {
            liveCinemachineCamera.transform.SetPositionAndRotation(position, rotation);
        }
    }

    private int GetActiveShotIndex(float elapsed)
    {
        int shotIndex = shots.Count - 1;
        for (int i = 0; i < shots.Count; i++)
        {
            float end = shots[i].startTime + shots[i].duration;
            if (elapsed >= shots[i].startTime && elapsed <= end)
            {
                shotIndex = i;
                break;
            }
        }

        return shotIndex;
    }

    private float GetActionShake(float elapsed)
    {
        float impulseShake = actionImpulse * actionShakeAmount;
        float chaseShake = chaseStartTime >= 0f
            ? Mathf.InverseLerp(chaseStartTime, chaseStartTime + 0.8f, elapsed) * Mathf.Clamp01(1f - Mathf.InverseLerp(chaseStartTime + 1.8f, chaseStartTime + 3.2f, elapsed)) * actionShakeAmount * 0.36f
            : 0f;

        return impulseShake + chaseShake;
    }

    private void UpdateAtmosphere(float elapsed)
    {
        UpdateTrailerAction(elapsed);
        UpdateTitleCard(elapsed);
        UpdateCinematicWeaponPose(elapsed);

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

        if (actionKeyLight != null)
        {
            actionKeyLight.intensity = Mathf.Lerp(0.55f, 2.9f, actionImpulse);
        }

        if (monsterRevealLight != null)
        {
            float reveal = actionStartTime >= 0f ? Mathf.Clamp01(Mathf.InverseLerp(actionStartTime - 7.2f, actionStartTime - 3.0f, elapsed)) : 0f;
            float pulse = 0.5f + Mathf.Sin(elapsed * 3.7f) * 0.5f;
            monsterRevealLight.intensity = Mathf.Lerp(0.18f, 1.95f, Mathf.Clamp01(reveal * 0.75f + pulse * 0.25f));
        }
    }

    private void UpdateTrailerAction(float elapsed)
    {
        if (!enableRuntimeTrailerEnhancements || actionStartTime < 0f)
        {
            return;
        }

        float local = elapsed - actionStartTime;
        float[] pulses = { 0.28f, 0.86f, 1.48f };
        for (int i = 0; i < pulses.Length; i++)
        {
            if (triggeredActionPulse < i && local >= pulses[i])
            {
                TriggerCinematicGunshot();
                triggeredActionPulse = i;
            }
        }

        actionImpulse = Mathf.MoveTowards(actionImpulse, 0f, Time.unscaledDeltaTime * 3.4f);
        enemyHitImpulse = Mathf.MoveTowards(enemyHitImpulse, 0f, Time.unscaledDeltaTime * 2.6f);

        if (muzzleFlashLight != null)
        {
            muzzleFlashLight.intensity = Mathf.Lerp(0f, 8.5f, actionImpulse);
        }

        if (growlSource != null)
        {
            growlSource.volume = Mathf.Lerp(growlSource.volume, growlVolume, Time.unscaledDeltaTime * 2.2f);
            growlSource.pitch = Mathf.Lerp(growlSource.pitch, 1f, Time.unscaledDeltaTime * 1.7f);
        }

        if (enemyOriginalCaptured && enemyTargetTransform != null)
        {
            Vector3 recoilDirection = enemyTargetTransform.position - (cinematicMuzzlePoint != null ? cinematicMuzzlePoint.position : playerTransform.position);
            recoilDirection.y = 0f;
            if (recoilDirection.sqrMagnitude < 0.001f)
            {
                recoilDirection = -playerTransform.forward;
            }

            recoilDirection.Normalize();
            Vector3 offset = recoilDirection * enemyHitImpulse * 0.28f + Vector3.up * Mathf.Sin(enemyHitImpulse * Mathf.PI) * 0.08f;
            Quaternion flinch = Quaternion.Euler(-enemyHitImpulse * 8f, enemyHitImpulse * 5f, enemyHitImpulse * -4f);
            enemyTargetTransform.SetPositionAndRotation(enemyOriginalPosition + offset, enemyOriginalRotation * flinch);
        }
    }

    private void TriggerCinematicGunshot()
    {
        actionImpulse = 1f;
        enemyHitImpulse = 1f;

        Vector3 muzzlePosition = cinematicMuzzlePoint != null ? cinematicMuzzlePoint.position : weaponFocusPoint;
        Vector3 fireDirection = (enemyFocusPoint - muzzlePosition).sqrMagnitude > 0.001f
            ? (enemyFocusPoint - muzzlePosition).normalized
            : playerTransform.forward;
        Quaternion fireRotation = Quaternion.LookRotation(fireDirection, Vector3.up);

        if (cinematicMuzzlePoint != null)
        {
            cinematicMuzzlePoint.SetPositionAndRotation(muzzlePosition, fireRotation);
        }

        PlayParticleBurst(cinematicMuzzleFlash, muzzlePosition, fireRotation);
        PlayParticleBurst(cinematicMuzzleSmoke, muzzlePosition, fireRotation);
        PlayParticleBurst(cinematicImpactSparks, enemyFocusPoint + UnityEngine.Random.insideUnitSphere * 0.08f, Quaternion.LookRotation(-fireDirection, Vector3.up));

        if (growlSource != null)
        {
            growlSource.pitch = UnityEngine.Random.Range(0.88f, 1.08f);
            growlSource.volume = Mathf.Clamp01(growlVolume + 0.18f);
        }
    }

    private void PlayParticleBurst(ParticleSystem particles, Vector3 position, Quaternion rotation)
    {
        if (particles == null)
        {
            return;
        }

        particles.transform.SetPositionAndRotation(position, rotation);
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        particles.Play();
    }

    private void UpdateCinematicWeaponPose(float elapsed)
    {
        if (cinematicWeaponRoot == null || playerTransform == null)
        {
            return;
        }

        Vector3 forward = playerTransform.forward.sqrMagnitude > 0.001f ? playerTransform.forward.normalized : Vector3.forward;
        Vector3 right = playerTransform.right.sqrMagnitude > 0.001f ? playerTransform.right.normalized : Vector3.right;
        Vector3 basePosition = playerTransform.position + Vector3.up * 1.05f + forward * 0.62f + right * 0.32f;
        float tension = actionStartTime >= 0f ? Mathf.Clamp01(Mathf.InverseLerp(actionStartTime - 3.2f, actionStartTime + 0.8f, elapsed)) : 0f;
        Vector3 recoilOffset = -forward * actionImpulse * 0.16f + Vector3.up * actionImpulse * 0.035f;
        Vector3 breathing = Vector3.up * Mathf.Sin(elapsed * 2.8f) * 0.012f + right * Mathf.Sin(elapsed * 1.7f) * 0.006f;
        Vector3 aimDirection = enemyFocusPoint - basePosition;
        if (aimDirection.sqrMagnitude < 0.001f)
        {
            aimDirection = forward;
        }

        cinematicWeaponRoot.position = basePosition + breathing + recoilOffset;
        cinematicWeaponRoot.rotation = Quaternion.LookRotation(Vector3.Slerp(forward, aimDirection.normalized, tension * 0.55f), Vector3.up);
        weaponFocusPoint = cinematicMuzzlePoint != null ? cinematicMuzzlePoint.position : basePosition + forward * 0.8f;
    }

    private void UpdateTitleCard(float elapsed)
    {
        if (titleCardGroup == null || titleStartTime < 0f)
        {
            return;
        }

        float local = elapsed - titleStartTime;
        float fadeIn = Mathf.InverseLerp(0f, 0.7f, local);
        float fadeOut = 1f - Mathf.InverseLerp(titleCardDuration - 0.65f, titleCardDuration, local);
        titleCardGroup.alpha = Mathf.Clamp01(Mathf.Min(fadeIn, fadeOut));

        if (subtitleText != null && local >= 0f)
        {
            Color color = subtitleText.color;
            color.a = Mathf.Lerp(color.a, 0f, Time.unscaledDeltaTime * 12f);
            subtitleText.color = color;
        }

        if (titleCardText != null)
        {
            titleCardText.transform.localScale = Vector3.one * Mathf.Lerp(0.985f, 1.015f, Mathf.Clamp01(local / Mathf.Max(0.1f, titleCardDuration)));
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
            mutedAudioListeners.Clear();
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

            foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (listener == null || listener == cinematicListener || !listener.enabled)
                {
                    continue;
                }

                mutedAudioListeners.Add(new AudioListenerState(listener, listener.enabled));
                listener.enabled = false;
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

        foreach (AudioListenerState state in mutedAudioListeners)
        {
            if (state.listener != null)
            {
                state.listener.enabled = state.wasEnabled;
            }
        }

        mutedAudioListeners.Clear();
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
        dustObject.SetActive(false);
        ParticleSystem particles = dustObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.duration = 9f;
        main.loop = true;
        main.startLifetime = 8.5f;
        main.startSpeed = 0.16f;
        main.startSize = 0.075f;
        main.startColor = new Color(0.18f, 0.21f, 0.25f, 0.34f);
        main.maxParticles = 520;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 58f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(22f, 3.2f, 22f);

        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.01f, 0.09f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        dustObject.SetActive(true);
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
        }
        else
        {
            object depthOfField = AddVolumeOverride(profileType, profile, depthOfFieldType);
            if (depthOfField != null)
            {
                SetMember(depthOfField, "active", true);
                Type dofModeType = FindType("UnityEngine.Rendering.Universal.DepthOfFieldMode");
                if (dofModeType != null)
                {
                    object mode = Enum.IsDefined(dofModeType, "Bokeh")
                        ? Enum.Parse(dofModeType, "Bokeh")
                        : Enum.Parse(dofModeType, "Gaussian");
                    SetVolumeParameter(depthOfField, "mode", mode);
                }

                SetVolumeParameter(depthOfField, "focusDistance", 3.1f);
                SetVolumeParameter(depthOfField, "aperture", 1.8f);
                SetVolumeParameter(depthOfField, "focalLength", 72f);
                SetVolumeParameter(depthOfField, "intensity", 0.46f);
            }
        }

        Type bloomType = FindType("UnityEngine.Rendering.Universal.Bloom", "UnityEngine.Rendering.HighDefinition.Bloom");
        object bloom = AddVolumeOverride(profileType, profile, bloomType);
        if (bloom != null)
        {
            SetMember(bloom, "active", true);
            SetVolumeParameter(bloom, "threshold", 0.72f);
            SetVolumeParameter(bloom, "intensity", 1.35f);
            SetVolumeParameter(bloom, "scatter", 0.62f);
            SetVolumeParameter(bloom, "tint", new Color(1f, 0.55f, 0.32f, 1f));
        }

        Type colorAdjustmentsType = FindType("UnityEngine.Rendering.Universal.ColorAdjustments");
        object colorAdjustments = AddVolumeOverride(profileType, profile, colorAdjustmentsType);
        if (colorAdjustments != null)
        {
            SetMember(colorAdjustments, "active", true);
            SetVolumeParameter(colorAdjustments, "postExposure", -0.45f);
            SetVolumeParameter(colorAdjustments, "contrast", 34f);
            SetVolumeParameter(colorAdjustments, "saturation", -18f);
            SetVolumeParameter(colorAdjustments, "colorFilter", new Color(0.88f, 0.93f, 1f, 1f));
        }

        Type vignetteType = FindType("UnityEngine.Rendering.Universal.Vignette", "UnityEngine.Rendering.HighDefinition.Vignette");
        object vignette = AddVolumeOverride(profileType, profile, vignetteType);
        if (vignette != null)
        {
            SetMember(vignette, "active", true);
            SetVolumeParameter(vignette, "intensity", 0.42f);
            SetVolumeParameter(vignette, "smoothness", 0.72f);
            SetVolumeParameter(vignette, "color", Color.black);
        }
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
        int sampleRate = GetProceduralAudioSampleRate();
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
        int sampleRate = GetProceduralAudioSampleRate();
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
        int sampleRate = GetProceduralAudioSampleRate();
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
        int sampleRate = GetProceduralAudioSampleRate();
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

    private static int GetProceduralAudioSampleRate()
    {
        int outputSampleRate = AudioSettings.outputSampleRate > 0
            ? AudioSettings.outputSampleRate
            : MaxProceduralAudioSampleRate;

        return Mathf.Clamp(outputSampleRate, 11025, MaxProceduralAudioSampleRate);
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

    private static object AddVolumeOverride(Type profileType, ScriptableObject profile, Type overrideType)
    {
        if (profileType == null || profile == null || overrideType == null)
        {
            return null;
        }

        MethodInfo addMethod = profileType.GetMethod("Add", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(Type), typeof(bool) }, null);
        return addMethod != null ? addMethod.Invoke(profile, new object[] { overrideType, true }) : null;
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

    private struct AudioListenerState
    {
        public readonly AudioListener listener;
        public readonly bool wasEnabled;

        public AudioListenerState(AudioListener listener, bool wasEnabled)
        {
            this.listener = listener;
            this.wasEnabled = wasEnabled;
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
