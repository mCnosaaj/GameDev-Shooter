# Kill the Monster Game Over UI Setup

The gameplay scene already has a `GameOverManager`, so the new system works from code:

1. Open `Assets/Scenes/Level_01.unity`.
2. Select the object with `GameOverManager` on it, usually the HUD/UI manager object.
3. Make sure `Player Health` points to the Player object's `PlayerHealth` component. If it is empty, the script will try to find it automatically.
4. Press Play, enter gameplay from the main menu, and reduce the player health to 0.

When health reaches 0, the game pauses, the cursor unlocks, and a dark horror Canvas appears with `YOU DIED`, `RETRY`, `MAIN MENU`, and `QUIT`.

Button behavior:

- `RETRY` reloads the current gameplay scene and skips the startup main-menu overlay.
- `MAIN MENU` loads `MainMenu` if that scene exists in Build Settings. If it has not been generated yet, it reloads gameplay and shows the runtime main-menu overlay.
- `QUIT` stops Play Mode in the editor or closes the built game.
