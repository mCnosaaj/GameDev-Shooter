using UnityEngine;
using UnityEngine.UI;

public class FPSToggleButton : MonoBehaviour
{
    public FirstPersonController fpController;
    private Button button;

    void Start()
    {
        button = GetComponent<Button>();
        if (button != null)
        {
            button.onClick.AddListener(OnToggleClick);
        }
        
        // Position button at bottom right
        RectTransform rt = GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.anchorMin = new Vector2(1, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(1, 0);
            rt.anchoredPosition = new Vector2(-20, 20);
        }
    }

    void OnToggleClick()
    {
        if (fpController != null)
        {
            fpController.ToggleFirstPerson();
        }
    }
}
