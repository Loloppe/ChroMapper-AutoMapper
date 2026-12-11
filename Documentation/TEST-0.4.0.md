# AutoMapper 0.4.0-beta – Offline reference

The Improved engine (`Methods/FlowEngine.cs`) and the Enhanced onset detection were run outside ChroMapper on the
audio of the two test maps (same code as in the plugin, default settings, Snap 1/4, no BPM changes) and checked with
`Tools/check-map.py`. In ChroMapper the numbers can differ slightly (timing offset, audio range, the exact samples
ChroMapper decodes). Use **Check Map** in the editor for the real result.

## Before: maps generated with 0.3.5-beta

```
Test 1 - Un jour au mauvais endroit  |  BPM 132  |  song length 291.7 s

== Standard / Expert (ExpertStandard.dat)
   WARN crossovers (sequential, <=0.5 beat): 63
   WARN crossovers / converging swings in doubles: 142
   WARN notes in doubles: 61.5 % (332 doubles)
   OK   parity errors: 0, resets after a pause >= 2 s: 0
   OK   vision blocks: 0
   OK   overlapping notes: 0
   WARN horizontal swings: 30.4 %
   OK   NPS: song 3.7, mapped 3.79, peak 2 s 9.0, peak 8 s 7.0  (BSMG 2.42-7.81)
   WARN JD: 19.09 m  (NJS 14.0, offset -0.5, HJD 1.5 beats; BSMG 21-27 m)
   OK   NJS: 14.0  (BSMG 12-18)
   INFO rhythm (gap between hits): {'<=1/8': 0.0, '1/4': 2.1, '1/3': 0.0, '1/2': 43.6, '3/4': 5.5, '1': 40.0, '>1': 8.7}
   INFO notes 1080, dots 0, arcs 0, chains 0, walls 0, bombs 0
   INFO Info.dat _information: ['132 BPM | Faded Memories color scheme', 'Melancholic French pop-rock with a muted gold and violet atmosphere.', '1533 notes | NJS 14 | JD 19.09 m']

Test 2 - The Best  |  BPM 103  |  song length 251.7 s

== Standard / Hard (HardStandard.dat)
   WARN crossovers (sequential, <=0.5 beat): 180
   WARN crossovers / converging swings in doubles: 221
   WARN notes in doubles: 75.1 % (471 doubles)
   OK   parity errors: 0, resets after a pause >= 2 s: 0
   OK   vision blocks: 0
   OK   overlapping notes: 0
   WARN horizontal swings: 25.5 %
   OK   NPS: song 4.99, mapped 5.23, peak 2 s 7.0, peak 8 s 6.25  (BSMG 1.73-5.22)
   WARN JD: 20.97 m  (NJS 12.0, offset -0.5, HJD 1.5 beats; BSMG 23-30 m)
   OK   NJS: 12.0  (BSMG 10-15)
   INFO rhythm (gap between hits): {'<=1/8': 0.0, '1/4': 4.7, '1/3': 0.0, '1/2': 85.7, '3/4': 4.1, '1': 5.2, '>1': 0.3}
   INFO notes 1255, dots 0, arcs 0, chains 0, walls 0, bombs 0
   INFO Info.dat _information: ['NJS: 12', 'JD: 20.97 m', 'RT: 874 ms']
```

## After: 0.4.0-beta engine, automatic density

