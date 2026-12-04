# GAMORA *Last Signal* — Progression & 10-Day Plan

**Demo Deadline:** December 10, 2026

## Progression Flow
```mermaid
flowchart TD
    A["1. BEACH (Crash Site) — DONE<br/>Loot Wooden Crates: Torch, Military Radio, Bandages, Med Pack, Energy Drinks<br/>Monkey Cutscene -> Head to Jungle"] --> B["2. JUNGLE<br/>Forage Berries, Coconut, Apple, Cloth Scrap<br/>Enemy plants & dark paths (Torch required)"]
    B --> C["3. CAVE (Sub-area of Jungle)<br/>Craft dishes & bandages (recipes.json), Sleep, Flashbacks<br/>Survive traps -> Collect FUSE"]
    C --> D["4. BRIDGE (Official Asset)<br/>Intact ravine crossing to Army Camp"]
    D --> E["5. ARMY CAMP<br/>Collect FUEL, POWER CABLE (Official), Med Packs<br/>Helipad extraction zone"]
    E --> F["6. TOWER SITE<br/>1. Refuel generator (Fuel)<br/>2. Connect Power Cable<br/>3. Fix short circuit (Fuse)<br/>4. Adjust frequency (Military Radio)<br/>5. Press activation button"]
    F --> G["TIMED STORM FINALE<br/>Sprint back to Army Camp Helipad -> Helicopter Escape"]
```

## 10-Day Milestone Schedule
| Dates | Milestone | Target | Status |
|---|---|---|---|
| **Nov 30 – Dec 2** | **A — Vertical Slice (Beach)** | First-person controller, 3 stats, inventory/crafting, 4 official prefabs, full low-poly Beach scene, Monkey cutscene, Torch/Radio, procedural audio & VFX | **Complete** |
| **Dec 3 – Dec 5** | **B — World Locations** | Army Camp (helipad, fuel, power cable), Jungle (foraging, enemy plants), Cave (crafting/sleep, traps, fuse), Bridge connection, Tower Site | Next |
| **Dec 6 – Dec 7** | **C — Full Gameplay Loop** | `QuestState`, Tower 5-step repair state machine, Radio frequency tuning UI, Cave crafting station UI, Timed Storm Finale & Helicopter arrival | Pending |
| **Dec 8 – Dec 9** | **D — Polish & Optimization** | Main menu / pause menu, texture compression (Military Radio pack), audio pass, full playthrough QA | Pending |
| **Dec 10** | **Demo Day** | Clean Windows build & final demo verification | Pending |
