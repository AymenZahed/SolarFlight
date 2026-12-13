# Solar Horizon (SolarFlight)

A 3D endless-flight survival game for Android, built with **Unity 6** and the **Universal Render Pipeline (URP)**.

The player pilots a small aircraft over an infinite desert, dodging geometric monoliths and collecting crystals. The plane is solar-powered: flying in sunlight recharges the battery, while flying through shadows drains it. The run ends when the aircraft crashes or the solar charge reaches zero.

---

## Game at a glance

| Item | Details |
|---|---|
| **Working title** | Solar Horizon (internal code name: SolarFlight) |
| **Project folder** | `DEV-GAME-PROJECT` |
| **Genre** | Endless runner / arcade flight / survival |
| **Perspective** | Third-person, behind-the-plane |
| **Platform** | Android (portrait / landscape via camera aspect handling) |
| **Engine** | Unity `6000.4.0f1` (Unity 6.4) |
| **Render pipeline** | Universal Render Pipeline `17.6.0` |
| **Input** | Unity Input System `1.20.1` (keyboard, mouse, gamepad, touch) |
| **Language** | C# |
| **Main scene** | `Assets/Scenes/SolarFlight.unity` |
| **Product name** | `DEV-GAME-PROJECT` |
| **Android min SDK** | 26 |
| **Color space** | Linear |

---

## How to play

### Controls

| Action | Keyboard | Mouse | Gamepad | Touch |
|---|---|---|---|---|
| **Steer left / right** | `A` / `D` or `←` / `→` | Move mouse horizontally | Left stick X | Drag / hold left or right side of the screen |
| **Launch / restart** | `Space` / `Enter` / `R` | Left click | South button (`A`) | Tap |
| **Boost** | Collected automatically from boost pads | — | — | — |

### Goal

Fly as far as possible, keep the solar battery alive, and build the highest score and multiplier.

---

## Core mechanics

### 1. Flight
- The plane auto-flies forward; the player only steers left and right.
- Forward speed ramps up gradually during a run (`baseSpeed = 48` → `maxNormalSpeed = 86`).
- Lateral steering is smooth and accelerated (`lateralSpeed = 40`, `lateralAccel = 11`).
- The plane visually banks, yaws and pitches into turns and boosts.

### 2. Solar charge (health)
- Starts at **72 / 100**.
- **Sunlight** recharges the battery (`+5.5 / second`).
- **Shadow** drains it much faster (`−11.5 / second`) on top of the base decay.
- Base dusk decay increases with distance, raising difficulty over time.
- If charge hits **0**, the run ends ("OUT OF SOLAR POWER").

### 3. Shadows
- A ray is cast from the plane toward the sun to detect whether an obstacle/tree is blocking the light.
- Standing in shadow shows an on-screen warning and drains the battery.
- Staying in shadow for more than **4.5 s** also reduces the score multiplier.
- The check is sampled ~10 times per second for performance.

### 4. Crystals (score + multiplier)
- Each crystal grants **+10 solar**, score (`250 × multiplier`), and increases the multiplier by **1** (max **×25**).
- Crystals must be collected within **5 s** of each other, otherwise the multiplier resets to **×1**.

### 5. Boost pads
- Grant **+20 solar**, score (`400 × multiplier`), and a temporary speed boost.
- Boost lasts about **2.2 s**, raises speed by **1.52×**, widens the field of view, and triggers particle effects.

### 6. Obstacles & crash
- Hitting any object on the **Obstacle** layer ends the run ("AIRCRAFT DESTROYED").
- Obstacle density and complexity increase with distance.

---

## Scoring

| Source | Points |
|---|---|
| Distance flown | `distance × 2.5 × multiplier` |
| Crystal | `250 × multiplier` (applied after multiplier increase) |
| Boost pad | `400 × multiplier` |
| Best score | Saved locally with `PlayerPrefs` under `SolarFlight_BestScore` |

The game-over screen shows **SCORE**, **BEST**, **DISTANCE**, and **MAX MULTIPLIER** for the run.

---

