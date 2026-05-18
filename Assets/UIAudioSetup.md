# Kill the Monster UI Audio

Generated sounds:

- `Assets/Resources/Audio/UI/KillTheMonster_UI_Hover.wav`
- `Assets/Resources/Audio/UI/KillTheMonster_UI_ClickConfirm.wav`
- `Assets/Resources/Audio/UI/KillTheMonster_Menu_AmbienceLoop.wav`

The menu buttons use `MenuButtonHoverEffect`, which now auto-loads these clips from `Resources` and plays:

- Hover sound on pointer hover or keyboard/controller selection.
- Click/confirm sound on pointer down or submit.

No scene wiring is required for buttons that already have `MenuButtonHoverEffect`.

`MainMenuController` auto-loads and loops the ambience clip when the menu starts.
