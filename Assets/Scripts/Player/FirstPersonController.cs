using UnityEngine;
using UnityEngine.UI;

public class FirstPersonController : MonoBehaviour
{
    public Camera fpCamera;
    public GameObject fpWeaponModel;
    public GameObject tpModel; // Third-person model
    public float mouseSensitivity = 100f;
    public Transform playerBody;
    [SerializeField] private bool startInFirstPerson = true;

    [Header("Input Deadzones")]
    [SerializeField, Min(0f)] private float mouseLookDeadzone = 0.03f;
    [SerializeField, Range(0f, 0.95f)] private float movementBobDeadzone = 0.2f;
    [SerializeField] private bool debugLookInput = false;
    [SerializeField, Min(0.1f)] private float lookDebugLogInterval = 1f;

    [Header("Movement Feel")]
    [SerializeField] private float sprintFovBonus = 6f;
    [SerializeField] private float crouchFovPenalty = 3f;
    [SerializeField] private float fovSmoothSpeed = 8f;

    private float xRotation = 0f;
    private bool isFirstPerson = false;
    private Camera mainCamera;
    private PlayerMovement playerMovement;
    private PlayerShooting playerShooting;
    private PlayerInventory playerInventory;
    private GameObject fpsToggleButton;

    [Header("Sway & Bob")]
    public float swayAmount = 0.02f;
    public float maxSwayAmount = 0.06f;
    public float swaySmoothAmount = 6f;
    public float bobSpeed = 10f;
    public float bobAmount = 0.05f;

    private Vector3 weaponOriginPos;
    private float bobTimer = 0;

    private Rigidbody rb;
    private float lastLookDebugTime = -999f;
    private Vector2 lastLoggedLookInput = Vector2.positiveInfinity;
    private float baseFov;
    private float currentFovKick;
    private bool isMoving;
    private bool isSprinting;
    private bool isCrouching;
    private UIMaster cachedUIMaster;

    void Start()
    {
        mainCamera = Camera.main;
        playerMovement = GetComponent<PlayerMovement>();
        playerShooting = GetComponentInChildren<PlayerShooting>(true);
        playerInventory = GetComponent<PlayerInventory>();
        rb = GetComponent<Rigidbody>();
        if (playerBody == null)
        {
            playerBody = transform;
        }
        
        if (tpModel == null)
        {
            Transform tpm = transform.Find("Player");
            if (tpm != null) tpModel = tpm.gameObject;
        }

        if (fpWeaponModel != null)
        {
            weaponOriginPos = fpWeaponModel.transform.localPosition;
            fpWeaponModel.SetActive(false);
        }

        if (fpCamera != null)
        {
            baseFov = fpCamera.fieldOfView;
            fpCamera.gameObject.SetActive(false);
        }

        // Find the FPS Toggle Button in the scene
        if (fpsToggleButton == null)
            fpsToggleButton = GameObject.Find("FPToggleButton");
        
        // Initial crosshair state
        UpdateCrosshairVisibility();

        if (startInFirstPerson)
        {
            SetFirstPerson(true);
        }
    }

    void Update()
    {
        if (isFirstPerson)
        {
            PlayerHealth ph = GetComponent<PlayerHealth>();
            if (ph != null && ph.currentHealth <= 0)
            {
                if (Cursor.lockState != CursorLockMode.None)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                return;
            }

            HandleWeaponSwayAndBob();
            UpdateCameraFeel();
        }
    }

    void LateUpdate()
    {
        if (isFirstPerson && Time.timeScale != 0 && Cursor.lockState == CursorLockMode.Locked)
        {
            HandleMouseLook();
        }
    }

    void HandleWeaponSwayAndBob()
    {
        if (fpWeaponModel == null) return;

        // Sway
        Vector2 lookInput = ReadFilteredMouseLook();
        float mouseX = -lookInput.x * swayAmount;
        float mouseY = -lookInput.y * swayAmount;
        mouseX = Mathf.Clamp(mouseX, -maxSwayAmount, maxSwayAmount);
        mouseY = Mathf.Clamp(mouseY, -maxSwayAmount, maxSwayAmount);

        Vector3 finalSwayPos = new Vector3(mouseX, mouseY, 0);
        
        // Bob
        Vector2 movementInput = ApplyDeadzone(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), movementBobDeadzone);
        Vector3 finalBobPos = Vector3.zero;

        if (movementInput.sqrMagnitude > 0f)
        {
            bobTimer += Time.deltaTime * bobSpeed;
            finalBobPos.y = Mathf.Sin(bobTimer) * bobAmount;
            finalBobPos.x = Mathf.Cos(bobTimer / 2) * bobAmount;
        }
        else
        {
            bobTimer = 0;
            finalBobPos = Vector3.Lerp(finalBobPos, Vector3.zero, Time.deltaTime * bobSpeed);
        }

