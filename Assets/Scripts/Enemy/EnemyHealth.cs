using System.Collections;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    public int startingHealth = 100;
    public int currentHealth;
    public float sinkSpeed = 2.5f;
    public int scoreValue = 10;
    public AudioClip deathClip;
    public GameObject deathEffectPrefab;
    public float deathCleanupDelay = 1.2f;

    [Header("Hit Reactions")]
    public float flinchDuration = 0.15f;
    public float eliteHealthMultiplier = 1f;

    Animator anim;
    AudioSource enemyAudio;
    ParticleSystem hitParticles;
    CapsuleCollider capsuleCollider;
    EnemyMovement enemyMovement;
    bool isDead;
    bool isSinking;
    Coroutine cleanupRoutine;
    private int baseStartingHealth;
    private int baseScoreValue;

    public bool IsAlive => gameObject.activeInHierarchy && !isDead && currentHealth > 0;


    void Awake()
    {
        //Menapatkan reference komponen
        anim = GetComponent<Animator>();
        enemyAudio = GetComponent<AudioSource>();
        hitParticles = GetComponentInChildren<ParticleSystem>();
        capsuleCollider = GetComponent<CapsuleCollider>();
        enemyMovement = GetComponent<EnemyMovement>();
        baseStartingHealth = startingHealth;
        baseScoreValue = scoreValue;

        //Set current health
        ResetEnemy();
    }

    private void OnEnable()
    {
        ResetEnemy();
    }


    void Update()
    {
        //Check jika sinking
        if (isSinking)
        {
            //memindahkan object kebawah
            transform.Translate(-Vector3.up * sinkSpeed * Time.deltaTime);
        }
    }


    public void TakeDamage(int amount, Vector3 hitPoint)
    {
        //Check jika dead
        if (isDead)
            return;

        //play audio
        if (enemyAudio != null && enemyAudio.clip != null) enemyAudio.Play();

        //kurangi health
        currentHealth -= amount;
        if (enemyMovement != null && currentHealth > 0 && flinchDuration > 0f)
        {
            enemyMovement.SetState(EnemyMovement.EnemyState.Stunned, flinchDuration);
        }

        //Ganti posisi particle
        if (hitParticles != null)
        {
            hitParticles.transform.position = hitPoint;
            //Play particle system
            hitParticles.Play();
        }

        //Dead jika health <= 0
        if (currentHealth <= 0)
        {
            Death();
        }
    }

    public void ApplyDifficulty(float healthMultiplier, float scoreMultiplier)
    {
        eliteHealthMultiplier = Mathf.Max(0.1f, healthMultiplier);
        startingHealth = Mathf.Max(1, Mathf.RoundToInt(baseStartingHealth * eliteHealthMultiplier));
        currentHealth = startingHealth;
        scoreValue = Mathf.Max(1, Mathf.RoundToInt(baseScoreValue * Mathf.Max(0.1f, scoreMultiplier)));
    }


    void Death()
    {
        //set isdead
        isDead = true;
        isSinking = false;

        //SetCapcollider ke trigger
        if (capsuleCollider != null) capsuleCollider.isTrigger = true;

        //trigger play animation Dead
        if (anim != null) anim.SetTrigger("Dead");
        SpawnDeathEffect();

        //Play Sound Dead
        if (enemyAudio != null && deathClip != null)
        {
            enemyAudio.clip = deathClip;
            enemyAudio.Play();
        }

        if (cleanupRoutine != null)
        {
            StopCoroutine(cleanupRoutine);
        }

        // Some imported enemy assets do not have animation events. This keeps
        // wave progression stable even when the death animation is missing.
        cleanupRoutine = StartCoroutine(AutoCleanupAfterDeath());
    }

    public void StartSinking()
    {
        if (isSinking)
        {
            return;
        }

        //disable Navmesh Component
        UnityEngine.AI.NavMeshAgent navMeshAgent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (navMeshAgent != null) navMeshAgent.enabled = false;

        //Set rigisbody ke kimematic
        Rigidbody enemyRigidbody = GetComponent<Rigidbody>();
        if (enemyRigidbody != null) enemyRigidbody.isKinematic = true;

        isSinking = true;
        ScoreManager.score += scoreValue;
        ObjectPoolManager.ReleaseAfter(gameObject, 2f);
    }

    private IEnumerator AutoCleanupAfterDeath()
    {
        yield return new WaitForSeconds(deathCleanupDelay);
        StartSinking();
    }

    private void SpawnDeathEffect()
    {
        if (deathEffectPrefab != null)
        {
            GameObject effect = ObjectPoolManager.Spawn(deathEffectPrefab, transform.position + Vector3.up * 0.5f, Quaternion.identity);
            ObjectPoolManager.ReleaseAfter(effect, 2f);
            return;
        }

        GameObject burst = new GameObject("EnemyDeathBurst");
        burst.transform.position = transform.position + Vector3.up * 0.55f;
        ParticleSystem particles = burst.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.45f;
        main.startLifetime = 0.35f;
        main.startSpeed = 2.2f;
        main.startSize = 0.16f;
        main.startColor = new Color(0.35f, 0f, 0.05f, 0.9f);

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;

        particles.Play();
        Destroy(burst, 2f);
    }

    private void ResetEnemy()
    {
        isDead = false;
        isSinking = false;
        cleanupRoutine = null;
        startingHealth = Mathf.Max(1, Mathf.RoundToInt(baseStartingHealth * Mathf.Max(0.1f, eliteHealthMultiplier)));
        scoreValue = baseScoreValue;
        currentHealth = startingHealth;

        if (capsuleCollider != null)
        {
            capsuleCollider.isTrigger = false;
        }

        Rigidbody enemyRigidbody = GetComponent<Rigidbody>();
        if (enemyRigidbody != null)
        {
            enemyRigidbody.isKinematic = false;
        }
    }
}