## HUD and screens

- **Top HUD:** score, multiplier, solar battery icon, solar charge bar, "IN SHADOW" warning.
- **Title panel:** game name and control hints.
- **Game-over panel:** crash reason, score/best/distance/max multiplier, restart button.
- **Safe-area fitting:** HUD respects notches and rounded corners via `SafeAreaFitter`.

---

## Technical overview

### Architecture
The game is organized around a small set of MonoBehaviour systems:

```
PlayerAircraftController  → plane movement, steering, boost, trails, crash
EndlessWorldGenerator     → infinite tiled world, obstacles, pickups, scenery
FollowCameraRig           → chase camera, FOV, shake, banking
SolarGameManager          → game state, solar charge, scoring, sun/dusk atmosphere
SolarHudController        → score/multiplier/solar/panels UI
PickupItem                → crystal and boost-pad behaviour
RotatorBobber             → rotating/bobbing obstacle and crystal animation
SafeAreaFitter            → mobile safe-area handling for UGUI
```

### Systems
- **Infinite 2D grid world:** tiles of `80` units are streamed around the player and removed behind them.
- **Deterministic generation:** each tile uses a local xorshift seed from its grid coordinate, so the world is reproducible and never mutates `UnityEngine.Random`.
- **Environmental zones:** five desert identities (Open Desert, Rocky Desert, Ancient Monoliths, Canyon, Solar Ruins) repeat over an `8 km` cycle and blend tints/densities across a `260`-unit boundary band.
- **Obstacle patterns:** hand-authored, fairness-validated formations gated across four difficulty stages; every pattern guarantees a passable corridor.
- **Object streaming:** tile creation/destruction is spread across frames to avoid hitches.
- **Camera collision:** a sphere-cast pulls the chase camera in when scenery would block the aircraft, and look-ahead/FOV scale with speed.
- **URP rendering:** mobile and PC render-pipeline assets, bloom + vignette volume, custom skybox shader.
- **Input System:** supports keyboard, mouse, gamepad, and touch in one steering function.
- **UI text:** all in-game text is English.

---

## Project structure

```
DEV-GAME-PROJECT/
├── Assets/
│   ├── Editor/
│   │   └── BuildSolarGameScene.cs      # Generates the scene, prefabs, materials, HUD
│   ├── Materials/                      # URP lit/unlit materials (ground, obstacles, VFX…)
│   ├── Models/
│   │   ├── Environment/                # Mountains, low-poly rocks
│   │   ├── Floor/                      # Forest-floor scan patch
│   │   ├── Obstacles/                  # Obelisk, pillar, pyramid, diamond, prism
│   │   ├── Pickups/                    # Crystal, boost pad
│   │   ├── Plane/                      # Animated plane FBX + textures
│   │   └── Trees/                      # Trees, grass, leaf/bark textures
│   ├── Prefabs/
│   │   ├── Environment/                # Trees, grass, rocks, floor patch
│   │   ├── Obstacles/                  # Obstacle prefabs with colliders
│   │   └── Pickups/                    # Crystal and boost-pad prefabs
│   ├── Scenes/
│   │   ├── SolarFlight.unity           # Main (and only) build scene
│   │   └── SampleScene.unity           # Leftover empty URP template scene
│   ├── Scripts/                        # Gameplay C# scripts (see table below)
│   ├── Settings/                       # URP assets, volume profiles, global settings
│   ├── Shaders/
│   │   └── SolarHorizonSkybox.shader   # Procedural day/dusk sky + sun disc
│   ├── Textures/                       # Icons, glow, speed streak, chevron
│   ├── InputSystem_Actions.inputactions
│   └── Readme.asset                    # Default URP template readme
├── Packages/manifest.json              # Unity package dependencies
├── ProjectSettings/                    # Unity project configuration
├── SourceModels/                       # Original plane FBX + source textures
├── Assembly-CSharp*.csproj             # Generated IDE project files
└── DEV-GAME-PROJECT.slnx               # Generated solution
```

