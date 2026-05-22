using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeaponPickup : MonoBehaviour
{
    private const string PromptText = "Press E to Pick Up";
    private static readonly List<WeaponPickup> ActivePickups = new List<WeaponPickup>();

    public WeaponType type;
    public GameObject prefab;
    public WeaponDefinition weaponDefinition;
    public AudioClip pickupClip;
    [SerializeField, Min(0.25f)] private float pickupDistance = 1.15f;
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [SerializeField] private bool allowPickupWhenAlreadyOwned;

    [HideInInspector] public WeaponSpawner spawner;

    private static PlayerInventory cachedInventory;
    private static WeaponPickup nearestPickup;
    private static Canvas promptCanvas;
    private static TextMeshProUGUI promptLabel;
    private static int lastGlobalUpdateFrame = -1;

    private bool hasBeenPickedUp;
    private Collider[] pickupColliders;
    private Renderer[] pickupRenderers;

    private void Awake()
    {
        if (pickupDistance < 0.25f)
        {
            pickupDistance = 1.15f;
        }

        if (pickupKey == KeyCode.None)
        {
            pickupKey = KeyCode.E;
        }

        CachePickupComponents();
        DisablePickupActionComponents();
    }

    private void OnEnable()
    {
        hasBeenPickedUp = false;
        DisablePickupActionComponents();
        RegisterPickup(this);
        SetPickupVisibleAndPhysical(true);
    }

    private void OnDisable()
    {
        UnregisterPickup(this);
    }

    private void OnDestroy()
    {
        UnregisterPickup(this);
    }

    private void Update()
    {
        UpdateGlobalPickupInteraction();
    }

    private static void RegisterPickup(WeaponPickup pickup)
    {
        if (pickup != null && !ActivePickups.Contains(pickup))
        {
            ActivePickups.Add(pickup);
        }
    }

    private static void UnregisterPickup(WeaponPickup pickup)
    {
        ActivePickups.Remove(pickup);
        if (nearestPickup == pickup)
        {
            nearestPickup = null;
            SetPromptVisible(false);
        }
    }

    private static void UpdateGlobalPickupInteraction()
    {
        if (lastGlobalUpdateFrame == Time.frameCount)
        {
            return;
        }

        lastGlobalUpdateFrame = Time.frameCount;

        if (Time.timeScale == 0f)
        {
            nearestPickup = null;
            SetPromptVisible(false);
            return;
        }

        PlayerInventory inventory = GetPlayerInventory();
        if (inventory == null)
        {
            nearestPickup = null;
            SetPromptVisible(false);
            return;
        }

        nearestPickup = FindNearestPickup(inventory);
        if (nearestPickup == null)
        {
            SetPromptVisible(false);
            return;
        }

        SetPromptVisible(true);
        if (Input.GetKeyDown(nearestPickup.pickupKey))
        {
            nearestPickup.TryPickup(inventory);
        }
    }

    private static PlayerInventory GetPlayerInventory()
    {
        if (cachedInventory != null && cachedInventory.isActiveAndEnabled)
        {
            return cachedInventory;
        }

        cachedInventory = Object.FindFirstObjectByType<PlayerInventory>();
        return cachedInventory;
    }

    private static WeaponPickup FindNearestPickup(PlayerInventory inventory)
    {
        Transform inventoryTransform = inventory.transform;
        WeaponPickup nearest = null;
        float nearestDistance = float.MaxValue;

        for (int i = ActivePickups.Count - 1; i >= 0; i--)
        {
            WeaponPickup pickup = ActivePickups[i];
            if (pickup == null || pickup.hasBeenPickedUp || !pickup.isActiveAndEnabled)
            {
                ActivePickups.RemoveAt(i);
                continue;
            }

            if (inventory.HasWeapon(pickup.type) && !pickup.CanPickupWhenAlreadyOwned())
            {
                continue;
            }

            float distance = pickup.GetDistanceTo(inventoryTransform.position);
            if (distance <= pickup.pickupDistance && distance < nearestDistance)
            {
                nearest = pickup;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private void TryPickup(PlayerInventory inventory)
    {
        if (hasBeenPickedUp || inventory == null)
        {
            return;
        }

        float distance = GetDistanceTo(inventory.transform.position);
        if (distance > pickupDistance)
        {
            Debug.Log($"Pickup blocked: {type} is too far away ({distance:0.00}m, max {pickupDistance:0.00}m).", this);
            return;
        }

        GameObject resolvedPrefab = prefab != null ? prefab : weaponDefinition != null ? weaponDefinition.weaponPrefab : null;
        if (resolvedPrefab == null)
        {
            Debug.LogError($"Cannot pick up {type}: inventory prefab is missing on {name}.", this);
            return;
        }

        hasBeenPickedUp = true;
        SetPickupVisibleAndPhysical(false);

        if (!inventory.AddWeapon(type, resolvedPrefab, weaponDefinition))
        {
            hasBeenPickedUp = false;
            SetPickupVisibleAndPhysical(true);
            Debug.Log($"Pickup cancelled: {type} was not added to inventory.", this);
            return;
        }

        if (type == WeaponType.Grenade)
        {
            Debug.Log($"Grenade picked up: {name} at {transform.position}.", this);
        }

        if (pickupClip != null)
        {
            AudioSource.PlayClipAtPoint(pickupClip, transform.position);
        }

        Debug.Log($"Pickup success: {type} collected from {name}.", this);

        if (spawner != null)
        {
            spawner.OnPickedUp(this);
        }
        else
        {
            DestroyPickupObject();
        }
    }

    public void ResetForSpawn()
    {
        hasBeenPickedUp = false;
        CachePickupComponents();
        DisablePickupActionComponents();
        SetPickupVisibleAndPhysical(true);
        RegisterPickup(this);
    }

    public void DestroyPickupObject()
    {
        SetPickupVisibleAndPhysical(false);
        Debug.Log($"Weapon destroyed: {name}.", this);
        Destroy(gameObject);
    }

    private bool CanPickupWhenAlreadyOwned()
    {
        // Grenades are repeat pickups: collecting them again should consume the
        // world pickup and restart the spawner without creating duplicate slots.
        return allowPickupWhenAlreadyOwned || type == WeaponType.Grenade;
    }

    private float GetDistanceTo(Vector3 playerPosition)
    {
        float nearestDistance = Vector3.Distance(transform.position, playerPosition);

        if (pickupRenderers == null || pickupRenderers.Length == 0)
        {
            pickupRenderers = GetComponentsInChildren<Renderer>(true);
        }

        foreach (Renderer pickupRenderer in pickupRenderers)
        {
            if (pickupRenderer == null || !pickupRenderer.enabled)
            {
                continue;
            }

            Vector3 closestPoint = pickupRenderer.bounds.ClosestPoint(playerPosition);
            float distance = Vector3.Distance(closestPoint, playerPosition);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
            }
        }

        return nearestDistance;
    }

    private void CachePickupComponents()
    {
        pickupColliders = GetComponentsInChildren<Collider>(true);
        pickupRenderers = GetComponentsInChildren<Renderer>(true);
    }

    private void SetPickupVisibleAndPhysical(bool enabled)
    {
        if (pickupColliders == null || pickupColliders.Length == 0)
        {
            pickupColliders = GetComponentsInChildren<Collider>(true);
        }

        if (pickupRenderers == null || pickupRenderers.Length == 0)
        {
            pickupRenderers = GetComponentsInChildren<Renderer>(true);
        }

        foreach (Collider pickupCollider in pickupColliders)
        {
            if (pickupCollider != null)
            {
                pickupCollider.enabled = enabled;
            }
        }

        foreach (Renderer pickupRenderer in pickupRenderers)
        {
            if (pickupRenderer != null)
            {
                pickupRenderer.enabled = enabled;
            }
        }
    }

    private void DisablePickupActionComponents()
    {
        // Pickup prefabs are display/interaction objects. Some imported grenade
        // pickups include live grenade behaviour, which made them explode and
        // disappear from the spawner before the player touched them.
        foreach (FearGrenade fearGrenade in GetComponentsInChildren<FearGrenade>(true))
        {
            if (fearGrenade != null)
            {
                fearGrenade.enabled = false;
            }
        }

        foreach (GrenadeThrower grenadeThrower in GetComponentsInChildren<GrenadeThrower>(true))
        {
            if (grenadeThrower != null)
            {
                grenadeThrower.enabled = false;
            }
        }

        foreach (KnifeSwing knifeSwing in GetComponentsInChildren<KnifeSwing>(true))
        {
            if (knifeSwing != null)
            {
                knifeSwing.enabled = false;
            }
        }
    }

    private static void SetPromptVisible(bool visible)
    {
        EnsurePrompt();
        if (promptCanvas != null)
        {
            promptCanvas.gameObject.SetActive(visible);
        }
    }

    private static void EnsurePrompt()
    {
        if (promptCanvas != null)
        {
            return;
        }

        GameObject canvasObject = new GameObject("WeaponPickupPromptCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        promptCanvas = canvasObject.GetComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        promptCanvas.sortingOrder = 1000;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform labelRect = new GameObject("PickupPrompt", typeof(RectTransform)).GetComponent<RectTransform>();
        labelRect.SetParent(canvasObject.transform, false);
        labelRect.anchorMin = new Vector2(0.5f, 0.5f);
        labelRect.anchorMax = new Vector2(0.5f, 0.5f);
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.sizeDelta = new Vector2(620f, 68f);
        labelRect.anchoredPosition = new Vector2(0f, -210f);

        Image background = labelRect.gameObject.AddComponent<Image>();
        background.color = new Color(0.015f, 0.012f, 0.018f, 0.78f);
        background.raycastTarget = false;

        RectTransform textRect = new GameObject("Label", typeof(RectTransform)).GetComponent<RectTransform>();
        textRect.SetParent(labelRect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(18f, 0f);
        textRect.offsetMax = new Vector2(-18f, 0f);

        promptLabel = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        promptLabel.text = PromptText;
        promptLabel.alignment = TextAlignmentOptions.Center;
        promptLabel.fontSize = 30f;
        promptLabel.fontStyle = FontStyles.Bold;
        promptLabel.characterSpacing = 2f;
        promptLabel.color = new Color(0.92f, 0.86f, 0.78f, 1f);
        promptLabel.raycastTarget = false;

        Outline outline = labelRect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.5f, 0f, 0f, 0.7f);
        outline.effectDistance = new Vector2(2f, -2f);

        promptCanvas.gameObject.SetActive(false);
    }
}