```
onsets 3338, candidates 2326: 1271 notes, 20% in doubles, 4.44 NPS (target 4.52), 53 dots, 63 arcs, 50 chains, 25 walls
Test 1 - Un jour au mauvais endroit  |  BPM 132  |  song length 291.7 s

== Standard / Expert (ExpertStandard.dat)
   OK   crossovers (sequential, <=0.5 beat): 0
   OK   crossovers / converging swings in doubles: 0
   OK   notes in doubles: 20.5 % (130 doubles)
   OK   parity errors: 0, resets after a pause >= 2 s: 0
   OK   vision blocks: 0
   OK   overlapping notes: 0
   OK   horizontal swings: 1.0 %
   OK   NPS: song 4.36, mapped 4.44, peak 2 s 7.0, peak 8 s 6.12  (BSMG 2.42-7.81)
   OK   JD: 23.4 m  (NJS 15.0, offset -0.284, HJD 1.716 beats; BSMG 21-27 m)
   OK   NJS: 15.0  (BSMG 12-18)
   INFO rhythm (gap between hits): {'<=1/8': 0.0, '1/4': 20.4, '1/3': 0.0, '1/2': 61.3, '3/4': 5.2, '1': 10.2, '>1': 2.9}
   INFO notes 1271, dots 53, arcs 63, chains 50, walls 25, bombs 0

onsets 1940, candidates 1428: 716 notes, 17% in doubles, 2.92 NPS (target 2.92), 24 dots, 25 arcs, 13 chains, 6 walls
Test 2 - The Best  |  BPM 103  |  song length 251.7 s

== Standard / Hard (HardStandard.dat)
   OK   crossovers (sequential, <=0.5 beat): 0
   OK   crossovers / converging swings in doubles: 0
   OK   notes in doubles: 16.8 % (60 doubles)
   OK   parity errors: 0, resets after a pause >= 2 s: 0
   OK   vision blocks: 0
   OK   overlapping notes: 0
   OK   horizontal swings: 1.5 %
   OK   NPS: song 2.85, mapped 2.92, peak 2 s 5.0, peak 8 s 4.12  (BSMG 1.73-5.22)
   OK   JD: 25.79 m  (NJS 12.0, offset -0.155, HJD 1.845 beats; BSMG 23-30 m)
   OK   NJS: 12.0  (BSMG 10-15)
   INFO rhythm (gap between hits): {'<=1/8': 0.0, '1/4': 10.2, '1/3': 0.0, '1/2': 55.4, '3/4': 6.6, '1': 25.8, '>1': 2.0}
   INFO notes 716, dots 24, arcs 25, chains 13, walls 6, bombs 0
```

## Test 2 with Target NPS = 5 (Hard)

```
onsets 1940, candidates 1428: 1225 notes, 17% in doubles, 5.00 NPS (target 5.00), 8 dots, 0 arcs, 8 chains, 10 walls
Test 2 - The Best  |  BPM 103  |  song length 251.7 s

== Standard / Hard (HardStandard.dat)
   OK   crossovers (sequential, <=0.5 beat): 0
   OK   crossovers / converging swings in doubles: 0
   OK   notes in doubles: 17.0 % (104 doubles)
   OK   parity errors: 0, resets after a pause >= 2 s: 0
   OK   vision blocks: 0
   OK   overlapping notes: 0
   OK   horizontal swings: 0.1 %
   OK   NPS: song 4.87, mapped 5.0, peak 2 s 6.5, peak 8 s 5.75  (BSMG 1.73-5.22)
   OK   JD: 25.79 m  (NJS 13.0, offset -0.297, HJD 1.703 beats; BSMG 23-30 m)
   OK   NJS: 13.0  (BSMG 10-15)
   INFO rhythm (gap between hits): {'<=1/8': 0.0, '1/4': 55.5, '1/3': 0.0, '1/2': 40.9, '3/4': 1.8, '1': 1.6, '>1': 0.2}
   INFO notes 1225, dots 8, arcs 0, chains 8, walls 10, bombs 0
```

---

## In-editor wall system tests - 2026-12-11

### Environment

- AutoMapper: 0.4.0-beta
- ChroMapper: v0.14.1000 Dev
- Platform: Windows
- Target framework: .NET Standard 2.1
- Settings version: 5
- Build errors: 0
- Build warnings: 2 existing CS0618 Unity API warnings
- DLL size: 340992 bytes
- SHA256: 592277B357A2A2C85357141D7FA6E36484DF24E7E16D5F9FC8D73EB98378CD7D
- Beat Saber playtest: 1.40.8

### Reference map

- Song: The Best
- Artist: Tina Turner
- Difficulty: Standard / Hard
- BPM: 103
- Song length: 251.7 seconds
- Generator: Improved
- Audio analysis: Enhanced
- Snap: 1/4
- Target NPS: Auto
- Double Amount: 1
- Max Horizontal: 6%
- Full Audio range

### Wall generator development

The initial wall generator produced no inside walls on the reference map.
Mixed therefore fell back to outside walls only.

Wall Generator V2 separates inside and outside generation.
Inside walls search quarter-beat positions with adaptive durations,
while retaining the 0.5-second clearance heuristic.

### Final wall mode results

| Metric | Outside Grid | Inside Grid | Mixed |
|---|---:|---:|---:|
| Notes | 724 | 724 | 724 |
| Dots | 22 | 22 | 22 |
| Arcs | 25 | 25 | 25 |
| Chains | 16 | 16 | 16 |
| Inside walls | 0 | 27 | 19 |
| Outside walls | 11 | 0 | 11 |
| Total walls | 11 | 27 | 30 |
| Wall-check warnings | 0 | 0 | 0 |
| Result | PASS | PASS | PASS |

