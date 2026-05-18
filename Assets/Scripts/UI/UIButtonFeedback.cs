using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;

public class UIButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public float scaleMultiplier = 1.1f;
    public float animationDuration = 0.1f;
    public Color hoverColor = new Color(0.9f, 0.9f, 0.9f);
    
    private Vector3 originalScale;
    private Color originalColor;
    private Image targetImage;
    private RectTransform rectTransform;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        targetImage = GetComponent<Image>();
        originalScale = rectTransform.localScale;
        if (targetImage != null) originalColor = targetImage.color;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        StopAllCoroutines();
        StartCoroutine(ScaleTo(originalScale * scaleMultiplier));
        if (targetImage != null) targetImage.color = hoverColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        StopAllCoroutines();
        StartCoroutine(ScaleTo(originalScale));
        if (targetImage != null) targetImage.color = originalColor;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // Simple click "bump"
        StopAllCoroutines();
        StartCoroutine(ClickEffect());
    }

    IEnumerator ScaleTo(Vector3 target)
    {
        float elapsed = 0f;
        Vector3 startScale = rectTransform.localScale;
        while (elapsed < animationDuration)
        {
            rectTransform.localScale = Vector3.Lerp(startScale, target, elapsed / animationDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        rectTransform.localScale = target;
    }

    IEnumerator ClickEffect()
    {
        rectTransform.localScale = originalScale * 0.9f;
        yield return new WaitForSeconds(0.05f);
        StartCoroutine(ScaleTo(originalScale * scaleMultiplier));
    }
}