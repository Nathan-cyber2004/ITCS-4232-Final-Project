# Tanks R Us

Tanks R Us is a top-down 2D action game built with Unity. Explore a procedurally generated dungeon, fight enemies, collect weapons and coins, and upgrade your tank while the challenge increases over time.

## How to Play

| Input | Action |
| --- | --- |
| **WASD** | Move |
| **Mouse** | Aim |
| **Left mouse button** | Shoot |
| **R** | Reload |
| **Space** | Dash |

Defeat enemies to earn coins and find weapon drops. Spend coins on health, movement speed, fire rate, dash cooldown, and ammunition upgrades. Each upgrade becomes more expensive each time you purchase it. The dungeon difficulty rises every 30 seconds, increasing enemy strength and numbers.

## Getting Started

1. Install **Unity 6 (6000.0.37f1)** using Unity Hub.
2. In Unity Hub, choose **Add** and select this project folder.
3. Open the project and load `Assets/Scenes/MainMenu.unity`.
4. Press **Play** to start from the main menu.

The project uses the Universal Render Pipeline (URP), Unity's Input System, and TextMesh Pro. Unity will restore the packages listed in `Packages/manifest.json` when opening the project.

## Project Structure

- `Assets/Scenes` — Main menu, gameplay, and sample scenes
- `Assets/Scripts` — Player, enemy, dungeon, UI, and game management code
- `Assets/Prefabs` — Player, enemies, weapons, bullets, and pickups
- `Assets/Effects` — Particle effects and related assets
- `Packages` — Unity package manifest and lock file
- `ProjectSettings` — Unity project and build settings

## Credits

- **Font:** Share Tech Mono by [Google Fonts](https://fonts.google.com/specimen/Share+Tech+Mono).
- **Music and sound effects:** [Pixabay](https://pixabay.com/), including `freemusicforvideo-retro-arcade-game-music-504904.mp3`, `mondamusic-retro-arcade-game-music-512837.mp3`, and `lumora_studios-pixel-explosion-319166.mp3`.