> `Library/`, `Temp/`, `Logs/`, `UserSettings/`, and `.csproj` files are generated by Unity and should not be committed or shared.

---

## Scripts reference

| Script | Responsibility |
|---|---|
| `Assets/Scripts/PlayerAircraftController.cs` | Forward flight, lateral steering, input reading (keyboard/gamepad/touch/mouse), speed ramp, boost, propeller spin, visual banking, wing trails, pickup burst, crash detection. |
| `Assets/Scripts/EndlessWorldGenerator.cs` | Streams 80-unit grid tiles around the player, builds ground/lane lines, places scenery, obstacles and pickups with deterministic seeds, and defers spawn/destroy work across frames. |
| `Assets/Scripts/FollowCameraRig.cs` | Smoothed chase camera with lateral look blending, aspect-aware FOV, boost FOV, banking roll and crash shake. |
| `Assets/Scripts/SolarGameManager.cs` | Singleton game state: Title/Playing/GameOver phases, score, multiplier/combo, distance, solar charge, shadow detection, sun position/color, fog and dusk atmosphere, best-score persistence. |
| `Assets/Scripts/SolarHudController.cs` | Updates score, multiplier, solar bar, shadow warning and title/game-over panels; throttled to avoid rebuilding UGUI every frame. |
| `Assets/Scripts/PickupItem.cs` | Crystal collection and boost-pad activation. |
| `Assets/Scripts/RotatorBobber.cs` | Rotates and bobs crystals and some obstacles. |
| `Assets/Scripts/SafeAreaFitter.cs` | Fits the HUD canvas to the device safe area. |
| `Assets/Scripts/ObstaclePattern.cs` | Obstacle-kind data, the reusable pattern library, and fairness validation (guaranteed passable corridors). |
| `Assets/Scripts/DesertZoneSystem.cs` | Allocation-free deterministic per-tile RNG and the five-zone desert layout with smooth tint/density blending. |
| `Assets/Editor/BuildSolarGameScene.cs` | Editor-only generator that creates the entire scene, materials, prefabs and HUD. Runs automatically on first open and via `SolarFlight ▸ Build Complete Scene & Prefabs`. |

### Key tuning values

| Setting | Value |
|---|---|
| Flight height | `2.1` |
| Base / max speed | `48` / `86` |
| Speed ramp | `0.55 / s` |
| Boost multiplier / duration | `1.52×` / `2.2 s` |
| Lateral speed / acceleration | `40` / `11` |
| Max bank / yaw / pitch | `38°` / `14°` / `7°` |
| Tile size | `80` units |
| Tiles around player | X radius `2`, behind `1`, ahead `5` (clamped 3–6) |
| Difficulty stages (start distance) | Stage 2 `900 m`, Stage 3 `2200 m`, Stage 4 `4200 m` |
| Obstacle chance per stage | `0.55` / `0.72` / `0.86` / `0.96` |
| Desert zone cycle | `5 × 1600 m`, blended across `260 m` |
| Pattern corridor limit | lane `±25`, z `8–72`, minimum row gap `8` |
| Start / max solar | `72` / `100` |
| Sun recharge / shadow drain | `5.5` / `11.5` per second |
| Base dusk decay | `2.1` per second (scales with distance) |
| Crystal combo window | `5 s` |
| Max multiplier | `×25` |
| Physics fixed timestep | `0.016666668` (60 Hz) |
| Mobile target frame rate | `60` |

---

## Assets reference

### Models
- **Plane:** `PlaneAnimated.fbx` (animated), `Plane_RGB.jpeg`, `Plane_PropBlur.png`.
- **Obstacles:** `Obelisk`, `TiltedPillar`, `PyramidBlock`, `HollowDiamond`, `SteppedPrism`.
- **Pickups:** `CrystalDiamond`, `BoostPad`.
- **Environment:** `DistantMountain`, `LowPolyRock_A/B`, `Tree_A/B`, `Grass_Small/Dense`, `ForestFloor`.

### Materials
URP Lit/Unlit materials for ground, lane streaks, stone, dark monolith, rock, mountains, crystal, boost pad, trees, grass, plane body, propeller blur, trails and VFX glow/streak.

