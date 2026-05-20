using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class ScoreManager : MonoBehaviour
{
    public static int score;

    Text text;
    private int lastScore = -1;
    private RectTransform rectTransform;

    public RectTransform progressFill;
    public int scorePerLevel = 1000;

    void Awake ()
    {
        text = GetComponent <Text> ();
        rectTransform = GetComponent<RectTransform>();
        if (progressFill == null)
        {
            Transform fillTrans = transform.Find("ProgressBar/Fill");
            if (fillTrans != null) progressFill = fillTrans.GetComponent<RectTransform>();
        }
        score = 0;
    }

    void Update ()
    {
        if (score != lastScore)
        {
            if (text != null) text.text = "Score: " + score;
            UpdateProgressBar();
            if (lastScore != -1 && score > lastScore)
            {
                StopAllCoroutines();
                StartCoroutine(PopUI());
            }
            lastScore = score;
        }
    }

    void UpdateProgressBar()
    {
        if (progressFill != null)
        {
            float progress = (float)(score % scorePerLevel) / scorePerLevel;
            progressFill.anchorMax = new Vector2(progress, 1);
        }
    }

    IEnumerator PopUI()
    {
        float elapsed = 0f;
        float duration = 0.2f;
        Vector3 originalScale = Vector3.one;
        Vector3 targetScale = Vector3.one * 1.5f;

        if (rectTransform == null)
        {
            yield break;
        }

        // Scale up
        while (elapsed < duration / 2)
        {
            rectTransform.localScale = Vector3.Lerp(originalScale, targetScale, elapsed / (duration / 2));
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        elapsed = 0f;
        // Scale down
        while (elapsed < duration / 2)
        {
            rectTransform.localScale = Vector3.Lerp(targetScale, originalScale, elapsed / (duration / 2));
            elapsed += Time.deltaTime;
            yield return null;
        }
        rectTransform.localScale = originalScale;
    }
}
