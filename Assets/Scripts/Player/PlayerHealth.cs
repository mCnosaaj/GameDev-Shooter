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

    void Update()
    {
        float healthPercent = (float)currentHealth / startingHealth * 100f;

        //Jika terkena damaage
        if (damaged)
        {
            //Merubah warna gambar menjadi value dari flashColour
            damageImage.color = flashColour;
            // Shake the health slider
            if (healthSlider != null) StartCoroutine(ShakeUI(healthSlider.GetComponent<RectTransform>()));
        }
        else if (healthPercent <= lowHealthThreshold && currentHealth > 0)
        {
            // Pulse red tint when health is low
            pulseTimer += Time.deltaTime * 2f;
            float alpha = (Mathf.Sin(pulseTimer * 5f) + 1f) / 2f * 0.15f;
            damageImage.color = new Color(lowHealthColor.r, lowHealthColor.g, lowHealthColor.b, 0.05f + alpha);
            
            // Trigger heartbeat sound logic here if needed
        }
        else
        {
            //Fade out damage image
            damageImage.color = Color.Lerp(damageImage.color, Color.clear, flashSpeed * Time.deltaTime);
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
    }


    //fungsi untuk mendapatkan damage
    public void TakeDamage(int amount)
    {
        damaged = true;

        //mengurangi health
        currentHealth -= amount;

        //Merubah tampilan dari health slider
        healthSlider.value = currentHealth;

        //Memainkan suara ketika terkena damage
        playerAudio.Play();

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
        if (newHealth >= 100)
        {
            currentHealth = 100;
        }
        else
        {
            currentHealth = newHealth;
        }

        //Merubah tampilan dari health slider
        healthSlider.value = currentHealth;
    }


    void Death()
    {
        isDead = true;

        playerShooting.DisableEffects ();

        //mentrigger animasi Die
        anim.SetTrigger("Die");

        //Memainkan suara ketika mati
        playerAudio.clip = deathClip;
        playerAudio.Play();

        //mematikan script player movement
        playerMovement.enabled = false;

        playerShooting.enabled = false;
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        MainMenuController.SkipNextGameplayMenu();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
