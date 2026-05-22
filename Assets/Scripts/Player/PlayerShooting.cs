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
    [HideInInspector] public int activeWeaponSlotForDebug = 1;
    [HideInInspector] public WeaponType activeWeaponTypeForDebug = WeaponType.Gun;

    [Header("Audio Mix")]
    [Range(0f, 1f)] public float fireVolume = 0.95f;
    [Range(0f, 1f)] public float reloadVolume = 0.65f;
    [Range(0f, 1f)] public float emptyVolume = 0.55f;
    [Range(0f, 1f)] public float hitVolume = 0.45f;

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
    private ParticleSystem muzzleSmokeParticles;
    private ParticleSystem configuredMuzzleFlashParticles;
    private ParticleSystem configuredMuzzleSmokeParticles;
    private LineRenderer gunLine;
    private AudioSource gunAudio;
    private Light gunLight;
    private float tracerVisibleTime = 0.08f;
    private const float MinTracerLength = 1.2f;
    private const float FirstPersonTracerStartOffset = 0.45f;
    private AudioClip generatedFireClip;
    private AudioClip generatedReloadClip;
    private AudioClip generatedEmptyClip;
    private AudioClip generatedHitClip;
    private AudioClip originalAudioSourceFireClip;
    private Coroutine hitFeedbackRoutine;
    [SerializeField] private bool debugShotVfx;

    public Animator fpWeaponAnimator;
    private FirstPersonController fpController;

    public int CurrentAmmo => currentAmmo;
    public bool IsReloading => isReloading;

    void Awake()
    {
        shootableMask = BuildShotHitMask();
        gunParticles = GetComponent<ParticleSystem>();
        gunLine = GetComponent<LineRenderer>();
        gunAudio = FindGunAudioSource();
        originalAudioSourceFireClip = GetAudioSourceClip(gunAudio);
        gunLight = GetComponent<Light>();
        fpController = GetComponentInParent<FirstPersonController>();

        if (muzzlePoint == null)
            muzzlePoint = FindMuzzlePoint();

        if (fpMuzzlePoint == null)
            fpMuzzlePoint = FindFPMuzzlePoint();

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

        if (timer >= tracerVisibleTime)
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

        PlayWeaponSound(reloadClip, reloadVolume);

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
        Transform currentMuzzle = ResolveCurrentMuzzle(isFP);

        PlayGunshotFeedback();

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
        }

        BuildFiringRay(isFP, currentMuzzle);
        Vector3 tracerStart = GetStableTracerStart(isFP, currentMuzzle);
        Vector3 targetPoint = shootRay.origin + shootRay.direction * range;
        Vector3 muzzleFireDirection = GetMuzzleFireDirection(isFP, currentMuzzle);

        // Muzzle effects are a fire event, not a hit-result event. Play them
        // before hit feedback so enemy impacts can never hide/skip the flash.
        PlayMuzzleEffects(currentMuzzle, muzzleFireDirection);

        bool didHit = TryFindShotHit(out shootHit);
        if (didHit)
        {
            targetPoint = shootHit.point;
        }

        Vector3 tracerEnd = ResolveTracerEnd(tracerStart, targetPoint, muzzleFireDirection);
        LogShootDebug(currentMuzzle, didHit, tracerStart, tracerEnd);

        if (gunLine != null)
        {
            gunLine.SetPosition(0, tracerStart);
            gunLine.SetPosition(1, tracerEnd);
        }

        if (didHit)
        {
            EnemyHealth enemyHealth = GetDamageableEnemy(shootHit.collider);
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(damagePerShot, shootHit.point);
                if (crosshair != null)
                {
                    if (hitFeedbackRoutine != null) StopCoroutine(hitFeedbackRoutine);
                    hitFeedbackRoutine = StartCoroutine(HitFeedback());
                }
                PlayWeaponSound(hitClip, hitVolume);
            }
            SpawnImpactFeedback(shootHit);
        }
    }

    private EnemyHealth GetDamageableEnemy(Collider hitCollider)
    {
        EnemyHealth enemyHealth = hitCollider != null ? hitCollider.GetComponentInParent<EnemyHealth>() : null;
        if (enemyHealth == null || !enemyHealth.IsAlive)
        {
            return null;
        }

        // Scene markers and managers may carry legacy EnemyHealth components.
        // Only actual enemies have EnemyMovement and should receive weapon damage.
        EnemyMovement enemyMovement = enemyHealth.GetComponent<EnemyMovement>();
        return enemyMovement != null && enemyMovement.enabled ? enemyHealth : null;
    }

    private int BuildShotHitMask()
    {
        int mask = LayerMask.GetMask("Shootable", "Default", "Floor");
        return mask != 0 ? mask : Physics.DefaultRaycastLayers;
    }

    private Transform ResolveCurrentMuzzle(bool isFirstPerson)
    {
        Transform currentMuzzle = isFirstPerson && fpMuzzlePoint != null ? fpMuzzlePoint : muzzlePoint;
        if (currentMuzzle != null)
        {
            return currentMuzzle;
        }

        if (muzzlePoint == null)
        {
            GameObject runtimeMuzzle = new GameObject("RuntimeFallbackMuzzlePoint");
            runtimeMuzzle.transform.SetParent(transform, false);
            runtimeMuzzle.transform.localPosition = Vector3.forward * 0.55f;
            runtimeMuzzle.transform.localRotation = Quaternion.identity;
            muzzlePoint = runtimeMuzzle.transform;
        }

        return muzzlePoint;
    }

    private void BuildFiringRay(bool isFirstPerson, Transform currentMuzzle)
    {
        // Stable FPS hit detection: the bullet ray uses the camera center, while
        // muzzle flash/tracer visuals use the weapon muzzle.
        if (isFirstPerson && fpController != null && fpController.fpCamera != null)
        {
            Transform cameraTransform = fpController.fpCamera.transform;
            shootRay.origin = cameraTransform.position;
            shootRay.direction = cameraTransform.forward.normalized;
            return;
        }

        Vector3 muzzlePosition = currentMuzzle != null ? currentMuzzle.position : transform.position;
        Vector3 aimDirection = currentMuzzle != null ? currentMuzzle.forward : transform.forward;
        shootRay.origin = muzzlePosition;
        shootRay.direction = ApplySpread(aimDirection).normalized;
    }

    private bool TryFindShotHit(out RaycastHit validHit)
    {
        RaycastHit[] hits = Physics.RaycastAll(shootRay, range, shootableMask, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0)
        {
            validHit = default(RaycastHit);
            return false;
        }

        System.Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (ShouldIgnoreShotHit(hit.collider))
            {
                continue;
            }

            validHit = hit;
            return true;
        }

        validHit = default(RaycastHit);
        return false;
    }

    private bool ShouldIgnoreShotHit(Collider hitCollider)
    {
        if (hitCollider == null)
        {
            return true;
        }

        Transform ownerRoot = GetShotOwnerRoot();
        return ownerRoot != null && hitCollider.transform.IsChildOf(ownerRoot);
    }

    private Transform GetShotOwnerRoot()
    {
        if (fpController != null)
        {
            return fpController.transform;
        }

        PlayerHealth playerHealth = GetComponentInParent<PlayerHealth>();
        if (playerHealth != null)
        {
            return playerHealth.transform;
        }

        PlayerInventory inventory = GetComponentInParent<PlayerInventory>();
        if (inventory != null)
        {
            return inventory.transform;
        }

        PlayerMovement movement = GetComponentInParent<PlayerMovement>();
        if (movement != null)
        {
            return movement.transform;
        }

        return transform;
    }

    private Vector3 GetStableTracerStart(bool isFirstPerson, Transform currentMuzzle)
    {
        if (isFirstPerson && currentMuzzle != null)
        {
            return currentMuzzle.position;
        }

        if (isFirstPerson && fpController != null && fpController.fpCamera != null)
        {
            return shootRay.origin + shootRay.direction * FirstPersonTracerStartOffset;
        }

        return currentMuzzle != null ? currentMuzzle.position : shootRay.origin;
    }

    private Vector3 GetMuzzleFireDirection(bool isFirstPerson, Transform currentMuzzle)
    {
        if (currentMuzzle != null && currentMuzzle.forward.sqrMagnitude > 0.0001f)
        {
            return currentMuzzle.forward.normalized;
        }

        if (isFirstPerson && fpController != null && fpController.fpCamera != null)
        {
            return fpController.fpCamera.transform.forward.normalized;
        }

        return shootRay.direction.sqrMagnitude > 0.0001f ? shootRay.direction.normalized : transform.forward;
    }

    private Vector3 ResolveTracerEnd(Vector3 tracerStart, Vector3 targetPoint, Vector3 fallbackDirection)
    {
        Vector3 tracerVector = targetPoint - tracerStart;
        float minTracerLengthSqr = MinTracerLength * MinTracerLength;
        if (tracerVector.sqrMagnitude >= minTracerLengthSqr)
        {
            return targetPoint;
        }

        Vector3 direction = tracerVector.sqrMagnitude > 0.0001f
            ? tracerVector.normalized
            : fallbackDirection;

        if (direction.sqrMagnitude <= 0.0001f)
        {
            direction = shootRay.direction.sqrMagnitude > 0.0001f ? shootRay.direction.normalized : transform.forward;
        }

        return tracerStart + direction.normalized * MinTracerLength;
    }

    private void LogShootDebug(Transform currentMuzzle, bool didHit, Vector3 tracerStart, Vector3 tracerEnd)
    {
        if (!debugShotVfx)
        {
            return;
        }

        string muzzleName = currentMuzzle != null ? currentMuzzle.name : "none";
        Vector3 muzzlePosition = currentMuzzle != null ? currentMuzzle.position : shootRay.origin;
        Vector3 muzzleRotation = currentMuzzle != null ? currentMuzzle.rotation.eulerAngles : Vector3.zero;
        string hitTarget = didHit && shootHit.collider != null
            ? $"{shootHit.collider.name} at {shootHit.point:F3}"
            : "none";

        Debug.Log($"Shoot debug -> slot {activeWeaponSlotForDebug}, weapon {activeWeaponTypeForDebug}, firepoint transform '{muzzleName}', muzzle position {muzzlePosition:F3}, muzzle rotation {muzzleRotation:F1}, raycast origin {shootRay.origin:F3}, ray dir {shootRay.direction:F3}, hit target {hitTarget}, tracer {tracerStart:F3} -> {tracerEnd:F3}.", this);
    }

    private void PlayMuzzleEffects(Transform currentMuzzle, Vector3 fireDirection)
    {
        if (currentMuzzle == null)
        {
            return;
        }

        Quaternion fireRotation = fireDirection.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(fireDirection.normalized, Vector3.up)
            : currentMuzzle.rotation;

        if (gunLight != null)
        {
            gunLight.transform.SetPositionAndRotation(currentMuzzle.position, fireRotation);
            gunLight.enabled = true;
        }

        if (gunParticles != null)
        {
            gunParticles.transform.SetPositionAndRotation(currentMuzzle.position, fireRotation);
            gunParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            gunParticles.Play();
        }

        if (muzzleSmokeParticles != null)
        {
            muzzleSmokeParticles.transform.SetPositionAndRotation(currentMuzzle.position, fireRotation);
            muzzleSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            muzzleSmokeParticles.Play();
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
        }

        gunAudio.playOnAwake = false;
        gunAudio.spatialBlend = 0f;
        gunAudio.dopplerLevel = 0f;
        gunAudio.priority = 32;
        if (gunAudio.volume < 0.01f) gunAudio.volume = 1f;
        gunAudio.mute = false;

        ConfigureShotTracer();

        if (AudioListener.volume <= 0.01f)
        {
            AudioListener.volume = 1f;
        }

        if (gunLight == null)
        {
            Transform lightParent = (muzzlePoint != null && muzzlePoint != transform) ? muzzlePoint : transform;
            GameObject lightObject = new GameObject("RuntimeMuzzleFlashLight");
            lightObject.transform.SetParent(lightParent, false);
            lightObject.transform.localPosition = Vector3.zero;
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
            Transform particleParent = (muzzlePoint != null && muzzlePoint != transform) ? muzzlePoint : transform;
            GameObject flashObject = new GameObject("RuntimeMuzzleFlashParticles");
            flashObject.transform.SetParent(particleParent, false);
            flashObject.transform.localPosition = Vector3.zero;
            flashObject.transform.localRotation = Quaternion.identity;
            gunParticles = flashObject.AddComponent<ParticleSystem>();
            gunParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = gunParticles.main;
            main.duration = 0.08f;
            main.startLifetime = 0.06f;
            main.startSpeed = 1.8f;
            main.startSize = 0.16f;
            main.startColor = new Color(1f, 0.68f, 0.26f, 1f);
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = gunParticles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

            ParticleSystem.ShapeModule shape = gunParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.025f;
        }

        if (gunParticles != null)
        {
            ConfigureMuzzleFlashParticles(gunParticles);
        }

        EnsureMuzzleSmokeParticles();
    }

    private void ConfigureMuzzleFlashParticles(ParticleSystem particles)
    {
        if (particles == null)
        {
            return;
        }

        if (configuredMuzzleFlashParticles == particles)
        {
            return;
        }

        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.08f;
        main.startLifetime = 0.055f;
        main.startSpeed = 2.25f;
        main.startSize = 0.18f;
        main.startColor = new Color(1f, 0.68f, 0.22f, 1f);
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 10f;
        shape.radius = 0.018f;
        configuredMuzzleFlashParticles = particles;
    }

    private void EnsureMuzzleSmokeParticles()
    {
        if (muzzleSmokeParticles == null)
        {
            Transform existing = transform.Find("RuntimeMuzzleSmokeParticles");
            if (existing != null)
            {
                muzzleSmokeParticles = existing.GetComponent<ParticleSystem>();
            }
        }

        if (muzzleSmokeParticles != null)
        {
            ConfigureMuzzleSmokeParticles(muzzleSmokeParticles);
            return;
        }

        Transform particleParent = (muzzlePoint != null && muzzlePoint != transform) ? muzzlePoint : transform;
        GameObject smokeObject = new GameObject("RuntimeMuzzleSmokeParticles");
        smokeObject.transform.SetParent(particleParent, false);
        smokeObject.transform.localPosition = Vector3.zero;
        smokeObject.transform.localRotation = Quaternion.identity;
        muzzleSmokeParticles = smokeObject.AddComponent<ParticleSystem>();
        muzzleSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = muzzleSmokeParticles.main;
        main.duration = 0.16f;
        main.startLifetime = 0.18f;
        main.startSpeed = 0.75f;
        main.startSize = 0.08f;
        main.startColor = new Color(0.45f, 0.42f, 0.38f, 0.5f);
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = muzzleSmokeParticles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });

        ParticleSystem.ShapeModule shape = muzzleSmokeParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.018f;

        ConfigureMuzzleSmokeParticles(muzzleSmokeParticles);
    }

    private void ConfigureMuzzleSmokeParticles(ParticleSystem particles)
    {
        if (particles == null)
        {
            return;
        }

        if (configuredMuzzleSmokeParticles == particles)
        {
            return;
        }

        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.16f;
        main.startLifetime = 0.18f;
        main.startSpeed = 0.75f;
        main.startSize = 0.08f;
        main.startColor = new Color(0.45f, 0.42f, 0.38f, 0.5f);
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.018f;
        configuredMuzzleSmokeParticles = particles;
    }

    private void ConfigureShotTracer()
    {
        if (gunLine == null)
        {
            gunLine = GetComponent<LineRenderer>();
        }

        if (gunLine == null)
        {
            return;
        }

        gunLine.useWorldSpace = true;
        gunLine.positionCount = 2;
        gunLine.alignment = LineAlignment.View;
        gunLine.startWidth = 0.055f;
        gunLine.endWidth = 0.026f;
        gunLine.numCapVertices = 2;
        gunLine.startColor = new Color(1f, 0.88f, 0.12f, 1f);
        gunLine.endColor = new Color(1f, 0.46f, 0.04f, 0.7f);
        gunLine.enabled = false;
    }

    private void EnsureGeneratedAudioClips()
    {
        if (generatedFireClip == null)
        {
            generatedFireClip = CreateGunshotClip();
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

        if (fireClip == null) fireClip = GetOriginalFireClip();
        if (fireClip == null) fireClip = generatedFireClip;
        if (reloadClip == null) reloadClip = generatedReloadClip;
        if (emptyClip == null) emptyClip = generatedEmptyClip;
        if (hitClip == null) hitClip = generatedHitClip;
    }

    private AudioSource FindGunAudioSource()
    {
        AudioSource[] sources = GetComponents<AudioSource>();
        if (sources == null || sources.Length == 0)
        {
            return null;
        }

        // If duplicate AudioSources are ever added, prefer the one with the
        // original inspector gunshot clip instead of a blank runtime source.
        foreach (AudioSource source in sources)
        {
            if (GetAudioSourceClip(source) != null)
            {
                return source;
            }
        }

        return sources[0];
    }

    private AudioClip GetOriginalFireClip()
    {
        if (originalAudioSourceFireClip == null)
        {
            originalAudioSourceFireClip = GetAudioSourceClip(gunAudio);
        }

        return originalAudioSourceFireClip;
    }

    private AudioClip GetAudioSourceClip(AudioSource source)
    {
        return source != null ? source.clip : null;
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

    private AudioClip CreateGunshotClip()
    {
        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * 0.16f);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float normalized = i / (float)sampleCount;
            float crackEnvelope = Mathf.Exp(-normalized * 35f);
            float bodyEnvelope = Mathf.Exp(-normalized * 11f);
            float crack = Random.Range(-1f, 1f) * crackEnvelope * 0.75f;
            float body = Mathf.Sin(2f * Mathf.PI * 92f * t) * bodyEnvelope * 0.55f;
            float metal = Mathf.Sin(2f * Mathf.PI * 1220f * t) * crackEnvelope * 0.18f;
            samples[i] = Mathf.Clamp(crack + body + metal, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("RuntimeFPSGunshot", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void SpawnDefaultImpactFeedback(RaycastHit hit)
    {
        GameObject impact = new GameObject("RuntimeBulletImpact");
        impact.transform.position = hit.point + hit.normal * 0.01f;
        impact.transform.rotation = Quaternion.LookRotation(hit.normal);

        ParticleSystem particles = impact.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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
        PlayWeaponSound(emptyClip, emptyVolume);
    }

    private void PlayGunshotFeedback()
    {
        EnsureFeedbackComponents();
        EnsureGeneratedAudioClips();
        PlayWeaponSound(fireClip, fireVolume);
    }

    private void PlayWeaponSound(AudioClip clip, float volume)
    {
        EnsureFeedbackComponents();
        if (clip != null && gunAudio != null && gunAudio.enabled && gameObject.activeInHierarchy)
        {
            gunAudio.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }

    IEnumerator HitFeedback()
    {
        crosshair.color = weaponDefinition != null ? weaponDefinition.hitMarkerColor : Color.red;
        crosshair.rectTransform.localScale = originalCrosshairScale * hitMarkerScale;
        yield return new WaitForSeconds(0.1f);
        crosshair.color = originalCrosshairColor;
        crosshair.rectTransform.localScale = originalCrosshairScale;
        hitFeedbackRoutine = null;
    }

    private Transform FindMuzzlePoint()
    {
        string[] candidateNames = { "GunBarrelEnd", "MuzzlePoint", "Muzzle", "BarrelTip", "FirePoint" };
        foreach (string n in candidateNames)
        {
            Transform t = transform.Find(n);
            if (t != null) return t;
        }
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t == transform) continue;
            string lower = t.name.ToLower();
            if (lower.Contains("muzzle") || lower.Contains("barrel") || lower.Contains("firepoint") || lower.Contains("tip"))
                return t;
        }
        // Runtime fallback: estimate barrel tip 0.55 units forward
        GameObject fallback = new GameObject("RuntimeFallbackMuzzle");
        fallback.transform.SetParent(transform, false);
        fallback.transform.localPosition = Vector3.forward * 0.55f;
        fallback.transform.localRotation = Quaternion.identity;
        return fallback.transform;
    }

    private Transform FindFPMuzzlePoint()
    {
        GameObject fpm = GameObject.Find("FPMuzzlePoint");
        if (fpm != null) return fpm.transform;

        if (fpController != null && fpController.fpWeaponModel != null)
        {
            Transform fpRoot = fpController.fpWeaponModel.transform;
            string[] names = { "GunBarrelEnd", "MuzzlePoint", "Muzzle", "FirePoint", "BarrelTip" };
            foreach (string n in names)
            {
                Transform found = fpRoot.Find(n);
                if (found != null) return found;
            }
            foreach (Transform t in fpController.fpWeaponModel.GetComponentsInChildren<Transform>(true))
            {
                string lower = t.name.ToLower();
                if (lower.Contains("muzzle") || lower.Contains("barrel") || lower.Contains("firepoint"))
                    return t;
            }
        }
        return null;
    }
}
