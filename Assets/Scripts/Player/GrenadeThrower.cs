using UnityEngine;
using System.Collections;

public class GrenadeThrower : MonoBehaviour
{
    public GameObject grenadePrefab;
    public float throwForce = 15f;
    public float throwRate = 1.0f;
    
    private float nextThrowTime;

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
        
        GameObject grenade = Instantiate(grenadePrefab, transform.position + transform.forward * 0.5f, transform.rotation);
        Rigidbody rb = grenade.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.AddForce(transform.forward * throwForce, ForceMode.Impulse);
        }
    }
}
