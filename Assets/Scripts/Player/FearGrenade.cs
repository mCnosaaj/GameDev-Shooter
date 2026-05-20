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
        ResetGrenade();
    }

    private void OnEnable()
    {
        ResetGrenade();
    }

    private void ResetGrenade()
    {
        timer = delay;
        exploded = false;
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
        if (explosionEffect)
        {
            GameObject effect = ObjectPoolManager.Spawn(explosionEffect, transform.position, transform.rotation);
            ObjectPoolManager.ReleaseAfter(effect, 3f);
        }
        
        // Audio
        if (explosionSound != null) AudioSource.PlayClipAtPoint(explosionSound, transform.position);

        // Flash/Light (handled by particle or temporary light)
        
        // Effects on enemies
        Collider[] colliders = Physics.OverlapSphere(transform.position, radius);
        foreach (Collider hit in colliders)
        {
            EnemyMovement em = hit.GetComponentInParent<EnemyMovement>();
            if (em != null)
            {
                em.SetState(EnemyMovement.EnemyState.Feared, fearDuration);
            }
        }

        ObjectPoolManager.ReleaseAfter(gameObject, 0.1f);
    }
}
