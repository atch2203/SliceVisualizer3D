# SliceVisualizer3D

A Beat Saber mod that shows how you cut each note, in 3D. Every cut appears as a small copy of the note, in a grid above
the track. Each copy shows the exact plane your saber cut along, and the slice it left on the note's surface. The cut is
colored by its accuracy score.

![Display notes with their cut planes and score-colored outlines](example.png)

## Features

- **3D cut display**: a copy of each cut note appears in its lane and layer, facing you, rotated to its cut direction,
  with an arrow or a dot to match the note
- **Cut plane**: a translucent plane along the exact angle and position of your cut, with a border, and an outline
  where it slices the note
- **Accuracy colors**: the plane and outlines are colored by the cut's accuracy points (out of 15):

  | Accuracy | Color   |
  |----------|---------|
  | 15       | white   |
  | 13–14    | magenta |
  | 10–12    | cyan    |
  | 7–9      | green   |
  | 4–6      | orange  |
  | 0–3      | red     |

- **Fading**: display notes dissolve out over their lifetime, and freeze while the game is paused
- **One note per slot**: a new cut in the same lane and layer replaces the old one

## Requirements

- Beat Saber 1.40.8 (PC)
- [BSIPA](https://github.com/nike4613/BeatSaber-IPA-Reloaded) 4.3.0 or later
- [BeatSaberMarkupLanguage](https://github.com/monkeymanboy/BeatSaberMarkupLanguage) 1.12.0 or later
- [SiraUtil](https://github.com/Auros/SiraUtil) 3.1.0 or later

All three are available through mod installers such as [BSManager](https://github.com/Zagrios/bs-manager).

## Installation

1. Download the latest zip from the [releases page](https://github.com/atch2203/SliceVisualizer3D/releases).
2. Extract it into your Beat Saber folder, so `SliceVisualizer3D.dll` ends up in `Plugins/`.

## Settings

**Mod Settings → SliceVisualizer3D** has every option:

| Setting             | What it does                                                    |
|---------------------|-----------------------------------------------------------------|
| Enabled             | Turns the display on or off                                     |
| Color Cuts          | Colors cuts by accuracy (off: plain green)                      |
| Fade notes          | Dissolves notes over their lifetime (off: they vanish at the end) |
| Note lifetime       | Seconds each display note stays                                 |
| Note scale          | Display note size, relative to a real note                      |
| Spacing             | Distance between grid slots, in meters                          |
| Grid center X/Y/Z   | Where the grid's center sits, in meters                         |
| Cut plane overhang  | How far the plane extends past the note (1.75+ covers every angle) |
| Cut plane thickness | Plane thickness, relative to the note                           |
| Line width          | Width of the border and outline, in meters                      |

The **SliceVisualizer3D** tab next to Modifiers on song select has a quick Enabled toggle. Changes apply from the next
map.

## Building from source

The project targets .NET Framework 4.7.2 and builds against the game's own assemblies. Point it at your Beat Saber
folder by creating `SliceVisualizer3D/SliceVisualizer3D.csproj.user` (it's git-ignored):

```xml
<Project>
  <PropertyGroup>
    <BeatSaberDir>C:\Program Files (x86)\Steam\steamapps\common\Beat Saber</BeatSaberDir>
  </PropertyGroup>
</Project>
```

The [BSMT Rider plugin](https://github.com/Fernthedev/BSMT-Rider) can create this file for you. Then build with
`dotnet build`, or from Rider. A Release build also writes an installable zip to `bin/Release/net472/zip/`.

## Credits

Inspired by [m1el's SliceVisualizer](https://github.com/m1el/BeatSaber-SliceVisualizer), which shows cuts as 2D sprites.
