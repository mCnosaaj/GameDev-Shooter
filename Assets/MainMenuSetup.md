# Kill the Monster Main Menu Setup

1. Open the Unity project.
2. In the top menu, run `Tools > Kill the Monster > Create Main Menu Scene`.
3. The tool creates `Assets/Scenes/MainMenu.unity`, puts it before `Assets/Scenes/Level_01.unity` in Build Settings, and sets Unity Play Mode to start from the menu scene.
4. Open `Assets/Scenes/MainMenu.unity` and press Play to test the fade-in, hover effects, options panel, and scene loading.
5. Optional ambient music: select `MainMenuCanvas`, find the `Audio Source` component, and assign a creepy music clip. The `MainMenuController` will loop it automatically.

The Play button loads `Level_01` and locks/hides the cursor for gameplay. The menu scene shows and unlocks the cursor when it starts.

If Unity ever starts directly in `Level_01` again, run `Tools > Kill the Monster > Fix Menu Play Startup`.
