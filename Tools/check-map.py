#!/usr/bin/env python3
"""
AutoMapper map check (read-only).

Reports for every difficulty (or one file): notes, NPS (song / mapped span / peak), double share,
crossovers (sequential and doubles), parity errors, vision blocks, overlapping notes, horizontal swings,
rhythm mix, dots/arcs/chains/walls and the jump distance (JD) from Info.dat - each against the BSMG ranges.

Usage:
    python check-map.py "<map folder>"                     # all difficulties listed in Info.dat
    python check-map.py "<map folder>" ExpertStandard.dat  # one difficulty
    python check-map.py "<folder 1>" "<folder 2>"          # several maps one after another (e.g. Test 1 and Test 2)
    python check-map.py "<map folder>" --json              # machine readable

Rules (same as the in-editor "Check Map" button of AutoMapper):
- Crossover (sequential): every pair of a red and a blue note 0 < dt <= 0.5 beats apart where red is right of blue (x).
- Crossover (double): red and blue on the same beat with red.x >= blue.x, or swing end points that run into each other
  (end point = x + horizontal direction component; required: end(red) < end(blue)).
- Parity: per hand, forehand and backhand must alternate (dots continue the alternation).
  Left hand forehand = Down, Down-Left, Down-Right, Right; backhand = Up, Up-Left, Up-Right, Left. Right hand mirrored.
  A same-parity repeat after a pause of 2 s or more is reported separately as a "reset after pause" (not an error).
- Vision block: a note in the middle row of the two centre columns followed by another note on that half of the grid
  (or in the centre) within 0.5 s.
- Horizontal: share of Left/Right cut directions.
- NPS: notes / song length, notes / (first to last note), and the densest 2 s and 8 s windows.
- JD: Beat Saber formula from NJS, offset and BPM (Info.dat), compared with the BSMG range of the difficulty.
"""
import json
import math
import os
import struct
import sys

# BSMG Basic Mapping ranges
BSMG = {
    "Easy":       {"nps": (0.82, 2.29), "njs": (10, 12), "jd": (25, 30)},
    "Normal":     {"nps": (1.05, 3.41), "njs": (10, 12), "jd": (25, 30)},
    "Hard":       {"nps": (1.73, 5.22), "njs": (10, 15), "jd": (23, 30)},
    "Expert":     {"nps": (2.42, 7.81), "njs": (12, 18), "jd": (21, 27)},
    "ExpertPlus": {"nps": (3.21, 10.66), "njs": (15, 23), "jd": (19, 27)},
}

DX = {0: 0, 1: 0, 2: -1, 3: 1, 4: -1, 5: 1, 6: -1, 7: 1, 8: 0}
FOREHAND = {0: {1, 6, 7, 3}, 1: {1, 6, 7, 2}}  # per color
BACKHAND = {0: {0, 4, 5, 2}, 1: {0, 4, 5, 3}}
EPS = 0.02


def jump_distance(njs, offset, bpm):
    if njs <= 0 or bpm <= 0:
        return 0.0, 0.0
    beat = 60.0 / bpm
    hjd = 4.0
    while njs * beat * hjd > 17.999:
        hjd /= 2.0
    hjd = max(hjd + offset, 0.25)
    return njs * beat * hjd * 2.0, hjd


def ogg_length_seconds(path):
    """Length of an Ogg Vorbis file from the last granule position (no decoder needed)."""
    try:
        with open(path, "rb") as f:
            data = f.read()
        rate = 0
        i = data.find(b"\x01vorbis")
        if i >= 0:
            rate = struct.unpack("<I", data[i + 12:i + 16])[0]
        j = data.rfind(b"OggS")
        if j < 0 or rate <= 0:
            return 0.0
        granule = struct.unpack("<q", data[j + 6:j + 14])[0]
        return granule / rate
    except OSError:
        return 0.0


def load_bpm_changes(diff):
    ev = diff.get("bpmEvents") or []
    return sorted(((e.get("b", 0.0), e.get("m", 0.0)) for e in ev), key=lambda t: t[0])


def make_to_seconds(bpm, changes):
    if not changes:
        return lambda b: b * 60.0 / bpm
    segs = []
    t = 0.0
    last_b, last_bpm = 0.0, bpm
    for b, m in changes:
        if b <= last_b:
            last_bpm = m if b == last_b else last_bpm
            continue
        t += (b - last_b) * 60.0 / last_bpm
        segs.append((b, t, m))
        last_b, last_bpm = b, m
    if changes and changes[0][0] <= 0:
        bpm = changes[0][1]

    def conv(beat):
        base_b, base_t, cur = 0.0, 0.0, bpm
        for b, t0, m in segs:
            if beat < b:
                break
            base_b, base_t, cur = b, t0, m
        return base_t + (beat - base_b) * 60.0 / cur
    return conv


