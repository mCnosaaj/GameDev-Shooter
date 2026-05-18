using System.Collections.Generic;
using UnityEngine;

public class InputHandler : MonoBehaviour
{
    public PlayerMovement playerMovement;
    public PlayerShooting playerShooting;
    private FirstPersonController fpController;

    //Queue untuk menyimpan list command
    Queue<Command> commands = new Queue<Command>();

    // Max history for undo
    private int maxHistory = 100;

    void Start()
    {
        fpController = GetComponent<FirstPersonController>();
    }

    private bool isUndoRequested = false;

    void Update()
    {
        // Toggle FPS mode with Tab
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            if (fpController != null) fpController.ToggleFirstPerson();
        }

        // Handle Undo input in Update to avoid missing frame
        if (Input.GetKeyDown(KeyCode.Z))
        {
            isUndoRequested = true;
        }

        //Mengahndle shoot
        Command shootCommand = InputShootHandling();
        if (shootCommand != null)
        {
            shootCommand.Execute();
        }
    }

    void FixedUpdate()
    {
        if (isUndoRequested)
        {
            Undo();
            isUndoRequested = false;
            return;
        }

        //Menghandle input movement
        Command moveCommand = InputMovementHandling();
        if (moveCommand != null)
        {
            commands.Enqueue(moveCommand);
            // Limit history size
            while (commands.Count > maxHistory)
            {
                commands.Dequeue();
            }

            moveCommand.Execute();
        }
        else
        {
            // Crucial: Call Move(0,0) when no movement keys are pressed
            // to prevent Rigidbody drift from residual velocity.
            if (playerMovement != null)
            {
                playerMovement.Move(0, 0);
                playerMovement.Animating(0, 0);
            }
        }
    }

    Command InputMovementHandling()
    {
        float h = 0;
        float v = 0;

        //Check jika movement sesuai dengan key nya
        if (Input.GetKey(KeyCode.D)) h = 1;
        else if (Input.GetKey(KeyCode.A)) h = -1;
        
        if (Input.GetKey(KeyCode.W)) v = 1;
        else if (Input.GetKey(KeyCode.S)) v = -1;

        // Only create command if there is actual movement
        if (h != 0 || v != 0)
        {
            return new MoveCommand(playerMovement, h, v);
        }
        
        return null;
    }

    Command Undo()
    {
        //Jika Queue command tidak kosong, lakukan perintah undo
        if (commands.Count > 0)
        {
            Command undoCommand = commands.Dequeue();
            undoCommand.UnExecute();
        }
        return null;
    }

    Command InputShootHandling()
    {
        //Jika menembak trigger shoot command
        if (Input.GetButtonDown("Fire1"))
        {
            return new ShootCommand(playerShooting);
        }
        else
        {
            return null;
        }
    }
}