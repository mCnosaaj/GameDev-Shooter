using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ShopUpgradeClickProxy : MonoBehaviour, IPointerClickHandler
{
    private WeaponUpgradeManager upgradeManager;
    private Button button;
    private string itemName;
    private int cost;

    public void Configure(WeaponUpgradeManager manager, Button targetButton, string targetItemName, int targetCost)
    {
        upgradeManager = manager;
        button = targetButton;
        itemName = targetItemName;
        cost = targetCost;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (button != null && button.interactable)
        {
            return;
        }

        if (upgradeManager != null)
        {
            upgradeManager.ShowInsufficientFunds(itemName, cost);
        }
    }
}
