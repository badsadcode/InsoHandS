# Art: user interface and textures

**Delivered and in the game: all 137 files**, except `title_logo.png`, which waits until the game has a name.
This page stays as the specification for changes and new pieces.

**Part 1** is the user interface, **Part 2** (at the end) is textures for the 3D world.

# Part 1: user interface

What the game needs drawn, with file names and sizes. Until a file arrives, the game keeps its current plain bars and text, so
you can deliver in any order. **Section 1 first**, it's what the player looks at all the time.

## Rules for every file

| | |
|---|---|
| Format | PNG, 32-bit with transparency, one element per file |
| Size | **Actual pixels, exactly as listed.** The UI is drawn on 640 × 360 and scaled ×3 to 1080p. Don't deliver it already enlarged |
| Edges | Hard pixels. No anti-aliasing, blur, soft shadows or glow; the game can add glow |
| Folder | `game/assets/ui/` |
| Names | lower case, underscores, exactly as below |
| Animation | Frames side by side in one row, no gaps. "17 × 13, 6 frames" is a 102 × 13 file |
| 9-slice | Corners stay as drawn, edges and middle get stretched. Keep details in the corners, and edges plain or evenly repeating |
| Text | **Don't draw any words or numbers.** The game writes them, so they can change |

## Style

**Cold, worn laboratory hardware that something is slowly growing through.** Think of the front panel of an old medical device:
dark steel, screws, scratches, a small status lamp. Then dark violet flesh, a thin tentacle or a half-open eye pushing out of a seam.

- About 80% hardware and 20% eldritch. The more dangerous the element, the more it is taken over: the health frame is nearly
  clean, the boss frame is mostly flesh and eyes.
- Dark and quiet. The game is nearly black, so bright frames would ruin it. Only what carries information may be bright.
- Light comes from the top left. One dark outline pixel around everything.
- Not wanted: gold fantasy frames, parchment, clean blue sci-fi holograms.

| Colour | Hex | Used for |
|---|---|---|
| Ink | `#080A0F` | outlines, panel insides |
| Dark steel | `#1C2228` | frames |
| Steel | `#3A444C` | frame highlights |
| Pale | `#D9EBEB` | main text |
| Dim | `#738C94` | less important text |
| Eldritch green | `#4DFFB8` | glow, runes, samples, selection |
| Amber | `#FFBF40` | tasks, iris of the eyes, warnings |
| Blood | `#F23833` | health, damage |
| Breath blue | `#80CCFF` | stamina |
| Dread violet | `#8C4DFF` | dread |
| Flesh | `#1A1030` to `#33265C` | everything that grows |

## 1. In-game HUD (needed first)

The bar *fills* are drawn by the game. You draw the frames, with a **fully transparent window** where the fill shows through.

| File | Size | What it is |
|---|---|---|
| `hud_vitals_frame.png` | 136 × 50 | Lower left panel holding four bars. Windows, as x, y, width, height: dread 34, 6, 88, 4 · breath 12, 17, 110, 4 · health 12, 26, 110, 9 · experience 12, 40, 110, 3 |
| `hud_dread_eye.png` | 17 × 13, 6 frames | Eye that opens as dread rises: 1 shut, 6 wide open and bloodshot. Sits at 10, 2 in the panel above |
| `hud_weapon_frame.png` | 120 × 44 | Lower right panel for weapon name, weapon icon and ammo. Keep the inside dark and calm, text goes on it |
| `hud_boss_frame.png` | 244 × 24 | Boss bar, bottom centre. Window for the fill: 12, 10, 220, 6. The most eldritch frame of all |
| `hud_task_frame.png` | 48 × 16, 9-slice, 6 px corners | Small plate behind the current task, top left. Its width follows the text |
| `hud_goal_arrow.png` | 13 × 13 | Points to the next goal, drawn **pointing right**; the game turns it |
| `icon_torch.png` | 12 × 12, 2 frames | Torch: on, off |
| `icon_noise.png` | 12 × 12, 3 frames | How loud you are: quiet, running, gunfire |

## 2. Crosshair and weapon icons

| File | Size | What it is |
|---|---|---|
| `cross_dot.png` | 3 × 3 | Centre of the crosshair |
| `cross_arm.png` | 5 × 3 | One arm, drawn **pointing right**. The game turns it four ways and moves the arms outwards when aim is bad |
| `cursor.png` | 13 × 13 | Mouse pointer in menus, tip in the top left corner |
| `weapon_pistol.png` | 40 × 16 | Side view, barrel to the right |
| `weapon_shotgun.png` | 40 × 16 | same |
| `weapon_arc.png` | 40 × 16 | Arc cannon: home-made lab coil with a handle |
| `weapon_wrench.png` | 40 × 16 | Heavy pipe wrench |
| `weapon_axe.png` | 40 × 16 | Fire axe |
| `ammo_pistol.png` | 5 × 9 | One round, standing up |
| `ammo_shotgun.png` | 5 × 9 | One shell |
| `ammo_arc.png` | 5 × 9 | One charge cell |

