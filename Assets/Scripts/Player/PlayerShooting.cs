using UnityEngine;
using System.Collections;

public class PlayerShooting : MonoBehaviour
{
    [Header("Weapon Data")]
    public WeaponDefinition weaponDefinition;

    [Header("Weapon Stats")]
    public int damagePerShot = 20;
    public float timeBetweenBullets = 0.15f;
    public float range = 100f;
    public int magazineSize = 30;
    public float reloadDuration = 1.5f;

    [Header("Weapon Feel")]
    public float spreadAngle = 0.35f;
    public float recoilPitch = 1.2f;
    public float recoilYaw = 0.35f;
    public float cameraFovKick = 2f;

    [Header("Feedback")]
    public UnityEngine.UI.Text ammoText;
    public UnityEngine.UI.Image crosshair;
    public Transform muzzlePoint;
    public Transform fpMuzzlePoint;
    public GameObject impactEffectPrefab;
    public AudioClip fireClip;
    public AudioClip reloadClip;
    public AudioClip emptyClip;
    public AudioClip hitClip;
    public Color lowAmmoColor = new Color(1f, 0.5f, 0.15f);
    public float lowAmmoPercent = 0.25f;
    public float hitMarkerScale = 1.5f;

    private Vector3 originalCrosshairScale;
    private Color originalCrosshairColor = Color.white;
    private Color originalAmmoColor = Color.white;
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
    private AudioClip generatedFireClip;
    private AudioClip generatedReloadClip;
    private AudioClip generatedEmptyClip;
    private AudioClip generatedHitClip;

    public Animator fpWeaponAnimator;
    private FirstPersonController fpController;

    public int CurrentAmmo => currentAmmo;
    public bool IsReloading => isReloading;

