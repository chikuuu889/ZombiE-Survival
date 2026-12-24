# Last Stand — Zombie Survival

A third-person survival shooter set in an evacuated freight depot and a military relay station. Clear each sector and follow the extraction lights out.

## Play on Windows

Run `Builds/Windows/Last Stand.exe`. Keep the executable in its build folder with the accompanying data and DLLs. Start at the title screen, then follow the objective at the top left. The extraction beacon turns green when the final enemy in the sector goes down.

| Control | Action |
| --- | --- |
| WASD | Move |
| Mouse | Look and aim |
| Hold left mouse button | Fire the field rifle |
| R | Reload |
| E near an ammunition cache | Refill reserve ammo |
| Esc | Pause or resume |
| Enter | Activate the primary menu action |

The Warehouse has two waves and five infected. The Outpost has three waves and ten infected. Outpost enemies move faster. Ammunition caches are available in both sectors.

## Open and build in Unity

1. Open this folder with Unity Hub using Unity 6.2 (`6000.2.10f1`).
2. Open `Assets/Scenes/Level_01_Warehouse.unity` and enter Play Mode.
3. Use **Last Stand → Build Windows Player** to rebuild the standalone executable.
4. Use **Last Stand → Verify Both Levels and Capture** in a visible Game view to run the automated Play Mode check and refresh the media in `Portfolio`.
5. Use **Last Stand → Verify Keyboard and Mouse Bindings** to exercise the configured controls through Unity Input System test devices.

## Edit the game

- Open either sector in `Assets/Scenes` to edit its layout, lighting, and sound. **Environment Details** contains set dressing, spotlights, and ambience. Solid cover is grouped under the level geometry so it can be included in NavMesh bakes.
- Expand **Canvas** in either scene to edit **Title Screen**, **HUD**, and **Pause and Results**. Each panel, label, and button is a regular Unity UI GameObject. Use the Inspector to edit its Rect Transform, Image, Text, or Button components. The Canvas Scaler uses a 1280 × 720 reference resolution.
- Select **Canvas** to see the references used by `FieldDisplay`. It connects the Canvas buttons to the mission actions and updates the HUD from gameplay values. The scene's **EventSystem** routes input to buttons using the project's UI Input Actions.
- Select **Mission** in either scene to tune the wave sizes, spawn points, and infected speed and damage. `Assets/Scripts/Gameplay` contains the mission and wave logic. Weapon and player code are in their corresponding script folders.

## Credits and contribution

The implementation, procedural art and sound, and verification tooling were generated with Codex in the user's Unity project. The user's confirmed contribution is creating the base Unity project and directing the scope and requirements. See `Assets/ASSET_CREDITS.md` for asset provenance.

See [QA results](Portfolio/QA.md) for the verified gameplay and Windows checks.
