# AutoMapper – Testplan v0.4.0-beta (ChroMapper Dev only)

Testmap: Kopie einer Map in `CustomWIPLevels\Test 1` (Generierung überschreibt Notes – Undo wird nicht unterstützt; Testmap verwenden).

## A – Fenster
| # | Test | Erwartet |
|---|---|---|
| A1 | Map öffnen, Tab, AutoMapper-Icon klicken | Fenster öffnet; oben das Original-Menü (Algorithm / Light / Audio / Map) |
| A2 | Titelleiste ziehen, an alle Ränder | Fenster folgt, bleibt sichtbar, nichts wird im Grid platziert |
| A3 | Mausrad über dem Fenster | Inhalt scrollt, Songzeit bewegt sich nicht |
| A4 | X, wieder öffnen; ChroMapper neu starten | Position und alle Werte bleiben erhalten |
| A5 | Reset Window / Reset Settings | Standardposition / Original-Standardwerte |
| A6 | Tooltips (Maus auf Beschriftungen und Buttons) | erscheinen |

## B – Original-Funktionen
| # | Test | Erwartet |
|---|---|---|
| B1 | Audio Analysis = Original, Snap = Off, **Audio** | Map wie mit dem Original-Plugin generiert (Noten auf Onsets, nicht auf Raster) |
| B2 | Generierung bestätigen | Native Undo/Redo nicht unterstützt; Map-Kopie verwenden |
| B3 | Audio Range Min 32, Max 64, **Audio** | Nur Beats 32–64 ersetzt |
| B4 | **Map** ohne Auswahl, dann mit Auswahl eines ganzen Abschnitts | Noten neu gemappt, neue Noten ausgewählt; Walls ausserhalb des Abschnitts bleiben |
| B5 | Optionen Bottom Row Only, Up and Down Only, Timing Only, Fused Only, Randomize Line, Wrist Limiter | Wirkung wie beschrieben |
| B6 | **Light** (Use Chroma an/aus, Boost an/aus) | Lightshow aus den Noten, Bestätigung vor dem Ersetzen |

## C – Verbesserungen
| # | Test | Erwartet |
|---|---|---|
| C1 | Audio Analysis = Enhanced, Snap 1/4, **Audio** | Fortschrittsbalken, ChroMapper bleibt bedienbar, Noten auf 1/4-Raster, Kicks/Snares gut getroffen |
| C2 | Vergleich Enhanced vs. Original im Spiel/Preview | Enhanced trifft die Musik besser (subjektiv bewerten) |
| C3 | Map mit BPM-Change (falls vorhanden) | Noten nach dem BPM-Change liegen musikalisch richtig |
| C4 | Statistik nach jedem Lauf | NPS und Anzahl aktualisiert |

Rückmeldung bitte mit Nummer + Beobachtung; bei Fehlern die Zeilen mit `[AutoMapper]` aus dem ChroMapper-Log (`Player.log`).

## D – TAB regression (0.3.4-beta)

Open AutoMapper; press TAB twice; verify visibility and input, drag/resize, close/reopen, then leave and reopen a map. Check that no duplicate window remains.

## E – Improved generator (0.4.0-beta)

Test maps: `CustomWIPLevels\Test 1` (Un jour au mauvais endroit, 132 BPM, Expert) and `Test 2` (The Best, 103 BPM, Hard).
Settings: Audio Analysis = Enhanced, Snap 1/4, Generator = Improved, Difficulty = From open difficulty, Target NPS 0.

| # | Test | Expected |
|---|---|---|
| E1 | **Audio** on Test 1 and Test 2, then **Check Map** | Crossovers 0, crossing doubles 0, parity errors 0, vision blocks 0, overlaps 0 |
| E2 | Same check | Notes in doubles ~15–25 %; NPS inside the BSMG range; JD inside the BSMG range |
| E3 | Rhythm line of the check | Mix of 1/4, 1/2 and 1; no long pure 1/2 streams |
| E4 | Target NPS 5 on Test 2 (Hard) | NPS ~5 (as far as the song has onsets) |
| E5 | Dots / Arcs / Chains / Walls off one by one | The element disappears, the rest stays |
| E6 | Save (Ctrl+S), open Info.dat | NJS / offset of this difficulty changed, note count in `_information` = notes in the map; other difficulties unchanged |
| E7 | **Map** button on a selected section | Same rhythm, no crossovers, flow continues from the notes before |
| E8 | `python Tools\check-map.py "<Test 1>" "<Test 2>"` | Same numbers as the in-editor check |
| E9 | Generator = Original | Original note generation available; obsolete attachments removed safely |

