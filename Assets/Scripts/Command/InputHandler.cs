using System.Collections.Generic;
using UnityEngine;

public class InputHandler : MonoBehaviour
{
    public PlayerMovement playerMovement;
    public PlayerShooting playerShooting;

    [Header("Movement Input")]
    [SerializeField, Range(0f, 0.95f)] private float gamepadMoveDeadzone = 0.2f;
    [SerializeField] private bool debugMovementInput = false;
    [SerializeField, Min(0.1f)] private float debugLogInterval = 1f;

    [Header("Combat Input")]
    [SerializeField] private bool useShootingCommand = false;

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
    private float lastDebugLogTime = -999f;
    private Vector2 lastLoggedInput = Vector2.positiveInfinity;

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
        if (playerMovement != null)
        {
            playerMovement.SetMovementModifiers(ReadSprintInput(), ReadCrouchInput());
        }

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
        Vector2 keyboardInput = ReadKeyboardMovement();
        Vector2 rawAxisInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        Vector2 gamepadInput = ApplyDeadzone(rawAxisInput, gamepadMoveDeadzone);
        Vector2 movementInput = keyboardInput.sqrMagnitude > 0f ? keyboardInput : gamepadInput;

        LogMovementInput(rawAxisInput, movementInput);

        // Only create command if there is actual movement
        if (movementInput.sqrMagnitude > 0f)
        {
            return new MoveCommand(playerMovement, movementInput.x, movementInput.y);
        }
        
        return null;
    }

    private Vector2 ReadKeyboardMovement()
    {
        float h = 0f;
        float v = 0f;

        if (Input.GetKey(KeyCode.D)) h += 1f;
        if (Input.GetKey(KeyCode.A)) h -= 1f;
        if (Input.GetKey(KeyCode.W)) v += 1f;
        if (Input.GetKey(KeyCode.S)) v -= 1f;

        return Vector2.ClampMagnitude(new Vector2(h, v), 1f);
    }

    private Vector2 ApplyDeadzone(Vector2 input, float deadzone)
    {
        if (input.sqrMagnitude <= deadzone * deadzone)
        {
            return Vector2.zero;
        }

        return Vector2.ClampMagnitude(input, 1f);
    }

    private void LogMovementInput(Vector2 rawAxisInput, Vector2 filteredInput)
    {
        if (!debugMovementInput || Time.unscaledTime - lastDebugLogTime < debugLogInterval)
        {
            return;
        }

        bool inputChanged = (filteredInput - lastLoggedInput).sqrMagnitude > 0.0001f;
        bool hasInput = filteredInput.sqrMagnitude > 0f;
        if (!inputChanged && !hasInput)
        {
            return;
        }

        lastDebugLogTime = Time.unscaledTime;
        lastLoggedInput = filteredInput;
        Debug.Log($"Movement input raw=({rawAxisInput.x:F3}, {rawAxisInput.y:F3}) filtered=({filteredInput.x:F3}, {filteredInput.y:F3}) deadzone={gamepadMoveDeadzone:F2}", this);
    }

    private bool ReadSprintInput()
    {
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.JoystickButton8);
    }

    private bool ReadCrouchInput()
    {
        return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.JoystickButton9);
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
        if (!useShootingCommand)
        {
            return null;
        }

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
