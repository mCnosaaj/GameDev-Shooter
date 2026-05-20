using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.AI;

public class EnemyManager : MonoBehaviour
{
    public PlayerHealth playerHealth;
    public float spawnTime = 3f;
    public bool useWaveDirector = false;
    public bool autoEnableWaveMode = true;
    public int startingEnemiesPerWave = 4;
    public int enemiesAddedPerWave = 2;
    public int maxAliveEnemies = 10;
    public float waveRestTime = 5f;
    public float healthMultiplierPerWave = 0.12f;
    public float scoreMultiplierPerWave = 0.1f;
    public float speedMultiplierPerWave = 0.08f;
    public float spawnDelayReductionPerWave = 0.15f;
    public float minimumWaveSpawnDelay = 0.8f;
    public bool replaceInvalidWaveEnemies = true;
    public float enemyCullBelowY = -1f;
    public float maxEnemyDistanceFromPlayer = 60f;
    public int spawnAttemptsPerEnemy = 4;
    public float failedSpawnRetryDelay = 0.35f;
    public float stuckEnemyRespawnAfter = 6f;
    public float stuckMoveThreshold = 0.08f;

    public int CurrentWave { get; private set; }
    public int EnemiesLeft { get; private set; }
    public bool IsWaveActive { get; private set; }

    private readonly List<EnemyHealth> activeWaveEnemies = new List<EnemyHealth>();
    private readonly Dictionary<EnemyHealth, WaveEnemyWatch> waveEnemyWatches = new Dictionary<EnemyHealth, WaveEnemyWatch>();
    private int enemiesRemainingToSpawn;
    private float countRefreshTimer;
    private float currentHealthMultiplier = 1f;
    private float currentScoreMultiplier = 1f;
    private float currentSpeedMultiplier = 1f;

    void Awake()
    {
        // Keep the scene beginner-friendly: this opt-in field enables waves
        // without requiring the existing Level_01 object to be reconfigured.
        if (autoEnableWaveMode)
        {
            useWaveDirector = true;
        }
    }

    [SerializeField]
    EnemyFactory factory;
    IFactory Factory
    {
        get
        {
            return factory as IFactory;
        }
    }

    void Start()
    {
        if (playerHealth == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerHealth = player.GetComponent<PlayerHealth>();
        }

        if (useWaveDirector)
        {
            StartCoroutine(WaveRoutine());
        }
        else
        {
            //Mengeksekusi fungs Spawn setiap beberapa detik sesuai dengan nilai spawnTime
            InvokeRepeating("Spawn", spawnTime, spawnTime);
        }
    }

    private void Update()
    {
        if (!useWaveDirector)
        {
            return;
        }

        countRefreshTimer -= Time.deltaTime;
        if (countRefreshTimer <= 0f)
        {
            countRefreshTimer = 0.2f;
            RefreshEnemiesLeft();
        }
    }


    void Spawn()
    {
        SpawnOneEnemy(1f, 1f, 1f);
    }

    private GameObject SpawnOneEnemy(float healthMultiplier, float scoreMultiplier, float speedMultiplier)
    {
        //Jika player telah mati maka tidak membuat enemy baru
        if (playerHealth == null || playerHealth.currentHealth <= 0f)
        {
            return null;
        }

        if (factory == null || factory.enemyPrefab == null || factory.enemyPrefab.Length == 0)
        {
            Debug.LogWarning("EnemyManager cannot respawn enemies: factory or enemy prefabs are missing.", this);
            return null;
        }

        if (maxAliveEnemies > 0 && GetCurrentAliveEnemyCount() >= maxAliveEnemies)
        {
            Debug.Log($"Enemy spawn delayed: alive cap reached ({GetCurrentAliveEnemyCount()}/{maxAliveEnemies}).", this);
            return null;
        }

        int attempts = Mathf.Max(1, spawnAttemptsPerEnemy);
        for (int i = 0; i < attempts; i++)
        {
            //Mendapatkan nilai random berdasarkan jumlah prefab yang tersedia
            int spawnEnemy = Random.Range(0, factory.enemyPrefab.Length);

            //Memduplikasi enemy
            GameObject enemy = factory.FactoryMethod(spawnEnemy, healthMultiplier, scoreMultiplier, speedMultiplier);
            if (enemy != null)
            {
                Debug.Log($"Enemy respawned: {enemy.name}", this);
                return enemy;
            }
        }

        Debug.LogWarning($"EnemyManager failed to spawn after {attempts} attempts. It will retry shortly.", this);
        return null;
    }

