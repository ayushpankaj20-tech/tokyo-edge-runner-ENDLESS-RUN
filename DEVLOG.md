# Dev log video plan: "TOKYO EDGE RUNNER: a neon endless runner in 5 days"

**Length:** 7:00 · **Format:** 1920×1080, 30 fps, MP4 (YouTube + itch.io)
**Music (CC0):** *Space City* (MintoDog) for the intro and outro, *Virtual Rush* (vitalezzz) for the build days
**Voice:** on-screen captions throughout. Ayush can record a voice-over over the same timeline later.
**Footage:** recorded inside Unity at a locked 30 fps with `DevLogRecorder` + `Autopilot` (Assets/_Project/Scripts/Runtime/Debug).
Raw clips live in `DevLog/DayN/`. The final cut is assembled with ffmpeg on Day 5.

## Timeline

| Time | Section | What's on screen |
|---|---|---|
| 0:00–1:00 | **Intro** | Best gameplay shot first (5 s hook), title card, "1 solo dev · 5 days · Unity 6 · free assets only", the rules (CC0 assets, AI-assisted code only, no AI art/music), the 5-day plan as a checklist |
| 1:00–2:00 | **Day 1: Foundations** | Empty project → code → first run. Lanes/jump/slide, endless track from recycled pieces, lighting fix, PC vs Android renderer |
| 2:00–3:00 | **Day 2: Gameplay** | Obstacles (jump / slide / dodge / moving), coins in lines and arcs, crashes, score, speed ramp, game over + instant restart |
| 3:00–4:00 | **Day 3: Visuals** | Real CC0 textures + night-sky HDRI, before/after wipe, the glowing orb runner and its light trail, power-ups (magnet, shield, 2×), particles, camera shake |
| 4:00–5:00 | **Day 4: Menus + sound** | Main menu, settings, pause, HUD, touch controls on Android, music + sound effects coming in |
| 5:00–6:00 | **Day 5: Ship it** | Balancing, optimisation numbers (FPS / draw calls / download size), Windows + Android + WebGL builds, phone footage, itch.io page going live |
| 6:00–7:00 | **Outro** | Best-of montage, "play it free on itch.io" + link, GitHub link, credits (assets + licences), AI disclosure, thanks |

## Section scripts and shot lists

### 0:00–1:00 Intro
- 0:00–0:05 Hook: fastest, flashiest gameplay clip (from Day 5 footage), no text.
- 0:05–0:12 Title card: game title in Orbitron over a blurred gameplay frame. *"Making a neon endless runner in 5 days."*
- 0:12–0:30 Caption cards: *"Solo dev: Ayush Pankaj"* · *"Engine: Unity 6, URP"* · *"Targets: PC, Android, Web"*.
- 0:30–0:45 Rules: *"Free assets only (CC0)"* · *"AI helped with code. Every model, texture, sound and song was made by people."*
- 0:45–1:00 The plan: five-line checklist (Day 1 … Day 5) that ticks as the music builds.

### 1:00–2:00 Day 1: Foundations ✅ footage recorded
| Clip | File | Caption |
|---|---|---|
| Project folder → Unity opens | screen recording by Ayush (optional) | *"Day 1: empty folder."* |
| Code scroll: PlayerController / ChunkSpawner | screen recording or still | *"Three lanes. Jump. Slide. Everything rebuilt from one menu click."* |
| `day1_before_lighting_fix.png` → `day1_after_lighting_fix.png` | DevLog/Day1 | *"First run: black buildings, blown-out neon… fixed the lighting."* |
| Chase-cam run | `day1_run.mp4` | *"The street never ends: 30 m pieces spawn ahead and get recycled behind."* |
| High drone shot | `day1_overview.mp4` | *"Only ~16 pieces ever exist. No loading, no hiccups."* |
| `day1_mobile_renderer.png` | DevLog/Day1 | *"A lighter renderer for Android and Web: looks the same, runs faster."* |
| Test results | still | *"8 automated tests pass."* |

### 2:00–3:00 Day 2: Gameplay ✅ footage recorded
| Clip | File | Caption |
|---|---|---|
| Side view, jumps and slides | `day2_side.mp4` | *"Four obstacles: jump the barrier, slide under the sign, dodge the wall…"* |
| Chase cam, early run | `day2_run.mp4` | *"…and hover vans that drive straight at you."* |
| Coins in lines and arcs | `day2_run.mp4` (coin moments) | *"Coins lead you to the safe lane, or arc over a jump."* |
| Top speed | `day2_fast.mp4` | *"Speed climbs from 14 to 36 m/s. Rows get tighter as you go."* |
| Crash | `day2_crash.mp4` | *"One hit and it's over. Best score is saved."* |
| Fairness | caption card | *"A bot played 4.4 km at full speed without crashing: every row can be beaten."* |
| Tests | caption card | *"16 automated tests."* |

### 3:00–4:00 Day 3: Visuals ✅ footage recorded
| Clip | File | Caption |
|---|---|---|
| Grey box → textured, same shot | `WorldBuilding/greybox_rise.mp4` then `worldbuilding_textured_rise.mp4` (or a wipe between them) | *"Same street, real materials: CC0 asphalt, concrete and night-time facades with lit windows."* |
| Textured run | `day3_run.mp4` | *"Wet road reflections from a real night-sky HDRI."* |
| Fog trick | caption over `day3_run.mp4` | *"Fog can't cover a skybox, so a fog-coloured curtain hides the horizon."* |
| Power-ups | `day3_powerups.mp4` | *"Magnet, shield, 2X score."* |
| Shield pop → crash | `day3_shield_crash.mp4` | *"The shield eats one crash. The next one counts."* |
| Speed | `day3_fast_v2.mp4` | *"At top speed the camera widens and streaks fly past."* |
| Obstacle dolly (textured) | `WorldBuilding/worldbuilding_textured_obstacles.mp4` | *"Every obstacle, up close."* |
| Bug of the day | caption card | *"Unity only links a component to its file if the class and file names match. Three of my scripts didn't, so the power-ups silently weren't there."* |
| Tests | caption card | *"21 automated tests."* |