        fpWeaponModel.transform.localPosition = Vector3.Lerp(fpWeaponModel.transform.localPosition, weaponOriginPos + finalSwayPos + finalBobPos, Time.deltaTime * swaySmoothAmount);
    }

    public void ToggleFirstPerson()
    {
        SetFirstPerson(!isFirstPerson);
    }

    public void SetFirstPerson(bool enabled)
    {
        isFirstPerson = enabled;
        AudioListener mainAL = mainCamera != null ? mainCamera.GetComponent<AudioListener>() : null;
        AudioListener fpAL = fpCamera != null ? fpCamera.GetComponent<AudioListener>() : null;

        if (isFirstPerson)
        {
            if (mainCamera != null) mainCamera.enabled = false;
            if (mainAL != null) mainAL.enabled = false;

            if (fpCamera != null)
            {
                fpCamera.gameObject.SetActive(true);
                fpCamera.enabled = true;
                if (fpAL == null)
                {
                    fpAL = fpCamera.gameObject.AddComponent<AudioListener>();
                }
            }
            if (fpAL != null) fpAL.enabled = true;

            if (fpWeaponModel != null) fpWeaponModel.SetActive(true);
            if (playerInventory != null) playerInventory.RefreshCurrentWeapon();
            if (tpModel != null) tpModel.SetActive(false);
            
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // Hide the toggle button if it exists
            if (fpsToggleButton != null) fpsToggleButton.SetActive(false);
        }
        else
        {
            if (mainCamera != null) mainCamera.enabled = true;
            if (mainAL != null) mainAL.enabled = true;

            if (fpCamera != null) 
            {
                fpCamera.enabled = false;
                fpCamera.gameObject.SetActive(false);
            }
            if (fpAL != null) fpAL.enabled = false;

            if (fpWeaponModel != null) fpWeaponModel.SetActive(false);
            if (tpModel != null) tpModel.SetActive(true);
            
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Show the toggle button if it exists
            if (fpsToggleButton != null) fpsToggleButton.SetActive(true);
        }

        UpdateCrosshairVisibility();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (cachedUIMaster == null) cachedUIMaster = FindFirstObjectByType<UIMaster>();
        bool shopOpen = cachedUIMaster != null && cachedUIMaster.IsShopOpen();
        if (hasFocus && isFirstPerson && Time.timeScale != 0f && !shopOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void UpdateCrosshairVisibility()
    {
        if (playerShooting != null && playerShooting.crosshair != null)
        {
            playerShooting.crosshair.gameObject.SetActive(isFirstPerson);
        }
    }

    void HandleMouseLook()
    {
        Vector2 rawLookInput = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        Vector2 filteredLookInput = ApplyDeadzone(rawLookInput, mouseLookDeadzone);
        LogLookInput(rawLookInput, filteredLookInput);

        float mouseX = filteredLookInput.x * mouseSensitivity * 0.05f;
        float mouseY = filteredLookInput.y * mouseSensitivity * 0.05f;

        if (mouseX != 0 || mouseY != 0)
        {
            xRotation -= mouseY;
            xRotation = Mathf.Clamp(xRotation, -90f, 90f);

            if (fpCamera != null)
            {
                fpCamera.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
            }
            
            if (rb != null)
            {
                Quaternion deltaRotation = Quaternion.Euler(0f, mouseX, 0f);
                rb.MoveRotation(rb.rotation * deltaRotation);
                rb.angularVelocity = Vector3.zero;
            }
            else if (playerBody != null)
            {
                playerBody.Rotate(Vector3.up * mouseX);
            }
        }
        else if (rb != null)
        {
            rb.angularVelocity = Vector3.zero;
        }
    }

    public void SetMovementState(bool moving, bool sprinting, bool crouching)
    {
        isMoving = moving;
        isSprinting = sprinting;
        isCrouching = crouching;
    }

    public void AddRecoil(float pitch, float yaw, float fovKick)
    {
        xRotation = Mathf.Clamp(xRotation - pitch, -90f, 90f);
        if (fpCamera != null)
        {
            fpCamera.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }

        if (rb != null)
        {
            rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, yaw, 0f));
            rb.angularVelocity = Vector3.zero;
        }
        else if (playerBody != null)
        {
            playerBody.Rotate(Vector3.up * yaw);
        }

        currentFovKick = Mathf.Max(currentFovKick, fovKick);
    }

    private void UpdateCameraFeel()
    {
        if (fpCamera == null)
        {
            return;
        }

        float movementFov = 0f;
        if (isMoving && isSprinting)
        {
            movementFov += sprintFovBonus;
        }

        if (isCrouching)
        {
            movementFov -= crouchFovPenalty;
        }

        currentFovKick = Mathf.Lerp(currentFovKick, 0f, fovSmoothSpeed * Time.deltaTime);
        float targetFov = baseFov + movementFov + currentFovKick;
        fpCamera.fieldOfView = Mathf.Lerp(fpCamera.fieldOfView, targetFov, fovSmoothSpeed * Time.deltaTime);
    }

    private Vector2 ReadFilteredMouseLook()
    {
        return ApplyDeadzone(new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")), mouseLookDeadzone);
    }

    private Vector2 ApplyDeadzone(Vector2 input, float deadzone)
    {
        if (input.sqrMagnitude <= deadzone * deadzone)
        {
            return Vector2.zero;
        }

        return input;
    }

    private void LogLookInput(Vector2 rawLookInput, Vector2 filteredLookInput)
    {
        if (!debugLookInput || Time.unscaledTime - lastLookDebugTime < lookDebugLogInterval)
        {
            return;
        }

        bool inputChanged = (filteredLookInput - lastLoggedLookInput).sqrMagnitude > 0.0001f;
        bool hasInput = filteredLookInput.sqrMagnitude > 0f;
        if (!inputChanged && !hasInput)
        {
            return;
        }

        lastLookDebugTime = Time.unscaledTime;
        lastLoggedLookInput = filteredLookInput;
        Debug.Log($"Look input raw=({rawLookInput.x:F3}, {rawLookInput.y:F3}) filtered=({filteredLookInput.x:F3}, {filteredLookInput.y:F3}) deadzone={mouseLookDeadzone:F3}", this);
    }

    public bool IsFirstPerson()
    {
        return isFirstPerson;
    }
}
