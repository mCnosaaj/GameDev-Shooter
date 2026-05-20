using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    public int startingHealth = 100;
    public int currentHealth;
    public Slider healthSlider;
    public Image damageImage;
    public AudioClip deathClip;
    public float flashSpeed = 5f;
    public Color flashColour = new Color(1f, 0f, 0f, 0.1f);


    Animator anim;
    AudioSource playerAudio;
    PlayerMovement playerMovement;
    PlayerShooting playerShooting;
    bool isDead;
    bool damaged;
    private Coroutine shakeRoutine;


    void Awake()
    {
        //Mendapatkan refernce komponen
        anim = GetComponent<Animator>();
        playerAudio = GetComponent<AudioSource>();
        playerMovement = GetComponent<PlayerMovement>();

        playerShooting = GetComponentInChildren <PlayerShooting> ();
        currentHealth = startingHealth;
    }


    [Header("Low Health Effects")]
    public float lowHealthThreshold = 25f;
    public Color lowHealthColor = new Color(1f, 0f, 0f, 0.2f);
    public AudioClip heartbeatClip;
    private float pulseTimer;
    private AudioSource heartbeatSource;

    private void Start()
    {
        if (heartbeatClip != null)
        {
            heartbeatSource = gameObject.AddComponent<AudioSource>();
            heartbeatSource.clip = heartbeatClip;
            heartbeatSource.loop = true;
            heartbeatSource.playOnAwake = false;
            heartbeatSource.volume = 0f;
        }
    }

    void Update()
    {
        float healthPercent = (float)currentHealth / startingHealth * 100f;

        //Jika terkena damaage
        if (damaged)
        {
            //Merubah warna gambar menjadi value dari flashColour
            if (damageImage != null) damageImage.color = flashColour;
            // Shake the health slider
            if (healthSlider != null)
            {
                if (shakeRoutine != null) StopCoroutine(shakeRoutine);
                shakeRoutine = StartCoroutine(ShakeUI(healthSlider.GetComponent<RectTransform>()));
            }
        }
        else if (healthPercent <= lowHealthThreshold && currentHealth > 0)
        {
            // Pulse red tint when health is low
            pulseTimer += Time.deltaTime * 2f;
            float alpha = (Mathf.Sin(pulseTimer * 5f) + 1f) / 2f * 0.15f;
            if (damageImage != null) damageImage.color = new Color(lowHealthColor.r, lowHealthColor.g, lowHealthColor.b, 0.05f + alpha);
            
            UpdateHeartbeat(true);
        }
        else
        {
            //Fade out damage image
            if (damageImage != null) damageImage.color = Color.Lerp(damageImage.color, Color.clear, flashSpeed * Time.deltaTime);
            UpdateHeartbeat(false);
        }

        //Set damage to false
        damaged = false;
    }

    IEnumerator ShakeUI(RectTransform rt)
    {
        Vector3 originalPos = rt.anchoredPosition;
        float elapsed = 0f;
        float duration = 0.2f;
        float magnitude = 5f;

        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;
            rt.anchoredPosition = originalPos + new Vector3(x, y, 0);
            elapsed += Time.deltaTime;
            yield return null;
        }
        rt.anchoredPosition = originalPos;
        shakeRoutine = null;
    }


    //fungsi untuk mendapatkan damage
    public void TakeDamage(int amount)
    {
        damaged = true;

        //mengurangi health
        currentHealth -= amount;

        //Merubah tampilan dari health slider
        if (healthSlider != null) healthSlider.value = currentHealth;

        //Memainkan suara ketika terkena damage
        if (playerAudio != null) playerAudio.Play();

        //Memanggil method Death() jika darahnya kurang dari sama dengan 10 dan belu mati
        if (currentHealth <= 0 && !isDead)
        {
            Death();
        }
    }

    // fungsi untuk menambah nyawa
    public void Healing()
    {
        //mengurangi health
        int newHealth = currentHealth + 40;
        if (newHealth >= startingHealth)
        {
            currentHealth = startingHealth;
        }
        else
        {
            currentHealth = newHealth;
        }

        //Merubah tampilan dari health slider
        if (healthSlider != null) healthSlider.value = currentHealth;
    }


    void Death()
    {
        isDead = true;

        if (playerShooting != null) playerShooting.DisableEffects ();

        //mentrigger animasi Die
        if (anim != null) anim.SetTrigger("Die");

        //Memainkan suara ketika mati
        if (playerAudio != null)
        {
            playerAudio.clip = deathClip;
            playerAudio.Play();
        }

        //mematikan script player movement
        if (playerMovement != null) playerMovement.enabled = false;

        if (playerShooting != null) playerShooting.enabled = false;
    }

    private void UpdateHeartbeat(bool shouldPlay)
    {
        if (heartbeatSource == null)
        {
            return;
        }

        if (shouldPlay && !heartbeatSource.isPlaying)
        {
            heartbeatSource.Play();
        }

        heartbeatSource.volume = Mathf.Lerp(heartbeatSource.volume, shouldPlay ? 0.45f : 0f, Time.deltaTime * 5f);
        if (!shouldPlay && heartbeatSource.volume < 0.02f && heartbeatSource.isPlaying)
        {
            heartbeatSource.Stop();
        }
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        MainMenuController.SkipNextGameplayMenu();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