### World-building clips (use across Days 1–3)
| Clip | File | Use |
|---|---|---|
| Street assembles itself (grey box) | `WorldBuilding/greybox_rise.mp4` | Day 1: *"Everything is built by code: one menu click."* |
| Street assembles itself (textured) | `WorldBuilding/worldbuilding_textured_rise.mp4` | Day 3 before/after, or the intro hook |
| Fly-over of all street variants | `WorldBuilding/greybox_lineup.mp4`, `worldbuilding_textured_lineup.mp4` | Day 1: *"5 street pieces, mixed at random"* (short, it's dark) |
| Obstacle dolly | `WorldBuilding/greybox_obstacles.mp4`, `worldbuilding_textured_obstacles.mp4` | Day 2 intro to the obstacles |

### 4:00–5:00 Day 4: Menus and sound ✅ footage recorded
| Clip | File | Caption |
|---|---|---|
| Main menu, orbiting camera | `day4_menu.mp4` | *"Day 4: making it a game. Menu, HUD, settings, sound."* (music cuts in hard here) |
| Run with HUD | `day4_play_hud.mp4` | *"Coin counter top-right, power-up timers, score x2."* |
| Pause | `day4_pause.mp4` | *"Esc or Android Back pauses."* |
| Settings | `day4_settings.mp4` | *"Volume, music, effects, graphics, speed lines."* |
| Game over | `day4_gameover.mp4` | *"New best!"* |
| Skins | caption card (or a quick screen capture of the < CYAN > picker) | *"The runner is a swappable skin: drop in any model."* |
| Phone | Ayush records on a phone (Day 5) | *"Swipe controls on Android."* |
| Bug of the day | caption card | *"Fast Play mode skips the script reload, so settings from the last session leaked in. Fixed with a reset on every Play."* |

### 5:00–6:00 Day 5: Ship it
Clips to record: profiler/FPS overlay before vs after, build sizes (Windows / APK / WebGL), game running on a phone and in a browser, itch.io page.

### 6:00–7:00 Outro
- 6:00–6:20 Best-of montage.
- 6:20–6:40 *"Play it free:"* itch.io URL (filled in on Day 5) · *"Source code:"* github.com/ayushpankaj20-tech/<repo>
- 6:40–6:55 Credits roll: every asset + licence from CREDITS.md, plus the AI-code disclosure.
- 6:55–7:00 Logo / "thanks for watching".

## Footage log
| Day | Clip | Length | Notes |
|---|---|---|---|
| 1 | DevLog/Day1/day1_run.mp4 | 14 s | chase cam, autopilot, 1080p30 |
| 1 | DevLog/Day1/day1_overview.mp4 | 10 s | drone cam, thin fog to show pieces streaming in |
| 1 | DevLog/Day1/*.png | stills | before/after lighting fix, mobile renderer |
| 2 | DevLog/Day2/day2_run.mp4 | 16 s | chase cam, autopilot, first 500 m |
| 2 | DevLog/Day2/day2_side.mp4 | 14 s | side camera: jumps, slides, coin pickups |
| 2 | DevLog/Day2/day2_fast.mp4 | 10 s | ~36 m/s after 4 km |
| 2 | DevLog/Day2/day2_crash.mp4 | 9 s | random-input crash into a hanging-sign row + shake |
| WB | DevLog/WorldBuilding/greybox_rise.mp4 | 16 s | 4 street pieces assemble in sequence, camera on the road |
| WB | DevLog/WorldBuilding/greybox_lineup.mp4 | 16 s | high fly-over of the 5 variants |
| WB | DevLog/WorldBuilding/greybox_obstacles.mp4 | 14 s | low dolly past each obstacle + coin line + coin arc |
| WB | DevLog/WorldBuilding/worldbuilding_textured_*.mp4 | 14–16 s | the same three shots with Day 3 textures |
| 3 | DevLog/Day3/day3_run.mp4 | 16 s | textured chase cam, first 300 m |
| 3 | DevLog/Day3/day3_powerups.mp4 | 14 s | shield + magnet + 2X active, magnet pulling coins |
| 3 | DevLog/Day3/day3_shield_crash.mp4 | 14 s | shield pops on a hit, then a real crash (sparks + freeze frame) |
| 3 | DevLog/Day3/day3_fast_v2.mp4 | 10 s | 36 m/s, speed streaks, wide FOV |
| 4 | DevLog/Day4/day4_menu.mp4 | 9 s | main menu with UI, camera orbiting the runner |
| 4 | DevLog/Day4/day4_play_hud.mp4 | 16 s | press PLAY → run with HUD, magnet + 2X timers, ends in a crash |
| 4 | DevLog/Day4/day4_pause.mp4 | 3 s | pause overlay |
| 4 | DevLog/Day4/day4_settings.mp4 | 3 s | settings screen |
| 4 | DevLog/Day4/day4_gameover.mp4 | 5 s | game over card, NEW BEST |