    private IEnumerator WaveRoutine()
    {
        yield return new WaitUntil(() => Time.timeScale > 0f);

        int wave = 1;

        while (playerHealth != null && playerHealth.currentHealth > 0)
        {
            activeWaveEnemies.Clear();
            waveEnemyWatches.Clear();
            CurrentWave = wave;
            IsWaveActive = true;
            int enemiesToSpawn = startingEnemiesPerWave + (wave - 1) * enemiesAddedPerWave;
            currentHealthMultiplier = 1f + (wave - 1) * healthMultiplierPerWave;
            currentScoreMultiplier = 1f + (wave - 1) * scoreMultiplierPerWave;
            currentSpeedMultiplier = 1f + (wave - 1) * speedMultiplierPerWave;
            float waveSpawnDelay = Mathf.Max(minimumWaveSpawnDelay, spawnTime - (wave - 1) * spawnDelayReductionPerWave);

            Debug.Log($"Wave {wave} started: {enemiesToSpawn} enemies.", this);

            int spawned = 0;
            enemiesRemainingToSpawn = enemiesToSpawn;
            RefreshEnemiesLeft();

            while (spawned < enemiesToSpawn && playerHealth != null && playerHealth.currentHealth > 0)
            {
                bool spawnedThisTick = false;
                if (maxAliveEnemies <= 0 || GetCurrentAliveEnemyCount() < maxAliveEnemies)
                {
                    GameObject enemy = SpawnOneEnemy(currentHealthMultiplier, currentScoreMultiplier, currentSpeedMultiplier);
                    if (enemy != null)
                    {
                        RegisterWaveEnemy(enemy);
                        enemiesRemainingToSpawn--;
                        spawned++;
                        spawnedThisTick = true;
                        RefreshEnemiesLeft();
                    }
                }

                if (!spawnedThisTick)
                {
                    RefreshEnemiesLeft();
                    Debug.LogWarning($"Wave {wave} spawn retry pending. Remaining to spawn: {enemiesRemainingToSpawn}, active: {GetActiveWaveEnemyCount()}.", this);
                }

                yield return new WaitForSeconds(spawnedThisTick ? waveSpawnDelay : failedSpawnRetryDelay);
            }

            yield return new WaitUntil(() =>
            {
                RefreshEnemiesLeft();
                return EnemiesLeft == 0 || playerHealth == null || playerHealth.currentHealth <= 0;
            });

            if (playerHealth != null && playerHealth.currentHealth <= 0)
            {
                IsWaveActive = false;
                yield break;
            }

            Debug.Log($"Wave {wave} cleared.", this);
            IsWaveActive = false;
            EnemiesLeft = 0;
            wave++;
            yield return new WaitForSeconds(waveRestTime);
        }
    }

    private void RefreshEnemiesLeft()
    {
        PruneWaveEnemyList();
        EnemiesLeft = Mathf.Max(0, enemiesRemainingToSpawn) + GetActiveWaveEnemyCount();
    }

    private void RegisterWaveEnemy(GameObject enemyObject)
    {
        EnemyHealth enemyHealth = enemyObject != null ? enemyObject.GetComponent<EnemyHealth>() : null;
        if (enemyHealth == null)
        {
            Debug.LogWarning($"Spawned enemy '{enemyObject?.name}' has no EnemyHealth, so it will not be counted in the wave.", enemyObject);
            return;
        }

        if (!activeWaveEnemies.Contains(enemyHealth))
        {
            activeWaveEnemies.Add(enemyHealth);
            waveEnemyWatches[enemyHealth] = new WaveEnemyWatch(enemyHealth.transform.position, Time.time);
            Debug.Log($"Wave enemy registered: {enemyHealth.name} at {enemyHealth.transform.position}. Enemies active: {activeWaveEnemies.Count}.", enemyHealth);
        }
    }

    private void PruneWaveEnemyList()
    {
        int invalidEnemies = 0;

        for (int i = activeWaveEnemies.Count - 1; i >= 0; i--)
        {
            EnemyHealth enemy = activeWaveEnemies[i];
            if (!IsCountableEnemy(enemy))
            {
                if (enemy != null)
                {
                    waveEnemyWatches.Remove(enemy);
                }

                activeWaveEnemies.RemoveAt(i);
                continue;
            }

            if (IsInvalidWaveEnemy(enemy) || IsStuckWaveEnemy(enemy))
            {
                Debug.LogWarning($"Wave enemy '{enemy.name}' became invalid at {enemy.transform.position}. Removing it from the wave count.", enemy);
                ObjectPoolManager.Release(enemy.gameObject);
                waveEnemyWatches.Remove(enemy);
                activeWaveEnemies.RemoveAt(i);
                invalidEnemies++;
            }
        }

        if (invalidEnemies > 0 && replaceInvalidWaveEnemies && IsWaveActive && playerHealth != null && playerHealth.currentHealth > 0)
        {
            for (int i = 0; i < invalidEnemies; i++)
            {
                GameObject replacement = SpawnOneEnemy(currentHealthMultiplier, currentScoreMultiplier, currentSpeedMultiplier);
                if (replacement != null)
                {
                    RegisterWaveEnemy(replacement);
                    Debug.Log($"Replacement wave enemy spawned for invalid enemy {i + 1}/{invalidEnemies}.", replacement);
                }
                else
                {
                    Debug.LogWarning($"Replacement wave enemy failed for invalid enemy {i + 1}/{invalidEnemies}; wave count was repaired so the wave cannot freeze.", this);
                }
            }
        }
    }

