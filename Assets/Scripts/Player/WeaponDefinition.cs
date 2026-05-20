using UnityEngine;

[CreateAssetMenu(menuName = "Shooter/Weapon Definition", fileName = "WeaponDefinition")]
public class WeaponDefinition : ScriptableObject
{
    [Header("Identity")]
    public WeaponType weaponType = WeaponType.Gun;
    public GameObject weaponPrefab;
    public Sprite icon;

    [Header("Stats")]
    public int damage = 20;
    public float secondsBetweenShots = 0.15f;
    public float range = 100f;
    public int magazineSize = 30;
    public float reloadDuration = 1.5f;

    [Header("Feel")]
    public float spreadAngle = 0.35f;
    public float recoilPitch = 1.2f;
    public float recoilYaw = 0.35f;
    public float cameraFovKick = 2f;
    public float hitMarkerScale = 1.5f;

    [Header("FPS Presentation")]
    public GameObject fpsModelPrefab;
    public bool overrideFpsPose;
    public Vector3 fpsLocalPosition = Vector3.zero;
    public Vector3 fpsLocalEulerAngles = Vector3.zero;
    public Vector3 fpsLocalScale = Vector3.one;
    public AudioClip equipClip;

    [Header("Feedback")]
    public AudioClip fireClip;
    public AudioClip reloadClip;
    public AudioClip emptyClip;
    public AudioClip hitClip;
    public GameObject impactEffectPrefab;
    public Color hitMarkerColor = Color.red;
}
