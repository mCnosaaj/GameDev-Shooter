using UnityEngine;
using UnityEngine.SceneManagement;

public class CombatAudioDirector : MonoBehaviour
{
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private float calmVolume = 0.45f;
    [SerializeField] private float combatVolume = 0.8f;
    [SerializeField] private float lowHealthVolumeBoost = 0.15f;
    [SerializeField] private float calmPitch = 1f;
    [SerializeField] private float combatPitch = 1.08f;
    [SerializeField] private float smoothing = 2f;
    [SerializeField] private float enemyScanInterval = 0.5f;

    private PlayerHealth playerHealth;
    private static CombatAudioDirector instance;
    private static bool sceneHookRegistered;
    private float enemyScanTimer;
    private int cachedAliveEnemies;
    private AudioClip generatedGameplayMusicClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureDirector();

        if (!sceneHookRegistered)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            sceneHookRegistered = true;
        }
    }

    private static void EnsureDirector()
    {
        if (instance != null)
        {
            return;
        }

        CombatAudioDirector existingDirector = FindFirstObjectByType<CombatAudioDirector>();
        if (existingDirector != null)
        {
            instance = existingDirector;
            return;
        }

        GameObject directorObject = new GameObject("CombatAudioDirector");
        instance = directorObject.AddComponent<CombatAudioDirector>();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureDirector();
        if (instance != null)
        {
            instance.RebindSceneReferences();
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        RebindSceneReferences();
    }

    private void RebindSceneReferences()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            playerHealth = playerObject.GetComponent<PlayerHealth>();
        }
        else
        {
            playerHealth = null;
            return;
        }

        if (musicSource == null)
        {
            GameObject musicObject = GameObject.Find("BackGroundMusic");
            if (musicObject != null)
            {
                musicSource = musicObject.GetComponent<AudioSource>();
            }
        }

        if (musicSource == null)
        {
            GameObject musicObject = new GameObject("BackGroundMusic");
            musicSource = musicObject.AddComponent<AudioSource>();
            musicSource.spatialBlend = 0f;
            musicSource.playOnAwake = false;
        }

        if (musicSource.clip == null)
        {
            musicSource.clip = GetGeneratedGameplayMusic();
        }

        musicSource.loop = true;
        if (!musicSource.isPlaying)
        {
            musicSource.Play();
        }
    }

    private void Update()
    {
        if (musicSource == null)
        {
            return;
        }

        enemyScanTimer -= Time.deltaTime;
        if (enemyScanTimer <= 0f)
        {
            enemyScanTimer = enemyScanInterval;
            cachedAliveEnemies = CountAliveEnemies();
        }

        float intensity = Mathf.Clamp01(cachedAliveEnemies / 8f);

        if (playerHealth != null && playerHealth.startingHealth > 0)
        {
            float healthPercent = (float)playerHealth.currentHealth / playerHealth.startingHealth;
            if (healthPercent <= 0.25f && playerHealth.currentHealth > 0)
            {
                intensity = Mathf.Clamp01(intensity + lowHealthVolumeBoost);
            }
        }

        musicSource.volume = Mathf.Lerp(musicSource.volume, Mathf.Lerp(calmVolume, combatVolume, intensity), smoothing * Time.deltaTime);
        musicSource.pitch = Mathf.Lerp(musicSource.pitch, Mathf.Lerp(calmPitch, combatPitch, intensity), smoothing * Time.deltaTime);
    }

    private int CountAliveEnemies()
    {
        EnemyHealth[] enemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        int count = 0;
        foreach (EnemyHealth enemy in enemies)
        {
            if (enemy != null && enemy.currentHealth > 0)
            {
                count++;
            }
        }

        return count;
    }

    private AudioClip GetGeneratedGameplayMusic()
    {
        if (generatedGameplayMusicClip != null)
        {
            return generatedGameplayMusicClip;
        }

        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int seconds = 6;
        int sampleCount = sampleRate * seconds;
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float lowDrone = Mathf.Sin(2f * Mathf.PI * 54f * t) * 0.18f;
            float pulse = Mathf.Sin(2f * Mathf.PI * 0.42f * t) * 0.08f;
            float tremble = Mathf.Sin(2f * Mathf.PI * 117f * t) * 0.035f;
            samples[i] = (lowDrone + tremble) * (0.7f + pulse);
        }

        generatedGameplayMusicClip = AudioClip.Create("RuntimeHorrorGameplayDrone", sampleCount, 1, sampleRate, false);
        generatedGameplayMusicClip.SetData(samples, 0);
        return generatedGameplayMusicClip;
    }
}
