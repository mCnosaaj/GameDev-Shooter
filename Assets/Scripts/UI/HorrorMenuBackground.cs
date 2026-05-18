using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class HorrorMenuBackground : MonoBehaviour
{
    public RectTransform[] driftingLayers = new RectTransform[0];
    public Graphic[] pulsingGraphics = new Graphic[0];
    public Vector2 driftAmplitude = new Vector2(24f, 10f);
    public Vector2 driftFrequency = new Vector2(0.08f, 0.13f);
    public float pulseSpeed = 0.8f;

    private Vector2[] startPositions;
    private Color[] startColors;

    private void Awake()
    {
        CacheStartPositions();
        CacheStartColors();
    }

    private void Update()
    {
        if (driftingLayers == null || pulsingGraphics == null)
        {
            return;
        }

        float time = Time.unscaledTime;

        for (int i = 0; i < driftingLayers.Length; i++)
        {
            RectTransform layer = driftingLayers[i];

            if (layer == null)
            {
                continue;
            }

            float phase = i * 1.73f;
            layer.anchoredPosition = startPositions[i] + new Vector2(
                Mathf.Sin((time + phase) * driftFrequency.x) * driftAmplitude.x,
                Mathf.Cos((time + phase) * driftFrequency.y) * driftAmplitude.y);
        }

        float pulse = Mathf.Lerp(0.65f, 1f, (Mathf.Sin(time * pulseSpeed) + 1f) * 0.5f);

        for (int i = 0; i < pulsingGraphics.Length; i++)
        {
            Graphic graphic = pulsingGraphics[i];

            if (graphic == null)
            {
                continue;
            }

            Color color = startColors[i];
            color.a *= pulse;
            graphic.color = color;
        }
    }

    private void CacheStartPositions()
    {
        if (driftingLayers == null)
        {
            driftingLayers = new RectTransform[0];
        }

        startPositions = new Vector2[driftingLayers.Length];

        for (int i = 0; i < driftingLayers.Length; i++)
        {
            startPositions[i] = driftingLayers[i] != null ? driftingLayers[i].anchoredPosition : Vector2.zero;
        }
    }

    private void CacheStartColors()
    {
        if (pulsingGraphics == null)
        {
            pulsingGraphics = new Graphic[0];
        }

        startColors = new Color[pulsingGraphics.Length];

        for (int i = 0; i < pulsingGraphics.Length; i++)
        {
            startColors[i] = pulsingGraphics[i] != null ? pulsingGraphics[i].color : Color.clear;
        }
    }
}
