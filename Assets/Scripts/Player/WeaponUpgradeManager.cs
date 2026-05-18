using UnityEngine;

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
    public UnityEngine.UI.Button dmgButton;
    public UnityEngine.UI.Button rateButton;
    public UnityEngine.UI.Button magButton;

    void Update()
    {
        if (dmgButton != null) dmgButton.interactable = ScoreManager.score >= damageCost;
        if (rateButton != null) rateButton.interactable = ScoreManager.score >= fireRateCost;
        if (magButton != null) magButton.interactable = ScoreManager.score >= magazineCost;
    }

    public void UpgradeDamage()
    {
        if (ScoreManager.score >= damageCost)
        {
            ScoreManager.score -= damageCost;
            playerShooting.damagePerShot += damageIncrement;
            Debug.Log("Upgraded Damage: " + playerShooting.damagePerShot);
        }
    }

    public void UpgradeFireRate()
    {
        if (ScoreManager.score >= fireRateCost)
        {
            ScoreManager.score -= fireRateCost;
            playerShooting.timeBetweenBullets = Mathf.Max(0.05f, playerShooting.timeBetweenBullets - fireRateDecrement);
            Debug.Log("Upgraded Fire Rate: " + playerShooting.timeBetweenBullets);
        }
    }

    public void UpgradeMagazine()
    {
        if (ScoreManager.score >= magazineCost)
        {
            ScoreManager.score -= magazineCost;
            playerShooting.magazineSize += magazineIncrement;
            Debug.Log("Upgraded Magazine: " + playerShooting.magazineSize);
        }
    }
}
