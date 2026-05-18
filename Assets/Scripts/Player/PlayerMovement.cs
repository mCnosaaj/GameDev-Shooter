using UnityEngine;
public class PlayerMovement : MonoBehaviour
{
    public float speed = 6f;
    Vector3 movement;
    Animator anim;
    Rigidbody playerRigidbody;
    int floorMask;
    float camRayLength = 100f;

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

        fpController = GetComponent<FirstPersonController>();
        mainCam = Camera.main;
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
        bool walking = h != 0f || v != 0f;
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
        if (fpController != null && fpController.IsFirstPerson())
        {
            // First Person movement is relative to player orientation
            movement = transform.forward * v + transform.right * h;
        }
        else
        {
            // Top-down movement is global
            movement.Set(h, 0f, v);
        }

        // Check if there is actual input
        if (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f)
        {
            //Menormalisasi nilai vector agar total panjang dari vector adalah 1
            movement = movement.normalized * speed * Time.deltaTime;

            //Move to position
            playerRigidbody.MovePosition(transform.position + movement);
        }
        else
        {
            // When no input, zero out the horizontal velocity to prevent drifting
            // but preserve vertical velocity for gravity.
            if (playerRigidbody != null)
            {
                Vector3 currentVelocity = playerRigidbody.linearVelocity;
                playerRigidbody.linearVelocity = new Vector3(0, currentVelocity.y, 0);
                playerRigidbody.angularVelocity = Vector3.zero;
            }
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