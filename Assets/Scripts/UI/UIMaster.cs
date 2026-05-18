using UnityEngine;

public class UIMaster : MonoBehaviour
{
    public UIPanelAnimator upgradePanel;
    public float autoHideDistance = 5f;
    
    private GameObject player;
    private bool panelVisible = true;

    void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        if (upgradePanel == null)
            upgradePanel = FindFirstObjectByType<UIPanelAnimator>();
    }

    void Update()
    {
        // Simple logic: Toggle panel with 'U' key
        if (Input.GetKeyDown(KeyCode.U))
        {
            panelVisible = !panelVisible;
            if (upgradePanel != null) upgradePanel.TogglePanel(panelVisible);
        }
    }
}