# Art: low-res pixel look in a muted olive palette

**Owner:** Codex (implementation) · **Spec and review:** Claude · **Playtest:** Emily
**Branch:** `codex/art-pixel-look` from `claude/project-thread-kwdbm6` after PR #3 (camera) is merged; PR into that branch
**Target:** 2026-12-22
**Status:** final

## Decision

**Emily, 2026-12-14:** restyle the game after a reference she picked (a low-res 3D game with a near-monochrome olive palette). **The close over-the-shoulder camera stays** (see AGENTS.md and `phase-3.md` section 1). The look is achieved by rendering and post-processing, not by changing the camera or the gameplay.

What makes the reference look the way it does, and what we copy:

| Trait | In the reference | What we do |
| --- | --- | --- |
| Resolution | 3D rendered at about 480x270, upscaled with hard pixels | Render the game camera to a low-res RenderTexture with point filtering |
| Palette | About 30 colors, all olive/sage greens, no pure black or white | Full-screen pass that maps every pixel to a small palette, with ordered dithering |
| Shading | Flat, soft, 2-3 light bands, no outlines | One banded "toon" lit shader for every material |
| Shadows | Soft, dithered, same hue as the lit side, only darker | Main-light shadows on; the palette pass handles the dithering |
| Edges of the world | Everything outside the play area melts into flat olive | Linear distance fog in the darkest-mid olive; sky is the same color |
| Shapes | Chunky low-poly props, small big-headed character, swaying tall grass | Optional (section 6); greybox shapes are fine for this PR |

Not copied: the isometric camera, the fog-of-war reveal around the player (our fog is distance-based, which also fits "you only see what's in front of you").

## 1. Low-res render

