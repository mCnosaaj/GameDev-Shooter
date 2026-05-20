using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public float speed = 6f;

    [Header("Input Filtering")]
    [SerializeField, Range(0f, 0.95f)] private float movementDeadzone = 0.2f;

    [Header("Movement Feel")]
    [SerializeField] private float sprintMultiplier = 1.45f;
    [SerializeField] private float crouchMultiplier = 0.55f;
    [SerializeField] private float crouchHeight = 0.85f;
    [SerializeField] private float crouchTransitionSpeed = 10f;

    [Header("Drift Prevention")]
    [SerializeField] private bool freezeHorizontalPositionWhenIdle = true;
    [SerializeField] private float groundedCheckDistance = 0.3f;

    Vector3 movement;
    Animator anim;
    Rigidbody playerRigidbody;
    CapsuleCollider capsuleCollider;
    CharacterController characterController;
    int floorMask;
    float camRayLength = 100f;
    private RigidbodyConstraints originalConstraints;
    private float originalCapsuleHeight;
    private Vector3 originalCapsuleCenter;
    private bool isSprinting;
    private bool isCrouching;

    private FirstPersonController fpController;

    private Camera mainCam;

    private void Awake()
    {
        //mendapatkan nilai mask dari layer yang bernama Floor
        floorMask = LayerMask.GetMask("Floor");

        //Mendapatkan komponen Animator
        anim = GetComponent<Animator>();

        //Mendapatkan komponen Rigidbody
        playerRigidbody = GetComponent<Rigidbody>();
        capsuleCollider = GetComponent<CapsuleCollider>();
        characterController = GetComponent<CharacterController>();
        if (capsuleCollider != null)
        {
            originalCapsuleHeight = capsuleCollider.height;
            originalCapsuleCenter = capsuleCollider.center;
        }

        if (playerRigidbody != null)
        {
            originalConstraints = playerRigidbody.constraints;
            playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            playerRigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        fpController = GetComponent<FirstPersonController>();
        mainCam = Camera.main;

        DisableDuplicateMovementScripts();
        DisableConflictingComponents();
    }

    private void FixedUpdate()
    {
        // Input is now handled by InputHandler/MoveCommand
        
        if (fpController == null || !fpController.IsFirstPerson())
        {
            Turning();
        }
    }

    public void Animating(float h, float v)
    {
        if (anim == null)
        {
            return;
        }

        Vector2 filteredInput = ApplyDeadzone(new Vector2(h, v), movementDeadzone);
        bool walking = filteredInput.sqrMagnitude > 0f;
        anim.SetBool("IsWalking", walking);
    }

    void Turning()
    {
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null || !mainCam.enabled) return;

        //Buat Ray dari posisi mouse di layar
        Ray camRay = mainCam.ScreenPointToRay(Input.mousePosition);

        //Buat raycast untuk floorHit
        RaycastHit floorHit;

        //Lakukan raycast
        if (Physics.Raycast(camRay, out floorHit, camRayLength, floorMask))
        {
            //Mendapatkan vector daro posisi player dan posisi floorHit
            Vector3 playerToMouse = floorHit.point - transform.position;
            playerToMouse.y = 0f;

            // Only rotate if the distance is significant to avoid jittering when mouse is over player
            if (playerToMouse.sqrMagnitude > 0.1f)
            {
                //Mendapatkan look rotation baru ke hit position
                Quaternion newRotation = Quaternion.LookRotation(playerToMouse);

                //Rotasi player
                playerRigidbody.MoveRotation(newRotation);
            }
        }
    }

    //Method player dapat berjalan
    public void Move(float h, float v)
    {
        if (playerRigidbody == null)
        {
            return;
        }

        Vector2 filteredInput = ApplyDeadzone(new Vector2(h, v), movementDeadzone);
        bool hasMovementInput = filteredInput.sqrMagnitude > 0f;

        if (fpController != null && fpController.IsFirstPerson())
        {
            // First Person movement is relative to player orientation
            movement = transform.forward * filteredInput.y + transform.right * filteredInput.x;
        }
        else
        {
            // Top-down movement is global
            movement.Set(filteredInput.x, 0f, filteredInput.y);
        }

        if (hasMovementInput)
        {
            RestoreMovementConstraints();

            //Menormalisasi nilai vector agar total panjang dari vector adalah 1
            movement = movement.normalized * GetCurrentSpeed() * Time.fixedDeltaTime * Mathf.Clamp01(filteredInput.magnitude);

            //Move to position
            playerRigidbody.MovePosition(transform.position + movement);
            ResetPlanarVelocity();
        }
        else
        {
            StopRigidbodyDrift();
        }

        ApplyCrouch();
        if (fpController != null)
        {
            fpController.SetMovementState(hasMovementInput, isSprinting, isCrouching);
        }
    }

    public void SetMovementModifiers(bool sprinting, bool crouching)
    {
        isCrouching = crouching;
        isSprinting = sprinting && !isCrouching;
    }

    private Vector2 ApplyDeadzone(Vector2 input, float deadzone)
    {
        if (input.sqrMagnitude <= deadzone * deadzone)
        {
            return Vector2.zero;
        }

        return Vector2.ClampMagnitude(input, 1f);
    }

    private void StopRigidbodyDrift()
    {
        ResetPlanarVelocity();
        playerRigidbody.angularVelocity = Vector3.zero;

        if (IsGrounded())
        {
            Vector3 velocity = playerRigidbody.linearVelocity;
            if (Mathf.Abs(velocity.y) < 0.05f)
            {
                playerRigidbody.linearVelocity = new Vector3(0f, 0f, 0f);
            }

            if (freezeHorizontalPositionWhenIdle)
            {
                playerRigidbody.constraints = originalConstraints | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
            }

            playerRigidbody.Sleep();
        }
    }

    private void RestoreMovementConstraints()
    {
        if (freezeHorizontalPositionWhenIdle && playerRigidbody.constraints != originalConstraints)
        {
            playerRigidbody.constraints = originalConstraints;
        }

        playerRigidbody.WakeUp();
    }

    private void ResetPlanarVelocity()
    {
        Vector3 currentVelocity = playerRigidbody.linearVelocity;
        playerRigidbody.linearVelocity = new Vector3(0f, currentVelocity.y, 0f);
    }

    private float GetCurrentSpeed()
    {
        if (isCrouching)
        {
            return speed * crouchMultiplier;
        }

        if (isSprinting)
        {
            return speed * sprintMultiplier;
        }

        return speed;
    }

    private void ApplyCrouch()
    {
        if (capsuleCollider == null || originalCapsuleHeight <= 0f)
        {
            return;
        }

        float targetHeight = isCrouching ? crouchHeight : originalCapsuleHeight;
        capsuleCollider.height = Mathf.Lerp(capsuleCollider.height, targetHeight, crouchTransitionSpeed * Time.fixedDeltaTime);
        float heightDelta = originalCapsuleHeight - capsuleCollider.height;
        capsuleCollider.center = originalCapsuleCenter - Vector3.up * (heightDelta * 0.5f);
    }

    private bool IsGrounded()
    {
        Vector3 origin = transform.position + Vector3.up * 0.1f;
        float checkDistance = groundedCheckDistance;
        if (capsuleCollider != null)
        {
            origin = transform.TransformPoint(capsuleCollider.center);
            origin.y -= Mathf.Max(0f, capsuleCollider.height * 0.5f - capsuleCollider.radius);
            checkDistance += capsuleCollider.radius + 0.05f;
        }

        return Physics.Raycast(origin, Vector3.down, checkDistance, ~0, QueryTriggerInteraction.Ignore);
    }

    private void DisableDuplicateMovementScripts()
    {
        MonoBehaviour[] behaviours = GetComponents<MonoBehaviour>();
        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour == null || behaviour == this || !behaviour.enabled)
            {
                continue;
            }

            if (behaviour.GetType().Name == nameof(PlayerMovement))
            {
                behaviour.enabled = false;
                Debug.LogWarning($"Disabled duplicate movement script '{behaviour.GetType().FullName}' on {name}.", this);
            }
        }
    }

    private void DisableConflictingComponents()
    {
        if (anim != null && anim.applyRootMotion)
        {
            anim.applyRootMotion = false;
            Debug.LogWarning("Disabled Animator root motion on player to prevent unintended movement.", this);
        }

        if (characterController != null && characterController.enabled)
        {
            characterController.enabled = false;
            Debug.LogWarning("Disabled CharacterController because this player uses Rigidbody movement.", this);
        }

        UnityEngine.AI.NavMeshAgent navMeshAgent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (navMeshAgent != null && navMeshAgent.enabled)
        {
            navMeshAgent.enabled = false;
            Debug.LogWarning("Disabled NavMeshAgent on player to prevent it from overriding manual movement.", this);
        }
    }

    // Method player berjalan lebih cepat
    public void SpeedUp()
    {
        speed = 10f;
        Invoke("ResetSpeed", 10);
    }

    // Mengembalikan ke speed semula
    public void ResetSpeed()
    {
        speed = 6f;
    }
}
