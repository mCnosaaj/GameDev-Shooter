using UnityEngine;

public class SunCycle : MonoBehaviour
{
    public Light sun;
    public float morningDuration = 30f;
    public float eveningDuration = 30f;
    public float maxIntensity = 1.5f;
    public float minIntensity = 0.1f;

    private float timer;
    private bool isMorning = true;

    void Start()
    {
        if (sun == null)
            sun = GetComponent<Light>();
        
        timer = 0;
    }

    void Update()
    {
        timer += Time.deltaTime;

        float cycleTotal = isMorning ? morningDuration : eveningDuration;
        float progress = timer / cycleTotal;

        if (isMorning)
        {
            // Morning: Rise (0 to 90 degrees) and brighten
            float angle = Mathf.Lerp(0f, 90f, progress);
            sun.transform.rotation = Quaternion.Euler(angle, -30f, 0f);
            sun.intensity = Mathf.Lerp(minIntensity, maxIntensity, progress);
        }
        else
        {
            // Evening: Set (90 to 180 degrees) and dim
            float angle = Mathf.Lerp(90f, 180f, progress);
            sun.transform.rotation = Quaternion.Euler(angle, -30f, 0f);
            sun.intensity = Mathf.Lerp(maxIntensity, minIntensity, progress);
        }

        if (timer >= cycleTotal)
        {
            timer = 0;
            isMorning = !isMorning;
        }
    }
}