## 3. Menus and buttons

| File | Size | What it is |
|---|---|---|
| `panel.png` | 48 × 48, 9-slice, 12 px corners | General window: pause, settings, death screen |
| `button_normal.png` | 48 × 20, 9-slice, 7 px corners | Button, at rest |
| `button_hover.png` | 48 × 20, same corners | Mouse over it: lamp on, or an eye opens |
| `button_pressed.png` | 48 × 20, same corners | Pushed in by 1 px |
| `button_disabled.png` | 48 × 20, same corners | Dead, no light |
| `slider_track.png` | 32 × 8, 9-slice, 4 px corners | Volume slider |
| `slider_knob.png` | 9 × 13 | Its handle |
| `checkbox.png` | 11 × 11, 2 frames | Off, on |
| `divider.png` | 160 × 7 | Ornament between a heading and the text: rune line or tentacle |

## 4. Mutation cards

Shown three at a time when the hero levels up. The game writes the number, name and description.

| File | Size | What it is |
|---|---|---|
| `card_normal.png` | 126 × 132 | Specimen label or petri dish frame. Icon goes at 47, 24 (32 × 32), text from y = 64 down, so keep that part calm |
| `card_hover.png` | 126 × 132 | The same card, waking up |

Icons, each 32 × 32:

| File | Mutation | Idea |
|---|---|---|
| `mut_bone_density.png` | Bone Density | thick, wrong-looking bone |
| `mut_twitch_fibre.png` | Twitch Fibre | leg muscle, stretched |
| `mut_heavy_hands.png` | Heavy Hands | swollen fist |
| `mut_steady_glands.png` | Steady Glands | gland with a crosshair |
| `mut_hungry_knuckles.png` | Hungry Knuckles | knuckles with small mouths |
| `mut_volatile_blood.png` | Volatile Blood | drop of blood, about to blow |
| `mut_extra_fingers.png` | Extra Fingers | hand with too many |
| `mut_long_arms.png` | Long Arms | arm with a second elbow |
| `mut_split_rounds.png` | Split Rounds | bullet dividing like a cell |
| `mut_static_skin.png` | Static Skin | skin with sparks |
| `mut_corrosive_sweat.png` | Corrosive Sweat | green drops eating metal |
| `mut_scavenger_gut.png` | Scavenger Gut | stomach with loot in it |

## 5. Full screens

| File | Size | What it is |
|---|---|---|
| `title_background.png` | 640 × 360 | Laboratory corridor, something huge watching from the dark. Keep the upper third calm for the logo and the lower half dark for text |
| `title_logo.png` | up to 400 × 90 | **Wait with this one until the game has a name.** The only file that contains text |
| `death_overlay.png` | 640 × 360 | Tentacles, eyes and blood closing in from the edges, middle transparent |
| `pause_overlay.png` | 640 × 360 | Optional: thin grime and scratches on glass, middle transparent |

## If time is short

These nine change the look the most: `hud_vitals_frame`, `hud_dread_eye`, `hud_weapon_frame`, `hud_boss_frame`, `panel`,
`button_normal`, `button_hover`, `card_normal`, `card_hover`.

A size that doesn't work for your drawing can change. Tell Sage the new size and, for frames, where the windows moved to.

# Part 2: textures (gentle pixel PBR)

The world is real 3D, drawn very small and shown very large. Floors, walls and flesh are currently painted by formulas in a shader;
your textures replace them surface by surface, so any order works here too.

## Rules for every texture

| | |
|---|---|
| Scale | **32 pixels = 1 metre**, everywhere. A 2 × 2 m floor tile is 64 × 64. Don't deliver bigger ones: extra pixels only flicker |
| Tiling | Seamless wherever the table says so |
| Light | **None painted in.** No shadows, highlights or dark corners in the colour map. The torch does that, and painted light would fight it |
| Colour | Rather grey and mid-bright. The game tints each room, and black paint can't be lit. Darkest about `#202428`, brightest about `#B8C0C0` |
| Pixels | Clear clusters of 2 to 4 pixels, no single-pixel noise, about 8 to 16 colours per texture |
| Folder | `game/assets/textures/` |

Each material is a set of files with the same size and the same start of the name:

