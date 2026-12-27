# Salt & Timber | UI Art Pack

A complete set of 38 individual RGBA PNG textures, built to the supplied UI art list, with handcrafted wood, weathered iron, parchment, chamfered corners and warm, readable contrast. All actual game textures are text-free.

## Use

Copy the `UI/` and `Fonts/` folders into your game's asset directory. Use `manifest.json` for exact filenames, texture dimensions, groups and slice margins in left/top/right/bottom order. Previews and `Source/` are working artwork/reference files, not needed at runtime.

| Texture | Dimensions | Stretch margins |
|---|---:|---|
| window | 512 × 512 | 64 all sides |
| inner_panel | 256 × 256 | 32 all sides |
| tooltip | 128 × 128 | 24 all sides |
| title_banner | 512 × 96 | 64 left/right; horizontal stretch only |
| button (four states) | 256 × 96 | 32 all sides |
| button_close (three states) | 96 × 96 | Fixed aspect |
| tab (two states) | 192 × 80 | 24 all sides |
| slot (four states), slot_quality | 128 × 128 | Fixed aspect |
| bar_frame | 512 × 48 | 24 horizontal end caps; use 12 pixels on top/bottom if vertical stretch is needed |
| bar_fill | 512 × 48 | Neutral greyscale; tint to suit the stat and clip to bar interior |
| scroll_track | 32 × 256 | 12 all sides |
| scroll_handle | 32 × 96 | 12 all sides |
| divider | 512 × 16 | Horizontal stretch or tile centre (keep end diamonds) |
| checkbox (two states) | 64 × 64 | Fixed aspect |
| 13 category icons | 128 × 128 | Fixed aspect; tintable achromatic foreground |

State suffixes: the base file is normal, `_hover`, `_pressed`, `_disabled`, `_selected`, `_blocked` as applicable. Checkbox states use `checkbox_empty.png` and `checkbox_ticked.png`. State sets share identical outer alpha masks.

For Godot, use StyleBoxTexture for windows, buttons and tabs; use the above native-source margins. If UI is displayed at half size, scale the source texture's border margins accordingly (e.g. 32 becomes 16 in the UI). Do not stretch corner ornaments into the middle. Preserve the title banner's vertical proportions. UI assets use straight alpha; no background baked in. Linear filtering is suitable for the textured UI, with mipmaps optional for smaller views. A sample interface was assembled using these actual textures; no game code or assets were changed.

## Palette

- Dark panel text: #E8DABB
- Secondary text: #B9B09B
- Parchment banner text: #271D13
- Disabled text: #81796B
- Selection accent: #91703D
- Suggested fill tints: health #A65B4B, stamina #C0B86B, progress #A7B875, condition #C8B57C

The 13 icons, slot quality frame and bar fill are greyscale with transparent backgrounds so their RGB values can be tinted in-game. Slots are intended for actual inventory item artwork, not just category icons.

## Fonts (both free for commercial games)

- **Alegreya SC Bold** (Juan Pablo del Peral / HT Fonts) for distinctive, small-cap headings. Included: unmodified TTF and SIL OFL 1.1 copyright/license. [Official Google Fonts repository](https://github.com/google/fonts/tree/main/ofl/alegreyasc).
- **Source Sans 3 Regular** (Adobe) for readable controls, tooltips and longer descriptions. Included: unmodified TTF and SIL OFL 1.1 copyright/license. [Official Adobe repository](https://github.com/adobe-fonts/source-sans/tree/release).

The supplied fonts are redistributable under their included licenses. Preserve the license files when distributing the fonts in a game. All 18 upper/lowercase Polish-specific letters were checked in both font files; the preview also demonstrates Polish text.

## Art credits

UI construction, rendering, individual icon design, state variations and packaging: **Spark** (OpenAI).
Original underlying oak, dark timber, wrought iron and parchment swatches: **OpenAI ImageGen**.
Alegreya SC and Source Sans 3 are separately licensed as noted above.

The source material sheet and reproducible Python generator are included under `Source/` if you want to make a variation. The generator needs Python, Pillow and NumPy; game runtime does not. No external asset packs were used for the graphics. The PNG dimensions and transparency were checked for all 38 assets; state outlines match and neutral greyscale assets were validated. Visual preview is an assembled example, not a live game screenshot.
