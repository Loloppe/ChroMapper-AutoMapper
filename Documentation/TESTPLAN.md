# AutoMapper – Testplan v0.2.0 (gesammelter Funktionstest, nur ChroMapper Dev)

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