    private int GetActiveWaveEnemyCount()
    {
        int count = 0;
        foreach (EnemyHealth enemy in activeWaveEnemies)
        {
            if (IsCountableEnemy(enemy))
            {
                count++;
            }
        }

        return count;
    }

    private int GetCurrentAliveEnemyCount()
    {
        return useWaveDirector ? GetActiveWaveEnemyCount() : CountAliveEnemies();
    }

    private bool IsInvalidWaveEnemy(EnemyHealth enemy)
    {
        if (enemy == null || playerHealth == null)
        {
            return false;
        }

        if (enemy.transform.position.y < enemyCullBelowY)
        {
            return true;
        }

        float distanceToPlayer = Vector3.Distance(enemy.transform.position, playerHealth.transform.position);
        if (distanceToPlayer > maxEnemyDistanceFromPlayer)
        {
            return true;
        }

        NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
        if (agent != null && (!agent.enabled || !agent.isOnNavMesh))
        {
            return true;
        }

        if (agent != null && NavMesh.SamplePosition(playerHealth.transform.position, out NavMeshHit playerHit, 4f, NavMesh.AllAreas))
        {
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(enemy.transform.position, playerHit.position, NavMesh.AllAreas, path))
            {
                return true;
            }

            if (path.status != NavMeshPathStatus.PathComplete)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsStuckWaveEnemy(EnemyHealth enemy)
    {
        if (enemy == null || stuckEnemyRespawnAfter <= 0f)
        {
            return false;
        }

        NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
        if (agent == null || !agent.enabled || !agent.isOnNavMesh || agent.pathPending)
        {
            return false;
        }

        if (!waveEnemyWatches.TryGetValue(enemy, out WaveEnemyWatch watch))
        {
            waveEnemyWatches[enemy] = new WaveEnemyWatch(enemy.transform.position, Time.time);
            return false;
        }

        float dt = Mathf.Max(0f, Time.time - watch.lastCheckTime);
        float moved = Vector3.Distance(enemy.transform.position, watch.lastPosition);
        bool shouldMove = agent.hasPath && agent.remainingDistance > agent.stoppingDistance + 0.35f;
        bool barelyMoving = moved < stuckMoveThreshold && agent.velocity.sqrMagnitude < 0.04f;

        if (shouldMove && barelyMoving)
        {
            watch.stuckTimer += dt;
        }
        else
        {
            watch.stuckTimer = 0f;
        }

        watch.lastPosition = enemy.transform.position;
        watch.lastCheckTime = Time.time;
        waveEnemyWatches[enemy] = watch;

        if (watch.stuckTimer >= stuckEnemyRespawnAfter)
        {
            Debug.LogWarning($"Wave enemy '{enemy.name}' appears stuck for {watch.stuckTimer:0.0}s and will be respawned.", enemy);
            return true;
        }

        return false;
    }

    private bool IsCountableEnemy(EnemyHealth enemy)
    {
        if (enemy == null || !enemy.IsAlive)
        {
            return false;
        }

        // Spawn marker objects in this scene used to have EnemyHealth on them.
        // Real enemies have movement AI; markers should never count toward waves.
        return enemy.GetComponent<EnemyMovement>() != null;
    }

    private int CountAliveEnemies()
    {
        EnemyHealth[] enemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        int count = 0;
        foreach (EnemyHealth enemy in enemies)
        {
            if (IsCountableEnemy(enemy))
            {
                count++;
            }
        }

        return count;
    }

    private struct WaveEnemyWatch
    {
        public Vector3 lastPosition;
        public float lastCheckTime;
        public float stuckTimer;

        public WaveEnemyWatch(Vector3 position, float time)
        {
            lastPosition = position;
            lastCheckTime = time;
            stuckTimer = 0f;
        }
    }
}