### Shaders
- `SolarHorizonSkybox.shader` — procedural gradient sky, sun disc, corona and dusk blending driven by `_DuskFactor`.

### Rendering settings
- **Mobile RP asset:** MSAA 2, render scale 1, shadow distance 50, 1 cascade, main-light shadows 1024, PC RP asset uses MSAA 4 and shadow distance 260.
- **Post-processing:** global volume with Bloom and Vignette.
- **Fog:** linear, `90 → 420` units, color shifts from day to dusk.
- **Shadows:** sun light casts soft shadows; some scenery (grass, ground, distant props, VFX) is set to not cast shadows for performance.

---

## Scene and editor tooling

The scene is **generated by code** (`Assets/Editor/BuildSolarGameScene.cs`) rather than hand-assembled. On first open, if `SolarFlight.unity` is missing or the internal build version is older, the editor builds:

1. Materials and prefabs.
2. Sun light, skybox, ambient and fog.
3. The player aircraft (rigidbody, collider, visual model, trails, particles).
4. The chase camera and speed-line particles.
5. The distant horizon backdrop.
6. The endless world generator with all prefab references.
7. The HUD canvas (score, multiplier, solar bar, panels, restart button).
8. The `SolarGameManager` wiring and initial world chunks.

You can rebuild everything at any time from the menu:

```
SolarFlight ▸ Build Complete Scene & Prefabs
```

The build settings contain only `Assets/Scenes/SolarFlight.unity`.

---

## Performance optimizations

The project is tuned for smooth mobile play:

- **60 Hz physics** fixed timestep to match 60 FPS rendering.
- **Frame-spread tile streaming** (max 2 creates / 4 destroys per frame) so crossing tile borders does not hitch.
- **Cached primitive meshes** for ground and lane lines instead of creating meshes per tile.
- **Per-tile zone tint** via one reused `MaterialPropertyBlock` (no per-tile material instances).
- **No ground colliders**, fewer lane lines, and reduced tree/grass/rock counts.
- **LOD-free low-poly assets** and shared materials for batching.
- **HUD updates throttled to ~12 Hz** with change detection to avoid UGUI mesh rebuilds every frame.
- **Shadow raycast sampled at 10 Hz** instead of every frame.
- **Grass/ground/distant props** set to not cast shadows.
- **Baked-in adaptive performance** package enabled; mobile target frame rate locked at 60.

---

## Build and run

### Requirements
- Unity Hub with **Unity 6000.4.0f1** installed (with Android Build Support for device builds).
- Android SDK/NDK configured through Unity Hub (for Android builds).
- The project uses the **new Input System** (`activeInputHandler: 1`).

### Run in the editor
1. Open `DEV-GAME-PROJECT` with Unity `6000.4.0f1`.
2. Open `Assets/Scenes/SolarFlight.unity`.
3. Press **Play**. Use `A`/`D` or `←`/`→` to steer and `Space` to launch.

> If the scene looks empty or out of date, run `SolarFlight ▸ Build Complete Scene & Prefabs`.

### Build for Android
1. `File ▸ Build Profiles` (or Build Settings).
2. Select **Android**, switch the platform if needed.
3. Set your package identifier in `Project Settings ▸ Player`.
4. Click **Build** or **Build And Run** with a device connected.

---

## Notes and limitations

- The game is single-scene and does not include menus beyond the in-scene title/game-over panels.
- All content is procedural or built from the included low-poly models; no external services are required.
- `SampleScene.unity` and `Readme.asset` are leftovers from the URP template and are not used by the build.
- Generated folders (`Library/`, `Temp/`, `Logs/`, `UserSettings/`) are machine-specific and should be excluded from submissions.

---

## Credits

- Concept and gameplay: Solar Horizon / SolarFlight course project.
- Engine: Unity 6 + Universal Render Pipeline.
- Models and textures: project assets in `Assets/Models` and `SourceModels`.
- Skybox: custom `SolarHorizonSkybox` shader.
