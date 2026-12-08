# TOKYO EDGE RUNNER

A 3D three-lane endless runner through a rain-wet neon city at night. Made in Unity 6 (URP) by Ayush Pankaj.

**Platforms:** Windows (PC), Android, WebGL (itch.io).

*An endless run through neon Tokyo at night... searching for his virtual girlfriend.*

## Features

- **Three worlds that change mid-run:** TOKYO (rain-wet neon streets), and at every 1,500 m mark a special
  stretch of 500-700 m: **OSAKA** (a glossy skybridge high above the city) or **NIGHT EDGE** (a blackout where
  only the windows, neon and glowing obstacles stay lit). Each one opens with a neon gate and a "WELCOME TO" banner.
- **Five runners:** YANAGI, PUNK, CYBORG (pixel art, fully animated: run, jump, somersault, fold-down slide,
  hurt, cheer, death), KAI A-P (3D, animated) and MOG (the original glowing capsule).
- **Checkpoints:** at 3,000 m, 6,000 m, ... the speed eases up, you get a gold overdrive shield that smashes
  everything for 6 s, and the giant hologram girl appears at the end of the street (a little closer each time).
- Power-ups (magnet, shield, 2X), coins in lines and arcs, four obstacle types, saved best score and coins.
- Music: main music **"no signal 2 (Slowed)" by juggsi & kyra** (all rights theirs; see CREDITS.md). MAIN / SIDE track picker on the menu and in the pause menu; tracks fade into each other when one ends.

## Controls

| Action | Keyboard | Mouse / touch |
|---|---|---|
| Change lane | ← → or A D | swipe left / right |
| Jump | ↑, W or Space | swipe up |
| Slide (dive when in the air) | ↓ or S | swipe down |
| Pause | Esc | pause button (top-left) or Android Back |
| Restart after crash | Space / Enter / R | RUN AGAIN button |
| Debug read-out | F1 | |

## Project layout

```
DevLog/              dev-log footage and stills (not part of the game)
Assets/_Project/
  Scripts/Runtime/   game code (Runner.Runtime.asmdef)
  Scripts/Editor/    one-click builders (Runner.Editor.asmdef)
  Tests/PlayMode/    automated Play-mode tests
  Settings/          URP asset, post-processing, lighting (generated)
  Prefabs/Chunks/    track pieces (generated)
  Generated/Meshes/  combined chunk meshes (generated)
  ThirdParty/        downloaded free assets (see ASSETS_TO_DOWNLOAD.md / CREDITS.md)
```

## Rendering tiers

| Quality level | Used by | URP asset | Notes |
|---|---|---|---|
| PC | Windows | `URP_PC_High` | Forward+, MSAA 4x, 2048 soft shadows |
| Mobile | Android, WebGL | `URP_Mobile` | Forward, MSAA 2x, 85% render scale, 1024 hard shadows, 4 lights/object |

Android: package `com.ayushpankaj.runner`, IL2CPP, ARM64, landscape only, 60 FPS cap.

## Changing the runner's look (skins)

The runner is a **skin prefab** spawned under `Player/Visual` by `PlayerAppearance`. Gameplay (collider, lanes, jump,
slide) never changes, so any look can be dropped in:

1. Make a prefab with your model at its root, feet at y = 0, facing +Z, about 1.8 m tall
   (mesh, rigged character, or a sprite billboard for a pixel-art look).
2. If it has an `Animator`, it is wired up automatically. Parameters it can use: `Speed` (float), `Grounded`, `Sliding` (bool),
   `Jump`, `Slide`, `Dead` (triggers).
3. Add the prefab to `PlayerAppearance.skins` (the builder does this in `RunnerSceneBuilder.Day5.cs` → `BuildRunnerSkins`).
   With more than one skin, the main menu shows a < NAME > picker, and the choice is saved.

## Rebuilding the scene

**Runner → Build Game Scene** regenerates the materials, track chunks, player, camera, lighting,
post-processing and `Scenes/Game.unity`. Anything under *generated* folders is overwritten, so change
the builder code (`RunnerSceneBuilder.cs`) rather than the generated assets.

## Tests

Window → General → Test Runner → **PlayMode** → Run All: 26 tests covering lanes, jump, slide, chunk pooling, floating origin, speed ramp, obstacle clearances, coins, score/saving, fairness of the generated rows, the three power-ups, pause, settings, skins and the menu flow.

## Status

- [x] Day 1: project setup, lane/jump/slide controller, chunk spawner with pooling, floating origin, grey-box neon city
- [x] Day 2: 4 obstacle types, coins in lines/arcs, collisions, score + saved best/coins, speed ramp, crash shake, quick restart, autopilot soak (4.4 km clean)
- [x] Day 3: CC0 PBR textures (wet asphalt, concrete, night facades with lit windows), night HDRI reflections + fog curtain, power-ups (magnet, shield, 2X), particles, hit-stop, speed streaks + FOV kick, higher camera, 21 tests
- [x] Character appearance: three CraftPix pixel runners, the Quaternius 3D runner, the capsule
- [x] Day 4: main menu (orbiting camera, skin picker), HUD (score, big coin counter top-right, power-up timers, pause button), pause (Esc / Android Back), game over, settings (master/music/effects volume, graphics, speed lines, FPS), credits, CC0 music + Kenney SFX, bigger coins, 26 tests
- [x] Day 5: OSAKA + NIGHT EDGE worlds, five runners, checkpoints with overdrive shield, hologram, music picker,
  three-page credits (big main-music card), balancing for long runs (autopilot soak to 9.9 km), Windows + WebGL + Android builds
- [ ] Publish: GitHub repository, itch.io page, 7-min dev log video (see DEVLOG.md)

## Building from the source

The CraftPix pixel characters may not be redistributed as source files, so they are **not in this repository**
(`.gitignore`). Download "Free 3 Cyberpunk Sprites Pixel Art" from https://craftpix.net/freebies/ and unzip the
three folders into `Assets/_Project/ThirdParty/Characters/CyberpunkPixel/` (`1 Biker`, `2 Punk`, `3 Cyborg`), then run
**Runner → Build Game Scene**. Your own music goes in `Assets/_Project/UserMusic/` (see the README there).

## AI disclosure

Code written with AI assistance (Claude). All art, models, textures, music, sound effects and fonts
are free third-party assets made by people. They are listed with their licences in CREDITS.md.