### Additional tests

| Test | Result |
|---|---|
| Outside Grid | PASS |
| Inside Grid | PASS |
| Mixed | PASS |
| Walls disabled | PASS (initial generator test) |
| Dots disabled | PASS - 0 dots, 724 notes |
| Arcs disabled | PASS |
| Chains disabled | PASS |
| Settings persistence | PASS - user confirmed |
| Direct note/wall conflict | PASS - 2 conflicts detected |
| Wall clearance | PASS - warning detected |
| Remove invalid test wall | PASS - all warnings returned to zero |
| External Python checker comparison | PASS - Test 2 Hard |
| Practical playtest | PASS - user reported acceptable gameplay |
| Python synthetic wall checks | PASS - 9/9 |

### Saved Mixed map - Python checker result

| Metric | Result |
|---|---:|
| Notes | 724 |
| Dots | 22 |
| Arcs | 25 |
| Chains | 16 |
| Walls | 30 |
| Inside walls | 19 |
| Outside walls | 11 |
| Bombs | 0 |
| Notes in doubles | 18.5% |
| Double events | 67 |
| Horizontal swings | 1.0% |
| NPS (song) | 2.88 |
| NPS (mapped) | 2.96 |
| Peak NPS (2 s) | 5.0 |
| Peak NPS (8 s) | 4.12 |
| NJS | 12 |
| Offset | -0.155 |
| JD | 25.79 m |
| Reaction time | 1075 ms |
| Crossovers | 0 |
| Crossing doubles | 0 |
| Parity errors | 0 |
| Vision blocks | 0 |
| Overlapping notes | 0 |
| Invalid walls | 0 |
| Note/wall conflicts | 0 |
| Arc/wall warnings | 0 |
| Chain/wall warnings | 0 |
| Blocking wall pairs | 0 |
| Wall clearance warnings | 0 |

Saved Info.dat information:

- NJS: 12
- JD: 25.79 m
- RT: 1075 ms
- 724 notes | NJS 12 | JD 25.79 m

### Python synthetic tests

All nine tests passed:

1. Outside wall
2. Safe inside wall
3. Note/wall conflict
4. Wall clearance warning
5. Arc/wall warning
6. Chain/wall warning
7. Blocking wall pair
8. Invalid wall
9. Mixed wall placement

### Remaining verification

- E3: maximum consecutive half-beat stream length.
- E6: confirm other difficulty metadata remains unchanged.
- E7: Improved Map button and section boundary flow.
- E8: external checker comparison for Test 1 Expert.
- E9: Original generator regression.
- F13-F14: partial Audio range behaviour.
- F15: additional difficulties and BPM-change wall tests.
- F16: remaining positive wall warning tests in the editor.
- Current-version regression tests for existing UI and lighting features.

The results above apply to the tested configuration.
Zero checker warnings do not establish universal playability,
full BSMG compliance or support for custom animated map geometry.

---

## Localization development and tests - 2026-12-11

### Environment

- AutoMapper: 0.4.0-beta development build
- ChroMapper: v0.14.1000 Dev
- Platform: Windows
- Target framework: .NET Standard 2.1
- Build errors: 0
- Build warnings: 2 existing CS0618 Unity API warnings
- DLL size: 449536 bytes
- Build timestamp: 2026-12-11 13:00:53
- SHA256: 84418F482244748FD94C4949EB5A649288FE59979F4619CF6CCA0B43B986F841

### Localization additions

| Area | New keys | Language entries |
|---|---:|---:|
| Generator settings | 17 | 255 |
| Tooltips and explanatory text | 14 | 210 |
| Static safety messages | 9 | 135 |
| Dynamic status messages | 9 | 135 |
| Audio summary | 2 | 30 |
| Map Checker | 16 | 240 |
| Wall Checker | 7 | 105 |
| Extended statistics | 5 | 75 |
| Total | 79 | 1185 |

Language entry counts include the English source entries.

### Test results