def analyse_walls(notes, bombs, arcs, chains, walls, to_sec):
    """Conservative wall checks, matching the in-editor WallCheck."""
    clearance = 0.5
    eps = 0.0001

    r = {
        "inside_walls": 0,
        "outside_walls": 0,
        "invalid_walls": 0,
        "note_wall_conflicts": 0,
        "arc_wall_warnings": 0,
        "chain_wall_warnings": 0,
        "blocking_wall_pairs": 0,
        "wall_clearance_warnings": 0,
    }

    def inside(w):
        return w.get("x", 0) < 4 and w.get("x", 0) + w.get("w", 0) > 0

    def valid(w):
        b = w.get("b", 0)
        d = w.get("d", 0)

        return (
            w.get("w", 0) > 0
            and w.get("h", 0) > 0
            and math.isfinite(b)
            and math.isfinite(d)
            and d > 0
            and math.isfinite(to_sec(b))
            and math.isfinite(to_sec(b + d))
            and to_sec(b + d) > to_sec(b)
        )

    def overlap(a0, a1, b0, b1):
        return a0 <= b1 + eps and b0 <= a1 + eps

    def contains(w, x, y):
        return (
            w.get("x", 0) <= x < w.get("x", 0) + w.get("w", 0)
            and w.get("y", 0) <= y < w.get("y", 0) + w.get("h", 0)
        )

    def touches_lane(w, x0, x1):
        return (
            min(x0, x1) < w.get("x", 0) + w.get("w", 0)
            and max(x0, x1) >= w.get("x", 0)
        )

    def touches_row(w, y0, y1):
        return (
            min(y0, y1) < w.get("y", 0) + w.get("h", 0)
            and max(y0, y1) >= w.get("y", 0)
        )

    def wall_times(w):
        b = w.get("b", 0)
        return to_sec(b), to_sec(b + w.get("d", 0))

    r["inside_walls"] = sum(1 for w in walls if inside(w))
    r["outside_walls"] = len(walls) - r["inside_walls"]
    r["invalid_walls"] = sum(1 for w in walls if not valid(w))

    inner = [w for w in walls if valid(w) and inside(w)]

    all_notes = list(notes) + [
        dict(n, d=8) for n in bombs
    ]

    for w in inner:
        start, end = wall_times(w)
        lower = start - clearance
        upper = end + clearance

        # Notes and bombs
        for n in all_notes:
            t = to_sec(n.get("b", 0))

            if t < lower - eps or t > upper + eps:
                continue

            x = n.get("x", 0)
            y = n.get("y", 0)

            if overlap(t, t, start, end) and contains(w, x, y):
                r["note_wall_conflicts"] += 1
                continue

            dx = DX.get(n.get("d", 8), 0)

            if touches_lane(w, x - dx, x + dx):
                r["wall_clearance_warnings"] += 1

        # Arc and chain endpoint approximations
        for objects, key in (
            (arcs, "arc_wall_warnings"),
            (chains, "chain_wall_warnings"),
        ):
            for a in objects:
                a0 = to_sec(a.get("b", 0))
                a1 = to_sec(a.get("tb", a.get("b", 0)))

                if not overlap(
                    min(a0, a1), max(a0, a1),
                    lower, upper
                ):
                    continue

                color = a.get("c", 0)

                same_side = (
                    (color == 0 and w.get("x", 0) < 2)
                    or (
                        color == 1
                        and w.get("x", 0) + w.get("w", 0) > 2
                    )
                )

                x = a.get("x", 0)
                y = a.get("y", 0)
                tx = a.get("tx", x)
                ty = a.get("ty", y)

                if same_side or (
                    touches_lane(w, x, tx)
                    and touches_row(w, y, ty)
                ):
                    r[key] += 1

    # Opposing full-height walls
    for i, a in enumerate(inner):
        if a.get("y", 0) > 0 or a.get("y", 0) + a.get("h", 0) < 3:
            continue

        a0, a1 = wall_times(a)

        a_left = a.get("x", 0) < 2
        a_right = a.get("x", 0) + a.get("w", 0) > 2

        if a_left and a_right:
            r["blocking_wall_pairs"] += 1

        for b in inner[i + 1:]:
            if b.get("y", 0) > 0 or b.get("y", 0) + b.get("h", 0) < 3:
                continue

            b0, b1 = wall_times(b)

            if not overlap(a0, a1, b0, b1):
                continue

            b_left = b.get("x", 0) < 2
            b_right = b.get("x", 0) + b.get("w", 0) > 2

            if (a_left and b_right) or (a_right and b_left):
                r["blocking_wall_pairs"] += 1

    return r


