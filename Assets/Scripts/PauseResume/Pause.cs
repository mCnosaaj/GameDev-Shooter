using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Pause : MonoBehaviour
{
    public GameObject pauseMenuPanel; // Assign this in the inspector
    bool paused = false;

    void Start()
    {
        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);
    }

    public void pausegame()
    {
        paused = !paused;

        if (paused)
        {
            Time.timeScale = 0;
            AudioListener.pause = true;
            if (pauseMenuPanel != null) pauseMenuPanel.SetActive(true);
            
            // Unlock cursor for UI interaction
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Time.timeScale = 1;
            AudioListener.pause = false;
            if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
            
            // Re-lock cursor if in first person
            // Note: the ToggleFirstPerson handles this usually, but good to be safe.
        }
    }
}
