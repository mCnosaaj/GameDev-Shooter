using UnityEngine;

public class FearGrenade : MonoBehaviour
{
    public float delay = 3f;
    public float radius = 8f;
    public float fearDuration = 5f;
    public GameObject explosionEffect;
    public AudioClip explosionSound;

    float timer;
    bool exploded = false;

    void Start()
    {
        timer = delay;
    }

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer <= 0f && !exploded)
        {
            Explode();
            exploded = true;
        }
    }

    void Explode()
    {
        // Visuals
        if (explosionEffect) Instantiate(explosionEffect, transform.position, transform.rotation);
        
        // Audio
        AudioSource.PlayClipAtPoint(explosionSound, transform.position);

        // Flash/Light (handled by particle or temporary light)
        
        // Effects on enemies
        Collider[] colliders = Physics.OverlapSphere(transform.position, radius);
        foreach (Collider hit in colliders)
        {
            EnemyMovement em = hit.GetComponent<EnemyMovement>();
            if (em != null)
            {
                em.SetState(EnemyMovement.EnemyState.Feared, fearDuration);
            }
        }

        Destroy(gameObject, 0.1f);
    }
}
