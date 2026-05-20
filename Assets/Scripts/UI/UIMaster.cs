using UnityEngine;

public class UIMaster : MonoBehaviour
{
    public UIPanelAnimator upgradePanel;
    public float autoHideDistance = 5f;
    public KeyCode shopToggleKey = KeyCode.U;
    
    private GameObject player;
    private bool shopFocused;
    private FirstPersonController firstPersonController;

    void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            firstPersonController = player.GetComponent<FirstPersonController>();
        }

        if (upgradePanel == null)
            upgradePanel = FindFirstObjectByType<UIPanelAnimator>();

        shopFocused = false;
        if (upgradePanel != null)
        {
            upgradePanel.TogglePanel(true);
        }
    }

    void Update()
    {
        // Press U to focus the shop. The panel stays visible on the right,
        // while the cursor is released only when the player wants to click it.
        if (Input.GetKeyDown(shopToggleKey))
        {
            shopFocused = !shopFocused;
            if (upgradePanel != null) upgradePanel.TogglePanel(true);
            ApplyCursorState();
        }
    }

    public bool IsShopOpen()
    {
        return shopFocused;
    }

    public void CloseShop()
    {
        shopFocused = false;
        if (upgradePanel != null) upgradePanel.TogglePanel(true);
        ApplyCursorState();
    }

    private void ApplyCursorState()
    {
        if (shopFocused)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        if (firstPersonController == null && player != null)
        {
            firstPersonController = player.GetComponent<FirstPersonController>();
        }

        if (Time.timeScale != 0f && firstPersonController != null && firstPersonController.IsFirstPerson())
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