    void Awake()
    {
        shootableMask = LayerMask.GetMask("Shootable");
        gunParticles = GetComponent<ParticleSystem>();
        gunLine = GetComponent<LineRenderer>();
        gunAudio = GetComponent<AudioSource>();
        gunLight = GetComponent<Light>();
        fpController = GetComponentInParent<FirstPersonController>();
        ApplyWeaponDefinition(weaponDefinition, false);
        EnsureFeedbackComponents();
        EnsureGeneratedAudioClips();
        currentAmmo = Mathf.Clamp(currentAmmo > 0 ? currentAmmo : magazineSize, 0, magazineSize);
        if (crosshair != null)
        {
            originalCrosshairScale = crosshair.rectTransform.localScale;
            originalCrosshairColor = crosshair.color;
        }

        if (ammoText != null)
        {
            originalAmmoColor = ammoText.color;
        }
        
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
            bool lowAmmo = magazineSize > 0 && currentAmmo <= Mathf.CeilToInt(magazineSize * lowAmmoPercent);
            ammoText.color = lowAmmo && !isReloading ? lowAmmoColor : originalAmmoColor;
        }
    }

    void Update()
    {
        timer += Time.deltaTime;

        if (Input.GetButton("Fire1") && timer >= timeBetweenBullets && Time.timeScale != 0 && !isReloading)
        {
            Shoot();
        }

        if ((currentAmmo <= 0 || Input.GetKeyDown(KeyCode.R)) && currentAmmo < magazineSize && !isReloading && Time.timeScale != 0)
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

        if (gunAudio != null && reloadClip != null)
        {
            gunAudio.PlayOneShot(reloadClip);
        }

        yield return new WaitForSeconds(reloadDuration);
        currentAmmo = magazineSize;
        if (crosshair != null) originalCrosshairScale = crosshair.rectTransform.localScale;
        isReloading = false;
        UpdateAmmoUI();
    }

    public void Shoot()
    {
        if (isReloading || timer < timeBetweenBullets || Time.timeScale == 0)
        {
            return;
        }

        if (currentAmmo <= 0)
        {
            PlayEmptyFeedback();
            return;
        }

        timer = 0f;
        currentAmmo--;
        UpdateAmmoUI();

        bool isFP = fpController != null && fpController.IsFirstPerson();
        Transform currentMuzzle = (isFP && fpMuzzlePoint != null) ? fpMuzzlePoint : muzzlePoint;

        if (gunAudio != null)
        {
            if (fireClip != null)
            {
                gunAudio.PlayOneShot(fireClip);
            }
            else
            {
                gunAudio.Play();
            }
        }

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

        if (isFP && fpController != null)
        {
            fpController.AddRecoil(recoilPitch, Random.Range(-recoilYaw, recoilYaw), cameraFovKick);
        }

        if (gunLine != null)
        {
            gunLine.enabled = true;
            gunLine.SetPosition(0, currentMuzzle.position);
        }

        if (isFP && fpController.fpCamera != null)
        {
            shootRay.origin = fpController.fpCamera.transform.position;
            shootRay.direction = ApplySpread(fpController.fpCamera.transform.forward);
        }
        else
        {
            shootRay.origin = currentMuzzle.position;
            shootRay.direction = ApplySpread(currentMuzzle.forward);
        }

        if (Physics.Raycast(shootRay, out shootHit, range, shootableMask))
        {
            EnemyHealth enemyHealth = shootHit.collider.GetComponentInParent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(damagePerShot, shootHit.point);
                if (crosshair != null) StartCoroutine(HitFeedback());
                if (gunAudio != null && hitClip != null) gunAudio.PlayOneShot(hitClip);
            }
            SpawnImpactFeedback(shootHit);
            if (gunLine != null) gunLine.SetPosition(1, shootHit.point);
        }
        else
        {
            if (gunLine != null) gunLine.SetPosition(1, shootRay.origin + shootRay.direction * range);
        }
    }

    public void ApplyWeaponDefinition(WeaponDefinition definition)
    {
        ApplyWeaponDefinition(definition, true);
    }

    private void ApplyWeaponDefinition(WeaponDefinition definition, bool refillAmmo)
    {
        if (definition == null)
        {
            return;
        }

        weaponDefinition = definition;
        damagePerShot = definition.damage;
        timeBetweenBullets = definition.secondsBetweenShots;
        range = definition.range;
        magazineSize = definition.magazineSize;
        reloadDuration = definition.reloadDuration;
        spreadAngle = definition.spreadAngle;
        recoilPitch = definition.recoilPitch;
        recoilYaw = definition.recoilYaw;
        cameraFovKick = definition.cameraFovKick;
        hitMarkerScale = definition.hitMarkerScale;
        fireClip = definition.fireClip;
        reloadClip = definition.reloadClip;
        emptyClip = definition.emptyClip;
        hitClip = definition.hitClip;
        impactEffectPrefab = definition.impactEffectPrefab;
        EnsureGeneratedAudioClips();

        if (refillAmmo)
        {
            currentAmmo = magazineSize;
            UpdateAmmoUI();
        }
    }

    private Vector3 ApplySpread(Vector3 direction)
    {
        if (spreadAngle <= 0f)
        {
            return direction;
        }

        Quaternion spread = Quaternion.Euler(Random.Range(-spreadAngle, spreadAngle), Random.Range(-spreadAngle, spreadAngle), 0f);
        return spread * direction;
    }

    private void SpawnImpactFeedback(RaycastHit hit)
    {
        if (impactEffectPrefab == null)
        {
            SpawnDefaultImpactFeedback(hit);
            return;
        }

        Quaternion rotation = Quaternion.LookRotation(hit.normal);
        GameObject impact = ObjectPoolManager.Spawn(impactEffectPrefab, hit.point, rotation);
        if (impact != null)
        {
            ObjectPoolManager.ReleaseAfter(impact, 2f);
        }
    }

    private void EnsureFeedbackComponents()
    {
        if (gunAudio == null)
        {
            gunAudio = gameObject.AddComponent<AudioSource>();
            gunAudio.playOnAwake = false;
            gunAudio.spatialBlend = 0.15f;
        }

        if (gunLight == null)
        {
            GameObject lightObject = new GameObject("RuntimeMuzzleFlashLight");
            lightObject.transform.SetParent(transform, false);
            gunLight = lightObject.AddComponent<Light>();
            gunLight.type = LightType.Point;
            gunLight.range = 3.5f;
            gunLight.intensity = 3.2f;
            gunLight.color = new Color(1f, 0.55f, 0.22f, 1f);
            gunLight.enabled = false;
        }

        if (gunParticles == null)
        {
            gunParticles = GetComponentInChildren<ParticleSystem>(true);
        }

        if (gunParticles == null)
        {
            GameObject flashObject = new GameObject("RuntimeMuzzleFlashParticles");
            flashObject.transform.SetParent(transform, false);
            gunParticles = flashObject.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = gunParticles.main;
            main.duration = 0.08f;
            main.startLifetime = 0.06f;
            main.startSpeed = 1.8f;
            main.startSize = 0.16f;
            main.startColor = new Color(1f, 0.68f, 0.26f, 1f);
            main.loop = false;

            ParticleSystem.EmissionModule emission = gunParticles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

            ParticleSystem.ShapeModule shape = gunParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.025f;
        }
    }

    private void EnsureGeneratedAudioClips()
    {
        if (generatedFireClip == null)
        {
            generatedFireClip = CreateToneClip("RuntimeGunShot", 0.09f, 120f, 0.7f, 23f);
        }

        if (generatedReloadClip == null)
        {
            generatedReloadClip = CreateToneClip("RuntimeReloadClick", 0.18f, 360f, 0.35f, 10f);
        }

        if (generatedEmptyClip == null)
        {
            generatedEmptyClip = CreateToneClip("RuntimeEmptyClick", 0.08f, 620f, 0.28f, 18f);
        }

        if (generatedHitClip == null)
        {
            generatedHitClip = CreateToneClip("RuntimeEnemyHit", 0.08f, 210f, 0.35f, 14f);
        }

        if (fireClip == null) fireClip = generatedFireClip;
        if (reloadClip == null) reloadClip = generatedReloadClip;
        if (emptyClip == null) emptyClip = generatedEmptyClip;
        if (hitClip == null) hitClip = generatedHitClip;
    }

    private AudioClip CreateToneClip(string clipName, float length, float frequency, float volume, float decay)
    {
        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * length);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float normalized = i / (float)sampleCount;
            float envelope = Mathf.Exp(-normalized * decay);
            float noise = Random.Range(-0.12f, 0.12f);
            samples[i] = (Mathf.Sin(2f * Mathf.PI * frequency * t) + noise) * envelope * volume;
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void SpawnDefaultImpactFeedback(RaycastHit hit)
    {
        GameObject impact = new GameObject("RuntimeBulletImpact");
        impact.transform.position = hit.point + hit.normal * 0.01f;
        impact.transform.rotation = Quaternion.LookRotation(hit.normal);

        ParticleSystem particles = impact.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.12f;
        main.startLifetime = 0.16f;
        main.startSpeed = 1.2f;
        main.startSize = 0.045f;
        main.startColor = new Color(0.9f, 0.75f, 0.52f, 1f);
        main.loop = false;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.08f;

        particles.Play();
        Destroy(impact, 1f);
    }

    private void PlayEmptyFeedback()
    {
        timer = 0f;
        if (gunAudio != null && emptyClip != null)
        {
            gunAudio.PlayOneShot(emptyClip);
        }
    }

    IEnumerator HitFeedback()
    {
        crosshair.color = weaponDefinition != null ? weaponDefinition.hitMarkerColor : Color.red;
        crosshair.rectTransform.localScale = originalCrosshairScale * hitMarkerScale;
        yield return new WaitForSeconds(0.1f);
        crosshair.color = originalCrosshairColor;
        crosshair.rectTransform.localScale = originalCrosshairScale;
    }
}
