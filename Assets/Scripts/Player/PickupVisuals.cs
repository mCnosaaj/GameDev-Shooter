using UnityEngine;

public class PickupVisuals : MonoBehaviour
{
    public float rotationSpeed = 50f;
    public float bobSpeed = 2f;
    public float bobAmount = 0.2f;
    public Color glowColor = new Color(1f, 0.85f, 0.25f);
    public float glowRange = 3f;
    public float glowIntensity = 1.6f;

    private Vector3 startPosition;
    private bool startPositionSet;
    private Light glowLight;

    private void OnEnable()
    {
        startPositionSet = false;
        EnsureGlow();
    }

    private void Update()
    {
        if (!startPositionSet)
        {
            startPosition = transform.position;
            startPositionSet = true;
        }

        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);

        float newY = startPosition.y + Mathf.Sin(Time.time * bobSpeed) * bobAmount;
        transform.position = new Vector3(startPosition.x, newY, startPosition.z);

        if (glowLight != null)
        {
            glowLight.intensity = glowIntensity + Mathf.Sin(Time.time * bobSpeed * 2f) * 0.35f;
        }
    }

    private void EnsureGlow()
    {
        glowLight = GetComponentInChildren<Light>();
        if (glowLight == null)
        {
            GameObject glowObject = new GameObject("PickupGlow");
            glowObject.transform.SetParent(transform);
            glowObject.transform.localPosition = Vector3.zero;
            glowLight = glowObject.AddComponent<Light>();
            glowLight.type = LightType.Point;
        }

        glowLight.color = glowColor;
        glowLight.range = glowRange;
        glowLight.intensity = glowIntensity;
    }
}
