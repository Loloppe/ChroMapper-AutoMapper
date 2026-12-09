# AutoMapper

## ChroMapper Plugin

Automatic audio, map and lighting generation for Beat Saber.

[![Release](https://img.shields.io/github/v/release/zhHighwayRacer03/ChroMapper-AutoMapper)](https://github.com/zhHighwayRacer03/ChroMapper-AutoMapper/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/zhHighwayRacer03/ChroMapper-AutoMapper/total)](https://github.com/zhHighwayRacer03/ChroMapper-AutoMapper/releases)
[![License](https://img.shields.io/badge/License-MIT-green)](LICENSE)
[![ChroMapper](https://img.shields.io/badge/ChroMapper-v0.14.1000-blue)](https://github.com/Caeden117/ChroMapper)

## Download

**[Download AutoMapper - Latest Release](https://github.com/zhHighwayRacer03/ChroMapper-AutoMapper/releases/latest)**

Built and tested for ChroMapper v0.14.1000 (Dev branch) on Windows.

## Installation

1. Close ChroMapper.
2. Download AutoMapper.dll from the latest release.
3. Remove or back up any previous AutoMapper DLL outside the Plugins folder.
4. Copy AutoMapper.dll into the ChroMapper Plugins folder.
5. Restart ChroMapper.

Keep LICENSES.txt with the downloaded plugin.

## How to use

Open a map and select AutoMapper from the extension toolbar.

- **Audio:** Generate notes based on the song's audio.
- **Map:** Remap existing notes using the selected mapping settings.
- **Light:** Generate lighting based on existing notes.

Press the selected generation button again within 8 seconds to confirm.

## Features

### Audio

- Original and enhanced audio analysis.
- Adjustable minimum volume and onset strength.
- Adjustable timing offset.
- Audio range selection.
- Beat-grid snapping and BPM-change handling.

### Mapping

- Automatic note generation.
- Remapping of existing notes.
- Configurable mapping settings.
- Optional preservation of walls outside the selected range.
- Map statistics.

### Lighting

- V2 Basic lighting.
- V3 GLS color lighting.
- Automatic environment detection.
- Smooth GLS color transitions.
- Dynamic brightness.
- Optional boost events.
- Lighting statistics.

### User Interface

- Resizable, movable and scrollable window.
- Support for 15 languages.
- Automatic editor language detection.
- Persistent settings and window dimensions.
- Reset settings and window controls.
- Independent window visibility when pressing TAB.

## Known limitations

- Native undo and redo are not supported.
- GLS rotation, translation and Float-FX are not implemented.
- Compatibility with other ChroMapper versions and the Stable branch has not yet been verified.
- Generated maps require manual review and playtesting.

**Always back up your map before generating or replacing objects.**

## Documentation

- [Changelog](Documentation/CHANGELOG.md)
- [Building from source](Documentation/BUILD.md)
- [Credits](Documentation/CREDITS.md)
- [Upstream review guide](Documentation/UPSTREAM-PORT.md)
- [Report a bug or request a feature](https://github.com/zhHighwayRacer03/ChroMapper-AutoMapper/issues)

## Credits and License

Based on the original [AutoMapper by Loloppe](https://github.com/Loloppe/ChroMapper-AutoMapper).

Onset detection by Anthony Lee (Teh-Lemon).
FFT code by Chris Lomont.

Independently maintained by zhHighwayRacer03.

Licensed under the [MIT License](LICENSE).
See [LICENSES.txt](LICENSES.txt) for copyright and third-party license notices.
