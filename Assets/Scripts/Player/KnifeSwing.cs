using UnityEngine;
using System.Collections;

public class KnifeSwing : MonoBehaviour
{
    public float damage = 50f;
    public float range = 2f;
    public float hitRadius = 0.35f;
    public float swingRate = 0.5f;
    public Animator animator;
    public AudioClip swingClip;
    public Vector3 visibleLocalPosition = new Vector3(0.35f, -0.22f, 0.72f);
    public Vector3 visibleLocalEulerAngles = new Vector3(8f, -25f, 6f);
    public Vector3 visibleLocalScale = Vector3.one;
    
    private float nextSwingTime;
    private int shootableMask;
    private AudioSource audioSource;
    private FirstPersonController fpController;
    private Camera fpCamera;
    private Vector3 restLocalPosition;
    private Quaternion restLocalRotation;
    private Coroutine swingRoutine;
    private bool hasSwingTrigger;

    void Awake()
    {
        shootableMask = LayerMask.GetMask("Shootable");
        if (animator == null) animator = GetComponentInParent<Animator>();
        audioSource = GetComponent<AudioSource>();
        fpController = GetComponentInParent<FirstPersonController>();
        if (fpController != null) fpCamera = fpController.fpCamera;
        restLocalPosition = visibleLocalPosition;
        restLocalRotation = Quaternion.Euler(visibleLocalEulerAngles);
        hasSwingTrigger = HasAnimatorParameter(animator, "Swing", AnimatorControllerParameterType.Trigger);
    }

    private void OnEnable()
    {
        ApplyVisiblePose();
    }

    void Update()
    {
        if (Input.GetButtonDown("Fire1") && Time.time >= nextSwingTime && Time.timeScale != 0)
        {
            Swing();
        }
    }

    void Swing()
    {
        nextSwingTime = Time.time + swingRate;

        if (hasSwingTrigger)
        {
            animator.SetTrigger("Swing");
        }
        else
        {
            if (swingRoutine != null) StopCoroutine(swingRoutine);
            swingRoutine = StartCoroutine(ProceduralSwing());
        }

        if (audioSource != null && swingClip != null) audioSource.PlayOneShot(swingClip);
        if (fpController != null && fpController.IsFirstPerson()) fpController.AddRecoil(0.4f, Random.Range(-0.2f, 0.2f), 1f);

        if (TryFindMeleeTarget(out EnemyHealth enemyHealth, out Vector3 hitPoint))
        {
            enemyHealth.TakeDamage((int)damage, hitPoint);
            Debug.Log($"Knife hit: {enemyHealth.name} for {damage:0} damage.", this);
        }

        Debug.Log("Knife swing fired.", this);
    }

    private Ray GetAttackRay()
    {
        if (fpController != null && fpController.IsFirstPerson() && fpCamera != null)
        {
            return new Ray(fpCamera.transform.position, fpCamera.transform.forward);
        }

        Transform root = transform.root != null ? transform.root : transform;
        Vector3 origin = root.position + Vector3.up * 1.2f;
        return new Ray(origin, root.forward);
    }

    private bool TryFindMeleeTarget(out EnemyHealth enemyHealth, out Vector3 hitPoint)
    {
        Ray attackRay = GetAttackRay();
        int primaryMask = shootableMask != 0 ? shootableMask : Physics.DefaultRaycastLayers;

        if (TryFindMeleeTargetInMask(attackRay, primaryMask, out enemyHealth, out hitPoint))
        {
            return true;
        }

        if (shootableMask != 0)
        {
            return TryFindMeleeTargetInMask(attackRay, Physics.DefaultRaycastLayers, out enemyHealth, out hitPoint);
        }

        enemyHealth = null;
        hitPoint = attackRay.origin + attackRay.direction * range;
        return false;
    }

    private bool TryFindMeleeTargetInMask(Ray attackRay, int mask, out EnemyHealth enemyHealth, out Vector3 hitPoint)
    {
        enemyHealth = null;
        hitPoint = attackRay.origin + attackRay.direction * range;

        RaycastHit[] hits = Physics.SphereCastAll(attackRay, hitRadius, range, mask, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0)
        {
            return false;
        }

        float closestDistance = float.MaxValue;
        Transform ownRoot = transform.root;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null)
            {
                continue;
            }

            EnemyHealth candidate = hit.collider.GetComponentInParent<EnemyHealth>();
            if (candidate == null || candidate.transform.root == ownRoot)
            {
                continue;
            }

            if (hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                enemyHealth = candidate;
                hitPoint = hit.point;
            }
        }

        return enemyHealth != null;
    }

    private IEnumerator ProceduralSwing()
    {
        float halfDuration = Mathf.Max(0.05f, swingRate * 0.35f);
        Quaternion swingRotation = restLocalRotation * Quaternion.Euler(26f, -42f, -18f);
        Vector3 swingPosition = restLocalPosition + new Vector3(0.05f, -0.05f, 0.12f);

        float timer = 0f;
        while (timer < halfDuration)
        {
            float t = timer / halfDuration;
            transform.localRotation = Quaternion.Slerp(restLocalRotation, swingRotation, t);
            transform.localPosition = Vector3.Lerp(restLocalPosition, swingPosition, t);
            timer += Time.deltaTime;
            yield return null;
        }

        timer = 0f;
        while (timer < halfDuration)
        {
            float t = timer / halfDuration;
            transform.localRotation = Quaternion.Slerp(swingRotation, restLocalRotation, t);
            transform.localPosition = Vector3.Lerp(swingPosition, restLocalPosition, t);
            timer += Time.deltaTime;
            yield return null;
        }

        ApplyVisiblePose();
        swingRoutine = null;
    }

    private void ApplyVisiblePose()
    {
        restLocalPosition = visibleLocalPosition;
        restLocalRotation = Quaternion.Euler(visibleLocalEulerAngles);
        transform.localPosition = restLocalPosition;
        transform.localRotation = restLocalRotation;
        transform.localScale = visibleLocalScale;
    }

    private bool HasAnimatorParameter(Animator targetAnimator, string parameterName, AnimatorControllerParameterType parameterType)
    {
        if (targetAnimator == null)
        {
            return false;
        }

        foreach (AnimatorControllerParameter parameter in targetAnimator.parameters)
        {
            if (parameter.name == parameterName && parameter.type == parameterType)
            {
                return true;
            }
        }

        return false;
    }
}