1. The gameplay camera renders into a RenderTexture of **480x270** (tunable; allow 320x180 to 640x360), `filterMode = Point`, no MSAA, depth 24.
2. Display it full screen with a `RawImage` on a Screen Space - Overlay canvas at the lowest sort order, or with a second camera that only blits it. Pick whichever is simpler; note it in the PR.
3. **UI stays full resolution** (chat box, phone app, speech bubbles, name labels), drawn above the pixelated image, so text stays readable.
4. Handle window resize and aspect: keep the low-res height fixed and derive the width from the screen aspect, so pixels stay square. Integer upscale where possible; letterbox is acceptable.
5. **Anything that converts a screen position to the world must change.** `Camera.WorldToViewportPoint` keeps working (Perception and "watching" use viewport coordinates, so they're unaffected), but `ScreenPointToRay` / `WorldToScreenPoint` now return RenderTexture pixels. Use `ViewportPointToRay` / `WorldToViewportPoint` and convert to canvas coordinates. Check speech bubble and name-label placement in particular.
6. Setting to turn the whole effect off (for debugging and the before/after comparison in the PR).

## 2. Palette pass

A URP **Full Screen Pass Renderer Feature** (Unity 6 / URP 17, Render Graph) with a Shader Graph Fullscreen material (or a small HLSL shader) that runs on the low-res image:

1. Read the color, compute luminance (and keep a little hue so greens and the accent colors stay apart), and map it to the nearest color of a **palette texture** (a 1-pixel-high PNG, one column per color, point filtered).
2. **Ordered dithering:** 4x4 Bayer matrix, strength tunable (0 = hard bands, default about 0.5). Dither in low-res pixels so the pattern is chunky like the reference.
3. Palettes are swappable at runtime (for later: a warmer campfire palette and a darker night palette). Ship only the day palette in this PR.
4. Add it to `PC_Renderer` (and `Mobile_Renderer` if trivial). Don't change URP or package versions.

### Day palette (`Assets/TeamBuilding/Art/Palettes/olive_day.png`)

Sampled from the reference, dark to light:

`#3d3e2b` `#595a3d` `#7b8357` `#7d8e4d` `#769652` `#94a271` `#a2b562` `#aeba8b` `#b6bea2` `#cad6aa`

Plus three muted accents (my choice; Emily can change them), used sparingly so they pop against the greens:

- `#4f7a6e` muted teal: the sea
- `#9a5a3c` rust: clues, evidence, danger (the cut rope, Greg's phone)
- `#d8c9a3` cream: faces and hands, so NPCs read at low res

Rule of thumb: if a greybox color doesn't land where you want after the palette pass, change the material color, not the pass.

## 3. Toon lit shader

One Shader Graph (or HLSL) shader `TeamBuilding/ToonLit` for all scene materials:

- Main light N·L quantized into **3 bands** (thresholds tunable), multiplied by the shadow attenuation. Additional lights (campfire, later) add one band.
- Flat ambient term so shadows never go fully dark.
- Properties: Base Color, optional Base Map, Band Softness (0 = hard), Shadow Tint.
- No outlines, no specular, no rim light.
- Convert every material in `Island_Day1` and the Day 0 scene to it. Keep the old materials; don't delete them in this PR.

## 4. Lighting, fog and sky

- One directional light, warm-neutral, high and to the side (like late morning) so props get a clear lit side and shadow side.
- Main-light shadows on, soft shadows off (the dither softens them), shadow distance about 40 m.
- **Fog:** linear, color `#7d8e4d`, start about 12 m, end about 35 m (tunable). Camera background = solid color, same as the fog. No skybox.
- Post-processing: turn off bloom, vignette, chromatic aberration, film grain and tonemapping (they fight the palette). Color Adjustments is fine if used gently before the palette pass.

## 5. UI

- Recolor the chat box, phone app, notifications and speech bubbles to the palette: panels `#3d3e2b` / `#595a3d`, text `#cad6aa`, highlights `#a2b562`, alerts rust `#9a5a3c`.
- Square corners, 1-2 px borders, no gradients or drop shadows.
- Keep the current TMP font. A pixel font is a nice-to-have; list a candidate under **Spec questions** (AGENTS.md: no new third-party assets without asking Emily).
- Small white squares top left, as in the reference, are not needed.

## 6. Optional, only if time remains

In order of value:

1. **Tall grass** clumps (quads or crossed planes) with a vertex sway in the shader, scattered around the camp and the trail.
2. **Big-head proportions** for NPC and player bodies: scale the head sphere up (about 1.4x) and shorten the body, so characters read as small and a bit comic.
3. **Ragged fog edge:** add world-space noise to the fog distance so the edge is blotchy rather than a clean gradient.
4. Low-poly crates, barrels and a shack to replace cubes near the camp.

## Settings

Put the tunable values in a ScriptableObject `ArtStyleSettings` (Runtime, `Assets/TeamBuilding/Data/ArtStyleSettings.asset`): render height, dither strength, palette texture, fog start/end/color, band thresholds. This is rendering, not game rules, so it doesn't belong in Core.

## Acceptance

- [ ] Play `Island_Day1` and Day 0: the 3D view is visibly pixelated (about 270 px tall) with square pixels at 16:9 and 16:10 window sizes.
- [ ] Every pixel of the 3D view is one of the palette colors (check a screenshot with a color picker).
- [ ] Shading shows 2-3 bands with dithered transitions; no pure black or white in the 3D view.
- [ ] Objects fade into flat olive with distance; there's no visible skybox.
- [ ] Chat box, phone app and speech bubbles render at full resolution and are readable.
- [ ] Speech bubbles and name labels sit over the right NPC heads; E/F targeting and "watching" behave exactly as before (turn your back on the crate pushers: they still slack).
- [ ] The effect can be switched off from `ArtStyleSettings` for comparison.
- [ ] No new packages; URP and editor versions unchanged.
- [ ] Frame rate on Emily's laptop is not worse than before (low-res rendering should make it better).
- [ ] EditMode tests pass.
- [ ] PR includes before/after screenshots of the camp and a short GIF walking around.

## Spec questions to answer in the PR

- RawImage vs blit camera: which did you use and why?
- How bad is pixel shimmer when the camera turns? If it's distracting, suggest a fix (for example a slightly higher render height) rather than building camera snapping.
- Pixel font candidate (name, license), if any.
