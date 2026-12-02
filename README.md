# GAMORA — *Last Signal*

Single-player first-person low-poly survival adventure built in **Unity 6 (`6000.6.8f1`, URP 3D)** for the **GAMORA 2026** Gaming Buildathon (Demo: **December 10, 2026**).

## Concept & Locked Scope
Stranded on an isolated tropical island after a shipwreck, you must explore 5 connected locations, manage **Health, Stamina, and Hunger**, gather missing repair components, restore the mountain communication tower, and escape by helicopter during a timed storm finale.

- **5 Locations:** Beach (crash site) → Jungle → Cave (sub-area of Jungle) → Bridge → Army Camp → Tower Site → Army Camp (Helipad Extraction)
- **3 Stats:** Health, Stamina (sprint drain + auto-regen), Hunger (time decay); no Anxiety bar, no Fast Travel
- **Key Items & Official Assets:**
  - **Wooden Crate** *(official)* — Beach crash site loot containers (`Torch`, `Military Radio`, `Bandages`, `Med Pack`, `Energy Drinks`, `Apple`, `Cloth Scrap`) + **Monkey Cutscene** on the hero crate
  - **Military Radio** *(official)* — Looted on Beach (`SM_WalkieTalkie_LongAntenna.fbx`), used for clues and the Tower frequency puzzle
  - **Fuse** — Found at the end of the **Cave** (behind traps)
  - **Bridge** *(official)* — Intact ravine crossing between Jungle and Army Camp
  - **Fuel & Power Cable** *(official)* — Found at the **Army Camp**
  - **Tower Repair:** Fuel → Power Cable → Fuse (short circuit) → Frequency Adjustment → Activation Button → **Timed Storm Run** to Army Camp Helipad

---

## Current Status (`feat/vertical-slice-and-beach`)

### Completed: Beach Crash Site (`Assets/Scenes/Beach.unity`)
- **Blender Low-Poly Models (`BlenderModels/` → `GamoraProject/Assets/Models/`):**
  - `Beach_Environment.fbx` — Flat-shaded multi-material cove (wet sand / dry sand / jungle ground), curved wrecked wooden ship with exposed hull ribs, cabin, mast, bowsprit & debris, sculpted palm trees with coconuts, tropical ferns, layered jungle trees, angular coastal boulders & pebbles, distant volcanic mountain peak + lattice radio tower + HDR amber beacon, and low-poly sky clouds.
  - `LowPolyMonkey.fbx` — Articulated two-tone low-poly monkey for the Beach crate cutscene.
  - `LowPolyTorch.fbx` — First-person flashlight model paired with a URP `SpotLight`.
- **Unity Systems (`GamoraProject/Assets/Scripts/`):**
  - `Core/GamoraPalette.cs` — Single palette source for materials, skybox, VFX, and HUD.
  - `Core/BeachAudioSynth.cs` — Procedural ocean waves loop, crate creak, pickup chime, monkey screech, and radio static + beacon tone.
  - `Player/` — `FirstPersonController`, `PlayerStats`, `Interactor`, `PlayerEquipment` (`[F]` Torch, `[R]` official Military Radio with idle sway).
  - `Inventory/` & `Crafting/` — `ItemData` ScriptableObjects (`Assets/Resources/Items/`), `Inventory`, `RecipeDatabase` (`Assets/Resources/recipes.json`).
  - `World/` & `Cutscenes/` — `LootContainer` (pooled amber loot-burst VFX), `CrateLidAnimator`, `MonkeyCutscene`, `OceanWaveAnimator` (480m × 480m animated low-poly ocean), `JungleEntranceGate` (requires Torch).
  - `UI/` — `SurvivalHUD` (`HP`/`STM`/`HNG` bars, crosshair, `[E]` prompt pill) & `BeachGameUI` (wake-up fade, objective card, pickup toasts, radio banner).
  - `Editor/BeachSceneBuilder.cs` — Rebuilds the complete Beach scene from **Gamora → Build Complete Beach Scene**.
- **Atmosphere & Post-Processing:** Custom `Mat_TropicalSky`, Trilight ambient lighting, tropical fog, and URP Global Volume (`ACES` Tonemapping, `Bloom`, `Vignette`, `ColorAdjustments`).

### Controls (Play Mode)
| Key | Action |
|---|---|
| `WASD` / Mouse | Move & Look |
| `Shift` / `Space` | Sprint (uses Stamina) / Jump |
| `E` | Loot Wooden Crate / Interact |
| `F` | Toggle Torch (after looting) |
| `R` | Toggle Military Radio (after looting) |
| `1` / `2` / `3` / `4` | Quick-use Bandage / Med Pack / Energy Drink / Island Feast |

---

## Project Structure
```text
gamora/
├── GamoraProject/           # Unity 6000.6.8f1 URP project
│   ├── Assets/
│   │   ├── Materials/       # URP Lit & Skybox materials
│   │   ├── Models/          # Exported Blender FBXs (Beach, Characters, Props)
│   │   ├── OfficialAssets/  # Extracted GAMORA official Fab assets
│   │   ├── Prefabs/         # WoodenCrate, PowerCable, Bridge, MilitaryRadio
│   │   ├── Resources/       # recipes.json & ItemData ScriptableObjects
│   │   ├── Scenes/          # Beach.unity (active), SampleScene.unity
│   │   ├── Scripts/         # Core, Player, Inventory, Crafting, World, UI, Cutscenes, Editor
│   │   └── Settings/        # URP assets & BeachVolumeProfile.asset
├── BlenderModels/           # Source .blend files & Python generator scripts
├── Images/ & Vids/          # Concept art and reference videos
├── docs/                    # Progression flow & 10-day implementation plan
└── recipes.json             # Master crafting recipe definitions
```

---

## Team Guidelines

### Git Branching
- **`main`**: Clean Unity project scaffold only.
- **Feature branches** (e.g., `feat/vertical-slice-and-beach`, `feat/army-camp`, `feat/props`): Do all work on branches and open PRs when ready to merge.

### Blender → Unity Export Checklist (for 3D Modelers)
1. **Scale:** Model in real-world **meters** (`1 Blender unit = 1m`, e.g., bandage ~`0.15m`, fuel can ~`0.4m`).
2. **Shading:** Use **Flat Shading** (`Shade Flat`) to match the project's low-poly art style.
3. **Origin / Pivot:** Place prop origins at the **bottom center** so items sit flush on ground/tables in Unity.
4. **Export:** Run `Ctrl + A → All Transforms`, then export `.fbx` with **Apply Transform** enabled (`axis_forward='-Z'`, `axis_up='Y'`).
