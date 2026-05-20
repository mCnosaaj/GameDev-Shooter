using UnityEngine;

[RequireComponent(typeof(Light))]
public class ScaryLightFlicker : MonoBehaviour
{
    public float flickerSpeed = 9f;
    public float flickerAmount = 0.18f;
    public float randomPulseChance = 0.015f;

    private Light targetLight;
    private float baseIntensity;
    private float randomOffset;
    private float pulseTimer;

    private void Awake()
    {
        targetLight = GetComponent<Light>();
        baseIntensity = targetLight.intensity;
        randomOffset = Random.Range(0f, 100f);
    }

    private void Update()
    {
        if (targetLight == null)
        {
            return;
        }

        if (Random.value < randomPulseChance)
        {
            pulseTimer = Random.Range(0.06f, 0.18f);
        }

        float noise = Mathf.PerlinNoise(randomOffset, Time.time * flickerSpeed);
        float flicker = Mathf.Lerp(1f - flickerAmount, 1f + flickerAmount, noise);

        if (pulseTimer > 0f)
        {
            pulseTimer -= Time.deltaTime;
            flicker *= 0.55f;
        }

        targetLight.intensity = Mathf.Lerp(targetLight.intensity, baseIntensity * flicker, Time.deltaTime * 12f);
    }
}
