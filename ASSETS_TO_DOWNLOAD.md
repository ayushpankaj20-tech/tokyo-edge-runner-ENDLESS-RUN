# Assets to download (all free)

Put each download in the folder shown, under `Assets/_Project/ThirdParty/`.
Unzip packs there and keep the original licence/readme file next to them.
The Day 3 builder picks them up from these paths automatically.

Theme: **neon city at night** (wet asphalt, neon signs, fog, bloom). Realistic PBR, not cartoon.

## Textures and HDRI (CC0, no login)

| What | Where to get it | Choose | Put in |
|---|---|---|---|
| Night sky HDRI | https://polyhaven.com/a/shanghai_bund | **2K, .hdr** (1K for a smaller WebGL build) | `ThirdParty/PolyHaven/` |
| Road | https://ambientcg.com/view?id=Asphalt031 | **1K-JPG** zip | `ThirdParty/ambientCG/Asphalt031/` |
| Building facades (night) | ambientCG `Facade009`, `Facade011`, `Facade013`, `Facade017` | **1K-JPG** zip each | `ThirdParty/ambientCG/<ID>/` |
| Concrete | ambientCG `Concrete049` | **1K-JPG** | `ThirdParty/ambientCG/Concrete049/` |

1K textures keep the WebGL download small. The game is mostly dark and the textures get re-used, so 2K adds little.

## Music (CC0)

| What | Where | File | Put in |
|---|---|---|---|
| Gameplay loop (energetic synthwave) | https://opengameart.org/content/virtual-rush (vitalezzz) | `virtual_rush_loop.mp3` | `ThirdParty/Music/` |
| Menu music (synthwave, city) | https://opengameart.org/content/space-city (MintoDog) | the .mp3/.ogg on the page | `ThirdParty/Music/` |

Check that each page still shows **CC0** when you download. (There is also a *remix* of Virtual Rush that is CC-BY. Don't download that one.)

## Sound effects (Kenney, CC0)

| Pack | Where | Put in |
|---|---|---|
| Interface Sounds | https://kenney.nl/assets/interface-sounds | `ThirdParty/Kenney/InterfaceSounds/` |
| Sci-fi Sounds | https://kenney.nl/assets/sci-fi-sounds | `ThirdParty/Kenney/SciFiSounds/` |
| Digital Audio | https://kenney.nl/assets/digital-audio | `ThirdParty/Kenney/DigitalAudio/` |
| Impact Sounds | https://kenney.nl/assets/impact-sounds | `ThirdParty/Kenney/ImpactSounds/` |

## Font (OFL)

| Font | Where | Put in |
|---|---|---|
| Orbitron | https://fonts.google.com/specimen/Orbitron → Get font → Download | `ThirdParty/Fonts/Orbitron/` (keep `OFL.txt`) |

## Character (Mixamo, needs your Adobe login)

1. https://www.mixamo.com → Characters → pick a realistic, sporty/sci-fi character (not a cartoon one).
2. Download the character: **FBX for Unity, T-pose, With Skin** → `ThirdParty/Mixamo/Character.fbx`
3. Download these animations with that character selected. Tick **In Place** where it's offered. Use **FBX for Unity, Without Skin**, 30 fps:
   - `Running` (or `Fast Run`) → `Run.fbx`
   - `Jump` (a running jump) → `Jump.fbx`
   - `Running Slide` → `Slide.fbx`
   - `Falling Back Death` (or `Stumble Backwards`) → `Death.fbx`
   - `Idle` → `Idle.fbx` (menu)
4. Put all of them in `ThirdParty/Mixamo/`.
