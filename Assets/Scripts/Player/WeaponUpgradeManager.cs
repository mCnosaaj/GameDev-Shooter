using UnityEngine;
using UnityEngine.UI;

public class WeaponUpgradeManager : MonoBehaviour
{
    public PlayerShooting playerShooting;

    [Header("Upgrade Values")]
    public int damageIncrement = 10;
    public float fireRateDecrement = 0.02f;
    public int magazineIncrement = 10;

    [Header("Costs")]
    public int damageCost = 500;
    public int fireRateCost = 300;
    public int magazineCost = 400;

    [Header("UI Buttons")]
    public Button dmgButton;
    public Button rateButton;
    public Button magButton;

    void Start()
    {
        RefreshButtonLabels();
        AddClickProxy(dmgButton, "Damage", damageCost);
        AddClickProxy(rateButton, "Fire Rate", fireRateCost);
        AddClickProxy(magButton, "Magazine", magazineCost);
    }

    void Update()
    {
        if (dmgButton != null) dmgButton.interactable = ScoreManager.score >= damageCost;
        if (rateButton != null) rateButton.interactable = ScoreManager.score >= fireRateCost;
        if (magButton != null) magButton.interactable = ScoreManager.score >= magazineCost;
    }

    public void UpgradeDamage()
    {
        if (playerShooting != null && ScoreManager.score >= damageCost)
        {
            ScoreManager.score -= damageCost;
            playerShooting.damagePerShot += damageIncrement;
            Debug.Log("Upgraded Damage: " + playerShooting.damagePerShot);
        }
        else
        {
            ShowInsufficientFunds("Damage", damageCost);
        }
    }

    public void UpgradeFireRate()
    {
        if (playerShooting != null && ScoreManager.score >= fireRateCost)
        {
            ScoreManager.score -= fireRateCost;
            playerShooting.timeBetweenBullets = Mathf.Max(0.05f, playerShooting.timeBetweenBullets - fireRateDecrement);
            Debug.Log("Upgraded Fire Rate: " + playerShooting.timeBetweenBullets);
        }
        else
        {
            ShowInsufficientFunds("Fire Rate", fireRateCost);
        }
    }

    public void UpgradeMagazine()
    {
        if (playerShooting != null && ScoreManager.score >= magazineCost)
        {
            ScoreManager.score -= magazineCost;
            playerShooting.magazineSize += magazineIncrement;
            Debug.Log("Upgraded Magazine: " + playerShooting.magazineSize);
        }
        else
        {
            ShowInsufficientFunds("Magazine", magazineCost);
        }
    }

    public void ShowInsufficientFunds(string itemName, int cost)
    {
        int missing = Mathf.Max(1, cost - ScoreManager.score);
        GameplayHUDManager.ShowShopMessage($"Need {missing} more score for {itemName}.");
        Debug.Log($"Shop blocked: {itemName} costs {cost}, current score is {ScoreManager.score}.", this);
    }

    private void RefreshButtonLabels()
    {
        SetButtonLabel(dmgButton, $"DMG\n{damageCost}");
        SetButtonLabel(rateButton, $"RATE\n{fireRateCost}");
        SetButtonLabel(magButton, $"MAG\n{magazineCost}");
    }

    private void SetButtonLabel(Button button, string label)
    {
        if (button == null)
        {
            return;
        }

        Text text = button.GetComponentInChildren<Text>(true);
        if (text != null)
        {
            text.text = label;
        }
    }

    private void AddClickProxy(Button button, string itemName, int cost)
    {
        if (button == null)
        {
            return;
        }

        ShopUpgradeClickProxy proxy = button.GetComponent<ShopUpgradeClickProxy>();
        if (proxy == null)
        {
            proxy = button.gameObject.AddComponent<ShopUpgradeClickProxy>();
        }

        proxy.Configure(this, button, itemName, cost);
    }
}
