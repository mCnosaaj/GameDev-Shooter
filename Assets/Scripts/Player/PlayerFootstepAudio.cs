using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class PlayerFootstepAudio : MonoBehaviour
{
    public AudioClip[] footstepClips;
    public float walkStepInterval = 0.42f;
    public float sprintStepInterval = 0.28f;
    [Range(0f, 1f)] public float volume = 0.42f;

    private AudioSource audioSource;
    private Rigidbody playerRigidbody;
    private AudioClip generatedFootstepClip;
    private float stepTimer;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        playerRigidbody = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (Time.timeScale == 0f || !IsMoving())
        {
            stepTimer = 0f;
            return;
        }

        float interval = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? sprintStepInterval : walkStepInterval;
        stepTimer += Time.deltaTime;
        if (stepTimer < interval)
        {
            return;
        }

        stepTimer = 0f;
        PlayFootstep();
    }

    private bool IsMoving()
    {
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (input.sqrMagnitude > 0.04f)
        {
            return true;
        }

        if (playerRigidbody == null)
        {
            return false;
        }

        Vector3 velocity = playerRigidbody.linearVelocity;
        velocity.y = 0f;
        return velocity.sqrMagnitude > 0.08f;
    }

    private void PlayFootstep()
    {
        AudioClip clip = GetFootstepClip();
        if (clip != null)
        {
            audioSource.pitch = Random.Range(0.92f, 1.08f);
            audioSource.PlayOneShot(clip, volume);
        }
    }

    private AudioClip GetFootstepClip()
    {
        if (footstepClips != null && footstepClips.Length > 0)
        {
            return footstepClips[Random.Range(0, footstepClips.Length)];
        }

        if (generatedFootstepClip == null)
        {
            generatedFootstepClip = CreateGeneratedFootstep();
        }

        return generatedFootstepClip;
    }

    private AudioClip CreateGeneratedFootstep()
    {
        int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * 0.1f);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float normalized = i / (float)sampleCount;
            float envelope = Mathf.Exp(-normalized * 14f);
            samples[i] = Random.Range(-0.28f, 0.28f) * envelope;
        }

        AudioClip clip = AudioClip.Create("RuntimeFootstepThump", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
