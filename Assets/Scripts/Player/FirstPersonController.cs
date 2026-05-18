using UnityEngine;
using UnityEngine.UI;

public class FirstPersonController : MonoBehaviour
{
    public Camera fpCamera;
    public GameObject fpWeaponModel;
    public GameObject tpModel; // Third-person model
    public float mouseSensitivity = 100f;
    public Transform playerBody;

    private float xRotation = 0f;
    private bool isFirstPerson = false;
    private Camera mainCamera;
    private PlayerMovement playerMovement;
    private PlayerShooting playerShooting;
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

    void Start()
    {
        mainCamera = Camera.main;
        playerMovement = GetComponent<PlayerMovement>();
        playerShooting = GetComponentInChildren<PlayerShooting>();
        rb = GetComponent<Rigidbody>();
        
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
            fpCamera.gameObject.SetActive(false);
        }

        // Find the FPS Toggle Button in the scene
        if (fpsToggleButton == null)
            fpsToggleButton = GameObject.Find("FPToggleButton");
        
        // Initial crosshair state
        UpdateCrosshairVisibility();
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
        }
    }

    void LateUpdate()
    {
        if (isFirstPerson && Time.timeScale != 0)
        {
            HandleMouseLook();
        }
    }

    void HandleWeaponSwayAndBob()
    {
        if (fpWeaponModel == null) return;

        // Sway
        float mouseX = -Input.GetAxis("Mouse X") * swayAmount;
        float mouseY = -Input.GetAxis("Mouse Y") * swayAmount;
        mouseX = Mathf.Clamp(mouseX, -maxSwayAmount, maxSwayAmount);
        mouseY = Mathf.Clamp(mouseY, -maxSwayAmount, maxSwayAmount);

        Vector3 finalSwayPos = new Vector3(mouseX, mouseY, 0);
        
        // Bob
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        Vector3 finalBobPos = Vector3.zero;

        if (Mathf.Abs(horizontal) > 0.1f || Mathf.Abs(vertical) > 0.1f)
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
        isFirstPerson = !isFirstPerson;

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
            }
            if (fpAL != null) fpAL.enabled = true;

            if (fpWeaponModel != null) fpWeaponModel.SetActive(true);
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

    void UpdateCrosshairVisibility()
    {
        if (playerShooting != null && playerShooting.crosshair != null)
        {
            playerShooting.crosshair.gameObject.SetActive(isFirstPerson);
        }
    }

    void HandleMouseLook()
    {
        // Mouse input is delta-based.
        float rawMouseX = Input.GetAxis("Mouse X");
        float rawMouseY = Input.GetAxis("Mouse Y");

        // Simple deadzone to prevent sensor noise from causing the camera to spin or drift
        float mouseX = (Mathf.Abs(rawMouseX) > 0.01f) ? rawMouseX * mouseSensitivity * 0.05f : 0f;
        float mouseY = (Mathf.Abs(rawMouseY) > 0.01f) ? rawMouseY * mouseSensitivity * 0.05f : 0f;

        if (mouseX != 0 || mouseY != 0)
        {
            xRotation -= mouseY;
            xRotation = Mathf.Clamp(xRotation, -90f, 90f);

            fpCamera.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
            
            if (rb != null)
            {
                Quaternion deltaRotation = Quaternion.Euler(0f, mouseX, 0f);
                rb.MoveRotation(rb.rotation * deltaRotation);
            }
            else
            {
                playerBody.Rotate(Vector3.up * mouseX);
            }
        }
    }

    public bool IsFirstPerson()
    {
        return isFirstPerson;
    }
}
