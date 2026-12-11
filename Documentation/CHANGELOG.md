# AutoMapper – Changelog

## 0.4.0-beta

New **Improved** generator (default; `Generator` = Original retains the 1.1.14 note generator with updated replacement safety).
Engine: `Methods/FlowEngine.cs` (pure code, tested offline against the real songs of Test 1 and Test 2).

- **Crossovers:** left hand only in lanes 0–1, right hand only in lanes 2–3; doubles are only placed when the notes do
  not cross and the swing end points do not run into each other (end point left < end point right).
  Cause in 0.3.5: positions were taken from the cut direction alone (`PossibleRed/BluePlacement` put red ↘/→/↗ on x2 and
  blue ↙/←/↖ on x1), and the wrist limiter mostly left ↘ (red) / ↙ (blue) for down swings.
- **Doubles:** one score per sound (class kick / snare / hat / full, loudness and accent); the same sound gets the same
  weight. Share per difficulty (Easy 5 %, Normal 10 %, Hard 18 %, Expert 22 %, Expert+ 26 % of the notes), adjustable
  with `Double Amount`. Cause in 0.3.5: every onset ≥ `Double Threshold` 0.2 (normalised) became a double.
- **Rhythm:** wide pool of audible onsets, the most salient ones per bar are picked within the density budget
  → mix of 1/1, 1/2, 1/4 from the song; never a note without an onset. Fast runs limited per difficulty.
- **Density:** `Target NPS` (0 = Auto). Auto uses the BSMG range of the difficulty, shaped by activity, drive and tempo of
  the song (calm songs thinner); loud sections denser, quiet sections thinner. Manual values are followed as far as the
  song has audible onsets (e.g. Hard 4.5–6).
- **Flow:** strict forehand / backhand per hand, each swing within 45° of the reverse of the previous one (90° when slow);
  forehand diagonals inward, backhand diagonals outward; horizontals limited (`Max Horizontal`, default 6 %), never palm-out.
  No middle-row notes in the two centre lanes (no vision blocks).
- **Dots / Arcs / Chains / Walls** (options): dots for weak sounds; arcs over sustained sounds between two swings of a hand;
  chains for short fast after-hits (Hard 2 segments, Expert 3, Expert+ 4).
  Arcs, chains and generated walls require V3 or newer beatmap support.
- **Wall Placement:** Outside Grid (default), Inside Grid and Mixed.
  - Outside walls retain the decorative side-wall algorithm.
  - Inside walls search quarter-beat positions on lanes 0 and 3.
  - Adaptive duration between 0.5 and 2 beats, with a minimum duration of 0.5 seconds.
  - A conservative 0.5-second clearance buffer is used before and after inside walls.
  - Mixed generates inside walls first and adds outside walls where sufficient spacing remains.
  - Inside walls are skipped during partial Audio generation.
  - Generated walls are kept within the selected range and song duration.
- **Wall Check:** invalid dimensions/duration, note conflicts, potential arc/chain conflicts,
  opposing full-height walls and clearance warnings.
- **Statistics:** dot counts and separate inside/outside wall counts.
- **Python checker:** matching wall-check rules and additional report fields.
- **NJS / offset:** set per difficulty so the JD lies in the BSMG range (Hard 23–30 m, Expert 21–27 m …).
- **Info text:** the note count (and NJS / JD / RT lines) of the open difficulty's `_information` is written after
  generation from the notes really placed. Only that difficulty is changed (in memory, written by ChroMapper when the
  map is saved); other difficulties and characteristics are never touched. (0.3.5 did not write `_information` at all.)
- **Map button** with the Improved generator: keeps the rhythm (and doubles), regenerates hands, directions and positions,
  continuing the flow of the notes before the section.
- **Check Map** button: crossovers, double share, parity, vision blocks, overlaps, horizontals, rhythm, NPS and JD against the
  BSMG ranges; appended to `Plugins\AutoMapper\check-log.txt`. Shown automatically after Audio / Map.
- `Tools/check-map.py`: the same check outside ChroMapper for one or more map folders.
- Settings version 5: persistent Wall Placement option, defaulting to Outside Grid.
  Existing settings are retained during migration from version 4.

- **Localization:** added 81 translation keys with 1,215 language entries across 15 supported variants (including English).
  - Improved generator settings and dropdown options.
  - Generator tooltips and explanatory text.
  - Static and dynamic mapping safety messages.
  - Audio and Map completion messages.
  - Note counts, doubles, target NPS, dots, arcs, chains and wall summaries.
  - Map Checker and Wall Checker output.
  - Extended statistics, GLS color group counts and checker headings.
  - Localized NJS, offset, JD and information update messages.
- **Localization architecture:** checker formatting accepts an optional translation callback; the underlying checks remain unchanged.
- **Technical logs:** check-log.txt remains in English regardless of the editor language.
- **Compatibility:** generated Info.dat information lines remain in English to preserve existing metadata recognition.
- Translation entry counts and dynamic format placeholders validated across all 15 variants.
- German editor tests completed; full runtime and linguistic verification of the remaining variants is pending.

- **Improved Map safety:** verifies note counts, exact rhythm and doubles before replacing a section.
- Preserves existing walls and difficulty metadata during partial Improved remapping.
- Rejects sections that cross existing arc or chain boundaries.
- **Attachment cleanup:** Original Audio and Map now account for existing arcs and chains.
- **Attachment checker:** validates arc endpoints, chain heads, forward timing, slice count and positive squish.
- Generated attachments are checked before Audio and Improved Map placement.
- Attachment warnings are included in localized editor statistics and English technical logs.
- The Python checker includes matching structural attachment checks.
- Existing basic lighting is protected when light generation returns no events.
- Four saved reference difficulties passed the implemented offline checks.
- Thirteen synthetic Python attachment tests passed.
- Basic lighting regression passed with 4,121 events and 53 boost events.
- Full GLS regression, additional partial Audio tests and broader playtesting remain pending.
- The checks are conservative heuristics, not a guarantee of playability or BSMG compliance.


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
