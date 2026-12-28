# InsoHandS (working title)

First-person pixel-art horror action RPG (V switches to a view from above) in a generated laboratory where the equipment comes alive and something older moves in.
Made on stream from viewers' ideas. Godot 4.8 (.NET), C#, .NET 10.

**Credits:** game idea by Mr. Insomniac, music by Serena.

## Play

Download the EXE from the [latest release](https://github.com/badsadcode/InsoHandS/releases/latest). Windows 10 or 11, 64-bit, and a graphics card with Vulkan or Direct3D 12.
Windows may warn about an unknown publisher, because the file is not signed: "More info", then "Run anyway".

## Run from source

```
dotnet build game
F:\Godot4.8\Godot_v4.8-stable_mono_win64_console.exe --path game
```

After adding or changing assets, import once: the same command with `--headless --import`.

**Keys:** WASD walk, Shift run (loud), left mouse wrench, right mouse gun (stand still to aim), 1 2 3 weapon, R reload, Space roll,
F torch, E use, M map, V view from above, P depth in that view, `-` and `=` volume, `[` and `]` mouse speed, F2 palette, F11 full screen, Esc options.
Walk against a ladder to climb it. A lift leaves when you step on, and comes when you wait beside it.
From the editor the volume always starts at 1 of 10; a released build starts at 6 and remembers.

**A level:** silence the nests, which opens Containment Zero, kill what lives there (Patient Zero or the Dreamer), take the lift down.
Corridors have their own inhabitants, and some of them walk around.

## Where things are

| Where | What |
|---|---|
| `core/` | The laboratory as data, without Godot: generator (`LabMaker`), floor plan of each kind of room (`Layouts`), tiles, heights and collision (`Lab`), pathfinding (`Flow`), seeded dice (`Rng`) |
| `tests/` | Tests for `core`: `dotnet test tests` |
| `game/src/Game.cs` | The one loop. Shots, blasts, loot, noise, dread, levels, input |
| `game/src/Hero.cs`, `Mutations.cs` | Player, guns, breath; level-up cards |
| `game/src/Hands.cs` | The weapon and arms seen in first person |
| `game/src/Hud.cs`, `Map.cs` | Interface and pause menu; the floor plan |
| `game/src/Art.cs` | Packs the drawn textures for the surface shader |
| `game/src/Foes.cs`, `OldOnes.cs`, `LivingGear.cs`, `Tentacles.cs` | Enemies |
| `game/src/LabWorld.cs`, `LabKit.cs`, `MeshKit.cs` | Walls, lamps and doors; furniture models built in code |
| `game/src/Fittings.cs` | Pipes, cables, ducts, beams, wall panels, door signs, rubbish. Only to look at, nothing collides |
| `game/src/Stains.cs`, `Splats.cs`, `Bits.cs` | Plague, ichor, burns and blood on floors; blood on walls; particles. `Marks.cs`: hand prints, scorch marks, cracks |
| `game/src/PixelView.cs` | Small 3D picture, shown large. Fog, ambient light, both cameras |
| `game/src/Puppet.cs` | Characters, animated at 12 pictures a second on purpose |
| `docs/UI_ASSETS.md` | Specification of the interface art and textures (delivered, except the logo) |

## Good to know

- 1 tile = 1 metre = 32 pixels. +X is east, +Z is south. Models face +Z.
- Only `Game` has a `_Process`; it calls everybody else in a fixed order.
- **Rooms have heights but never lie above each other** (2.5D). Corridors are at 0, rooms at -4, -3, 0 or +3, joined by stairs, a lift or a
  ladder outside their door. Everything that moves has `Z`, the height of its feet.
- `LabWorld` builds two buildings from the same tiles: one with full walls and ceilings for first person, one with walls cut low for the
  view from above. The rules are the same in both, except that nobody can aim up or down from above (`Game.Ray`).
- **Darkness is a rule, not a filter.** `LabWorld.Wire` decides which rooms still have power. Torch off halves how far enemies see.
- **Noise** (`Game.Noise`) wakes enemies by walking distance: shotgun 15 tiles, pistol 11, arc cannon 9, running 5.
- The drawn normal maps are nearly flat. `Art.Pack` makes relief and roughness stronger while loading; change it there, not in the pictures.
- Shader mistakes don't fail the build, they turn things grey at run time. Always look at the output of `tools/play.sh`.

## Tools

| | |
|---|---|
| `tools/play.sh <name> [options]` | Builds, lets a bot play, prints errors, puts screenshots in `shots/`. Options: `--god`, `--seed 7`, `--time 60`, `--every 5`, `--depth 3`, `--boss`, `--gore`, `--title`, `--pause`, `--top`, `--deep` (from above with perspective) |
| `tools/release.sh` | Exports the EXE to `build/` |
| `tools/avatarlab.cjs` | Exports the characters in `tools/cast.json` from AvatarLab |
| `tools/weapons.mts` | Exports weapons from NoorArmory (run it there with `npx tsx`) |
| `tools/sounds.json` | Prompts of the sounds made with BadSFX |

**Sounds are not for the repository.** The ElevenLabs licence forbids sharing them as loose files, so `game/assets/sfx/*.ogg` is in
`.gitignore`. The game runs silently without them. The music
(`game/assets/music/dark_ambient.mp3`) is left out too. To get the sounds back: `badsfx export`. A file `name_a.ogg` is a variant of `name`.

*Code shall remain understandable to whichever AI inherits this mess.*
