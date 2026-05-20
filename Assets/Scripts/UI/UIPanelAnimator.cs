using UnityEngine;
using System.Collections;

public class UIPanelAnimator : MonoBehaviour
{
    public Vector2 hiddenPositionOffset = new Vector2(400, 0);
    public float animationDuration = 0.5f;
    private RectTransform rectTransform;
    private Vector2 visiblePosition;
    private bool isVisible = true;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        visiblePosition = rectTransform.anchoredPosition;
    }

    public void SetVisiblePosition(Vector2 position, bool showNow)
    {
        if (rectTransform == null)
        {
            rectTransform = GetComponent<RectTransform>();
        }

        visiblePosition = position;
        isVisible = showNow;
        rectTransform.anchoredPosition = showNow ? visiblePosition : visiblePosition + hiddenPositionOffset;
    }

    public void TogglePanel(bool show)
    {
        if (show == isVisible) return;
        isVisible = show;
        StopAllCoroutines();
        StartCoroutine(AnimatePanel(show ? visiblePosition : visiblePosition + hiddenPositionOffset));
    }

    IEnumerator AnimatePanel(Vector2 target)
    {
        float elapsed = 0f;
        Vector2 start = rectTransform.anchoredPosition;
        while (elapsed < animationDuration)
        {
            rectTransform.anchoredPosition = Vector2.Lerp(start, target, elapsed / animationDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        rectTransform.anchoredPosition = target;
    }
}