def analyse_attachments(notes, arcs, chains):
    """Structural attachment checks for standard V3 objects."""
    eps = 0.0001
    index = {}

    for n in notes:
        key = (n.get("c", 0), n.get("x", 0),
               n.get("y", 0), n.get("d", 0))
        index.setdefault(key, []).append(n.get("b", 0))

    def has_note(beat, x, y, color, direction):
        return any(
            abs(b - beat) < eps
            for b in index.get((color, x, y, direction), [])
        )

    invalid_arcs = 0
    invalid_chains = 0

    for a in arcs:
        if (
            not a.get("tb", 0) > a.get("b", 0)
            or not has_note(
                a.get("b", 0), a.get("x", 0),
                a.get("y", 0), a.get("c", 0),
                a.get("d", 0))
            or not has_note(
                a.get("tb", 0), a.get("tx", 0),
                a.get("ty", 0), a.get("c", 0),
                a.get("tc", 0))
        ):
            invalid_arcs += 1

    for c in chains:
        if (
            not c.get("tb", 0) > c.get("b", 0)
            or c.get("sc", 0) < 2
            or not c.get("s", 0) > 0
            or not has_note(
                c.get("b", 0), c.get("x", 0),
                c.get("y", 0), c.get("c", 0),
                c.get("d", 0))
        ):
            invalid_chains += 1

    return {
        "invalid_arcs": invalid_arcs,
        "invalid_chains": invalid_chains,
    }



