# INHUMANITY: Last Ferry Out

INHUMANITY is a single-player 3D action-survival game set in the Harbor District. You play a lone zombie who infects survivors, builds a horde, and spends XP-earned mutation points to grow stronger. Disable three harbor relays and board the last ferry as survivor resistance escalates.

## Open the project

- **Engine:** Unity 6.6, Editor version `6000.6.7f1`
- **Target platform:** Windows PC
- **Repository:** `Inhumanity/INHUMANITY_Test` source snapshot from Unity Version Control changeset 26

1. Download or switch to the repository's `main` branch.
2. In Unity Hub, select **Add project from disk** and choose the folder containing `Assets/`, `Packages/`, and `ProjectSettings/`.
3. Open with Unity Editor `6000.6.7f1` and let Unity finish importing.
4. Open `Assets/Scenes/InhumanityPlaytest.unity`, press **Play**, and select **New game**.

This repository contains the editable Unity project. Unity generates local caches and builds separately.

## Default controls

| Input | Action |
| --- | --- |
| WASD and mouse | Move and look |
| Left Shift and Space | Sprint and jump |
| Left and right mouse buttons | Attack and infect |
| E and 1 | Interact and use field dressing |
| J, R, K, L, F | Swarm, follow, stay, defend, and attack target |
| Tab, M, Escape | District map, mutations, and pause |

## Team No Mustard

| Group member | Contribution |
| --- | --- |
| Eliceo Andrade | Worked on a zombie character for the game. |
| Nathaniel Mcalpine | Applied merges, helped review Unity Version Control changesets, and created a branch to test new features before merging. |
| Adrian Rodarte | Tested the game and fixed bugs, including doors clipping into walls. Also contributed the UI scaling fix. |
| Yessica Serrano Martinez | Prepared drafts of the first and second Game Design Document (GDD) submissions and the PowerPoint presentation. |
| Anthony Velasquez | Created voxel character models and terrain textures. Led Harbor District playtesting and visual polish across streets, buildings, and the ferry area. Helped implement and verify relay progression and autosaves, NPC roaming and combat, horde-based difficulty, NPC health bars, the rotatable character preview, and HUD and map improvements. Coordinated Unity Version Control merges and rollback, updated the GDD with current screenshots, and prepared the GitHub submission. |

## How we built the game

**Survivors and zombies.** We created the character models directly in Unity using C# to generate block-shaped 3D meshes. The head, torso, arms, and legs are built from separate pieces so the limbs can move during walking, running, and attacks.

**Buildings and environment.** We assembled the Harbor District in Unity using simple 3D shapes. We varied their size, color, materials, and textures to distinguish the houses, shops, hospital, and waterfront. The characters and environment share a low-poly, blocky style inspired by *Unturned*.

**User interface.** We built the menus, gameplay HUD, and district map with C# and Unity’s built-in immediate-mode GUI (IMGUI). The scripts handle menu interactions and display live gameplay information such as health, horde size, and relay progress. The character selection menu uses a separate camera to show a rotatable 3D preview of the selected zombie.

## Asset credits

- **Anthony Velasquez:** Original voxel character models generated with C# scripts in Unity, and terrain textures for the Harbor District.
- **Eliceo Andrade:** Zombie character work.
