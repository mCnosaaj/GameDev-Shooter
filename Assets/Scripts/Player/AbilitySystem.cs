using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class AbilitySystem : MonoBehaviour
{
    [Header("Fear Grenade")]
    public GameObject grenadePrefab;
    public float grenadeCooldown = 12f;
    private float grenadeTimer;

    [Header("Laser Cannon")]
    public Transform laserMuzzle;
    public LineRenderer laserLine;
    public float laserDamage = 50f;
    public float laserOverheatTime = 4f;
    public float laserCooldown = 5f;
    private float laserTimer;
    private float overheatProgress;
    private bool isOverheated;

    [Header("Scare Bomb")]
    public float scareBombRadius = 10f;
    public float scareBombCooldown = 15f;
    private float scareBombTimer;

    private FirstPersonController fpController;

    void Awake()
    {
        fpController = GetComponent<FirstPersonController>();
        if (laserLine) laserLine.enabled = false;
        
        if (laserMuzzle == null)
        {
            PlayerShooting ps = GetComponentInChildren<PlayerShooting>();
            if (ps != null) laserMuzzle = ps.transform;
        }
    }

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip scareBombClip;
    public AudioClip laserClip;

    [Header("Visuals")]
    public GameObject scareBombPulseEffect;
    public Light abilityFlashLight;

    void Start()
    {
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
    }

    private void Update()
    {
        grenadeTimer -= Time.deltaTime;
        scareBombTimer -= Time.deltaTime;
        
        if (Input.GetKeyDown(KeyCode.G) && grenadeTimer <= 0)
        {
            ThrowGrenade();
        }

        if (Input.GetKeyDown(KeyCode.Q) && scareBombTimer <= 0)
        {
            UseScareBomb();
        }

        HandleLaser();
    }

    private void ThrowGrenade()
    {
        if (grenadePrefab == null) return;
        grenadeTimer = grenadeCooldown;

        bool isFP = fpController != null && fpController.IsFirstPerson();
        Vector3 spawnPos = transform.position + transform.forward * 1.5f;
        
        // Use muzzle point for spawn if available
        PlayerShooting ps = GetComponentInChildren<PlayerShooting>();
        if (ps != null)
        {
            Transform m = (isFP && ps.fpMuzzlePoint != null) ? ps.fpMuzzlePoint : ps.muzzlePoint;
            if (m != null) spawnPos = m.position;
        }

        GameObject grenade = ObjectPoolManager.Spawn(grenadePrefab, spawnPos, transform.rotation);
        Rigidbody rb = grenade.GetComponent<Rigidbody>();
        if (rb)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.AddForce(transform.forward * 15f, ForceMode.Impulse);
        }
        StartCoroutine(FlashMuzzle());
    }

    private void UseScareBomb()
    {
        scareBombTimer = scareBombCooldown;
        if (audioSource && scareBombClip) audioSource.PlayOneShot(scareBombClip);
        if (scareBombPulseEffect)
        {
            GameObject pulse = ObjectPoolManager.Spawn(scareBombPulseEffect, transform.position, Quaternion.identity);
            ObjectPoolManager.ReleaseAfter(pulse, 3f);
        }
        
        Collider[] hits = Physics.OverlapSphere(transform.position, scareBombRadius);
        foreach (var hit in hits)
        {
            EnemyMovement em = hit.GetComponentInParent<EnemyMovement>();
            if (em) em.SetState(EnemyMovement.EnemyState.Feared, 6f);
        }
        StartCoroutine(FlashMuzzle());
    }

    private IEnumerator FlashMuzzle()
    {
        if (abilityFlashLight)
        {
            abilityFlashLight.enabled = true;
            yield return new WaitForSeconds(0.1f);
            abilityFlashLight.enabled = false;
        }
    }

    private float laserDamageAccumulator;

    private void HandleLaser()
    {
        if (isOverheated)
        {
            laserTimer -= Time.deltaTime;
            if (laserTimer <= 0) isOverheated = false;
            if (laserLine != null) laserLine.enabled = false;
            return;
        }

        if (Input.GetButton("Fire2")) // Right click for Laser
        {
            overheatProgress += Time.deltaTime;
            if (laserLine != null) laserLine.enabled = true;
            
            laserDamageAccumulator += laserDamage * Time.deltaTime;
            int damageThisFrame = 0;
            if (laserDamageAccumulator >= 1f)
            {
                damageThisFrame = Mathf.FloorToInt(laserDamageAccumulator);
                laserDamageAccumulator -= damageThisFrame;
            }

            // Set laser points
            bool isFP = fpController != null && fpController.IsFirstPerson();
            
            // Get correct visual origin from PlayerShooting muzzle points
            Transform currentMuzzle = null;
            PlayerShooting ps = GetComponentInChildren<PlayerShooting>();
            if (ps != null)
            {
                currentMuzzle = (isFP && ps.fpMuzzlePoint != null) ? ps.fpMuzzlePoint : ps.muzzlePoint;
            }

            Vector3 visualOrigin = currentMuzzle ? currentMuzzle.position : transform.position;
            Vector3 direction = transform.forward;
            Vector3 rayOrigin = transform.position + Vector3.up * 1.5f;

            if (isFP && fpController.fpCamera != null)
            {
                rayOrigin = fpController.fpCamera.transform.position;
                direction = fpController.fpCamera.transform.forward;
            }

            if (laserLine != null) laserLine.SetPosition(0, visualOrigin);
            
            RaycastHit[] hits = Physics.RaycastAll(rayOrigin, direction, 100f);
            foreach (var hit in hits)
            {
                EnemyHealth eh = hit.collider.GetComponentInParent<EnemyHealth>();
                if (eh)
                {
                    if (damageThisFrame > 0)
                        eh.TakeDamage(damageThisFrame, hit.point);
                    
                    EnemyMovement em = eh.GetComponent<EnemyMovement>();
                    if (em) em.SetState(EnemyMovement.EnemyState.Panicked, 2f);
                }
            }
            if (laserLine != null) laserLine.SetPosition(1, rayOrigin + direction * 100f);

            if (overheatProgress >= laserOverheatTime)
            {
                isOverheated = true;
                laserTimer = laserCooldown;
                overheatProgress = 0;
            }
        }
        else
        {
            if (laserLine != null) laserLine.enabled = false;
            overheatProgress = Mathf.Max(0, overheatProgress - Time.deltaTime);
            laserDamageAccumulator = 0;
        }
    }
}
