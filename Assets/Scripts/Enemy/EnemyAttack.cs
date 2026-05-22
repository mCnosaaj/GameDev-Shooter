using UnityEngine;
using System.Collections;

public class EnemyAttack : MonoBehaviour
{
    public float timeBetweenAttacks = 0.5f;
    public int attackDamage = 10;
    public float attackDistance = 2.5f;
    public AudioClip attackClip;
    [Range(0f, 1f)] public float attackVolume = 0.8f;

    Animator anim;
    GameObject player;
    PlayerHealth playerHealth;
    EnemyHealth enemyHealth;
    EnemyMovement enemyMovement;
    AudioSource attackAudio;
    AudioClip generatedAttackClip;
    bool playerInRange;
    float timer;


    void Awake()
    {
        //Mencari game object dengan tag "Player"
        player = GameObject.FindGameObjectWithTag("Player");

        //mendapatkan komponen player health
        if (player != null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        //mendapatkan komponen Animator
        anim = GetComponent<Animator>();

        //Mendapatkan Enemy health
        enemyHealth = GetComponent<EnemyHealth>();
        enemyMovement = GetComponent<EnemyMovement>();
        attackAudio = GetComponent<AudioSource>();
        if (attackAudio == null)
        {
            attackAudio = gameObject.AddComponent<AudioSource>();
            attackAudio.playOnAwake = false;
            attackAudio.spatialBlend = 0.85f;
        }

        if (attackClip == null)
        {
            attackClip = CreateGeneratedAttackClip();
        }
    }

    void OnEnable()
    {
        playerDeadTriggered = false;
        playerInRange = false;
        timer = 0f;
    }

    //Callback jika ada suatu object masuk kedalam trigger
    void OnTriggerEnter(Collider other)
    {
        //Set player in range
        if (player != null && other.gameObject == player && other.isTrigger == false)
        {
            playerInRange = true;
        }
    }

    //Callback jika ada object yang keluar dari trigger
    void OnTriggerExit(Collider other)
    {
        //Set player jika tidak dalam range
        if (player != null && other.gameObject == player)
        {
            playerInRange = false;
        }
    }


    bool playerDeadTriggered = false;

    void Update()
    {
        timer += Time.deltaTime;

        if (timer >= timeBetweenAttacks && playerInRange && CanAttack())
        {
            Attack();
        }

        if (playerHealth != null && playerHealth.currentHealth <= 0 && !playerDeadTriggered)
        {
            playerDeadTriggered = true;
            if (anim != null) anim.SetTrigger("PlayerDead");
        }
    }

    private bool CanAttack()
    {
        if (enemyHealth == null || playerHealth == null)
        {
            return false;
        }

        if (enemyHealth.currentHealth <= 0 || playerHealth.currentHealth <= 0)
        {
            return false;
        }

        if (player != null && Vector3.Distance(transform.position, player.transform.position) > attackDistance)
        {
            return false;
        }

        return enemyMovement == null || enemyMovement.CanAttack();
    }


    void Attack()
    {
        //Reset timer
        timer = 0f;

        //Taking Damage
        if (playerHealth != null && playerHealth.currentHealth > 0)
        {
            if (enemyMovement != null)
            {
                enemyMovement.SetState(EnemyMovement.EnemyState.Attack);
            }

            if (attackAudio != null && attackClip != null)
            {
                attackAudio.PlayOneShot(attackClip, attackVolume);
            }

            playerHealth.TakeDamage(attackDamage);
        }
    }

    private AudioClip CreateGeneratedAttackClip()
    {
        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * 0.14f);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float normalized = i / (float)sampleCount;
            float envelope = Mathf.Exp(-normalized * 11f);
            float growl = Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.3f;
            samples[i] = (growl + Random.Range(-0.18f, 0.18f)) * envelope;
        }

        AudioClip clip = AudioClip.Create("RuntimeEnemyAttack", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
