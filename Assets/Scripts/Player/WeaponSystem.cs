using UnityEngine;

public enum WeaponType { Gun, Rifle, Grenade, Knife }

[System.Serializable]
public class WeaponSlot
{
    public WeaponType type;
    public bool isOwned;
    public GameObject weaponPrefab;
    public WeaponDefinition weaponDefinition;
    public GameObject activeModel;
}