| Test | Result |
|---|---|
| G1 - New localization entries | PASS - all 79 new keys populated across 15 variants |
| G2 - Dynamic placeholders | PASS |
| G3 - German generator controls | PASS - editor test |
| G4 - German Wall Placement dropdown | PASS - editor test |
| G5 - German tooltips | PASS - Arc tooltip tested; other tooltips not individually verified |
| G6 - German arc boundary safety message | PASS - user confirmed |
| G7 - German Map completion message | PASS - user confirmed |
| G8 - German Audio completion message | PASS - user confirmed |
| G9 - German Map Checker | PASS - user confirmed |
| G10 - German Wall Checker | PASS - user confirmed |
| G11 - German extended statistics | PASS - user confirmed |
| G12 - English technical check log | PASS - current-build log verified |
| G13 - Runtime language switching and settings retention | NOT VERIFIED |
| G14 - All language variants | PARTIAL - German runtime tests only |
| G15 - Independent linguistic review | NOT VERIFIED |

The user chose not to individually test all remaining language variants.
Structural validation is complete; runtime and linguistic coverage is limited.

### English log verification

- Checker build timestamp: 2026-12-11 12:53:49
- New log report timestamp: 2026-12-11 12:56:51
- Report remained in English while the editor displayed German.
- No map or wall warnings were reported in that check.

### Test map preservation

An additional Expert generation produced a saved map containing
911 notes, 79 dots, 45 arcs, no chains and 32 walls.

The editor report showed 34 walls and 0.5% horizontal swings,
while the saved map showed 32 walls and 0.8% horizontal swings.
The reason for these differences has not yet been established.

The saved version had 82.7% half-beat gaps and 3.78 mapped NPS.
The generation settings and cause of the density difference require
further investigation.

The 911-note map and its metadata were preserved in:

Backups/Localization-TestMap-20261211-125940

The previous E7 reference map was restored from:

Backups/E7-ConflictTests-BeforeSave

All three restored or retained files were verified by SHA256.
The Hard difficulty remained byte-identical.

### Restored Expert reference

| Metric | Result |
|---|---:|
| Notes | 1230 |
| Dots | 8 |
| Arcs | 29 |
| Chains | 12 |
| Walls | 28 |
| Inside walls | 7 |
| Outside walls | 21 |
| Double events | 133 |
| Notes in doubles | 21.6% |
| NPS (song) | 4.89 |
| NPS (mapped) | 5.02 |
| NJS | 15 |
| Offset | -0.661 |
| JD | 23.40 m |
| Map and wall checker warnings | 0 |

The restored Expert map was verified using Tools/check-map.py.
The existing E7 test data is preserved for further regression testing.

### Remaining verification

- Full runtime language switching and settings-retention tests.
- Individual runtime tests and linguistic review for remaining locales.
- Investigate the additional 911-note generation and editor/file differences.
- Complete the remaining mapping, rhythm, wall and regression tests.

Localization changes do not establish mapping quality or universal playability.

---

## Rhythm and audio analysis comparison - 2026-12-11

### Environment

- AutoMapper: 0.4.0-beta development build
- ChroMapper: v0.14.1000 Dev
- DLL size: 449536 bytes
- Generator: Improved
- Test map: Test 2 - Rhythm Test
- Song: The Best
- Difficulty: Standard / Expert
- BPM: 103
- Snap: 1/4
- Double Amount: 1
- Max Horizontal: 6%
- Wall Placement: Mixed
- Full Audio range
- Dots, Arcs, Chains and Walls enabled

### E3 - Audio analysis comparison

| Metric | Original / Target 5 | Enhanced / Target 5 | Original / Auto | Enhanced / Auto |
|---|---:|---:|---:|---:|
| Notes | 911 | 1230 | 671 | 1049 |
| NPS (song) | 3.62 | 4.89 | 2.67 | 4.17 |
| NPS (mapped) | 3.78 | 5.02 | 2.79 | 4.29 |
| Notes in doubles | 22.0% | 21.6% | 22.1% | 20.4% |
| Double events | 100 | 133 | 74 | 107 |
| Horizontal swings | 0.8% | 0.0% | 2.2% | 0.7% |
| Dots | 79 | 8 | 28 | 18 |
| Arcs | 45 | 29 | 33 | 52 |
| Chains | 0 | 16 | 4 | 16 |
| Walls | 32 | 28 | 32 | 27 |
| Inside walls | 15 | 7 | 18 | 12 |
| Outside walls | 17 | 21 | 14 | 15 |
| JD | 23.40 m | 23.40 m | 23.40 m | 23.40 m |
| Map and wall warnings | 0 | 0 | 0 | 0 |

Original Audio Analysis with a manual target of 5 NPS
reproduced the earlier 911-note result.

Enhanced Audio Analysis reached 5.02 mapped NPS
with the same requested target.

