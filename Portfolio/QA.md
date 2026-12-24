# Last Stand QA

## Unity Play Mode

The latest playthrough covered the Warehouse and Outpost with the new Canvas interface in Unity 6.2 (`6000.2.10f1`). The Begin Operation and Controls buttons were also exercised directly in Play Mode. See [the execution log](Playthrough-results.txt) and [the campaign recording](Last%20Stand%20-%20Both%20Levels.mp4).

| Checks | Executed result |
| --- | --- |
| QA-01 to QA-03 | Correct spawn. Forward, backward, and lateral movement. Floor and wall collision. Camera rotation. |
| QA-04 to QA-07 | Valid raycasts damage enemies and show hit feedback. Shots past rifle range leave the target untouched. Shot cadence, empty magazine, reload lockout, and reserve transfer passed. |
| QA-08 and QA-09 | An infected closed distance toward the player. A baked path routed around a freight obstacle. Enemies dealt damage in reach and left health unchanged while out of reach. |
| QA-10 and QA-14 | Health reached zero and the loss screen opened. Health stayed at zero. Restart restored the spawn position, full health, full magazine, and a clean wave state. |
| QA-11 to QA-13 | Warehouse cleared with 5 enemies in 2 waves. Extraction moved to a fresh Outpost with 10 enemies in 3 waves. The Outpost cleared and extraction showed the campaign win screen. |

The automated run reported zero errors or exceptions. The Warehouse scene already had its Main Camera Audio Listener disabled, which produces a warning while that scene is playing.

## Windows standalone

QA-15 passed on the user's PC. The rebuilt x64 executable displayed the Canvas title menu and loaded the Warehouse from the Begin Operation button. A mouse shot reduced the magazine from 18 to 17 in the Canvas HUD. Pause, resume, game over, restart, and both level results were covered in Unity Play Mode.

The Computer Use keyboard events did not register in the standalone window. In the [virtual-device binding check](Input-results.txt), Enter, WASD, mouse look, Escape pause and resume, left mouse firing, reload, and ammo resupply all passed through Unity's Input System in Play Mode. Physical keyboard input in the standalone remains unverified.

## Issue fixed

The first automated run inherited mouse state from the Editor menu click and exhausted the magazine before the fire-rate check. The rerun isolated the test driver's input and the game now requires a fresh trigger press after starting or resuming. The fire-rate, empty-magazine, and reload checks subsequently passed.

## Coverage notes

The complete campaign was driven in Unity Play Mode by the automated test. The gameplay recording is silent. Detailed frame-time profiling and compatibility across other PCs were outside this run.