| Ending | Map | Notes |
|---|---|---|
| `_color.png` | Colour | always |
| `_normal.png` | Normal | always. OpenGL style (green = up), **gentle**: strong normals turn to noise at this size |
| `_rough.png` | Roughness, greyscale | always. Black = wet and shiny, white = matt. This is what makes the torch glide over a surface, so give it the most care |
| `_metal.png` | Metal, greyscale | only where listed. Black or white, hardly anything in between |
| `_glow.png` | Light of its own | only where listed. Black = none |

Example: `floor_lab_color.png`, `floor_lab_normal.png`, `floor_lab_rough.png`.

If you'd rather only draw the colour map, that's fine: I can derive a usable normal and roughness map from it.

## Floors (seen most, needed first)

All seamless in both directions.

| Name | Size | Extra maps | What it is |
|---|---|---|---|
| `floor_lab` | 64 × 64 (2 m) | | Large vinyl or ceramic tile, one thin joint around it, scuffed. Airlock, biology, chemical storage |
| `floor_small_tiles` | 64 × 64 (2 m) | | Surgery: small tiles of 16 px, some cracked, dirty joints |
| `floor_steel` | 64 × 64 (2 m) | metal | Steel plates of 1 m with studs and screws. Servers, containment, armoury, boss room |
| `floor_concrete` | 128 × 128 (4 m) | | Corridors: worn concrete, faint stains and cracks |
| `floor_grate` | 32 × 32 (1 m) | metal | Drain grate, single tile, used here and there |

## Walls

Walls are 2.5 m high, so 80 px. The bottom of the picture is the floor. Seamless **left to right only**.

| Name | Size | Extra maps | What it is |
|---|---|---|---|
| `wall_lab` | 64 × 80 | | Panels with a dark skirting board, a coloured stripe at about 1.1 m, dirt towards the floor |
| `wall_steel` | 64 × 80 | metal | Riveted plates, pipes or cable duct |
| `wall_corridor` | 64 × 80 | | Bare concrete with a hazard stripe |
| `wall_strip_light` | 64 × 80 | glow | Like `wall_lab`, with a strip light near the top. The game switches the glow off in dead rooms |
| `wall_vent` | 64 × 80 | metal | Like `wall_lab`, with a grille something could come out of |
| `wall_top` | 32 × 32 | | Cut-off top of the walls. Very dark and nearly plain; seamless both ways |

## Doors and equipment

The equipment is made of simple boxes, so it needs surfaces, not finished objects.

| Name | Size | Extra maps | What it is |
|---|---|---|---|
| `door_panel` | 48 × 70 | metal | One wing of a sliding blast door: small window, hazard stripe. Not tiling |
| `gear_white` | 32 × 32 | | Painted metal of lab devices, chipped edges, slightly yellowed. Seamless |
| `gear_steel` | 32 × 32 | metal | Brushed steel. Seamless |
| `gear_dark` | 32 × 32 | | Black plastic and rubber. Seamless |
| `gear_wood` | 32 × 32 | | Crates and desks. Seamless |
| `screens` | 128 × 32 | glow | Four screens of 32 × 32: data, a pulse line, static, an eye looking back. Colour and glow only |
| `idol_stone` | 32 × 64 | glow | Black-green monolith with carved runes that glow. Seamless |

## The things that grow

| Name | Size | Extra maps | What it is |
|---|---|---|---|
| `plague_flesh` | 128 × 128 (4 m) | glow | Dark violet and teal tissue over the floor, thin green veins in the glow map. Seamless both ways. **Leave out the eyes**, the game adds them so they can blink and follow the player |
| `plague_edge` | 128 × 32 | | Ragged rim of the same tissue, with transparency. Seamless left to right |
| `tentacle_skin` | 32 × 64 | | Skin on the left half, pale suckers on the right half. Seamless from top to bottom |

## Blood and other marks

With transparency, not tiling. Very low roughness, because the shine is the point. Each file is a row of variants side by side.

| Name | Size | What it is |
|---|---|---|
| `blood_splat` | 4 × (48 × 48) | Fresh blots for walls and floor. **No drips**, the game makes them run down by itself |
| `blood_spray` | 4 × (64 × 24) | Directional spray, flying **to the right** |
| `blood_hand` | 2 × (16 × 20) | Hand prints, one of them smeared |
| `blood_drag` | 64 × 24 | Trail of somebody dragged. Seamless left to right |
| `ichor_splat` | 4 × (48 × 48) | The same for the old ones: black-teal, slightly oily |
| `burn_mark` | 2 × (64 × 64) | Scorch marks. Matt |
| `cracks` | 4 × (32 × 32) | Cracks where a tentacle comes through the floor |

## If time is short

Start with `floor_lab`, `floor_steel`, `floor_concrete`, `wall_lab` and `plague_flesh`. They cover most of what is on screen.

Characters and monsters are not on this list: they come from AvatarLab and BadMonsters with their own textures.