Offline reference (engine run outside ChroMapper on the same audio, default settings): see `TEST-0.4.0.md`.

## F - Wall placement and wall checker (0.4.0-beta)

Test map: Test 2 - The Best, Standard / Hard.

Settings: Improved, Enhanced, Snap 1/4, Target NPS 0,
Double Amount 1, Max Horizontal 6%, full Audio range.
Dots, Arcs, Chains and Walls enabled unless specified.

| # | Test | Expected |
|---|---|---|
| F1 | Outside Grid, Audio, Check Map | Outside walls only; previous decorative behaviour retained |
| F2 | Inside Grid, Audio, Check Map | Inside walls only where valid positions exist |
| F3 | Mixed, Audio, Check Map | Both wall types on the reference map |
| F4 | Disable Walls and regenerate | No generated walls |
| F5 | Disable Dots and regenerate | Zero dot notes; total note count retained on reference map |
| F6 | Restart ChroMapper | Wall Placement and generator settings persist |
| F7 | Add a wall overlapping an existing note | Note / wall conflict reported |
| F8 | Add a wall near a note's swing | Clearance warning reported |
| F9 | Remove the intentionally invalid test wall | Previous clean checker result restored |
| F10 | Save and run Tools/check-map.py | Matching counts and wall-check results |
| F11 | Play the generated Mixed map in Beat Saber | Acceptable gameplay and wall transitions |
| F12 | Python synthetic wall-check tests | All nine test cases pass |
| F13 | Partial Audio range with Inside Grid | No new inside walls generated |
| F14 | Partial Audio range with Mixed | No new inside walls; outside walls may be generated |
| F15 | Test all modes on additional difficulties and BPM-change maps | Correct placement and timing |
| F16 | Manually test arc, chain, invalid-wall and opposing-wall warnings | Expected warnings reported in the editor |

Never save intentionally invalid test objects into the clean reference map.
Use map copies because native undo/redo is not supported.

Inside-wall clearance checks are conservative heuristics,
not a complete gameplay simulation.

## G - Localization (0.4.0-beta)

Supported language variants: English, German, French, Spanish,
Dutch, Danish, Swedish, Finnish, Estonian, Russian, Japanese,
Korean, Chinese, Pirate English and OwO English.

Use an existing clean test map for read-only checks.
Use a separate map copy for Audio or Map generation tests.

| # | Test | Expected |
|---|---|---|
| G1 | Validate new localization entries | 81 new keys, 15 non-empty entries per key |
| G2 | Validate dynamic format placeholders | All required placeholders and numeric formats preserved |
| G3 | Open AutoMapper in German | Improved generator controls and settings localized |
| G4 | Open Wall Placement dropdown | All three wall placement options localized |
| G5 | Hover over generator controls | Localized tooltips displayed |
| G6 | Select notes at an arc boundary and press Map | Operation rejected; localized safety message |
| G7 | Remap a valid selected section | Localized Map completion message |
| G8 | Run Audio on a disposable test map | Localized Audio summary and completion message |
| G9 | Run Check Map | Localized Map Checker output |
| G10 | Inspect Wall Check | Localized wall counts and warning labels |
| G11 | Inspect extended statistics | Localized dot counts, wall placement, headings and GLS labels |
| G12 | Inspect the newest check-log.txt report | English output regardless of editor language |
| G13 | Switch editor language and reopen AutoMapper | Correct language; settings retained |
| G14 | Test all supported language variants | No missing labels, broken formatting, clipping or missing glyphs |
| G15 | Review translation quality | Accurate terminology and meaning in every language |

Technical validation does not replace runtime testing or linguistic review.
Keep technical logs and generated Info.dat information lines in English.

## H - Attachment safety and regression

| Test | Expected |
|---|---|
| H1 | Original Audio replaces notes and removes obsolete attachments |
| H2 | Improved Audio generates valid attached arcs and chains |
| H3 | Improved Map preserves note counts and rhythm |
| H4 | Basic lighting generation retains mapping objects |
| H5 | Inside wall generation retains existing lighting |
| H6 | Switching generators removes obsolete attachments |
| H7 | Invalid arc endpoint produces an attachment warning |
| H8 | Synthetic invalid chain cases produce warnings |
| H9 | Map rejects selections crossing attachment boundaries |
| H10 | Partial Audio boundary handling preserves external objects |
| H11 | GLS lighting and boost regression |
| H12 | Empty output does not remove existing objects |

Use disposable test maps.
Do not rely on native Undo/Redo.

See TEST-0.4.0.md for completed tests and remaining limitations.