Enhanced Audio Analysis generated 35.0% more notes
at Target NPS 5 and 56.3% more notes in Auto mode.

These results support retaining Enhanced as the default
audio analysis mode.

The Original generator remains separately available.
An accidental Original generator run was excluded
from the audio analysis comparison.

### Rhythm distribution

Rounded editor percentages:

| Configuration | Quarter beat | Half beat | Full beat |
|---|---:|---:|---:|
| Original / Target 5 | 8% | 83% | 2% |
| Enhanced / Target 5 | 53% | 42% | 2% |
| Original / Auto | 5% | 56% | 29% |
| Enhanced / Auto | 36% | 54% | 5% |

### Consecutive half-beat sequences

Simultaneous notes count as one hit time.
Half-beat tolerance: 0.02 beats.
Duration is calculated using the constant song BPM.

| Reference | Max gaps | Approx. duration | Runs >= 8 | Runs >= 16 | Runs >= 32 |
|---|---:|---:|---:|---:|---:|
| Test 1 Expert | 20 | 4.55 s | 28 | 2 | 0 |
| Test 2 Hard | 13 | 3.79 s | 6 | 0 | 0 |
| Test 2 Expert E7 reference | 15 | 4.37 s | 6 | 0 | 0 |
| Original / Target 5 backup | 53 | 15.44 s | 34 | 12 | 5 |
| Original / Auto | Not measured | - | - | - | - |
| Enhanced / Auto | 24 | 6.99 s | 13 | 1 | 0 |

The 1230-note E7 reference preserves the earlier
Enhanced Target 5 rhythm. The newly generated
Enhanced Target 5 map was not separately measured
before the subsequent comparison runs.

The analysis thresholds are diagnostic values,
not official BSMG requirements.

No hard half-beat sequence limit was added.
Musically appropriate repeated rhythms should remain possible.

E3 status: PARTIAL.
Rhythm distribution and reference sequence lengths measured.
Original Auto sequence length and musical playtesting remain open.

### E8 - External Python checker

All four saved beatmap files were checked using
Tools/check-map.py.

| Metric | Test 1 Expert | Test 2 Hard | Test 2 Expert | Rhythm Test Expert |
|---|---:|---:|---:|---:|
| Notes | 1269 | 724 | 1230 | 1049 |
| Dots | 56 | 22 | 8 | 18 |
| Arcs | 63 | 25 | 29 | 52 |
| Chains | 50 | 16 | 12 | 16 |
| Walls | 26 | 30 | 28 | 27 |
| Inside walls | 0 | 19 | 7 | 12 |
| Outside walls | 26 | 11 | 21 | 15 |
| Notes in doubles | 20.2% | 18.5% | 21.6% | 20.4% |
| Horizontal swings | 1.2% | 1.0% | 0.2% | 0.7% |
| NPS (mapped) | 4.44 | 2.96 | 5.02 | 4.29 |
| NJS | 15 | 12 | 15 | 15 |
| JD | 23.40 m | 25.79 m | 23.40 m | 23.40 m |
| Checker warnings | 0 | 0 | 0 | 0 |
| File unchanged | PASS | PASS | PASS | PASS |

All tested crossover, double-crossing, parity,
vision, overlap and wall warning counters were zero.

### Verified beatmap SHA256 hashes

Test 1 Expert:
1175DFAE15C838206B85818F461B7A6B28B3BFD94CD6814B3B28EC4DDC0C1265

Test 2 Hard:
037FDEA9DD5F2373847CB0C045386F3F2887ACA1592F947B7006DDE96AD0A619

Test 2 Expert:
92AD399E7C288A171165342B64CCF7621EF867BB29EBEB7FF1FEBDBDD777F753

Test 2 Rhythm Test Expert:
7A2B55C29399E44DFE4603E2F74333C555F055DDDC31FABDEBD5F7CA187C02B1

All four files retained identical hashes before and
after the offline check.

E8 status: PASS for the tested reference maps.

These results do not guarantee universal playability
or complete BSMG compliance.

### Reference map preservation

The changed Expert reference was backed up in:

Backups/E7-ReferenceChanged-20261211-131216

The clean E7 reference was restored and verified
before the rhythm comparison tests.

All new generation tests were performed on the separate
Test 2 - Rhythm Test map.

No mapping engine changes were made during this comparison.

---

## Attachment safety and regression tests - 2026-12-11

