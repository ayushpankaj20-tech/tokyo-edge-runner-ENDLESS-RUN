# Credits

**TOKYO EDGE RUNNER**: a 3D endless runner by **Ayush Pankaj**, https://github.com/ayushpankaj20-tech

All art, audio and fonts are free third-party assets made by people (no AI-generated art, models,
textures, music or sound). Code was written with AI assistance (see README, "AI disclosure").

Status legend: ✅ in the project · ⏳ chosen, not imported yet

## 3D, textures and lighting

| Status | Asset | Author / source | Licence | Used for |
|---|---|---|---|---|
| ✅ | Shanghai Bund (HDRI) | Greg Zaal / Poly Haven, https://polyhaven.com/a/shanghai_bund | CC0 | Night sky + reflections |
| ✅ | Asphalt031 | ambientCG, https://ambientcg.com | CC0 | Wet road |
| ✅ | Facade009, Facade011, Facade013, Facade017 (night facades) | ambientCG | CC0 | Building fronts |
| ✅ | Concrete049 | ambientCG | CC0 | Sidewalks, barriers |

| ✅ | Cyberpunk Game Kit (platforms, props, signs, character) | Quaternius, https://quaternius.com | CC0 | OSAKA skybridge world, Japanese neon signs, KAI 3D runner |

## Characters

| Status | Asset | Author / source | Licence | Used for |
|---|---|---|---|---|
| ✅ | Free 3 Cyberpunk Sprites Pixel Art (Biker, Punk, Cyborg) | CraftPix.net, https://craftpix.net/freebies/ ("Free 3 Cyberpunk Sprites Pixel Art") | CraftPix free licence (https://craftpix.net/file-licenses/): use in games allowed, attribution not required, **no redistribution of the source files** | BIKER, PUNK and CYBORG runners |

The CraftPix sprite sheets are not included in the public source repository (licence: no redistribution).
Download them from the link above into `Assets/_Project/ThirdParty/Characters/CyberpunkPixel/` to build the pixel runners.

Smoothness maps (`Generated/Textures/*_MetallicSmoothness.png`) are computed by the editor builder from the
ambientCG roughness/metalness maps: same CC0 licence, no new artwork.

## Music

### ★ Main music: "no signal 2 (Slowed)" by juggsi & kyra ★

| | |
|---|---|
| **Track** | no signal 2 (Slowed), from the release *no signal 2* |
| **Artists** | **juggsi** & **kyra** (YouTube: *juggsi - Topic*) |
| **Used for** | MAIN MUSIC on the menu and in runs |
| **Rights** | All rights belong to juggsi & kyra. Used with full credit in a free, non-commercial portfolio game; not sold, not redistributed in this repository. Go listen to the original and support the artists. |

### Hologram voice lines

The hologram girl's short voice lines (when she appears and vanishes) are vocal clips cut from existing
recordings. **The voice belongs to its original owner / artist, and all rights are theirs.** They are used only
as short clips in this free, non-commercial portfolio game, are not included in this repository, and will be
removed on request.

### Free music (CC0)

| Status | Track | Author / source | Licence | Used for |
|---|---|---|---|---|
| ✅ | Virtual Rush (loop) | vitalezzz / OpenGameArt, https://opengameart.org/content/virtual-rush | CC0 | Gameplay music |
| ✅ | Space City | MintoDog / OpenGameArt, https://opengameart.org/content/space-city | CC0 | Menu music |

## Sound effects

| Status | Pack | Author / source | Licence | Used for |
|---|---|---|---|---|
| ✅ | Interface Sounds | Kenney, https://kenney.nl/assets/interface-sounds | CC0 | Button clicks, lane-change swipe (maximize/minimize_003) |
| ✅ | Sci-fi Sounds | Kenney, https://kenney.nl/assets/sci-fi-sounds | CC0 | Power-ups, shield, hit, world change (forceField_000) |
| ✅ | Digital Audio | Kenney, https://kenney.nl/assets/digital-audio | CC0 | Coin pickup |
| ✅ | Impact Sounds | Kenney, https://kenney.nl (Impact Sounds) | CC0 | Landing, crash |

## Fonts

| Status | Font | Author / source | Licence |
|---|---|---|---|
| ✅ | Orbitron | Matt McInerney / Google Fonts, https://fonts.google.com/specimen/Orbitron | SIL Open Font License 1.1 |

## Your own music (optional)

Tracks dropped into `Assets/_Project/UserMusic/` become the MAIN MUSIC and the hologram voice. They are excluded
from the public repository (this is why a fresh clone plays only the CC0 music). If you use one in a shared build,
credit the artist here, as above.

## Engine

Made with Unity 6 (Universal Render Pipeline, Input System).
