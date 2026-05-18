using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum WeaponType { Gun, Rifle, Grenade, Knife }

[System.Serializable]
public class WeaponSlot
{
    public WeaponType type;
    public GameObject weaponPrefab;
    public GameObject activeModel;
}

public class PlayerInventory : MonoBehaviour
{
    public WeaponSlot[] slots = new WeaponSlot[5];
    public int currentSlot = -1;
    
    private PlayerShooting playerShooting;

    void Awake()
    {
        playerShooting = GetComponentInChildren<PlayerShooting>();
        
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) slots[i] = new WeaponSlot();
        }
    }

    void Update()
    {
        for (int i = 0; i < 5; i++)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)))
            {
                SwitchToSlot(i);
            }
        }
    }

    public void AddWeapon(WeaponType type, GameObject prefab)
    {
        if (prefab == null)
        {
            Debug.LogError("Cannot add weapon: Prefab is null!");
            return;
        }

        int slotIndex = GetSlotForType(type);
        if (slotIndex != -1)
        {
            if (slots[slotIndex] == null) slots[slotIndex] = new WeaponSlot();
            
            slots[slotIndex].type = type;
            slots[slotIndex].weaponPrefab = prefab;
            
            // Auto-link the active model from the WeaponHolder based on name
            if (slots[slotIndex].activeModel == null)
            {
                Transform holder = transform.Find("FPCamera/WeaponHolder");
                if (holder != null)
                {
                    string searchName = type.ToString();
                    if (type == WeaponType.Rifle) searchName = "HighQualityRifle";
                    if (type == WeaponType.Grenade) searchName = "GrenadeVisual";
                    
                    Transform modelTransform = holder.Find(searchName);
                    if (modelTransform != null)
                    {
                        slots[slotIndex].activeModel = modelTransform.gameObject;
                    }
                }
            }
            
            Debug.Log("Picked up weapon: " + type + " in slot " + (slotIndex + 1));

            // Auto-equip the newly picked up weapon
            SwitchToSlot(slotIndex);
        }
    }

    int GetSlotForType(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Gun: return 0;
            case WeaponType.Rifle: return 1;
            case WeaponType.Grenade: return 2;
            case WeaponType.Knife: return 3;
            default: return 4;
        }
    }

    public void SwitchToSlot(int index)
    {
        if (index < 0 || index >= slots.Length) return;
        
        // Fix: Check if we have the weapon prefab stored in the slot
        if (slots[index] == null || slots[index].weaponPrefab == null)
        {
            // Do not log "empty" if we are just initializing or switching back to an empty slot
            // but the user wants to know why it fails if they expect a weapon there.
            Debug.Log("Slot " + (index + 1) + " is empty.");
            return;
        }
        
        currentSlot = index;
        UpdateWeaponVisibility();
        
        Debug.Log("Equipped weapon: " + slots[index].type + " from slot " + (index + 1));
    }

    void UpdateWeaponVisibility()
    {
        if (currentSlot == -1) return;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && slots[i].activeModel != null)
            {
                slots[i].activeModel.SetActive(i == currentSlot);
            }
        }

        WeaponType currentType = slots[currentSlot].type;
        
        // Handle PlayerShooting (Gun/Rifle)
        if (playerShooting != null) 
        {
            playerShooting.enabled = (currentType == WeaponType.Gun || currentType == WeaponType.Rifle);
        }
    }
}

public class WeaponPickup : MonoBehaviour
{
    public WeaponType type;
    public GameObject prefab;
    [HideInInspector] public WeaponSpawner spawner;

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            PlayerInventory inv = other.GetComponent<PlayerInventory>();
            if (inv != null && prefab != null)
            {
                inv.AddWeapon(type, prefab);
                
                // Notify spawner instead of destroying
                if (spawner != null)
                {
                    spawner.OnPickedUp();
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}

public class WeaponSpawner : MonoBehaviour
{
    public GameObject weaponPickupPrefab;
    public GameObject weaponModelPrefab;
    public WeaponType type;
    public float respawnTime = 20f;
    
    private GameObject currentInstance;
    private GameObject previewInstance;
    private bool isWaitingForRespawn = false;
    private float timer;

    void Start()
    {
        Spawn();
    }

    void Update()
    {
        if (isWaitingForRespawn)
        {
            timer += Time.deltaTime;

            if (previewInstance == null && weaponModelPrefab != null)
            {
                CreatePreview();
            }

            if (timer >= respawnTime)
            {
                Respawn();
            }
        }
    }

    public void OnPickedUp()
    {
        if (currentInstance != null)
        {
            // Disable pickup but don't destroy it so we can reuse or just manage timer here
            currentInstance.SetActive(false);
            isWaitingForRespawn = true;
            timer = 0;
            Debug.Log("Weapon pickup hidden, respawning in 20 seconds");
        }
    }

    void Respawn()
    {
        isWaitingForRespawn = false;
        if (currentInstance != null)
        {
            currentInstance.SetActive(true);
            // Ensure collider is re-enabled if it was specifically disabled
            var col = currentInstance.GetComponent<Collider>();
            if (col != null) col.enabled = true;
        }
        else
        {
            Spawn();
        }

        if (previewInstance != null)
        {
            Destroy(previewInstance);
        }
        
        Debug.Log("Weapon pickup respawned");
    }

    void CreatePreview()
    {
        previewInstance = Instantiate(weaponModelPrefab, transform.position, transform.rotation);
        previewInstance.transform.SetParent(transform);
        previewInstance.transform.localPosition = Vector3.up * 0.5f;
        
        PickupVisuals visuals = previewInstance.AddComponent<PickupVisuals>();
        visuals.rotationSpeed = 60f;
        visuals.bobAmount = 0.15f;
        visuals.bobSpeed = 1.5f;

        foreach (var col in previewInstance.GetComponentsInChildren<Collider>()) col.enabled = false;
    }

    void Spawn()
    {
        if (previewInstance != null) Destroy(previewInstance);
        
        currentInstance = Instantiate(weaponPickupPrefab, transform.position, transform.rotation);
        WeaponPickup pickup = currentInstance.GetComponent<WeaponPickup>();
        if (pickup != null)
        {
            pickup.type = type;
            pickup.spawner = this;
            // Ensure visual state is correct
            currentInstance.SetActive(true);
        }
    }
}

public class PickupVisuals : MonoBehaviour
{
    public float rotationSpeed = 50f;
    public float bobSpeed = 2f;
    public float bobAmount = 0.2f;

    private Vector3 startPos;

    void Start()
    {
        startPos = transform.position;
    }

    void Update()
    {
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
        float newY = startPos.y + Mathf.Sin(Time.time * bobSpeed) * bobAmount;
        transform.position = new Vector3(startPos.x, newY, startPos.z);
    }
}



