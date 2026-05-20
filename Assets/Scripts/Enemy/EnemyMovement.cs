using UnityEngine;
using UnityEngine.AI;

public class EnemyMovement : MonoBehaviour
{
    Transform player;
    PlayerHealth playerHealth;
    EnemyHealth enemyHealth;
    NavMeshAgent nav;


    public enum EnemyState { Normal, Patrol, Chase, Attack, Stunned, Feared, Panicked }
    public EnemyState currentState = EnemyState.Normal;

    [Header("Awareness")]
    public float detectionRange = 24f;
    public float attackRange = 2.2f;
    public float patrolRadius = 6f;
    public float fleeDistance = 7f;

    [Header("Movement")]
    public float pathUpdateInterval = 0.2f;
    public float panickedSpeedMultiplier = 0.5f;
    public float stunnedSpeedMultiplier = 0f;
    public float repathIfStuckAfter = 1.25f;
    public float stuckDistanceThreshold = 0.08f;
    
    private float stateTimer;
    private float originalSpeed;
    private float difficultySpeedMultiplier = 1f;
    private float pathUpdateTimer;
    private float stuckTimer;
    private Vector3 patrolDestination;
    private Vector3 lastPosition;

    void Awake()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            player = playerObject.transform;
            playerHealth = playerObject.GetComponent<PlayerHealth>();
        }

        enemyHealth = GetComponent<EnemyHealth>();
        nav = GetComponent<NavMeshAgent>();
        originalSpeed = nav != null ? nav.speed : 0f;
    }

    private void OnEnable()
    {
        stateTimer = 0f;
        pathUpdateTimer = pathUpdateInterval;
        stuckTimer = 0f;
        lastPosition = transform.position;
        currentState = EnemyState.Normal;

        if (nav != null)
        {
            nav.enabled = true;
            nav.speed = originalSpeed * difficultySpeedMultiplier;
            nav.autoRepath = true;
            nav.stoppingDistance = Mathf.Max(nav.stoppingDistance, attackRange * 0.6f);
            nav.angularSpeed = Mathf.Max(nav.angularSpeed, 240f);
            nav.acceleration = Mathf.Max(nav.acceleration, 12f);
            nav.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            if (nav.isOnNavMesh)
            {
                nav.isStopped = false;
            }
        }
    }

    void Update()
    {
        if (stateTimer > 0)
        {
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0)
            {
                SetState(EnemyState.Normal);
            }
        }

        pathUpdateTimer += Time.deltaTime;

        // Check if agent is valid and active
        if (nav == null || !nav.enabled || !nav.isOnNavMesh) return;
        if (player == null || playerHealth == null || enemyHealth == null) return;

        RecoverIfStuck();

        //Pindah ke player position
        if (enemyHealth.currentHealth > 0 && playerHealth.currentHealth > 0)
        {
            if (pathUpdateTimer >= pathUpdateInterval)
            {
                pathUpdateTimer = 0f;
                UpdateDestination();
            }
        }
        else //Stop moving
        {
            nav.isStopped = true;
            nav.enabled = false;
        }
    }

    private void UpdateDestination()
    {
        if (currentState == EnemyState.Stunned)
        {
            nav.isStopped = true;
            return;
        }

        nav.isStopped = false;

        if (currentState == EnemyState.Feared)
        {
            MoveAwayFromPlayer();
            return;
        }

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);
        if (distanceToPlayer <= attackRange)
        {
            SetState(EnemyState.Attack);
            nav.ResetPath();
            return;
        }

        if (distanceToPlayer <= detectionRange || currentState == EnemyState.Chase || currentState == EnemyState.Panicked)
        {
            SetState(currentState == EnemyState.Panicked ? EnemyState.Panicked : EnemyState.Chase);
            SetSafeDestination(player.position);
            return;
        }

        SetState(EnemyState.Patrol);
        Patrol();
    }

    private void MoveAwayFromPlayer()
    {
        Vector3 runDirection = transform.position - player.position;
        if (runDirection.sqrMagnitude < 0.01f)
        {
            runDirection = Random.insideUnitSphere;
            runDirection.y = 0f;
        }

        Vector3 dest = transform.position + runDirection.normalized * fleeDistance;
        if (NavMesh.SamplePosition(dest, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
        {
            SetSafeDestination(hit.position);
        }
    }

    private void Patrol()
    {
        if (patrolDestination == Vector3.zero || Vector3.Distance(transform.position, patrolDestination) < 1f)
        {
            Vector2 offset = Random.insideUnitCircle * patrolRadius;
            Vector3 candidate = transform.position + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, patrolRadius, NavMesh.AllAreas))
            {
                patrolDestination = hit.position;
            }
        }

        SetSafeDestination(patrolDestination);
    }

    public void SetState(EnemyState newState, float duration = 0f)
    {
        if (currentState == newState && duration <= 0f)
        {
            return;
        }

        currentState = newState;
        stateTimer = duration;

        if (nav == null)
        {
            return;
        }

        if (nav.enabled && nav.isOnNavMesh)
        {
            nav.isStopped = newState == EnemyState.Stunned;
        }

        if (newState == EnemyState.Stunned)
        {
            nav.speed = originalSpeed * difficultySpeedMultiplier * stunnedSpeedMultiplier;
        }
        else if (newState == EnemyState.Panicked)
        {
            nav.speed = originalSpeed * difficultySpeedMultiplier * panickedSpeedMultiplier;
        }
        else
        {
            nav.speed = originalSpeed * difficultySpeedMultiplier;
        }
    }

    public bool CanAttack()
    {
        return currentState != EnemyState.Feared && currentState != EnemyState.Stunned && currentState != EnemyState.Panicked;
    }

    public void ApplyDifficulty(float speedMultiplier)
    {
        difficultySpeedMultiplier = Mathf.Max(0.2f, speedMultiplier);
        if (nav != null && nav.enabled)
        {
            nav.speed = originalSpeed * difficultySpeedMultiplier;
        }
    }

    private void SetSafeDestination(Vector3 destination)
    {
        if (nav == null || !nav.enabled || !nav.isOnNavMesh)
        {
            return;
        }

        if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
        {
            nav.SetDestination(hit.position);
        }
    }

    private void RecoverIfStuck()
    {
        if (currentState == EnemyState.Attack || currentState == EnemyState.Stunned || nav.pathPending)
        {
            lastPosition = transform.position;
            stuckTimer = 0f;
            return;
        }

        float movedDistance = Vector3.Distance(transform.position, lastPosition);
        if (nav.hasPath && nav.remainingDistance > nav.stoppingDistance + 0.2f && movedDistance < stuckDistanceThreshold)
        {
            stuckTimer += Time.deltaTime;
        }
        else
        {
            stuckTimer = 0f;
        }

        lastPosition = transform.position;

        if (stuckTimer < repathIfStuckAfter)
        {
            return;
        }

        stuckTimer = 0f;
        patrolDestination = Vector3.zero;

        Vector3 nudge = transform.position + Random.insideUnitSphere * 2f;
        nudge.y = transform.position.y;
        if (NavMesh.SamplePosition(nudge, out NavMeshHit hit, 3f, NavMesh.AllAreas))
        {
            nav.Warp(hit.position);
        }

        UpdateDestination();
    }
}
