using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    Transform player;
    PlayerHealth playerHealth;
    EnemyHealth enemyHealth;
    UnityEngine.AI.NavMeshAgent nav;


    public enum EnemyState { Normal, Feared, Panicked }
    public EnemyState currentState = EnemyState.Normal;
    
    private float stateTimer;
    private float originalSpeed;

    void Awake()
    {
        //Cari game object with tag player
        player = GameObject.FindGameObjectWithTag("Player").transform;

        //Mendapatkan componen reference
        playerHealth = player.GetComponent<PlayerHealth>();
        enemyHealth = GetComponent<EnemyHealth>();
        nav = GetComponent<UnityEngine.AI.NavMeshAgent>();
        
        originalSpeed = nav.speed;
    }


    private float pathUpdateTimer;
    public float pathUpdateInterval = 0.2f;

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

        //Pindah ke player position
        if (enemyHealth.currentHealth > 0 && playerHealth.currentHealth > 0)
        {
            if (pathUpdateTimer >= pathUpdateInterval)
            {
                pathUpdateTimer = 0f;

                if (currentState == EnemyState.Normal)
                {
                    nav.SetDestination(player.position);
                }
                else if (currentState == EnemyState.Feared)
                {
                    // Run away from player
                    Vector3 runDirection = transform.position - player.position;
                    Vector3 dest = transform.position + runDirection.normalized * 5f;
                    
                    // Sample position to ensure it's on NavMesh
                    UnityEngine.AI.NavMeshHit hit;
                    if (UnityEngine.AI.NavMesh.SamplePosition(dest, out hit, 2.0f, UnityEngine.AI.NavMesh.AllAreas))
                    {
                        nav.SetDestination(hit.position);
                    }
                }
            }
            // Panicked state: speed is reduced in SetState
        }
        else //Stop moving
        {
            nav.isStopped = true;
            nav.enabled = false;
        }
    }

    public void SetState(EnemyState newState, float duration = 0f)
    {
        currentState = newState;
        stateTimer = duration;

        if (newState == EnemyState.Panicked)
        {
            nav.speed = originalSpeed * 0.5f; // Slow down
        }
        else
        {
            nav.speed = originalSpeed;
        }
    }
}