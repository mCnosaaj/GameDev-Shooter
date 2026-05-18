using UnityEngine;
using System.Collections;

public class PlayerShooting : MonoBehaviour
{
    public int damagePerShot = 20;
    public float timeBetweenBullets = 0.15f;
    public float range = 100f;
    public int magazineSize = 30;
    public UnityEngine.UI.Text ammoText;
    public UnityEngine.UI.Image crosshair;
    public Transform muzzlePoint;
    public Transform fpMuzzlePoint;

    private Vector3 originalCrosshairScale;
    private int currentAmmo;
    private bool isReloading;
    private float timer;
    private Ray shootRay = new Ray();
    private RaycastHit shootHit;
    private int shootableMask;
    private ParticleSystem gunParticles;
    private LineRenderer gunLine;
    private AudioSource gunAudio;
    private Light gunLight;
    private float effectsDisplayTime = 0.2f;

    public Animator fpWeaponAnimator;
    private FirstPersonController fpController;

    void Awake()
    {
        shootableMask = LayerMask.GetMask("Shootable");
        gunParticles = GetComponent<ParticleSystem>();
        gunLine = GetComponent<LineRenderer>();
        gunAudio = GetComponent<AudioSource>();
        gunLight = GetComponent<Light>();
        fpController = GetComponentInParent<FirstPersonController>();
        currentAmmo = magazineSize;
        if (crosshair != null) originalCrosshairScale = crosshair.rectTransform.localScale;
        
        if (muzzlePoint == null)
        {
            Transform found = transform.Find("GunBarrelEnd");
            if (found == null) found = transform;
            muzzlePoint = found;
        }

        if (fpMuzzlePoint == null)
        {
            GameObject fpm = GameObject.Find("FPMuzzlePoint");
            if (fpm != null) fpMuzzlePoint = fpm.transform;
        }
        
        UpdateAmmoUI();
    }

    void UpdateAmmoUI()
    {
        if (ammoText != null)
        {
            ammoText.text = isReloading ? "Reloading..." : currentAmmo + " / " + magazineSize;
        }
    }

    void Update()
    {
        timer += Time.deltaTime;

        if (Input.GetButton("Fire1") && timer >= timeBetweenBullets && Time.timeScale != 0 && !isReloading)
        {
            if (currentAmmo > 0)
                Shoot();
        }

        if (currentAmmo <= 0 && !isReloading && Time.timeScale != 0)
        {
            StartCoroutine(Reload());
        }

        if (timer >= timeBetweenBullets * effectsDisplayTime)
        {
            DisableEffects();
        }
    }

    public void DisableEffects()
    {
        if (gunLine != null) gunLine.enabled = false;
        if (gunLight != null) gunLight.enabled = false;
    }

    IEnumerator Reload()
    {
        isReloading = true;
        UpdateAmmoUI();
        yield return new WaitForSeconds(1.5f);
        currentAmmo = magazineSize;
        if (crosshair != null) originalCrosshairScale = crosshair.rectTransform.localScale;
        isReloading = false;
        UpdateAmmoUI();
    }

    public void Shoot()
    {
        timer = 0f;
        currentAmmo--;
        UpdateAmmoUI();

        bool isFP = fpController != null && fpController.IsFirstPerson();
        Transform currentMuzzle = (isFP && fpMuzzlePoint != null) ? fpMuzzlePoint : muzzlePoint;

        if (gunAudio != null) gunAudio.Play();
        if (gunLight != null) gunLight.enabled = true;
        
        if (gunParticles != null)
        {
            gunParticles.transform.position = currentMuzzle.position;
            gunParticles.transform.rotation = currentMuzzle.rotation;
            gunParticles.Stop();
            gunParticles.Play();
        }

        if (isFP && fpWeaponAnimator != null)
        {
            fpWeaponAnimator.SetTrigger("Fire");
        }

        if (gunLine != null)
        {
            gunLine.enabled = true;
            gunLine.SetPosition(0, currentMuzzle.position);
        }

        if (isFP && fpController.fpCamera != null)
        {
            shootRay.origin = fpController.fpCamera.transform.position;
            shootRay.direction = fpController.fpCamera.transform.forward;
        }
        else
        {
            shootRay.origin = currentMuzzle.position;
            shootRay.direction = currentMuzzle.forward;
        }

        if (Physics.Raycast(shootRay, out shootHit, range, shootableMask))
        {
            EnemyHealth enemyHealth = shootHit.collider.GetComponent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(damagePerShot, shootHit.point);
                if (crosshair != null) StartCoroutine(HitFeedback());
            }
            if (gunLine != null) gunLine.SetPosition(1, shootHit.point);
        }
        else
        {
            if (gunLine != null) gunLine.SetPosition(1, shootRay.origin + shootRay.direction * range);
        }
    }

    IEnumerator HitFeedback()
    {
        crosshair.color = Color.red;
        crosshair.rectTransform.localScale = originalCrosshairScale * 1.5f;
        yield return new WaitForSeconds(0.1f);
        crosshair.color = Color.white;
        crosshair.rectTransform.localScale = originalCrosshairScale;
    }
    }
