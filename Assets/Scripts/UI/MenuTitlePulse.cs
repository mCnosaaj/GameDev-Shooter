using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class MenuTitlePulse : MonoBehaviour
{
    [SerializeField] private Color baseColor = new Color(0.88f, 0.78f, 0.7f, 1f);
    [SerializeField] private Color pulseColor = new Color(1f, 0.06f, 0.03f, 1f);
    [SerializeField] private float pulseSpeed = 1.25f;
    [SerializeField] private Vector2 minGlowOffset = new Vector2(2f, -2f);
    [SerializeField] private Vector2 maxGlowOffset = new Vector2(6f, -6f);

    private TMP_Text titleText;
    private Shadow[] shadows;
    private Outline[] outlines;

    private void Awake()
    {
        titleText = GetComponent<TMP_Text>();
        shadows = GetComponents<Shadow>();
        outlines = GetComponents<Outline>();
    }

    private void Update()
    {
        float pulse = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;

        if (titleText != null)
        {
            titleText.color = Color.Lerp(baseColor, pulseColor, pulse * 0.35f);
        }

        Color glowColor = pulseColor;
        glowColor.a = Mathf.Lerp(0.35f, 0.85f, pulse);
        Vector2 glowOffset = Vector2.Lerp(minGlowOffset, maxGlowOffset, pulse);

        for (int i = 0; i < shadows.Length; i++)
        {
            if (shadows[i] == null)
            {
                continue;
            }

            shadows[i].effectColor = glowColor;
            shadows[i].effectDistance = glowOffset;
        }

        for (int i = 0; i < outlines.Length; i++)
        {
            if (outlines[i] == null)
            {
                continue;
            }

            outlines[i].effectColor = glowColor;
        }
    }
}