def analyse(diff, bpm, njs, offset, song_len, difficulty):
    notes = sorted(diff.get("colorNotes", []), key=lambda n: (n.get("b", 0), n.get("c", 0)))
    arcs = diff.get("sliders", [])
    chains = diff.get("burstSliders", [])
    walls = diff.get("obstacles", [])
    bombs = diff.get("bombNotes", [])
    to_sec = make_to_seconds(bpm, load_bpm_changes(diff))
    r = {"difficulty": difficulty, "notes": len(notes), "bombs": len(bombs), "arcs": len(arcs),
         "chains": len(chains), "walls": len(walls)}
    r.update(analyse_walls(notes, bombs, arcs, chains, walls, to_sec))
    r.update(analyse_attachments(notes, arcs, chains))

    if not notes:
        return r
    for n in notes:
        n.setdefault("x", 0); n.setdefault("y", 0); n.setdefault("c", 0); n.setdefault("d", 0); n.setdefault("b", 0.0)

    # ---- groups (same beat)
    groups = []
    for n in notes:
        if groups and abs(n["b"] - groups[-1][0]["b"]) <= EPS:
            groups[-1].append(n)
        else:
            groups.append([n])
    in_double = 0
    double_events = 0
    double_cross = 0
    for g in groups:
        reds = [n for n in g if n["c"] == 0]
        blues = [n for n in g if n["c"] == 1]
        if reds and blues:
            double_events += 1
            in_double += len(g)
            for a in reds:
                for b in blues:
                    if a["x"] >= b["x"] or (a["x"] + DX.get(a["d"], 0)) >= (b["x"] + DX.get(b["d"], 0)):
                        double_cross += 1
    r["double_events"] = double_events
    r["double_share_pct"] = round(100.0 * in_double / len(notes), 1)
    r["crossovers_double"] = double_cross

    # ---- sequential crossovers: every red/blue pair 0 < dt <= 0.5 beats with red right of blue
    seq_cross = 0
    reds = [n for n in notes if n["c"] == 0]
    blues = [n for n in notes if n["c"] == 1]
    j0 = 0
    for a in reds:
        while j0 < len(blues) and blues[j0]["b"] < a["b"] - 0.5 - 1e-6:
            j0 += 1
        j = j0
        while j < len(blues) and blues[j]["b"] <= a["b"] + 0.5 + 1e-6:
            b = blues[j]
            if abs(b["b"] - a["b"]) > EPS and a["x"] > b["x"]:
                seq_cross += 1
            j += 1
    r["crossovers_sequential"] = seq_cross

    # ---- parity
    errors, resets = 0, 0
    examples = []
    for c in (0, 1):
        hand = [n for n in notes if n["c"] == c]
        state = None  # 'F' or 'B' of last swing
        prev_t = None
        for n in hand:
            d = n["d"]
            cur = "F" if d in FOREHAND[c] else ("B" if d in BACKHAND[c] else None)
            t = to_sec(n["b"])
            if cur is None:  # dot: continues alternation
                cur = "B" if state == "F" else "F"
            elif state is not None and cur == state:
                if prev_t is not None and t - prev_t >= 2.0:
                    resets += 1
                else:
                    errors += 1
                    if len(examples) < 5:
                        examples.append(round(n["b"], 3))
            state = cur
            prev_t = t
    r["parity_errors"] = errors
    r["parity_resets_after_pause"] = resets
    r["parity_error_beats"] = examples

    # ---- overlaps
    seen = set()
    overlaps = 0
    for n in notes:
        key = (round(n["b"] / EPS), n["x"], n["y"])
        if key in seen:
            overlaps += 1
        seen.add(key)
    r["overlapping_notes"] = overlaps

    # ---- vision blocks
    vb = 0
    times = [to_sec(n["b"]) for n in notes]
    for i, n in enumerate(notes):
        if n["y"] == 1 and n["x"] in (1, 2):
            side = 0 if n["x"] == 1 else 1
            for j in range(i + 1, len(notes)):
                dt = times[j] - times[i]
                if dt <= EPS * 60.0 / bpm:
                    continue
                if dt > 0.5:
                    break
                m = notes[j]
                if (side == 0 and m["x"] <= 1) or (side == 1 and m["x"] >= 2):
                    vb += 1
                    break
    r["vision_blocks"] = vb

    # ---- directions
    horiz = sum(1 for n in notes if n["d"] in (2, 3))
    dots = sum(1 for n in notes if n["d"] == 8)
    r["horizontal_pct"] = round(100.0 * horiz / len(notes), 1)
    r["dots"] = dots

    # ---- rhythm (gaps between events)
    gaps = [groups[i + 1][0]["b"] - groups[i][0]["b"] for i in range(len(groups) - 1)]
    def share(lo, hi):
        return round(100.0 * sum(1 for g in gaps if lo <= g < hi) / max(1, len(gaps)), 1)
    r["rhythm_pct"] = {"<=1/8": share(0, 0.2), "1/4": share(0.2, 0.3), "1/3": share(0.3, 0.4),
                       "1/2": share(0.4, 0.6), "3/4": share(0.6, 0.9), "1": share(0.9, 1.1),
                       ">1": share(1.1, 1e9)}

    # ---- NPS
    first, lastt = times[0], times[-1]
    span = max(1e-6, lastt - first)
    r["nps_song"] = round(len(notes) / song_len, 2) if song_len > 0 else None
    r["nps_mapped"] = round(len(notes) / span, 2)
    peak = 0.0
    j = 0
    for i in range(len(times)):
        while times[i] - times[j] > 2.0:
            j += 1
        peak = max(peak, (i - j + 1) / 2.0)
    r["nps_peak_2s"] = round(peak, 2)
    peak8 = 0.0
    j = 0
    for i in range(len(times)):
        while times[i] - times[j] > 8.0:
            j += 1
        peak8 = max(peak8, (i - j + 1) / 8.0)
    r["nps_peak_8s"] = round(peak8, 2)

    # ---- JD
    jd, hjd = jump_distance(njs, offset, bpm)
    r["njs"] = njs
    r["offset"] = offset
    r["hjd_beats"] = round(hjd, 3)
    r["jd"] = round(jd, 2)
    rng = BSMG.get(difficulty)
    if rng:
        r["bsmg"] = rng
    return r


