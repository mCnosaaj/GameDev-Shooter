using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerProgression : MonoBehaviour
{
    [SerializeField] private int scorePerLevel = 1000;
    [SerializeField] private int damagePerLevel = 2;
    [SerializeField] private float speedPerLevel = 0.15f;
    [SerializeField] private int healthPerLevel = 5;
    [SerializeField] private bool debugProgression = true;

    private int currentLevel;
    private PlayerShooting shooting;
    private PlayerMovement movement;
    private PlayerHealth health;
    private static bool sceneHookRegistered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        AttachToPlayer();

        if (!sceneHookRegistered)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            sceneHookRegistered = true;
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToPlayer();
    }

    private static void AttachToPlayer()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null && player.GetComponent<PlayerProgression>() == null)
        {
            player.AddComponent<PlayerProgression>();
        }
    }

    private void Awake()
    {
        shooting = GetComponentInChildren<PlayerShooting>();
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
    }

    private void Update()
    {
        if (scorePerLevel <= 0)
        {
            return;
        }

        int targetLevel = ScoreManager.score / scorePerLevel;
        while (currentLevel < targetLevel)
        {
            currentLevel++;
            ApplyLevelReward(currentLevel);
        }
    }

    private void ApplyLevelReward(int level)
    {
        if (shooting != null)
        {
            shooting.damagePerShot += damagePerLevel;
        }

        if (movement != null)
        {
            movement.speed += speedPerLevel;
        }

        if (health != null)
        {
            health.startingHealth += healthPerLevel;
            health.currentHealth = Mathf.Min(health.currentHealth + healthPerLevel, health.startingHealth);
            if (health.healthSlider != null)
            {
                health.healthSlider.maxValue = health.startingHealth;
                health.healthSlider.value = health.currentHealth;
            }
        }

        if (debugProgression)
        {
            Debug.Log($"Player progression level {level}: damage +{damagePerLevel}, speed +{speedPerLevel}, health +{healthPerLevel}.", this);
        }
    }
}
