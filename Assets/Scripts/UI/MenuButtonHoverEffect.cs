using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MenuButtonHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
{
    private const string DefaultHoverClipPath = "Audio/UI/KillTheMonster_UI_Hover";
    private const string DefaultClickClipPath = "Audio/UI/KillTheMonster_UI_ClickConfirm";

    [SerializeField] private float hoverScale = 1.06f;
    [SerializeField] private float pressedScale = 0.98f;
    [SerializeField] private float animationSpeed = 16f;
    [SerializeField] private Color normalTextColor = new Color(0.82f, 0.72f, 0.66f, 1f);
    [SerializeField] private Color hoverTextColor = new Color(1f, 0.2f, 0.18f, 1f);
    [SerializeField] private Color normalBackgroundColor = new Color(0.08f, 0.07f, 0.07f, 0.82f);
    [SerializeField] private Color hoverBackgroundColor = new Color(0.22f, 0.02f, 0.02f, 0.95f);
    [Header("Audio")]
    [SerializeField] private AudioClip hoverClip;
    [SerializeField] private AudioClip clickClip;
    [SerializeField, Range(0f, 1f)] private float hoverVolume = 0.72f;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 0.9f;

    private RectTransform rectTransform;
    private Image targetImage;
    private TMP_Text label;
    private Vector3 baseScale;
    private Vector3 targetScale;
    private Color targetTextColor;
    private Color targetBackgroundColor;
    private bool isHovering;
    private static AudioSource sharedAudioSource;
    private static AudioListener sharedAudioListener;
    private static AudioClip defaultHoverClip;
    private static AudioClip defaultClickClip;
    private static float lastHoverTime;

    private void Awake()
    {
        rectTransform = transform as RectTransform;
        targetImage = GetComponent<Image>();
        label = GetComponentInChildren<TMP_Text>();

        baseScale = rectTransform != null ? rectTransform.localScale : Vector3.one;
        targetScale = baseScale;
        targetTextColor = normalTextColor;
        targetBackgroundColor = normalBackgroundColor;

        LoadDefaultClips();

        if (Application.isPlaying)
        {
            GetSharedAudioSource();
        }

        ApplyImmediate();
    }

    private void Update()
    {
        float t = 1f - Mathf.Exp(-animationSpeed * Time.unscaledDeltaTime);

        if (rectTransform != null)
        {
            rectTransform.localScale = Vector3.Lerp(rectTransform.localScale, targetScale, t);
        }

        if (label != null)
        {
            label.color = Color.Lerp(label.color, targetTextColor, t);
        }

        if (targetImage != null)
        {
            targetImage.color = Color.Lerp(targetImage.color, targetBackgroundColor, t);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;
        SetHoverState(true);
        PlayHoverSound();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;
        SetHoverState(false);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        targetScale = baseScale * pressedScale;
        PlayClickSound();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        targetScale = isHovering ? baseScale * hoverScale : baseScale;
    }

    public void OnSelect(BaseEventData eventData)
    {
        SetHoverState(true);
        PlayHoverSound();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        SetHoverState(false);
    }

    public void OnSubmit(BaseEventData eventData)
    {
        PlayClickSound();
    }

    private void SetHoverState(bool hovering)
    {
        targetScale = hovering ? baseScale * hoverScale : baseScale;
        targetTextColor = hovering ? hoverTextColor : normalTextColor;
        targetBackgroundColor = hovering ? hoverBackgroundColor : normalBackgroundColor;
    }

    private void ApplyImmediate()
    {
        if (label != null)
        {
            label.color = targetTextColor;
        }

        if (targetImage != null)
        {
            targetImage.color = targetBackgroundColor;
        }
    }

    private void PlayHoverSound()
    {
        if (!Application.isPlaying || Time.unscaledTime - lastHoverTime < 0.045f)
        {
            return;
        }

        lastHoverTime = Time.unscaledTime;
        PlaySound(hoverClip != null ? hoverClip : defaultHoverClip, hoverVolume);
    }

    private void PlayClickSound()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        PlaySound(clickClip != null ? clickClip : defaultClickClip, clickVolume);
    }

    private static void PlaySound(AudioClip clip, float volume)
    {
        if (clip == null || volume <= 0f)
        {
            return;
        }

        AudioSource source = GetSharedAudioSource();
        source.pitch = Random.Range(0.96f, 1.04f);
        source.PlayOneShot(clip, volume);
    }

    private static AudioSource GetSharedAudioSource()
    {
        if (sharedAudioSource != null)
        {
            EnsureAudioListener();
            return sharedAudioSource;
        }

        GameObject audioObject = new GameObject("Horror UI Audio");
        Object.DontDestroyOnLoad(audioObject);
        audioObject.hideFlags = HideFlags.HideInHierarchy;

        sharedAudioSource = audioObject.AddComponent<AudioSource>();
        sharedAudioSource.playOnAwake = false;
        sharedAudioSource.loop = false;
        sharedAudioSource.spatialBlend = 0f;
        sharedAudioSource.ignoreListenerPause = true;
        sharedAudioSource.volume = 1f;

        sharedAudioListener = audioObject.AddComponent<AudioListener>();
        audioObject.AddComponent<TemporaryUiAudioListener>();
        EnsureAudioListener();

        return sharedAudioSource;
    }

    private static void EnsureAudioListener()
    {
        if (sharedAudioSource == null)
        {
            return;
        }

        if (sharedAudioListener == null)
        {
            sharedAudioListener = sharedAudioSource.GetComponent<AudioListener>();
        }

        if (sharedAudioListener == null)
        {
            sharedAudioListener = sharedAudioSource.gameObject.AddComponent<AudioListener>();
        }

        sharedAudioListener.enabled = !HasOtherEnabledAudioListener(sharedAudioListener);
    }

    private static bool HasOtherEnabledAudioListener(AudioListener listenerToIgnore)
    {
        AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);

        for (int i = 0; i < listeners.Length; i++)
        {
            AudioListener listener = listeners[i];

            if (listener != null && listener != listenerToIgnore && listener.enabled && listener.gameObject.activeInHierarchy)
            {
                return true;
            }
        }

        return false;
    }

    private static void LoadDefaultClips()
    {
        if (defaultHoverClip == null)
        {
            defaultHoverClip = Resources.Load<AudioClip>(DefaultHoverClipPath);
        }

        if (defaultClickClip == null)
        {
            defaultClickClip = Resources.Load<AudioClip>(DefaultClickClipPath);
        }
    }

    private sealed class TemporaryUiAudioListener : MonoBehaviour
    {
        private AudioListener listener;

        private void Awake()
        {
            listener = GetComponent<AudioListener>();
        }

        private void Update()
        {
            if (listener == null)
            {
                return;
            }

            listener.enabled = !HasOtherEnabledAudioListener(listener);
        }
    }
}
