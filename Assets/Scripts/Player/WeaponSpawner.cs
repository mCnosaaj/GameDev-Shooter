using UnityEngine;

public class WeaponSpawner : MonoBehaviour
{
    private const float MinimumRespawnTime = 0.1f;

    public GameObject weaponPickupPrefab;
    public GameObject weaponModelPrefab;
    public WeaponDefinition weaponDefinition;
    public WeaponType type;
    [Min(MinimumRespawnTime)] public float respawnTime = 20f;

    private GameObject currentInstance;
    private bool isWaitingForRespawn;
    private bool hasSpawnedAtLeastOnce;
    private float respawnTimer;

    private void Start()
    {
        Spawn();
    }

    private void Update()
    {
        if (!isWaitingForRespawn)
        {
            if (hasSpawnedAtLeastOnce && currentInstance == null)
            {
                Debug.LogWarning($"Respawn recovery: {type} pickup reference was missing, restarting timer.", this);
                StartRespawnTimer();
            }

            return;
        }

        respawnTimer += Time.deltaTime;
        if (respawnTimer >= GetRespawnDelay())
        {
            Respawn();
        }
    }

    public void OnPickedUp(WeaponPickup pickup)
    {
        if (isWaitingForRespawn)
        {
            Debug.LogWarning($"Pickup ignored for {type}: respawn timer is already running.", this);
            return;
        }

        GameObject pickedObject = pickup != null ? pickup.gameObject : currentInstance;
        if (pickedObject == null)
        {
            StartRespawnTimer();
            return;
        }

        if (currentInstance != null && pickedObject != currentInstance)
        {
            Debug.LogWarning($"Ignoring stale pickup for {pickedObject.name}; current spawn is {currentInstance.name}.", this);
            return;
        }

        if (type == WeaponType.Grenade)
        {
            Debug.Log($"Grenade picked up by player. Starting respawn from spawner '{name}'.", this);
        }

        currentInstance = null;
        HidePickupImmediately(pickedObject);
        Debug.Log(type == WeaponType.Grenade ? $"Grenade destroyed: {pickedObject.name}." : $"Weapon destroyed: {pickedObject.name}.", this);
        Destroy(pickedObject);

        StartRespawnTimer();
    }

    private void Respawn()
    {
        isWaitingForRespawn = false;
        respawnTimer = 0f;
        Spawn();

        if (currentInstance != null)
        {
            Debug.Log(type == WeaponType.Grenade ? $"Grenade respawned at {transform.position}." : $"Weapon respawned: {type}.", this);
        }
    }

    private void Spawn()
    {
        if (currentInstance != null)
        {
            return;
        }

        if (weaponPickupPrefab == null)
        {
            Debug.LogError($"Cannot spawn {type}: weapon pickup prefab is missing.", this);
            return;
        }

        currentInstance = Instantiate(weaponPickupPrefab, transform.position, transform.rotation);
        if (currentInstance == null)
        {
            Debug.LogError($"Cannot spawn {type}: Instantiate returned null.", this);
            return;
        }

        WeaponPickup pickup = currentInstance.GetComponent<WeaponPickup>();
        if (pickup == null)
        {
            Debug.LogError($"Spawned pickup {currentInstance.name} is missing a WeaponPickup component.", currentInstance);
            return;
        }

        pickup.type = type;
        pickup.spawner = this;
        pickup.weaponDefinition = weaponDefinition;

        if (pickup.prefab == null && weaponModelPrefab != null)
        {
            pickup.prefab = weaponModelPrefab;
        }

        currentInstance.SetActive(true);
        SetCollidersEnabled(currentInstance, true);
        SetRenderersEnabled(currentInstance, true);
        pickup.ResetForSpawn();
        hasSpawnedAtLeastOnce = true;

        Debug.Log($"Spawned {type} pickup at {transform.position}.", this);
    }

    private void StartRespawnTimer()
    {
        isWaitingForRespawn = true;
        respawnTimer = 0f;
        Debug.Log($"Respawn timer started for {type}. Delay: {GetRespawnDelay():0.0}s.", this);
    }

    private float GetRespawnDelay()
    {
        return Mathf.Max(MinimumRespawnTime, respawnTime);
    }

    private void HidePickupImmediately(GameObject pickupObject)
    {
        SetCollidersEnabled(pickupObject, false);
        SetRenderersEnabled(pickupObject, false);
        pickupObject.SetActive(false);
    }

    private void SetCollidersEnabled(GameObject root, bool enabled)
    {
        if (root == null)
        {
            return;
        }

        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        foreach (Collider pickupCollider in colliders)
        {
            if (pickupCollider != null)
            {
                pickupCollider.enabled = enabled;
            }
        }
    }

    private void SetRenderersEnabled(GameObject root, bool enabled)
    {
        if (root == null)
        {
            return;
        }

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer pickupRenderer in renderers)
        {
            if (pickupRenderer != null)
            {
                pickupRenderer.enabled = enabled;
            }
        }
    }

    private void OnValidate()
    {
        if (respawnTime < MinimumRespawnTime)
        {
            respawnTime = MinimumRespawnTime;
        }
    }
}
