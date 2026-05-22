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
    public float waveSpawnInterval = 0.45f;
    public bool replaceInvalidWaveEnemies = true;
    public float enemyCullBelowY = -1f;
    public float maxEnemyDistanceFromPlayer = 36f;
    public int spawnAttemptsPerEnemy = 4;
    public float failedSpawnRetryDelay = 0.35f;
    public float stuckEnemyRespawnAfter = 6f;
    public float stuckMoveThreshold = 0.08f;
    public float spawnGraceTime = 1.5f;
    public float waveSpawnTimeout = 30f;

    public int CurrentWave { get; private set; }
    public int EnemiesLeft { get; private set; }
    public bool IsWaveActive { get; private set; }

    private readonly List<EnemyHealth> activeWaveEnemies = new List<EnemyHealth>();
    private readonly Dictionary<EnemyHealth, WaveEnemyWatch> waveEnemyWatches = new Dictionary<EnemyHealth, WaveEnemyWatch>();
    private int enemiesRemainingToSpawn;
    private bool isSpawning;
    private float countRefreshTimer;
    private float currentHealthMultiplier = 1f;
    private float currentScoreMultiplier = 1f;
    private float currentSpeedMultiplier = 1f;

    void Awake()
    {
        DisableSceneMarkerEnemyComponents();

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
        DisableSceneMarkerEnemyComponents();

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
        Debug.Log($"[WaveManager] WaveRoutine running. useWaveDirector: {useWaveDirector}", this);
        yield return new WaitUntil(() => Time.timeScale > 0f && IsPlayerAlive());

        int wave = 1;

        while (IsPlayerAlive())
        {
            activeWaveEnemies.Clear();
            waveEnemyWatches.Clear();
            CurrentWave = wave;
            IsWaveActive = true;
            isSpawning = true;

            int enemiesToSpawn = Mathf.Max(0, startingEnemiesPerWave + (wave - 1) * enemiesAddedPerWave);
            currentHealthMultiplier = 1f + (wave - 1) * healthMultiplierPerWave;
            currentScoreMultiplier = 1f + (wave - 1) * scoreMultiplierPerWave;
            currentSpeedMultiplier = 1f + (wave - 1) * speedMultiplierPerWave;
            float waveSpawnDelay = Mathf.Min(
                Mathf.Max(0.05f, waveSpawnInterval),
                Mathf.Max(minimumWaveSpawnDelay, spawnTime - (wave - 1) * spawnDelayReductionPerWave));

            int spawned = 0;
            enemiesRemainingToSpawn = enemiesToSpawn;
            RefreshEnemiesLeft();

            Debug.Log($"[WaveManager] Starting Wave {wave}", this);
            Debug.Log($"[WaveManager] Starting Wave {wave} - spawning {enemiesToSpawn} enemies. " +
                      $"(Health x{currentHealthMultiplier:0.##}, Speed x{currentSpeedMultiplier:0.##})", this);

            float spawnDeadline = Time.time + waveSpawnTimeout;
            while (spawned < enemiesToSpawn && IsPlayerAlive())
            {
                if (Time.timeScale <= 0f)
                {
                    yield return null;
                    continue;
                }

                if (Time.time > spawnDeadline)
                {
                    Debug.LogWarning($"[WaveManager] Wave {wave} spawn timed out after {waveSpawnTimeout}s " +
                                     $"({spawned}/{enemiesToSpawn} spawned). Forcing wave into clear phase. " +
                                     "Check NavMesh baking and spawn point setup.", this);
                    enemiesRemainingToSpawn = 0;
                    break;
                }

                bool spawnedThisTick = false;
                if (maxAliveEnemies <= 0 || GetCurrentAliveEnemyCount() < maxAliveEnemies)
                {
                    GameObject enemy = SpawnOneEnemy(currentHealthMultiplier, currentScoreMultiplier, currentSpeedMultiplier);
                    if (enemy != null)
                    {
                        RegisterWaveEnemy(enemy);
                        enemiesRemainingToSpawn = Mathf.Max(0, enemiesRemainingToSpawn - 1);
                        spawned++;
                        spawnedThisTick = true;
                        RefreshEnemiesLeft();
                        Debug.Log($"[WaveManager] Spawned enemy {spawned}/{enemiesToSpawn}", this);
                    }
                }

                if (!spawnedThisTick)
                {
                    RefreshEnemiesLeft();
                }

                yield return new WaitForSeconds(spawnedThisTick ? waveSpawnDelay : failedSpawnRetryDelay);
            }

            isSpawning = false;
            enemiesRemainingToSpawn = Mathf.Max(0, enemiesRemainingToSpawn);
            RefreshEnemiesLeft();
            Debug.Log($"[WaveManager] Enemies Left: {EnemiesLeft}", this);

            while (IsPlayerAlive())
            {
                RefreshEnemiesLeft();
                if (EnemiesLeft <= 0)
                {
                    break;
                }

                yield return new WaitForSeconds(0.1f);
            }

            if (!IsPlayerAlive())
            {
                break;
            }

            Debug.Log($"[WaveManager] Enemies Left: {EnemiesLeft}", this);
            Debug.Log($"[WaveManager] Wave {wave} cleared! Next wave in {waveRestTime:0.#}s.", this);
            IsWaveActive = false;
            EnemiesLeft = 0;

            yield return WaitForWaveRestTime();
            wave++;
        }

        IsWaveActive = false;
        isSpawning = false;
    }

    private IEnumerator WaitForWaveRestTime()
    {
        float remaining = Mathf.Max(0f, waveRestTime);
        while (remaining > 0f && IsPlayerAlive())
        {
            if (Time.timeScale > 0f)
            {
                remaining -= Time.unscaledDeltaTime;
            }

            yield return null;
        }
    }

    private void DisableSceneMarkerEnemyComponents()
    {
        // Some scene versions accidentally kept EnemyHealth/colliders/tag on the
        // EnemyManager marker. If it gets shot, the manager can die and stop waves.
        if (CompareTag("Enemy"))
        {
            gameObject.tag = "Untagged";
        }

        foreach (EnemyHealth markerHealth in GetComponents<EnemyHealth>())
        {
            markerHealth.currentHealth = 0;
            markerHealth.enabled = false;
        }

        foreach (EnemyAttack markerAttack in GetComponents<EnemyAttack>())
        {
            markerAttack.enabled = false;
        }

        foreach (EnemyMovement markerMovement in GetComponents<EnemyMovement>())
        {
            markerMovement.enabled = false;
        }

        foreach (Collider markerCollider in GetComponents<Collider>())
        {
            markerCollider.enabled = false;
        }
    }

    private void RefreshEnemiesLeft()
    {
        PruneWaveEnemyList();
        EnemiesLeft = Mathf.Max(0, enemiesRemainingToSpawn) + GetActiveWaveEnemyCount();
    }

    public void OnEnemyKilled(EnemyHealth enemy)
    {
        if (!useWaveDirector || enemy == null)
        {
            return;
        }

        Debug.Log($"[WaveManager] Enemy killed: {enemy.name}", enemy);
        waveEnemyWatches.Remove(enemy);
        activeWaveEnemies.Remove(enemy);
        RefreshEnemiesLeft();
        Debug.Log($"[WaveManager] Enemies Left: {EnemiesLeft}", this);
    }

    private void RegisterWaveEnemy(GameObject enemyObject)
    {
        EnemyHealth enemyHealth = enemyObject != null ? enemyObject.GetComponent<EnemyHealth>() : null;
        if (enemyHealth == null)
        {
            Debug.LogWarning($"Spawned enemy '{enemyObject?.name}' has no EnemyHealth, so it will not be counted in the wave.", enemyObject);
            return;
        }

        enemyHealth.SetWaveManager(this);

        if (!activeWaveEnemies.Contains(enemyHealth))
        {
            activeWaveEnemies.Add(enemyHealth);
            waveEnemyWatches[enemyHealth] = new WaveEnemyWatch(enemyHealth.transform.position, Time.time);
            Debug.Log($"[WaveManager] Registered: {enemyHealth.name} at {enemyHealth.transform.position}. Tracking: {activeWaveEnemies.Count}.", enemyHealth);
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
                    int aliveAfter = GetActiveWaveEnemyCount();
                    Debug.Log($"[WaveManager] Enemy removed. Alive: {aliveAfter} | To spawn: {Mathf.Max(0, enemiesRemainingToSpawn)}", enemy);
                }

                activeWaveEnemies.RemoveAt(i);
                continue;
            }

            bool pathInvalid = IsInvalidWaveEnemy(enemy);
            bool stuck = !pathInvalid && IsStuckWaveEnemy(enemy);
            if (pathInvalid || stuck)
            {
                Debug.LogWarning($"Wave enemy '{enemy.name}' {(stuck ? "stuck" : "unreachable")} at {enemy.transform.position}. Removing.", enemy);
                ObjectPoolManager.Release(enemy.gameObject);
                waveEnemyWatches.Remove(enemy);
                activeWaveEnemies.RemoveAt(i);
                if (pathInvalid) invalidEnemies++;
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
                    Debug.Log($"Replacement wave enemy spawned for unreachable enemy {i + 1}/{invalidEnemies}.", replacement);
                }
                else
                {
                    Debug.LogWarning($"Replacement wave enemy failed for unreachable enemy {i + 1}/{invalidEnemies}.", this);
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

        if (waveEnemyWatches.TryGetValue(enemy, out WaveEnemyWatch graceWatch) &&
            Time.time - graceWatch.spawnTime < spawnGraceTime)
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

    private bool IsPlayerAlive()
    {
        return playerHealth != null && playerHealth.currentHealth > 0;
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
        public float spawnTime;

        public WaveEnemyWatch(Vector3 position, float time)
        {
            lastPosition = position;
            lastCheckTime = time;
            stuckTimer = 0f;
            spawnTime = time;
        }
    }
}
