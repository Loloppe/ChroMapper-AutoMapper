# AutoMapper – Changelog

## 0.3.5-beta

- Restore upstream-style root project and Items, Methods, Onset and UI directories.
- Retain existing CM14 implementation, plugin identity, settings, build/install scripts and algorithms.
- Move original algorithm namespaces to AutoMapper.Items, AutoMapper.Methods and AutoMapper.Onset.
- Resolve the Onset class and namespace naming conflict.
- Build and installation verified on ChroMapper v0.14.1000 Dev.
- All 14 manual regression tests passed.
- Localization validated: 133 keys across 15 languages.

## 0.3.4-beta

- Resolve the editor root canvas through MapEditorUI.MainUIGroup[5].
- Initialize window CanvasGroup explicitly and show/hide directly without fading.
- TAB visibility, interaction and scene lifecycle require in-editor verification. No generation algorithm changes.

## 0.3.3-beta (experimental)

- Move lighting below map settings; wrap confirmation in a taller footer; ignore parent CanvasGroups.
- Enhanced audio only: local RMS gate (-40 dBFS), minimum relative onset strength (0.08), configurable timing offset (0 ms).
- Count and verify GLS boost events; retain proven Unity descriptor lookup.
- Requires Dev build and editor regression tests.

## 0.3.2-beta (experimental)

- Connected GLS color states with density-based brightness and optional linear transitions; fewer groups.
- GLS boost events; mode-specific color controls.
- Double-click confirmation for destructive generation; native Undo/Redo unsupported.
- Updated deprecated Unity searches. Rotation, translation and Float-FX remain pending.

## 0.3.1-beta (experimental)
- Added Auto / V2 Basic / V3 GLS color-only generation using live environment group IDs.
- Clear UI and map selection before registering placement actions (candidate fix for shortcut focus). Native Undo/Redo and GLS placement routing still require verification in ChroMapper Dev.
- GLS rotation, translation, boost and Chroma generation are not implemented.

## 0.3.0-beta
- Public release preparation: configurable Dev path, installation guide, license and release checklist.
- Completed 279 previously empty locale dictionary entries across nine languages.
- No algorithm changes. Build and in-editor regression testing pending.

## 0.2.3
- Added 15 locale variants, localized tooltips and status messages.

## 0.2.2
- Resizable window with persisted size; reset buttons in scroll area.

## 0.2.1
- Clean scrollable UI and initial localization.

## 0.2.0 – 2026-12-08
**Funktional 1:1 wie AutoMapper 1.1.14 (Loloppe), plus Verbesserungen.**

Original übernommen (MIT, siehe `CREDITS.md`):
- Buttons **Audio**, **Map**, **Light** mit unverändertem Note- und Light-Generator.
- Alle Original-Optionen mit Original-Standardwerten und Original-Anordnung (360 × 225):
  Light (Speed, Offset, Boost, Use Chroma, Ignore Bombs, Nerf Strobes, Use Boost Events),
  Audio (Max Speed, Max Double Speed, Double Threshold, Onset Sensitivity, Indistinguishable Range, Audio Range Min/Max),
  Map (Wrist Limiter, Timing Only, Bottom Row Only, Up and Down Only, Randomize Line, Fused Only).

Verbesserungen gegenüber dem Original:
- **Verschiebbares Fenster** (Titelleiste, bleibt sichtbar, Position gespeichert, Reset Window, Scrollbereich).
- **Undo/Redo:** Experimental placement integration (later tests failed; unsupported).
- **Audio aus ChroMapper:** Samples kommen aus dem geladenen AudioClip statt aus einem fest verdrahteten `song.ogg`;
  NAudio/NVorbis entfernt, kein Audio-Ausgabegerät mehr geöffnet.
- **Enhanced Audio Analysis** (wählbar, Standard): Mehrband-Spektralfluss Kick/Snare/Hats/Full, adaptive Schwelle,
  kalibrierte Zeiten (±3 ms auf Testsignalen); läuft im Hintergrund-Thread mit Fortschrittsbalken.
  „Original (1.1.14)“ bleibt wählbar.
- **Snap to Beat Grid** (Standard 1/4, „Off“ = Original), berücksichtigt BPM-Changes.
- **BPM-Changes:** generierte Noten werden korrekt in JsonTime umgerechnet.
- **Map-Button:** entfernt nur Walls im neu generierten Bereich (Original: alle Walls der Map; als Option abschaltbar).
- Robustheit: Zahlenfelder akzeptieren `1.5` und `1,5`; Fehlermeldungen im Fenster statt nur im Log;
  Abbruch statt Absturz bei Maps mit nur einer Note.
- Alle Einstellungen werden gespeichert (`Plugins\AutoMapper\settings.json`); Tooltips überall.
- Statistik (NPS usw.) aktualisiert sich nach jedem Lauf.

## 0.1.0 – 2026-12-08
- Projekt eingerichtet, Skripte (Dev-only), verschiebbares Fenster, Statistik.
