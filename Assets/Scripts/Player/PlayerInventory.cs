using System.Collections;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    private const int DefaultSlotCount = 5;
    private const float GeneratedEquipClipLength = 0.14f;
    private const string RuntimeMuzzleName = "RuntimeFPMuzzlePoint";
    private const string RuntimeGunMuzzleName = "RuntimeFPMuzzlePoint_Gun";
    private const string RuntimeRifleMuzzleName = "RuntimeFPMuzzlePoint_Rifle";
    private const float GunMuzzleTipForwardOffset = 0.035f;
    private const float GunMuzzleTipFaceThreshold = 0.08f;
    private static readonly Vector3 RifleMuzzleLocalPosition = new Vector3(-0.549f, -0.063f, 0.028f);
    private static readonly Vector3 GunMuzzleHolderFallbackLocalPosition = new Vector3(0.38f, -0.23f, 1.78f);
    private static readonly Vector3 GunMuzzleLookDownFallbackOffset = new Vector3(0.06f, -0.18f, -0.08f);

    public WeaponSlot[] slots = new WeaponSlot[DefaultSlotCount];
    public int currentSlot = -1;
    [SerializeField] private bool grantConfiguredWeaponOnStart;
    [SerializeField, Min(0.01f)] private float equipAnimationDuration = 0.18f;
    [SerializeField, Range(0f, 1f)] private float equipSoundVolume = 0.65f;

    private PlayerShooting playerShooting;
    private KnifeSwing[] knifeSwings;
    private GrenadeThrower[] grenadeThrowers;
    private Transform weaponHolder;
    private Transform fpsCameraTransform;
    private AudioSource equipAudioSource;
    private Coroutine equipRoutine;
    private AudioClip generatedEquipClip;

    private void Awake()
    {
        if (equipAnimationDuration <= 0f)
        {
            equipAnimationDuration = 0.18f;
        }

        if (equipSoundVolume <= 0f)
        {
            equipSoundVolume = 0.65f;
        }

        playerShooting = GetComponentInChildren<PlayerShooting>(true);
        weaponHolder = FindWeaponHolder();
        fpsCameraTransform = FindFpsCameraTransform();
        equipAudioSource = GetComponent<AudioSource>();
        if (equipAudioSource == null)
        {
            equipAudioSource = gameObject.AddComponent<AudioSource>();
            equipAudioSource.playOnAwake = false;
            equipAudioSource.spatialBlend = 0f;
        }

        EnsureSlots();
        InitializeStartingOwnership();
        ResolveConfiguredModels();
        RefreshActionComponents();
        UpdateWeaponVisibility();
    }

    private void Start()
    {
        if (!IsUsableSlot(currentSlot))
        {
            currentSlot = FindFirstOwnedSlot();
        }

        if (IsUsableSlot(currentSlot))
        {
            SwitchToSlot(currentSlot, true);
        }
        else
        {
            UpdateWeaponVisibility();
        }
    }

    private void Update()
    {
        int slotCount = slots != null ? Mathf.Min(slots.Length, DefaultSlotCount) : 0;
        for (int i = 0; i < slotCount; i++)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)))
            {
                SwitchToSlot(i);
            }
        }
    }

    private void LateUpdate()
    {
        KeepEquippedWeaponVisible();
    }

    public bool AddWeapon(WeaponType type, GameObject prefab)
    {
        return AddWeapon(type, prefab, null);
    }

    public bool AddWeapon(WeaponType type, GameObject prefab, WeaponDefinition weaponDefinition)
    {
        GameObject resolvedPrefab = ResolveWeaponPrefab(prefab, weaponDefinition);
        if (resolvedPrefab == null)
        {
            Debug.LogError($"Cannot add weapon {type}: prefab is missing.", this);
            return false;
        }

        EnsureSlots();

        int slotIndex = GetSlotForType(type);
        if (slotIndex < 0 || slotIndex >= slots.Length)
        {
            Debug.LogError($"Cannot add weapon {type}: slot {slotIndex} is invalid.", this);
            return false;
        }

        WeaponSlot slot = slots[slotIndex];
        if (slot.isOwned)
        {
            if (CanRefreshOwnedPickup(type))
            {
                slot.type = type;
                slot.weaponPrefab = resolvedPrefab;
                if (weaponDefinition != null)
                {
                    slot.weaponDefinition = weaponDefinition;
                }

                slot.activeModel = ResolveOrCreateActiveModel(slot, true);
                RefreshActionComponents();
                SwitchToSlot(slotIndex);
                Debug.Log($"Pickup refreshed existing {type} in slot {slotIndex + 1}; no duplicate slot created.", this);
                return true;
            }

            Debug.Log($"Pickup ignored: {type} is already owned in slot {slotIndex + 1}.", this);
            return false;
        }

        slot.type = type;
        slot.isOwned = true;
        slot.weaponPrefab = resolvedPrefab;
        slot.weaponDefinition = weaponDefinition;
        slot.activeModel = ResolveOrCreateActiveModel(slot, true);

        RefreshActionComponents();
        Debug.Log($"Weapon picked up: {type} added to inventory slot {slotIndex + 1}.", this);
        SwitchToSlot(slotIndex);
        return true;
    }

    public bool HasWeapon(WeaponType type)
    {
        EnsureSlots();
        int slotIndex = GetSlotForType(type);
        return slotIndex >= 0 && slotIndex < slots.Length && slots[slotIndex] != null && slots[slotIndex].isOwned;
    }

    private bool CanRefreshOwnedPickup(WeaponType type)
    {
        // Grenades are collectable again after respawn, but they still reuse the
        // same inventory slot so the player never gets duplicate grenade entries.
        return type == WeaponType.Grenade;
    }

    public void SwitchToSlot(int index)
    {
        SwitchToSlot(index, false);
    }

    public void RefreshCurrentWeapon()
    {
        EnsureSlots();

        if (!IsUsableSlot(currentSlot))
        {
            return;
        }

        WeaponSlot slot = slots[currentSlot];
        slot.activeModel = ResolveOrCreateActiveModel(slot, true);
        RefreshActionComponents();
        UpdateWeaponVisibility();
        ApplyWeaponDefinition(slot);
    }

    private void SwitchToSlot(int index, bool instant)
    {
        EnsureSlots();

        if (index < 0 || index >= slots.Length)
        {
            return;
        }

        WeaponSlot slot = slots[index];
        if (slot == null || !slot.isOwned || slot.weaponPrefab == null)
        {
            Debug.Log($"Slot {index + 1} is empty.", this);
            return;
        }

        slot.activeModel = ResolveOrCreateActiveModel(slot, true);
        currentSlot = index;
        RefreshActionComponents();
        UpdateWeaponVisibility();
        ApplyWeaponDefinition(slot);
        PlayEquipFeedback(slot);

        if (slot.activeModel != null)
        {
            if (instant)
            {
                ApplyHeldPose(slot, slot.activeModel.transform);
            }
            else
            {
                StartEquipAnimation(slot);
            }
        }

        string activeModelName = slot.activeModel != null ? slot.activeModel.name : "MissingModel";
        string parentName = slot.activeModel != null && slot.activeModel.transform.parent != null ? slot.activeModel.transform.parent.name : "NoParent";
        Debug.Log($"Weapon switch -> selected slot {index + 1}, active weapon {slot.type}, model '{activeModelName}', parent '{parentName}'.", this);
    }

    private void EnsureSlots()
    {
        if (slots == null || slots.Length == 0)
        {
            slots = new WeaponSlot[DefaultSlotCount];
        }

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null)
            {
                slots[i] = new WeaponSlot();
            }
        }
    }

    private void InitializeStartingOwnership()
    {
        bool hasExplicitOwnedSlot = false;
        for (int i = 0; i < slots.Length; i++)
        {
            hasExplicitOwnedSlot |= slots[i] != null && slots[i].isOwned;
        }

        if (hasExplicitOwnedSlot)
        {
            return;
        }

        if (!grantConfiguredWeaponOnStart)
        {
            currentSlot = -1;
            return;
        }

        int slotToGrant = currentSlot >= 0 ? currentSlot : FindFirstConfiguredSlot();
        if (slotToGrant >= 0 && slotToGrant < slots.Length && slots[slotToGrant] != null && slots[slotToGrant].weaponPrefab != null)
        {
            slots[slotToGrant].isOwned = true;
            currentSlot = slotToGrant;
        }
    }

    private void ResolveConfiguredModels()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            WeaponSlot slot = slots[i];
            if (slot == null)
            {
                continue;
            }

            if (slot.activeModel == null)
            {
                slot.activeModel = FindActiveModel(slot.type);
            }

            if (slot.activeModel != null)
            {
                slot.activeModel = PrepareResolvedModel(slot, slot.activeModel, true);
            }
        }
    }

    private int FindFirstOwnedSlot()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (IsUsableSlot(i))
            {
                return i;
            }
        }

        return -1;
    }

    private int FindFirstConfiguredSlot()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && slots[i].weaponPrefab != null)
            {
                return i;
            }
        }

        return -1;
    }

    private bool IsUsableSlot(int index)
    {
        return index >= 0
            && index < slots.Length
            && slots[index] != null
            && slots[index].isOwned
            && slots[index].weaponPrefab != null;
    }

    private int GetSlotForType(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Gun:
                return 0;
            case WeaponType.Rifle:
                return 1;
            case WeaponType.Grenade:
                return 2;
            case WeaponType.Knife:
                return 3;
            default:
                return 4;
        }
    }

    private GameObject ResolveOrCreateActiveModel(WeaponSlot slot, bool instantiateIfMissing)
    {
        if (slot == null)
        {
            return null;
        }

        if (slot.activeModel != null)
        {
            return PrepareResolvedModel(slot, slot.activeModel, instantiateIfMissing);
        }

        GameObject foundModel = FindActiveModel(slot.type);
        if (foundModel != null)
        {
            slot.activeModel = PrepareResolvedModel(slot, foundModel, instantiateIfMissing);
            return slot.activeModel;
        }

        if (!instantiateIfMissing || weaponHolder == null)
        {
            Debug.LogWarning($"Missing FPS model for {slot.type}: no WeaponHolder or model prefab could be used.", this);
            return null;
        }

        GameObject modelPrefab = ResolveFpsModelPrefab(slot);
        if (modelPrefab == null)
        {
            Debug.LogWarning($"Missing FPS model prefab for {slot.type}. Check the weapon definition and pickup prefab references.", this);
            return null;
        }

        GameObject model = Instantiate(modelPrefab, weaponHolder);
        model.name = GetModelSearchName(slot.type);
        model = PrepareResolvedModel(slot, model, false);
        model.SetActive(false);
        slot.activeModel = model;
        Debug.Log($"Created FPS weapon model for {slot.type}.", model);
        return model;
    }

    private GameObject PrepareResolvedModel(WeaponSlot slot, GameObject model, bool addVisibleChildIfMissing)
    {
        if (slot == null || model == null)
        {
            return model;
        }

        if (weaponHolder == null)
        {
            weaponHolder = FindWeaponHolder();
        }

        if (weaponHolder != null && model.transform.parent != weaponHolder)
        {
            model.transform.SetParent(weaponHolder, false);
        }

        PrepareHeldModel(slot, model);

        if (!HasRenderableGeometry(model) && addVisibleChildIfMissing)
        {
            GameObject modelPrefab = ResolveFpsModelPrefab(slot);
            if (modelPrefab != null)
            {
                GameObject visual = Instantiate(modelPrefab, model.transform);
                visual.name = $"{slot.type}ViewMesh";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                PrepareHeldModel(slot, model);
                Debug.Log($"Added missing visible FPS mesh for {slot.type} under '{model.name}' from prefab '{modelPrefab.name}'.", this);
            }
        }

        if (!HasRenderableGeometry(model))
        {
            Debug.LogWarning($"Slot model '{model.name}' for {slot.type} has no MeshRenderer or SkinnedMeshRenderer. The slot will switch, but nothing can be drawn.", model);
        }

        ApplyHeldPose(slot, model.transform);
        WarnIfViewModelMayBeInvisible(slot, model);
        return model;
    }

    private GameObject ResolveFpsModelPrefab(WeaponSlot slot)
    {
        if (slot.weaponDefinition != null && slot.weaponDefinition.fpsModelPrefab != null)
        {
            return slot.weaponDefinition.fpsModelPrefab;
        }

        return ResolveWeaponPrefab(slot.weaponPrefab, slot.weaponDefinition);
    }

    private GameObject ResolveWeaponPrefab(GameObject prefab, WeaponDefinition weaponDefinition)
    {
        if (weaponDefinition != null)
        {
            if (weaponDefinition.weaponPrefab != null)
            {
                return weaponDefinition.weaponPrefab;
            }
        }

        return prefab;
    }

    private Transform FindWeaponHolder()
    {
        Transform holder = transform.Find("FPCamera/WeaponHolder");
        if (holder != null)
        {
            return holder;
        }

        FirstPersonController controller = GetComponent<FirstPersonController>();
        if (controller != null && controller.fpWeaponModel != null)
        {
            return controller.fpWeaponModel.transform;
        }

        return transform;
    }

    private Transform FindFpsCameraTransform()
    {
        if (weaponHolder != null && weaponHolder.parent != null)
        {
            return weaponHolder.parent;
        }

        Transform cameraTransform = transform.Find("FPCamera");
        if (cameraTransform != null)
        {
            return cameraTransform;
        }

        Camera camera = GetComponentInChildren<Camera>(true);
        return camera != null ? camera.transform : null;
    }

    private GameObject FindActiveModel(WeaponType type)
    {
        if (weaponHolder == null)
        {
            weaponHolder = FindWeaponHolder();
        }

        if (weaponHolder == null)
        {
            return null;
        }

        string[] searchNames = GetModelSearchNames(type);
        foreach (string searchName in searchNames)
        {
            Transform modelTransform = weaponHolder.Find(searchName);
            if (modelTransform != null)
            {
                return modelTransform.gameObject;
            }
        }

        return null;
    }

    private string[] GetModelSearchNames(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Rifle:
                return new[] { "HighQualityRifle", "Rifle" };
            case WeaponType.Grenade:
                return new[] { "GrenadeVisual", "Grenade" };
            case WeaponType.Knife:
                return new[] { "Knife" };
            default:
                return new[] { "Gun" };
        }
    }

    private string GetModelSearchName(WeaponType type)
    {
        return GetModelSearchNames(type)[0];
    }

    private void PrepareHeldModel(WeaponSlot slot, GameObject model)
    {
        if (model == null)
        {
            return;
        }

        ApplyViewModelLayer(model);

        foreach (Collider heldCollider in model.GetComponentsInChildren<Collider>(true))
        {
            heldCollider.enabled = false;
        }

        foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        foreach (WeaponPickup pickup in model.GetComponentsInChildren<WeaponPickup>(true))
        {
            pickup.enabled = false;
        }

        foreach (PickupVisuals pickupVisuals in model.GetComponentsInChildren<PickupVisuals>(true))
        {
            pickupVisuals.enabled = false;
        }

        foreach (FearGrenade fearGrenade in model.GetComponentsInChildren<FearGrenade>(true))
        {
            fearGrenade.enabled = false;
        }

        foreach (Light pickupLight in model.GetComponentsInChildren<Light>(true))
        {
            pickupLight.enabled = false;
        }

        DisableHeldWeaponShadows(model);

        if (slot != null)
        {
            EnsureActionComponent(slot, model);
        }
    }

    private void EnsureActionComponent(WeaponSlot slot, GameObject model)
    {
        if (slot.type == WeaponType.Knife && model.GetComponent<KnifeSwing>() == null)
        {
            KnifeSwing knifeSwing = model.AddComponent<KnifeSwing>();
            if (slot.weaponDefinition != null)
            {
                knifeSwing.damage = slot.weaponDefinition.damage;
                knifeSwing.range = slot.weaponDefinition.range;
                knifeSwing.swingRate = Mathf.Max(0.05f, slot.weaponDefinition.secondsBetweenShots);
                knifeSwing.visibleLocalPosition = ResolveFpsPosition(slot);
                knifeSwing.visibleLocalEulerAngles = ResolveFpsEulerAngles(slot);
                knifeSwing.visibleLocalScale = ResolveFpsScale(slot);
            }
        }
        else if (slot.type == WeaponType.Grenade && model.GetComponent<GrenadeThrower>() == null)
        {
            GrenadeThrower thrower = model.AddComponent<GrenadeThrower>();
            thrower.grenadePrefab = slot.weaponPrefab;
            if (slot.weaponDefinition != null)
            {
                thrower.throwRate = Mathf.Max(0.05f, slot.weaponDefinition.secondsBetweenShots);
            }
        }
    }

    private void UpdateWeaponVisibility()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            WeaponSlot slot = slots[i];
            if (slot == null)
            {
                continue;
            }

            bool isActive = i == currentSlot && slot.isOwned;
            if (isActive && slot.activeModel == null)
            {
                slot.activeModel = ResolveOrCreateActiveModel(slot, true);
            }

            if (slot.activeModel != null)
            {
                slot.activeModel.SetActive(isActive);
                SetHeldRenderersEnabled(slot.activeModel, isActive);
                if (isActive)
                {
                    Debug.Log($"Weapon visibility active -> Slot {i + 1}: {slot.type}, model '{slot.activeModel.name}'.", this);
                }
            }
            else if (isActive)
            {
                Debug.LogWarning($"Selected slot {i + 1} ({slot.type}) has no active FPS model. Check missing prefab references.", this);
            }
        }

        if (!IsUsableSlot(currentSlot))
        {
            if (playerShooting != null)
            {
                playerShooting.enabled = false;
            }

            SetWeaponActionsEnabled(WeaponType.Gun, false);
            return;
        }

        WeaponSlot current = slots[currentSlot];
        WeaponType currentType = current.type;
        if (playerShooting != null)
        {
            bool canShootWithVisibleModel = current.activeModel != null && (currentType == WeaponType.Gun || currentType == WeaponType.Rifle);
            playerShooting.enabled = canShootWithVisibleModel;
            playerShooting.fpWeaponAnimator = current.activeModel != null ? current.activeModel.GetComponentInChildren<Animator>(true) : null;
            playerShooting.activeWeaponSlotForDebug = currentSlot + 1;
            playerShooting.activeWeaponTypeForDebug = currentType;

            Transform muzzle = current.activeModel != null ? EnsureFpsMuzzleTransform(current, current.activeModel.transform) : null;
            if (muzzle != null)
            {
                playerShooting.fpMuzzlePoint = muzzle;
                Debug.Log($"Slot {currentSlot + 1} {currentType} firing point -> '{muzzle.name}', world {muzzle.position:F3}, local {muzzle.localPosition:F3}, weapon local rotation {current.activeModel.transform.localEulerAngles:F1}.", this);
            }
            else if (currentType == WeaponType.Gun || currentType == WeaponType.Rifle)
            {
                Debug.LogWarning($"Equipped {currentType}, but no FPS model/muzzle was found. Shooting disabled until a visible model is available.", this);
            }
        }

        SetWeaponActionsEnabled(currentType, true);
    }

    private Transform FindMuzzleTransform(Transform modelRoot)
    {
        if (modelRoot == null)
        {
            return null;
        }

        foreach (Transform child in modelRoot.GetComponentsInChildren<Transform>(true))
        {
            string lowerName = child.name.ToLowerInvariant();
            if (lowerName.Contains("fpmuzzle") || lowerName.Contains("muzzle") || lowerName.Contains("barrel"))
            {
                return child;
            }
        }

        return null;
    }

    private Transform EnsureFpsMuzzleTransform(WeaponSlot slot, Transform modelRoot)
    {
        if (slot == null || modelRoot == null)
        {
            return null;
        }

        if (slot.type == WeaponType.Gun || slot.type == WeaponType.Rifle)
        {
            return EnsureBarrelTipMuzzleTransform(slot, modelRoot);
        }

        Transform existing = FindMuzzleTransform(modelRoot);
        if (existing != null && existing != modelRoot)
        {
            AlignMuzzleRotation(existing);
            return existing;
        }

        Transform runtimeMuzzle = modelRoot.Find(RuntimeMuzzleName);
        if (runtimeMuzzle == null)
        {
            GameObject muzzleObject = new GameObject(RuntimeMuzzleName);
            runtimeMuzzle = muzzleObject.transform;
            runtimeMuzzle.SetParent(modelRoot, false);
        }

        runtimeMuzzle.localPosition = EstimateMuzzleLocalPosition(slot, modelRoot);
        AlignMuzzleRotation(runtimeMuzzle);
        return runtimeMuzzle;
    }

    private Transform EnsureBarrelTipMuzzleTransform(WeaponSlot slot, Transform modelRoot)
    {
        Transform muzzleParent = modelRoot;
        if (muzzleParent == null)
        {
            return null;
        }

        string muzzleName = slot.type == WeaponType.Rifle ? RuntimeRifleMuzzleName : RuntimeGunMuzzleName;
        Transform runtimeMuzzle = muzzleParent.Find(muzzleName);
        if (runtimeMuzzle == null)
        {
            GameObject muzzleObject = new GameObject(muzzleName);
            runtimeMuzzle = muzzleObject.transform;
            runtimeMuzzle.SetParent(muzzleParent, false);
        }
        else if (runtimeMuzzle.parent != muzzleParent)
        {
            runtimeMuzzle.SetParent(muzzleParent, false);
        }

        if (slot.type == WeaponType.Rifle)
        {
            // The rifle prefab used in the scene already proved this local
            // barrel-tip offset. Runtime copy keeps it on the equipped model.
            runtimeMuzzle.localPosition = RifleMuzzleLocalPosition;
        }
        else
        {
            // The imported pistol has no authored muzzle child. Find the
            // visible forward mesh tip so the flash sits on the barrel mouth.
            runtimeMuzzle.position = ResolveGunMuzzleWorldPosition(modelRoot);
        }

        AlignMuzzleRotation(runtimeMuzzle);
        return runtimeMuzzle;
    }

    private Vector3 ResolveGunMuzzleWorldPosition(Transform modelRoot)
    {
        if (TryFindForwardMeshTip(modelRoot, out Vector3 tipWorld))
        {
            return tipWorld;
        }

        Transform fallbackParent = weaponHolder != null ? weaponHolder : modelRoot;
        return fallbackParent.TransformPoint(ResolveGunMuzzleFallbackLocalPosition());
    }

    private Vector3 ResolveGunMuzzleFallbackLocalPosition()
    {
        return GunMuzzleHolderFallbackLocalPosition + GunMuzzleLookDownFallbackOffset * GetLookDownAmount();
    }

    private bool TryFindForwardMeshTip(Transform modelRoot, out Vector3 tipWorld)
    {
        tipWorld = Vector3.zero;
        if (modelRoot == null)
        {
            return false;
        }

        if (fpsCameraTransform == null)
        {
            fpsCameraTransform = FindFpsCameraTransform();
        }

        Vector3 forward = fpsCameraTransform != null ? fpsCameraTransform.forward.normalized : modelRoot.forward.normalized;
        float maxProjection = -Mathf.Infinity;
        int scannedCorners = 0;

        foreach (MeshFilter meshFilter in modelRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (meshFilter == null || meshFilter.sharedMesh == null)
            {
                continue;
            }

            ScanBoundsCorners(meshFilter.transform, meshFilter.sharedMesh.bounds, forward, ref maxProjection, ref scannedCorners);
        }

        foreach (SkinnedMeshRenderer skinnedRenderer in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skinnedRenderer == null)
            {
                continue;
            }

            ScanBoundsCorners(skinnedRenderer.transform, skinnedRenderer.localBounds, forward, ref maxProjection, ref scannedCorners);
        }

        if (scannedCorners == 0)
        {
            return false;
        }

        Vector3 sum = Vector3.zero;
        int matchingCorners = 0;

        foreach (MeshFilter meshFilter in modelRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (meshFilter == null || meshFilter.sharedMesh == null)
            {
                continue;
            }

            AccumulateForwardTipCorners(meshFilter.transform, meshFilter.sharedMesh.bounds, forward, maxProjection, ref sum, ref matchingCorners);
        }

        foreach (SkinnedMeshRenderer skinnedRenderer in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skinnedRenderer == null)
            {
                continue;
            }

            AccumulateForwardTipCorners(skinnedRenderer.transform, skinnedRenderer.localBounds, forward, maxProjection, ref sum, ref matchingCorners);
        }

        if (matchingCorners == 0)
        {
            return false;
        }

        tipWorld = (sum / matchingCorners) + forward * GunMuzzleTipForwardOffset;
        return true;
    }

    private void ScanBoundsCorners(Transform source, Bounds bounds, Vector3 forward, ref float maxProjection, ref int scannedCorners)
    {
        if (source == null)
        {
            return;
        }

        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        ScanBoundsCorner(source, new Vector3(min.x, min.y, min.z), forward, ref maxProjection, ref scannedCorners);
        ScanBoundsCorner(source, new Vector3(min.x, min.y, max.z), forward, ref maxProjection, ref scannedCorners);
        ScanBoundsCorner(source, new Vector3(min.x, max.y, min.z), forward, ref maxProjection, ref scannedCorners);
        ScanBoundsCorner(source, new Vector3(min.x, max.y, max.z), forward, ref maxProjection, ref scannedCorners);
        ScanBoundsCorner(source, new Vector3(max.x, min.y, min.z), forward, ref maxProjection, ref scannedCorners);
        ScanBoundsCorner(source, new Vector3(max.x, min.y, max.z), forward, ref maxProjection, ref scannedCorners);
        ScanBoundsCorner(source, new Vector3(max.x, max.y, min.z), forward, ref maxProjection, ref scannedCorners);
        ScanBoundsCorner(source, new Vector3(max.x, max.y, max.z), forward, ref maxProjection, ref scannedCorners);
    }

    private void AccumulateForwardTipCorners(Transform source, Bounds bounds, Vector3 forward, float maxProjection, ref Vector3 sum, ref int matchingCorners)
    {
        if (source == null)
        {
            return;
        }

        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        AccumulateForwardTipCorner(source, new Vector3(min.x, min.y, min.z), forward, maxProjection, ref sum, ref matchingCorners);
        AccumulateForwardTipCorner(source, new Vector3(min.x, min.y, max.z), forward, maxProjection, ref sum, ref matchingCorners);
        AccumulateForwardTipCorner(source, new Vector3(min.x, max.y, min.z), forward, maxProjection, ref sum, ref matchingCorners);
        AccumulateForwardTipCorner(source, new Vector3(min.x, max.y, max.z), forward, maxProjection, ref sum, ref matchingCorners);
        AccumulateForwardTipCorner(source, new Vector3(max.x, min.y, min.z), forward, maxProjection, ref sum, ref matchingCorners);
        AccumulateForwardTipCorner(source, new Vector3(max.x, min.y, max.z), forward, maxProjection, ref sum, ref matchingCorners);
        AccumulateForwardTipCorner(source, new Vector3(max.x, max.y, min.z), forward, maxProjection, ref sum, ref matchingCorners);
        AccumulateForwardTipCorner(source, new Vector3(max.x, max.y, max.z), forward, maxProjection, ref sum, ref matchingCorners);
    }

    private void ScanBoundsCorner(Transform source, Vector3 localCorner, Vector3 forward, ref float maxProjection, ref int scannedCorners)
    {
        Vector3 cornerWorld = source.TransformPoint(localCorner);
        maxProjection = Mathf.Max(maxProjection, Vector3.Dot(cornerWorld, forward));
        scannedCorners++;
    }

    private void AccumulateForwardTipCorner(Transform source, Vector3 localCorner, Vector3 forward, float maxProjection, ref Vector3 sum, ref int matchingCorners)
    {
        Vector3 cornerWorld = source.TransformPoint(localCorner);
        float projection = Vector3.Dot(cornerWorld, forward);
        if (maxProjection - projection > GunMuzzleTipFaceThreshold)
        {
            return;
        }

        sum += cornerWorld;
        matchingCorners++;
    }

    private Vector3 EstimateMuzzleLocalPosition(WeaponSlot slot, Transform modelRoot)
    {
        if (slot.type == WeaponType.Gun)
        {
            return EstimateForwardBoundsTip(modelRoot, new Vector3(0f, 0.035f, 0.62f));
        }

        if (slot.type == WeaponType.Rifle)
        {
            return EstimateForwardBoundsTip(modelRoot, new Vector3(-0.55f, -0.06f, 0.03f));
        }

        return Vector3.zero;
    }

    private Vector3 EstimateForwardBoundsTip(Transform modelRoot, Vector3 fallback)
    {
        if (modelRoot == null)
        {
            return fallback;
        }

        Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            return fallback;
        }

        bool hasBounds = false;
        Vector3 min = Vector3.zero;
        Vector3 max = Vector3.zero;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            Bounds bounds = renderer.bounds;
            Vector3[] corners =
            {
                new Vector3(bounds.min.x, bounds.min.y, bounds.min.z),
                new Vector3(bounds.min.x, bounds.min.y, bounds.max.z),
                new Vector3(bounds.min.x, bounds.max.y, bounds.min.z),
                new Vector3(bounds.min.x, bounds.max.y, bounds.max.z),
                new Vector3(bounds.max.x, bounds.min.y, bounds.min.z),
                new Vector3(bounds.max.x, bounds.min.y, bounds.max.z),
                new Vector3(bounds.max.x, bounds.max.y, bounds.min.z),
                new Vector3(bounds.max.x, bounds.max.y, bounds.max.z)
            };

            foreach (Vector3 corner in corners)
            {
                Vector3 local = modelRoot.InverseTransformPoint(corner);
                if (!hasBounds)
                {
                    min = local;
                    max = local;
                    hasBounds = true;
                }
                else
                {
                    min = Vector3.Min(min, local);
                    max = Vector3.Max(max, local);
                }
            }
        }

        if (!hasBounds)
        {
            return fallback;
        }

        Vector3 center = (min + max) * 0.5f;
        Vector3 localCameraForward = fpsCameraTransform != null
            ? modelRoot.InverseTransformDirection(fpsCameraTransform.forward).normalized
            : Vector3.forward;

        float absX = Mathf.Abs(localCameraForward.x);
        float absY = Mathf.Abs(localCameraForward.y);
        float absZ = Mathf.Abs(localCameraForward.z);
        Vector3 muzzle = center;

        if (absX >= absY && absX >= absZ)
        {
            muzzle.x = localCameraForward.x >= 0f ? max.x : min.x;
        }
        else if (absY >= absX && absY >= absZ)
        {
            muzzle.y = localCameraForward.y >= 0f ? max.y : min.y;
        }
        else
        {
            muzzle.z = localCameraForward.z >= 0f ? max.z : min.z;
        }

        muzzle += localCameraForward * 0.045f;
        return muzzle;
    }

    private void AlignMuzzleRotation(Transform muzzle)
    {
        if (muzzle == null)
        {
            return;
        }

        if (fpsCameraTransform != null)
        {
            muzzle.rotation = Quaternion.LookRotation(fpsCameraTransform.forward, fpsCameraTransform.up);
        }
    }

    private void ApplyWeaponDefinition(WeaponSlot slot)
    {
        if (slot == null)
        {
            return;
        }

        if (playerShooting != null && slot.weaponDefinition != null)
        {
            playerShooting.ApplyWeaponDefinition(slot.weaponDefinition);
        }

        ApplyWeaponStatsToActions(slot);
    }

    private void ApplyWeaponStatsToActions(WeaponSlot slot)
    {
        if (slot == null || slot.activeModel == null || slot.weaponDefinition == null)
        {
            return;
        }

        KnifeSwing knifeSwing = slot.activeModel.GetComponent<KnifeSwing>();
        if (knifeSwing != null)
        {
            knifeSwing.damage = slot.weaponDefinition.damage;
            knifeSwing.range = slot.weaponDefinition.range;
            knifeSwing.swingRate = Mathf.Max(0.05f, slot.weaponDefinition.secondsBetweenShots);
            knifeSwing.visibleLocalPosition = ResolveFpsPosition(slot);
            knifeSwing.visibleLocalEulerAngles = ResolveFpsEulerAngles(slot);
            knifeSwing.visibleLocalScale = ResolveFpsScale(slot);
        }

        GrenadeThrower thrower = slot.activeModel.GetComponent<GrenadeThrower>();
        if (thrower != null)
        {
            thrower.grenadePrefab = slot.weaponPrefab;
            thrower.throwRate = Mathf.Max(0.05f, slot.weaponDefinition.secondsBetweenShots);
        }
    }

    private void SetWeaponActionsEnabled(WeaponType currentType, bool hasEquippedWeapon)
    {
        if (knifeSwings != null)
        {
            foreach (KnifeSwing knifeSwing in knifeSwings)
            {
                if (knifeSwing != null)
                {
                    knifeSwing.enabled = hasEquippedWeapon && currentType == WeaponType.Knife;
                }
            }
        }

        if (grenadeThrowers != null)
        {
            foreach (GrenadeThrower grenadeThrower in grenadeThrowers)
            {
                if (grenadeThrower != null)
                {
                    grenadeThrower.enabled = hasEquippedWeapon && currentType == WeaponType.Grenade;
                }
            }
        }
    }

    private void RefreshActionComponents()
    {
        knifeSwings = GetComponentsInChildren<KnifeSwing>(true);
        grenadeThrowers = GetComponentsInChildren<GrenadeThrower>(true);
    }

    private void StartEquipAnimation(WeaponSlot slot)
    {
        if (slot == null || slot.activeModel == null)
        {
            return;
        }

        if (equipRoutine != null)
        {
            StopCoroutine(equipRoutine);
        }

        equipRoutine = StartCoroutine(EquipAnimation(slot));
    }

    private IEnumerator EquipAnimation(WeaponSlot slot)
    {
        Transform modelTransform = slot.activeModel.transform;
        Vector3 targetPosition = ResolveFpsPosition(slot);
        Quaternion targetRotation = Quaternion.Euler(ResolveFpsEulerAngles(slot));
        Vector3 targetScale = ResolveFpsScale(slot);
        Vector3 hiddenPosition = targetPosition + new Vector3(0f, -0.24f, -0.12f);
        Quaternion hiddenRotation = targetRotation * Quaternion.Euler(8f, 0f, -3f);

        modelTransform.localPosition = hiddenPosition;
        modelTransform.localRotation = hiddenRotation;
        modelTransform.localScale = targetScale;

        float elapsed = 0f;
        while (elapsed < equipAnimationDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / equipAnimationDuration);
            t = t * t * (3f - 2f * t);

            modelTransform.localPosition = Vector3.Lerp(hiddenPosition, targetPosition, t);
            modelTransform.localRotation = Quaternion.Slerp(hiddenRotation, targetRotation, t);
            modelTransform.localScale = targetScale;
            yield return null;
        }

        ApplyHeldPose(slot, modelTransform);
        equipRoutine = null;
    }

    private void ApplyHeldPose(WeaponSlot slot, Transform modelTransform)
    {
        if (modelTransform == null)
        {
            return;
        }

        modelTransform.localPosition = ResolveFpsPosition(slot);
        modelTransform.localRotation = Quaternion.Euler(ResolveFpsEulerAngles(slot));
        modelTransform.localScale = ResolveFpsScale(slot);
    }

    private void KeepEquippedWeaponVisible()
    {
        if (equipRoutine != null || !IsUsableSlot(currentSlot))
        {
            return;
        }

        WeaponSlot slot = slots[currentSlot];
        if (slot == null)
        {
            return;
        }

        if (slot.activeModel == null)
        {
            slot.activeModel = ResolveOrCreateActiveModel(slot, true);
        }

        if (slot.activeModel == null)
        {
            return;
        }

        if (weaponHolder != null && slot.activeModel.transform.parent != weaponHolder)
        {
            slot.activeModel.transform.SetParent(weaponHolder, false);
            ApplyHeldPose(slot, slot.activeModel.transform);
        }

        slot.activeModel.SetActive(true);
        SetHeldRenderersEnabled(slot.activeModel, true);

        if (slot.type == WeaponType.Gun)
        {
            ApplyHeldPose(slot, slot.activeModel.transform);
            ApplyGunFloorLookOffset(slot.activeModel, slot.activeModel.transform);
        }

        RefreshActiveFiringPoint(slot);
    }

    private void RefreshActiveFiringPoint(WeaponSlot slot)
    {
        if (playerShooting == null || slot == null || slot.activeModel == null)
        {
            return;
        }

        if (slot.type != WeaponType.Gun && slot.type != WeaponType.Rifle)
        {
            return;
        }

        Transform muzzle = EnsureFpsMuzzleTransform(slot, slot.activeModel.transform);
        if (muzzle != null)
        {
            playerShooting.fpMuzzlePoint = muzzle;
        }
    }

    private void ApplyGunFloorLookOffset(GameObject gunModel, Transform modelTransform)
    {
        if (gunModel == null || modelTransform == null)
        {
            return;
        }

        float lookDownAmount = GetLookDownAmount();
        Vector3 normalPosition = ResolveFpsPosition(slots[currentSlot]);
        Vector3 loweredPosition = normalPosition + new Vector3(0.08f, -0.38f, -0.16f);
        modelTransform.localPosition = Vector3.Lerp(normalPosition, loweredPosition, lookDownAmount);

        Vector3 normalScale = ResolveFpsScale(slots[currentSlot]);
        modelTransform.localScale = normalScale;
    }

    private float GetLookDownAmount()
    {
        if (fpsCameraTransform == null)
        {
            fpsCameraTransform = FindFpsCameraTransform();
        }

        if (fpsCameraTransform == null)
        {
            return 0f;
        }

        float pitch = NormalizeSignedAngle(fpsCameraTransform.localEulerAngles.x);
        float pitchAmount = Mathf.InverseLerp(8f, 22f, pitch);
        float lookingAtFloor = Vector3.Dot(fpsCameraTransform.forward.normalized, Vector3.down);
        float floorAmount = Mathf.InverseLerp(0.18f, 0.38f, lookingAtFloor);
        return Mathf.Clamp01(Mathf.Max(pitchAmount, floorAmount));
    }

    private float NormalizeSignedAngle(float angle)
    {
        return angle > 180f ? angle - 360f : angle;
    }

    private void DisableHeldWeaponShadows(GameObject model)
    {
        if (model == null)
        {
            return;
        }

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer != null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }
    }

    private bool HasRenderableGeometry(GameObject model)
    {
        if (model == null)
        {
            return false;
        }

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
            {
                return true;
            }
        }

        return false;
    }

    private void ApplyViewModelLayer(GameObject model)
    {
        if (model == null)
        {
            return;
        }

        int targetLayer = weaponHolder != null ? weaponHolder.gameObject.layer : gameObject.layer;
        foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = targetLayer;
        }
    }

    private void WarnIfViewModelMayBeInvisible(WeaponSlot slot, GameObject model)
    {
        if (slot == null || model == null)
        {
            return;
        }

        if (fpsCameraTransform == null)
        {
            fpsCameraTransform = FindFpsCameraTransform();
        }

        Camera fpsCamera = fpsCameraTransform != null ? fpsCameraTransform.GetComponent<Camera>() : null;
        if (fpsCamera == null || weaponHolder == null)
        {
            return;
        }

        int holderLayerMask = 1 << weaponHolder.gameObject.layer;
        if ((fpsCamera.cullingMask & holderLayerMask) == 0)
        {
            Debug.LogWarning($"FPS camera does not render the WeaponHolder layer for slot {GetSlotForType(slot.type) + 1} ({slot.type}).", this);
        }

        if (ResolveFpsPosition(slot).z <= fpsCamera.nearClipPlane)
        {
            Debug.LogWarning($"FPS pose for slot {GetSlotForType(slot.type) + 1} ({slot.type}) is too close to the camera near clip plane.", this);
        }
    }

    private void SetHeldRenderersEnabled(GameObject model, bool enabled)
    {
        if (model == null)
        {
            return;
        }

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer != null)
            {
                if (enabled)
                {
                    renderer.gameObject.SetActive(true);
                }

                renderer.enabled = enabled;
            }
        }
    }

    private Vector3 ResolveFpsPosition(WeaponSlot slot)
    {
        if (slot != null && slot.weaponDefinition != null && slot.weaponDefinition.overrideFpsPose)
        {
            return slot.weaponDefinition.fpsLocalPosition;
        }

        switch (slot != null ? slot.type : WeaponType.Gun)
        {
            case WeaponType.Knife:
                return new Vector3(0.35f, -0.22f, 0.72f);
            case WeaponType.Grenade:
                return new Vector3(0.28f, -0.28f, 0.62f);
            case WeaponType.Rifle:
                return new Vector3(0.32f, -0.25f, 0.86f);
            case WeaponType.Gun:
                return new Vector3(0.36f, -0.27f, 0.78f);
            default:
                return new Vector3(0.32f, -0.24f, 0.72f);
        }
    }

    private Vector3 ResolveFpsEulerAngles(WeaponSlot slot)
    {
        if (slot != null && slot.weaponDefinition != null && slot.weaponDefinition.overrideFpsPose)
        {
            return slot.weaponDefinition.fpsLocalEulerAngles;
        }

        switch (slot != null ? slot.type : WeaponType.Gun)
        {
            case WeaponType.Knife:
                return new Vector3(8f, -25f, 6f);
            case WeaponType.Grenade:
                return new Vector3(8f, -16f, -8f);
            case WeaponType.Rifle:
                return new Vector3(3f, -90f, 0f);
            case WeaponType.Gun:
                return new Vector3(3f, -90f, 0f);
            default:
                return new Vector3(3f, -90f, 0f);
        }
    }

    private Vector3 ResolveFpsScale(WeaponSlot slot)
    {
        if (slot != null && slot.weaponDefinition != null && slot.weaponDefinition.overrideFpsPose && slot.weaponDefinition.fpsLocalScale != Vector3.zero)
        {
            return slot.weaponDefinition.fpsLocalScale;
        }

        switch (slot != null ? slot.type : WeaponType.Gun)
        {
            case WeaponType.Knife:
                return Vector3.one * 1.35f;
            case WeaponType.Grenade:
                return Vector3.one * 0.85f;
            case WeaponType.Rifle:
                return Vector3.one * 1.05f;
            case WeaponType.Gun:
                return Vector3.one * 2.05f;
            default:
                return Vector3.one;
        }
    }

    private void PlayEquipFeedback(WeaponSlot slot)
    {
        if (equipAudioSource == null)
        {
            return;
        }

        AudioClip clip = slot != null && slot.weaponDefinition != null ? slot.weaponDefinition.equipClip : null;
        if (clip == null)
        {
            clip = GetGeneratedEquipClip();
        }

        equipAudioSource.PlayOneShot(clip, equipSoundVolume);
    }

    private AudioClip GetGeneratedEquipClip()
    {
        if (generatedEquipClip != null)
        {
            return generatedEquipClip;
        }

        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * GeneratedEquipClipLength);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float normalized = i / (float)sampleCount;
            float envelope = Mathf.Exp(-normalized * 11f);
            float click = Mathf.Sin(2f * Mathf.PI * 760f * t) * 0.42f;
            float body = Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.22f;
            samples[i] = (click + body) * envelope;
        }

        generatedEquipClip = AudioClip.Create("GeneratedWeaponEquipClick", sampleCount, 1, sampleRate, false);
        generatedEquipClip.SetData(samples, 0);
        return generatedEquipClip;
    }
}
