using UnityEngine;
using System.Collections;

public class KnifeSwing : MonoBehaviour
{
    public float damage = 50f;
    public float range = 2f;
    public float swingRate = 0.5f;
    public Animator animator;
    
    private float nextSwingTime;
    private int shootableMask;

    void Awake()
    {
        shootableMask = LayerMask.GetMask("Shootable");
        if (animator == null) animator = GetComponentInParent<Animator>();
    }

    void Update()
    {
        if (Input.GetButtonDown("Fire1") && Time.time >= nextSwingTime && Time.timeScale != 0)
        {
            Swing();
        }
    }

    void Swing()
    {
        nextSwingTime = Time.time + swingRate;
        
        if (animator != null) animator.SetTrigger("Swing");
        
        RaycastHit hit;
        if (Physics.Raycast(transform.position, transform.forward, out hit, range, shootableMask))
        {
            EnemyHealth enemyHealth = hit.collider.GetComponent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage((int)damage, hit.point);
            }
        }
    }
}