def verdicts(r):
    out = []
    rng = r.get("bsmg")
    def flag(ok):
        return "OK  " if ok else "WARN"
    out.append(f"{flag(r.get('crossovers_sequential', 0) == 0)} crossovers (sequential, <=0.5 beat): {r.get('crossovers_sequential', 0)}")
    out.append(f"{flag(r.get('crossovers_double', 0) == 0)} crossovers / converging swings in doubles: {r.get('crossovers_double', 0)}")
    out.append(f"{flag(r.get('double_share_pct', 0) <= 30)} notes in doubles: {r.get('double_share_pct', 0)} % ({r.get('double_events', 0)} doubles)")
    out.append(f"{flag(r.get('parity_errors', 0) == 0)} parity errors: {r.get('parity_errors', 0)}"
               + (f" (first at beats {r['parity_error_beats']})" if r.get('parity_error_beats') else "")
               + f", resets after a pause >= 2 s: {r.get('parity_resets_after_pause', 0)}")
    out.append(f"{flag(r.get('vision_blocks', 0) == 0)} vision blocks: {r.get('vision_blocks', 0)}")
    out.append(f"{flag(r.get('overlapping_notes', 0) == 0)} overlapping notes: {r.get('overlapping_notes', 0)}")
    out.append(f"{flag(r.get('horizontal_pct', 0) <= 12)} horizontal swings: {r.get('horizontal_pct', 0)} %")
    if rng:
        lo, hi = rng["nps"]
        nps = r.get("nps_song") or r.get("nps_mapped")
        out.append(f"{flag(lo <= nps <= hi)} NPS: song {r.get('nps_song')}, mapped {r.get('nps_mapped')}, peak 2 s {r.get('nps_peak_2s')}, peak 8 s {r.get('nps_peak_8s')}  (BSMG {lo}-{hi})")
        lo, hi = rng["jd"]
        out.append(f"{flag(lo <= r.get('jd', 0) <= hi)} JD: {r.get('jd')} m  (NJS {r.get('njs')}, offset {r.get('offset')}, HJD {r.get('hjd_beats')} beats; BSMG {lo}-{hi} m)")
        lo, hi = rng["njs"]
        out.append(f"{flag(lo <= r.get('njs', 0) <= hi)} NJS: {r.get('njs')}  (BSMG {lo}-{hi})")
    out.append(f"INFO rhythm (gap between hits): {r.get('rhythm_pct')}")
    out.append(f"INFO notes {r['notes']}, dots {r.get('dots', 0)}, arcs {r['arcs']}, chains {r['chains']}, walls {r['walls']}, bombs {r['bombs']}")
    out.append(
        f"INFO walls - Inside Grid: {r.get('inside_walls', 0)}"
        f" | Outside Grid: {r.get('outside_walls', 0)}"
    )

    wall_checks = (
        ("invalid_arcs", "Arc attachment warnings"),
        ("invalid_chains", "Chain attachment warnings"),
        ("invalid_walls", "Invalid walls"),
        ("note_wall_conflicts", "Note / wall conflicts"),
        ("arc_wall_warnings", "Arc / wall warnings"),
        ("chain_wall_warnings", "Chain / wall warnings"),
        ("blocking_wall_pairs", "Blocking wall pairs"),
        ("wall_clearance_warnings", "Wall clearance warnings"),
    )

    for key, label in wall_checks:
        count = r.get(key, 0)
        out.append(f"{flag(count == 0)} {label}: {count}")

    return out


def check_folder(folder, only):
    with open(os.path.join(folder, "Info.dat"), encoding="utf-8-sig") as f:
        info = json.load(f)
    bpm = float(info.get("_beatsPerMinute", 120))
    song_len = ogg_length_seconds(os.path.join(folder, info.get("_songFilename", "")))
    results = []
    for s in info.get("_difficultyBeatmapSets", []):
        for d in s.get("_difficultyBeatmaps", []):
            fn = d.get("_beatmapFilename")
            if only and fn not in only:
                continue
            p = os.path.join(folder, fn)
            if not os.path.exists(p):
                continue
            with open(p, encoding="utf-8-sig") as f:
                diff = json.load(f)
            r = analyse(diff, bpm, float(d.get("_noteJumpMovementSpeed", 0)), float(d.get("_noteJumpStartBeatOffset", 0)),
                        song_len, d.get("_difficulty", ""))
            r["characteristic"] = s.get("_beatmapCharacteristicName")
            r["file"] = fn
            info_lines = (d.get("_customData") or {}).get("_information")
            if info_lines:
                r["info_text"] = info_lines
            results.append(r)
    return info, bpm, song_len, results


def main(argv):
    args = argv[1:]
    if not args:
        print(__doc__)
        return 2
    want_json = "--json" in args
    folders = [a for a in args if a != "--json" and not a.lower().endswith(".dat")]
    only = [a for a in args if a.lower().endswith(".dat")]
    everything = []
    for folder in folders:
        info, bpm, song_len, results = check_folder(folder, only)
        everything.append({"folder": folder, "song": info.get("_songName"), "results": results})
        if want_json:
            continue
        print(f"{info.get('_songName')}  |  BPM {bpm:g}  |  song length {song_len:.1f} s  |  {folder}")
        for r in results:
            print(f"\n== {r['characteristic']} / {r['difficulty']} ({r['file']})")
            for line in verdicts(r):
                print("   " + line)
            if r.get("info_text"):
                print(f"   INFO Info.dat _information: {r['info_text']}")
        print()
    if want_json:
        print(json.dumps(everything, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
