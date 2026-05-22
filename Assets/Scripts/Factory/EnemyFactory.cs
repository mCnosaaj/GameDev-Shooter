using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyFactory : MonoBehaviour, IFactory
{
    [SerializeField]
    public GameObject[] enemyPrefab;
    public Transform[] spawnPoints;
    public bool useObjectPooling = true;
    public bool randomizeSpawnPoint = true;
    public float navMeshSampleRadius = 4f;
    public bool validateSpawnPoints = true;
    public bool requireReachablePathToPlayer = true;
    public float minSpawnDistanceFromPlayer = 5f;
    public float maxSpawnDistanceFromPlayer = 28f;
    public float fallbackMinRadius = 6f;
    public float fallbackMaxRadius = 14f;
    public float groundProbeHeight = 8f;
    public float groundProbeDistance = 18f;
    public float spawnClearRadius = 0.45f;
    public float spawnClearHeight = 0.85f;
    public int fallbackSpawnAttempts = 32;
    public bool preferDynamicSpawnNearPlayer = true;
    public bool allowEmergencySpawn = true;
    public int emergencySpawnAttempts = 24;
    public float emergencyClearRadius = 0.2f;
    public bool forceSpawnedEnemiesToChase = true;
    public bool drawSpawnGizmos = true;

    private Transform player;

    private void Awake()
    {
        CleanSpawnPointMarkers();
        CachePlayer();
    }

    public GameObject FactoryMethod(int tag)
    {
        return FactoryMethod(tag, 1f, 1f, 1f);
    }

    public GameObject FactoryMethod(int tag, float healthMultiplier, float scoreMultiplier)
    {
        return FactoryMethod(tag, healthMultiplier, scoreMultiplier, 1f);
    }

    public GameObject FactoryMethod(int tag, float healthMultiplier, float scoreMultiplier, float speedMultiplier)
    {
        if (enemyPrefab == null || enemyPrefab.Length == 0)
        {
            Debug.LogWarning("EnemyFactory cannot spawn: no enemy prefabs are assigned.", this);
            return null;
        }
        
        // Clamp tag to available prefabs
        tag = Mathf.Clamp(tag, 0, enemyPrefab.Length - 1);
        GameObject prefab = enemyPrefab[tag];
        if (prefab == null)
        {
            Debug.LogWarning($"EnemyFactory cannot spawn enemy index {tag}: prefab is missing.", this);
            return null;
        }
        
        if (!TryResolveSpawnPose(tag, out Vector3 pos, out Quaternion rot, out string spawnSource))
        {
            Debug.LogWarning("EnemyFactory could not find a safe spawn position. Enemy spawn skipped.", this);
            return null;
        }

        GameObject enemy = useObjectPooling ? ObjectPoolManager.Spawn(prefab, pos, rot) : Instantiate(prefab, pos, rot);
        if (enemy != null)
        {
            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
            if (agent != null && !agent.enabled)
            {
                agent.enabled = true;
            }

            if (agent != null && agent.enabled)
            {
                agent.Warp(pos);
            }

            EnemyHealth enemyHealth = enemy.GetComponent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.ApplyDifficulty(healthMultiplier, scoreMultiplier);
            }

            EnemyMovement movement = enemy.GetComponent<EnemyMovement>();
            if (movement != null)
            {
                movement.ApplyDifficulty(speedMultiplier);
                if (forceSpawnedEnemiesToChase)
                {
                    movement.SetState(EnemyMovement.EnemyState.Chase);
                }
            }

            Debug.Log($"EnemyFactory spawned {prefab.name} at {pos} from {spawnSource}.", this);
        }
        else
        {
            Debug.LogWarning($"EnemyFactory failed to spawn {prefab.name}.", this);
        }

        return enemy;
    }

    private bool TryResolveSpawnPose(int tag, out Vector3 position, out Quaternion rotation, out string spawnSource)
    {
        position = transform.position;
        rotation = transform.rotation;
        spawnSource = "Factory fallback";
        CachePlayer();

        if (preferDynamicSpawnNearPlayer && TryResolveDynamicSpawn(out position, out rotation, out spawnSource))
        {
            return true;
        }

        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            int startIndex = randomizeSpawnPoint ? Random.Range(0, spawnPoints.Length) : Mathf.Clamp(tag, 0, spawnPoints.Length - 1);
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                int spawnIndex = randomizeSpawnPoint ? (startIndex + i) % spawnPoints.Length : Mathf.Min(i, spawnPoints.Length - 1);
                Transform spawnPoint = spawnPoints[spawnIndex];
                if (spawnPoint == null)
                {
                    continue;
                }

                if (TryValidateSpawnCandidate(spawnPoint.position, out position))
                {
                    rotation = spawnPoint.rotation;
                    spawnSource = $"{spawnPoint.name} ({spawnIndex})";
                    return true;
                }

                Debug.LogWarning($"Rejected enemy spawn point '{spawnPoint.name}' at {spawnPoint.position}; not safe/reachable.", spawnPoint);
            }
        }

        if (!preferDynamicSpawnNearPlayer && TryResolveDynamicSpawn(out position, out rotation, out spawnSource))
        {
            return true;
        }

        if (allowEmergencySpawn && TryResolveEmergencySpawn(out position, out rotation, out spawnSource))
        {
            return true;
        }

        return false;
    }

    private bool TryResolveDynamicSpawn(out Vector3 position, out Quaternion rotation, out string spawnSource)
    {
        position = transform.position;
        rotation = transform.rotation;
        spawnSource = "runtime fallback";

        // If scene markers are bad, use a safe point around the player on the NavMesh.
        for (int i = 0; i < Mathf.Max(1, fallbackSpawnAttempts); i++)
        {
            Vector3 center = player != null ? player.position : transform.position;
            Vector2 randomCircle = Random.insideUnitCircle.normalized * Random.Range(fallbackMinRadius, fallbackMaxRadius);
            Vector3 candidate = center + new Vector3(randomCircle.x, 0f, randomCircle.y);

            if (TryValidateSpawnCandidate(candidate, out position))
            {
                Vector3 lookDirection = player != null ? player.position - position : transform.forward;
                lookDirection.y = 0f;
                rotation = lookDirection.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookDirection.normalized) : transform.rotation;
                spawnSource = $"runtime fallback attempt {i + 1}";
                return true;
            }
        }

        return false;
    }

    private bool TryResolveEmergencySpawn(out Vector3 position, out Quaternion rotation, out string spawnSource)
    {
        position = transform.position;
        rotation = transform.rotation;
        spawnSource = "emergency fallback";

        Vector3 center = player != null ? player.position : transform.position;
        float minRadius = Mathf.Max(3f, minSpawnDistanceFromPlayer * 0.7f);
        float maxRadius = Mathf.Max(minRadius + 2f, fallbackMaxRadius);

        for (int i = 0; i < Mathf.Max(1, emergencySpawnAttempts); i++)
        {
            Vector2 randomCircle = Random.insideUnitCircle.normalized * Random.Range(minRadius, maxRadius);
            Vector3 candidate = center + new Vector3(randomCircle.x, 0f, randomCircle.y);

            if (!TryProjectToGroundAndNavMesh(candidate, out position))
            {
                continue;
            }

            if (player != null)
            {
                float distanceToPlayer = Vector3.Distance(position, player.position);
                if (distanceToPlayer < minRadius)
                {
                    continue;
                }

                if (requireReachablePathToPlayer && !HasCompletePathToPlayer(position))
                {
                    continue;
                }
            }

            if (!HasEmergencyClearance(position))
            {
                continue;
            }

            Vector3 lookDirection = player != null ? player.position - position : transform.forward;
            lookDirection.y = 0f;
            rotation = lookDirection.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookDirection.normalized) : transform.rotation;
            spawnSource = $"emergency fallback attempt {i + 1}";
            Debug.LogWarning($"EnemyFactory used emergency spawn at {position}. Check scene spawn points if this happens often.", this);
            return true;
        }

        return false;
    }

    private bool TryValidateSpawnCandidate(Vector3 candidate, out Vector3 position)
    {
        position = candidate;

        if (!validateSpawnPoints)
        {
            return true;
        }

        if (!TryProjectToGroundAndNavMesh(candidate, out position))
        {
            return false;
        }

        if (player != null)
        {
            float distanceToPlayer = Vector3.Distance(position, player.position);
            if (distanceToPlayer < minSpawnDistanceFromPlayer || distanceToPlayer > maxSpawnDistanceFromPlayer)
            {
                return false;
            }

            if (requireReachablePathToPlayer && !HasCompletePathToPlayer(position))
            {
                return false;
            }
        }

        return HasEnoughClearance(position);
    }

    private bool TryProjectToGroundAndNavMesh(Vector3 candidate, out Vector3 position)
    {
        position = candidate;

        if (NavMesh.SamplePosition(candidate, out NavMeshHit navHit, navMeshSampleRadius, NavMesh.AllAreas))
        {
            position = navHit.position;
        }

        Vector3 rayOrigin = position + Vector3.up * groundProbeHeight;
        float rayDistance = groundProbeHeight + groundProbeDistance;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit groundHit, rayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position = groundHit.point;
        }

        if (!NavMesh.SamplePosition(position, out navHit, navMeshSampleRadius, NavMesh.AllAreas))
        {
            return false;
        }

        position = navHit.position;
        return position.y > -0.5f;
    }

    private bool HasCompletePathToPlayer(Vector3 position)
    {
        if (player == null)
        {
            return true;
        }

        if (!NavMesh.SamplePosition(player.position, out NavMeshHit playerHit, navMeshSampleRadius, NavMesh.AllAreas))
        {
            return true;
        }

        NavMeshPath path = new NavMeshPath();
        if (!NavMesh.CalculatePath(position, playerHit.position, NavMesh.AllAreas, path))
        {
            return false;
        }

        return path.status == NavMeshPathStatus.PathComplete;
    }

    private bool HasEnoughClearance(Vector3 position)
    {
        Collider[] blockers = Physics.OverlapSphere(position + Vector3.up * spawnClearHeight, spawnClearRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider blocker in blockers)
        {
            if (blocker == null || IsSpawnMarkerCollider(blocker))
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private bool HasEmergencyClearance(Vector3 position)
    {
        Collider[] blockers = Physics.OverlapSphere(position + Vector3.up * spawnClearHeight, emergencyClearRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider blocker in blockers)
        {
            if (blocker == null || IsSpawnMarkerCollider(blocker))
            {
                continue;
            }

            if (blocker.GetComponentInParent<EnemyHealth>() != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private bool IsSpawnMarkerCollider(Collider target)
    {
        if (spawnPoints == null || target == null)
        {
            return false;
        }

        foreach (Transform spawnPoint in spawnPoints)
        {
            if (spawnPoint != null && (target.transform == spawnPoint || target.transform.IsChildOf(spawnPoint)))
            {
                return true;
            }
        }

        return false;
    }

    private void CleanSpawnPointMarkers()
    {
        if (spawnPoints == null)
        {
            return;
        }

        foreach (Transform spawnPoint in spawnPoints)
        {
            if (spawnPoint == null)
            {
                continue;
            }

            foreach (EnemyHealth markerHealth in spawnPoint.GetComponents<EnemyHealth>())
            {
                markerHealth.currentHealth = 0;
                markerHealth.enabled = false;
                Debug.LogWarning($"Disabled EnemyHealth on spawn marker '{spawnPoint.name}' so it is not counted as a living enemy.", spawnPoint);
            }

            foreach (EnemyMovement markerMovement in spawnPoint.GetComponents<EnemyMovement>())
            {
                markerMovement.enabled = false;
            }

            foreach (EnemyAttack markerAttack in spawnPoint.GetComponents<EnemyAttack>())
            {
                markerAttack.enabled = false;
            }

            foreach (Collider markerCollider in spawnPoint.GetComponents<Collider>())
            {
                markerCollider.enabled = false;
            }

            if (spawnPoint.CompareTag("Enemy"))
            {
                spawnPoint.tag = "Untagged";
            }
        }
    }

    private void CachePlayer()
    {
        if (player != null)
        {
            return;
        }

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            player = playerObject.transform;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawSpawnGizmos || spawnPoints == null)
        {
            return;
        }

        Gizmos.color = new Color(0.2f, 1f, 0.45f, 0.85f);
        foreach (Transform spawnPoint in spawnPoints)
        {
            if (spawnPoint == null)
            {
                continue;
            }

            Gizmos.DrawWireSphere(spawnPoint.position, 0.75f);
            Gizmos.DrawLine(spawnPoint.position, spawnPoint.position + Vector3.up * 2f);
        }
    }
}
