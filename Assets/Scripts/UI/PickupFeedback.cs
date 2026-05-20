using UnityEngine;

public class PickupFeedback : MonoBehaviour
{
    public float bounceSpeed = 2f;
    public float bounceHeight = 0.5f;
    public float rotationSpeed = 50f;
    
    private Vector3 startPos;
    private Light glowLight;

    void Start()
    {
        startPos = transform.position;
        glowLight = GetComponentInChildren<Light>();
        if (glowLight == null)
        {
            GameObject lightObj = new GameObject("PickupGlow");
            lightObj.transform.SetParent(transform);
            lightObj.transform.localPosition = Vector3.zero;
            glowLight = lightObj.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.range = 3f;
            glowLight.intensity = 2f;
            glowLight.color = Color.yellow;
        }
    }

    void Update()
    {
        // Bounce
        float newY = startPos.y + Mathf.Sin(Time.time * bounceSpeed) * bounceHeight;
        transform.position = new Vector3(startPos.x, newY, startPos.z);

        // Rotate
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime);

        // Pulsate Glow
        if (glowLight != null)
        {
            glowLight.intensity = 2f + Mathf.Sin(Time.time * bounceSpeed * 2f);
        }
    }
}