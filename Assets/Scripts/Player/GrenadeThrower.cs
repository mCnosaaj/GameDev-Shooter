using UnityEngine;
using System.Collections;

public class GrenadeThrower : MonoBehaviour
{
    public GameObject grenadePrefab;
    public float throwForce = 15f;
    public float throwRate = 1.0f;
    public AudioClip throwClip;
    
    private float nextThrowTime;
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    void Update()
    {
        if (Input.GetButtonDown("Fire1") && Time.time >= nextThrowTime && Time.timeScale != 0)
        {
            Throw();
        }
    }

    void Throw()
    {
        if (grenadePrefab == null) return;
        
        nextThrowTime = Time.time + throwRate;
        
        GameObject grenade = ObjectPoolManager.Spawn(grenadePrefab, transform.position + transform.forward * 0.5f, transform.rotation);
        if (grenade == null) return;
        Rigidbody rb = grenade.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.AddForce(transform.forward * throwForce, ForceMode.Impulse);
        }

        if (audioSource != null && throwClip != null)
        {
            audioSource.PlayOneShot(throwClip);
        }
    }
}