The Original Audio and Map actions now account for existing
arcs and chains when replacing notes.

Existing attachments crossing a selected range boundary
cause the action to be rejected before placement.

### Completed editor regression tests

| Test | Result |
|---|---|
| Original Audio | PASS - 1154 notes, no remaining arcs or walls |
| Improved Audio / Target 5 | PASS - 1230 notes, 5.02 mapped NPS |
| Improved full Map | PASS - 1230 notes, 133 doubles retained |
| Basic lighting | PASS - 4121 events, 53 boost events |
| Inside wall placement | PASS - 8 inside, 0 outside |
| Original attachment cleanup | PASS - 29 arcs and 16 chains removed |
| Final Improved Auto generation | PASS - 1049 notes, 4.29 mapped NPS |

The attachment cleanup test used the Original generator
with Enhanced Audio Analysis.

Lighting counts remained unchanged during note regeneration.

The earlier full remapping test preserved exact note timings.
The latest regression run confirmed counts and rhythm statistics.

### Additional safety implementation

- Shared attachment validation for standard V3 objects.
- Generated attachments checked before Audio or Improved Map placement.
- Arc head and tail note matching.
- Chain head matching, forward timing, slice count and positive squish.
- Integrated attachment warnings in the editor and English log.
- Matching structural checks in the Python checker.
- Protection against removing existing basic lights on empty generation.
- Two additional localization keys across 15 language variants.

### Limitations

The checks are conservative and do not simulate gameplay.
Arc endpoint warnings may also flag intentionally unbound arcs.
Custom modded geometry is not fully supported.

Partial generation boundary tests, exact current-build
attachment checks, GLS regression and musical playtesting
remain subject to further verification.

No claim of exact compatibility with upstream 1.1.14
output is made without a direct upstream comparison.

---

## Release candidate verification - 2026-12-11

### Tested development build

- Version: 0.4.0-beta
- Platform: Windows
- ChroMapper: v0.14.1000 Dev
- Target framework: .NET Standard 2.1
- DLL size: 455168 bytes
- Build errors: 0
- Build warnings: 2 existing CS0618 Unity warnings
- SHA256: BB08C99B17E0B22010CB3592C656C77974FC7158139F1A4A0230673B60AF784A

### Automated verification

- 13/13 synthetic Python attachment tests passed.
- Four saved reference difficulties passed all implemented checks.
- 4272 color notes across the four reference difficulties.
- Arc attachment warnings: 0 on all four maps.
- Chain attachment warnings: 0 on all four maps.
- Reference files remained unchanged during automated verification.

### Latest editor verification

| Test | Result |
|---|---|
| Original Audio | PASS |
| Original cleanup of 29 arcs and 16 chains | PASS |
| Improved Audio | PASS |
| Improved full Map | PASS |
| Basic lighting | PASS |
| Inside wall placement | PASS |
| Mixed wall placement | PASS |
| Valid arc and chain checks | PASS |
| Intentionally broken arc endpoint | PASS - one warning |
| Selection crossing arc boundary | PASS - user confirmed |
| Manually detached chain head | Not performed |
| Synthetic invalid chain cases | PASS - Python |

Latest saved Rhythm Test reference:

- Notes: 1049
- Dots: 18
- Arcs: 52
- Chains: 16
- Walls: 23 (8 inside, 15 outside)
- Mapped NPS: 4.29
- Horizontal swings: 1.1%
- Map, attachment and wall warnings: 0

Lighting retained during editor regression:
4121 basic events and 53 boost events.

### Release limitations

- Native Undo/Redo is unsupported and not planned.
- Full GLS regression on this build remains pending.
- Additional partial Audio boundary tests remain pending.
- Manual invalid-chain testing was not performed because
  the editor moves the connected chain objects together.
- Exact timings were verified in earlier full and partial
  remapping tests, not every subsequent regression run.
- E3 remains partial: musical playtesting and the
  Original Auto maximum half-beat sequence remain open.
- E9 confirms Original Audio functionality and attachment cleanup,
  not exact equivalence with upstream 1.1.14.
- Original Map attachment cleanup needs separate runtime verification.
- Empty-generation guards have not all been exercised in the editor.
- Complete A-D regression testing on the latest build remains open.
- Complete runtime and linguistic verification of all
  15 language variants remains pending.
- Two existing Unity API deprecation warnings remain.
- Full source provenance review remains pending.
- Stable ChroMapper compatibility is not claimed.

This is a beta release candidate, not a fully validated stable build.
