using System;
using System.Collections.Generic;
using System.Linq;
using AutoMapper.Audio;
using AutoMapper.Items;
using AutoMapper.Methods;
using Beatmap.Base;
using Beatmap.Enums;
using Beatmap.Info;
using UnityEngine;

namespace AutoMapper.Core
{
    /// <summary>
    /// The three buttons of the original plugin (Audio, Map, Light), ported 1:1 from Loloppe's AutoMapper 1.1.14
    /// (Automapper.cs) with these AutoMapper improvements:
    /// - Audio is read from ChroMapper's loaded AudioClip (works for any song file name/format).
    /// - Audio: optional Enhanced onset detection, snapping to the beat grid, BPM changes respected (JsonTime).
    /// - Map: only walls inside the regenerated range are removed (the original removed every wall of the map).
    /// Each method returns a short status text for the window.
    /// </summary>
    internal static class MappingActions
    {
        private const int BombType = 3;

        // ------------------------------------------------------------------ Audio

        /// <summary>Data of one Audio run. Begin (main thread) -> Analyse (worker thread) -> Finish (main thread).</summary>
        internal sealed class AudioJob
        {
            internal float[] Samples;
            internal int SampleRate;
            internal float Bpm;
            internal int Mode;
            internal float Sensitivity;
            internal float MinVolumeDb, MinOnsetStrength, TimingOffsetMs;
            internal float IndistinguishableRange;
            internal int Generator;
            internal List<(double beat, float onset)> Onsets;
            internal List<(float kick, float snare, float hat)> Bands;
        }

        /// <summary>Main thread: validates the state and reads the audio samples from ChroMapper.</summary>
        internal static AudioJob BeginAudio()
        {
            var song = BeatSaberSongContainer.Instance;
            var settings = SettingsStore.Current;
            settings.ApplyToOptions();
            var audio = SongAudio.GetMono();
            return new AudioJob
            {
                Samples = audio.Samples,
                SampleRate = audio.SampleRate,
                Bpm = song.Info.BeatsPerMinute,
                Mode = settings.AudioMode,
                MinVolumeDb = settings.MinVolumeDb, MinOnsetStrength = settings.MinOnsetStrength, TimingOffsetMs = settings.TimingOffsetMs,
                Sensitivity = Options.Mapper.OnsetSensitivity,
                IndistinguishableRange = Options.Mapper.IndistinguishableRange,
                Generator = settings.Generator
            };
        }

        /// <summary>Worker thread: onset detection only (no Unity or ChroMapper calls).</summary>
        internal static void AnalyseAudio(AudioJob job, Action<float> progress)
        {
            if (job.Mode == 0)
            {
                job.Onsets = global::AutoMapper.Methods.Onset.GetMapOnsets(job.Samples, job.SampleRate, job.Bpm);
            }
            else
            {
                var sensitivity = job.Sensitivity;
                var range = job.IndistinguishableRange;
                var minStrength = job.MinOnsetStrength;
                if (job.Generator == 1)
                {
                    // Improved generator: collect a wide pool of audible onsets; the generator picks the musically
                    // important ones for the target density (more candidates = more rhythm choices, not more notes).
                    sensitivity *= 0.62f;
                    range = Math.Max(range, 0.01f);
                    minStrength *= 0.25f;
                }

                var detected = EnhancedOnsetDetector.Detect(job.Samples, job.SampleRate, sensitivity,
                    range, progress, job.MinVolumeDb, minStrength);
                job.Onsets = detected.Onsets.Select(o => (Math.Max(0, o.seconds + job.TimingOffsetMs / 1000.0) * job.Bpm / 60.0, o.strength)).ToList();
                job.Bands = detected.Bands.ToList();
            }
        }

        /// <summary>Main thread: snap, original timing selection + note generator, range replacement.</summary>
        internal static string FinishAudio(AudioJob job)
        {
            var map = BeatSaberSongContainer.Instance.Map;
            var settings = SettingsStore.Current;
            settings.ApplyToOptions();
            var onsets = job.Onsets ?? new List<(double beat, float onset)>();
            if (onsets.Count == 0) return "No onsets found in the audio.";
            if (settings.Generator == 1) return FinishAudioImproved(job, map, settings);

            // Snap to the beat grid (in JsonTime, so BPM changes are respected), merging onsets on the same grid line.
            onsets = Snap(onsets, settings.SnapDivision, map);

            // Original timing selection + original note generator (song-BPM beats).
            var generated = global::AutoMapper.Methods.Onset.GetMapFromOnsets(onsets, job.Bpm);
            if (generated.Count == 0) return "No notes were generated.";

            // Song-BPM beats -> JsonTime (identical when the map has no BPM changes).
            foreach (var note in generated) note.JsonTime = ToJsonTime(map, note.JsonTime);

            // Original range handling: replace notes (incl. bombs) and walls inside the Audio Range.
            float min = Options.Mapper.MinRange, max = Options.Mapper.MaxRange;
            var removed = new List<BaseObject>();
            removed.AddRange(Obstacles().MapObjects.Where(o => o.JsonTime >= min && o.JsonTime <= max));
            removed.AddRange(Notes().MapObjects.Where(n => n.JsonTime >= min && n.JsonTime <= max));
            var placed = generated.Where(n => n.JsonTime >= min && n.JsonTime <= max).Cast<BaseObject>().ToList();

            if (placed.Count == 0)
                return "No notes were generated.";

            var attachmentError = CollectReplacedAttachments(
                removed, min, max);

            if (attachmentError != null)
                return attachmentError;

            var validationError = ValidateGeneratedAttachments(
                placed, removed);

            if (validationError != null)
                return validationError;

            Commit(placed, removed, "AutoMapper: Audio");
            return Loc.F("Audio: {0} notes generated ({1}, snap {2}), {3} objects replaced.", placed.Count, Loc.T(AutoMapperSettings.AudioModes[job.Mode]), Loc.T(AutoMapperSettings.SnapLabels[settings.SnapIndex]), removed.Count);
        }

        // ------------------------------------------------------------------ Map (Converter)

        internal static string Map()
        {
            var settings = SettingsStore.Current;
            settings.ApplyToOptions();
            var noteCollection = Notes();

            if (!noteCollection.MapObjects.Any()) return "Map: the difficulty has no notes.";

            List<BaseNote> notes = noteCollection.MapObjects.Where(n => n.Type != BombType).OrderBy(o => o.JsonTime).ToList();
            if (notes.Count == 0) return "Map: the difficulty has no color notes.";
            List<BaseNote> select = null;

            var selection = SelectionController.SelectedObjects;
            if (selection.Count > 0)
            {
                if (selection.All(x => x is BaseNote))
                {
                    select = selection.Cast<BaseNote>().Where(n => n.Type != BombType).OrderBy(o => o.JsonTime).ToList();
                    if (select.Count == 0) return "Map: the selection contains no color notes.";
                    if (notes.Exists(o => o.JsonTime >= select.First().JsonTime && o.JsonTime <= select.Last().JsonTime && !select.Contains(o)))
                    {
                        // This is not a whole selection
                        return "Map: not a whole section. Select all notes in the range (including both notes of doubles).";
                    }
                }
                else
                {
                    return "Map: the selection must contain notes only.";
                }
            }
            else
            {
                select = new List<BaseNote>(notes);
            }

            // Add the first note if the second note is selected
            if (notes.Count > 1 && select.Contains(notes[1]) && !select.Contains(notes.First()))
            {
                select.Add(notes.First());
                select = select.OrderBy(o => o.JsonTime).ToList();
            }

            if (settings.Generator == 1) return MapImproved(notes, select, settings);

            List<BaseNote> redNotes = select.Where(w => w.Type == 0).ToList();
            List<BaseNote> blueNotes = select.Where(w => w.Type == 1).ToList();
            List<List<BaseNote>> patterns;

            List<BaseNote> toDelete = new List<BaseNote>(select);
            select = new List<BaseNote>();

            if (redNotes.Any())
            {
                if (redNotes.Count > 1)
                {
                    (patterns, redNotes) = Helper.FindPattern(redNotes);
                    // We keep the first note of each pattern
                    foreach (List<BaseNote> pattern in patterns) redNotes.Add(pattern[0]);
                }

                select.AddRange(redNotes);
            }

            if (blueNotes.Any())
            {
                if (blueNotes.Count > 1)
                {
                    (patterns, blueNotes) = Helper.FindPattern(blueNotes);
                    foreach (List<BaseNote> pattern in patterns) blueNotes.Add(pattern[0]);
                }

                select.AddRange(blueNotes);
            }

            if (!select.Any()) return "Map: nothing to convert.";

            select = select.OrderBy(o => o.JsonTime).ToList();
            List<float> timings = select.Select(n => n.JsonTime).ToList();

            BaseNote lastBlue = null;
            BaseNote lastRed = null;

            // Original logic: take the flow of the notes before the selection into account.
            if (notes.Count > 1 && !select.Contains(notes.First()) && !select.Contains(notes[1]))
            {
                var first = select.First();
                if (first.Type == 0)
                {
                    lastRed = notes.FindLast(o => o.JsonTime < first.JsonTime && o.Type == first.Type);
                    lastBlue = notes.FindLast(o => o.JsonTime < first.JsonTime && o.Type != first.Type);
                }
                else
                {
                    lastBlue = notes.FindLast(o => o.JsonTime < first.JsonTime && o.Type == first.Type);
                    lastRed = notes.FindLast(o => o.JsonTime < first.JsonTime && o.Type != first.Type);
                }
            }
            else if (notes.Count > 1 && !select.Contains(notes.First()) && select.First().JsonTime != notes[0].JsonTime)
            {
                int index = notes.FindIndex(o => o == select.First());
                if (index > 0)
                {
                    if (notes[index - 1].Type == 0)
                    {
                        lastRed = notes[index - 1];
                        lastBlue = new BaseNote { Type = 1 };
                    }
                    else
                    {
                        lastBlue = notes[index - 1];
                        lastRed = new BaseNote { Type = 0 };
                    }
                }
            }

            // Get new notes
            List<BaseNote> generated = NoteGenerator.AutoMapper(timings, BeatSaberSongContainer.Instance.Info.BeatsPerMinute,
                select.First().Type, lastRed, lastBlue);

            var removed = new List<BaseObject>(toDelete);
            var from = toDelete.Min(n => n.JsonTime);
            var to = toDelete.Max(n => n.JsonTime);
            var obstacles = Obstacles().MapObjects;
            removed.AddRange(settings.KeepWallsOutsideRange
                ? obstacles.Where(o => o.JsonTime <= to && o.JsonTime + o.Duration >= from)
                : obstacles); // original behaviour: every wall of the map

            if (generated.Count == 0)
                return "No notes were generated.";

            var attachmentError = CollectReplacedAttachments(
                removed, from, to,
                toDelete.Count == notes.Count);

            if (attachmentError != null)
                return attachmentError;

            Commit(generated.Cast<BaseObject>().ToList(), removed, "AutoMapper: Map");

            // Original: the new notes are selected afterwards.
            SelectionController.DeselectAll();
            foreach (var n in generated) SelectionController.Select(n, true, false, false);
            SelectionController.NotifySelectionChanged();

            return Loc.F("Map: {0} notes generated from {1} notes.", generated.Count, toDelete.Count);
        }

        // ------------------------------------------------------------------ Improved generator (0.4)

        /// <summary>Difficulty 0..4 for the generator: the setting, or the open difficulty (Expert if unknown).</summary>
        internal static int GeneratorDifficulty(AutoMapperSettings settings)
        {
            if (settings.TargetDifficulty > 0) return settings.TargetDifficulty - 1;
            var index = JumpDistance.DifficultyIndex(BeatSaberSongContainer.Instance.MapDifficultyInfo?.Difficulty);
            return index >= 0 ? index : 3;
        }

        private static FlowEngine.Config EngineConfig(AutoMapperSettings settings, BaseDifficulty map, int difficulty)
        {
            var v3 = map != null && map.MajorVersion >= 3;
            return new FlowEngine.Config
            {
                Difficulty = difficulty,
                TargetNps = settings.TargetNps,
                DoubleAmount = settings.DoubleAmount,
                HorizontalPercent = settings.HorizontalPercent,
                Dots = settings.UseDots,
                Arcs = settings.UseArcs && v3,      // arcs and chains need the V3 (or newer) format
                Chains = settings.UseChains && v3,
                Walls = settings.UseWalls && v3,
                WallPlacement = settings.WallPlacement
            };
        }

        private static string FinishAudioImproved(AudioJob job, BaseDifficulty map, AutoMapperSettings settings)
        {
            var division = settings.SnapDivision;
            Func<double, double> snap = beat =>
            {
                if (division <= 0) return beat;
                var json = ToJsonTime(map, (float)beat);
                return ToSongBpmTime(map, (float)(Math.Round(json * division) / division));
            };

            var input = new List<FlowEngine.OnsetIn>(job.Onsets.Count);
            for (var i = 0; i < job.Onsets.Count; i++)
            {
                var o = new FlowEngine.OnsetIn { Seconds = job.Onsets[i].beat * 60.0 / job.Bpm, Strength = job.Onsets[i].onset };
                if (job.Bands != null && i < job.Bands.Count) { o.Kick = job.Bands[i].kick; o.Snare = job.Bands[i].snare; o.Hat = job.Bands[i].hat; }
                input.Add(o);
            }

            var difficulty = GeneratorDifficulty(settings);
            var cfg = EngineConfig(settings, map, difficulty);
            float min = Options.Mapper.MinRange, max = Options.Mapper.MaxRange;
            // The range is given in JsonTime (editor beats); the engine works in song-BPM beats.
            var result = FlowEngine.Generate(job.Samples, job.SampleRate, input, job.Bpm, snap,
                ToSongBpmTime(map, min), ToSongBpmTime(map, Math.Min(max, 1e6f)), cfg);
            if (result.Notes.Count == 0) return Loc.T("No notes were generated.") + (string.IsNullOrEmpty(result.Summary) ? "" : " " + Loc.T(result.Summary));

            var placed = ToMapObjects(result, map);
            var removed = new List<BaseObject>();
            removed.AddRange(Obstacles().MapObjects.Where(o => o.JsonTime >= min && o.JsonTime <= max));
            removed.AddRange(Notes().MapObjects.Where(n => n.JsonTime >= min && n.JsonTime <= max));
            var attachmentError = CollectReplacedAttachments(removed, min, max);
            if (attachmentError != null) return attachmentError;
            placed = placed.Where(o =>
                o.JsonTime >= min && o.JsonTime <= max &&
                (!(o is BaseArc arc) || arc.TailJsonTime <= max) &&
                (!(o is BaseChain chain) || chain.TailJsonTime <= max))
                .ToList();

            if (!placed.OfType<BaseNote>().Any())
                return "No notes were generated.";

            var validationError = ValidateGeneratedAttachments(
                placed, removed);

            if (validationError != null)
                return validationError;

            Commit(placed, removed, "AutoMapper: Audio");
            var info = AfterGenerate(settings, difficulty, result);
            return Loc.F("Audio ({0}): {1}. {2} objects replaced.", FlowEngine.DifficultyNames[difficulty], LocalizedSummary(result, job.Bpm), removed.Count) + info;
        }

        private static string MapImproved(List<BaseNote> allNotes, List<BaseNote> select, AutoMapperSettings settings)
        {
            var map = BeatSaberSongContainer.Instance.Map;
            var bpm = BeatSaberSongContainer.Instance.Info.BeatsPerMinute;
            var difficulty = GeneratorDifficulty(settings);

            // Timings of the section: one per beat; a beat with both colours is a double.
            var originalGroups = select
                .GroupBy(n => n.JsonTime)
                .OrderBy(g => g.Key)
                .ToList();

            if (originalGroups.Any(g =>
                g.Count() > 2 ||
                g.GroupBy(n => n.Type).Any(c => c.Count() > 1)))
            {
                return "Map: unsupported stacked notes. No objects changed.";
            }

            var timings = select.GroupBy(n => n.JsonTime)
                .Select(g => new FlowEngine.Timing
                {
                    Beat = ToSongBpmTime(map, g.First().JsonTime),
                    Double = g.Any(n => n.Type == 0) && g.Any(n => n.Type == 1),
                    Strength = 1f
                })
                .OrderBy(t => t.Beat).ToList();
            if (timings.Count == 0) return "Map: nothing to convert.";

            // Continue the flow of the notes before the section.
            var first = select.Min(n => n.JsonTime);
            FlowEngine.HandStart Start(int color)
            {
                var before = allNotes.LastOrDefault(n => n.Type == color && n.JsonTime < first - 0.001f);
                return before == null ? null : new FlowEngine.HandStart
                {
                    Beat = ToSongBpmTime(map, before.JsonTime), X = before.PosX, Y = before.PosY, Dir = before.CutDirection
                };
            }

            var cfg = EngineConfig(settings, map, difficulty);
            var partial = select.Count != allNotes.Count;
            var sectionStart = select.Min(n => n.JsonTime);
            var sectionEnd = select.Max(n => n.JsonTime);

            var existingArcs = Arcs()?.MapObjects.ToList()
                ?? new List<BaseArc>();

            var existingChains = Chains()?.MapObjects.ToList()
                ?? new List<BaseChain>();

            bool Inside(double beat)
            {
                return beat >= sectionStart &&
                       beat <= sectionEnd;
            }

            bool CrossesBoundary(double head, double tail)
            {
                return head <= sectionEnd &&
                       tail >= sectionStart &&
                       !(Inside(head) && Inside(tail));
            }

            if (partial)
            {
                if (allNotes.Any(n =>
                    Inside(n.JsonTime) && !select.Contains(n)))
                {
                    return "Map: select all notes in the section, including doubles. No objects changed.";
                }

                if (existingArcs.Any(a =>
                    CrossesBoundary(a.JsonTime, a.TailJsonTime)))
                {
                    return "Map: an arc crosses the selection boundary. Expand the selection. No objects changed.";
                }

                if (existingChains.Any(c =>
                    CrossesBoundary(c.JsonTime, c.TailJsonTime)))
                {
                    return "Map: a chain crosses the selection boundary. Expand the selection. No objects changed.";
                }

                // Walls are preserved during partial remapping.
                cfg.Walls = false;
            }

            var job = BeginAudio();
            AnalyseAudio(job, null);

            if (job.Onsets == null || job.Onsets.Count == 0)
                return "Map: no audio onsets found. No objects changed.";

            var input = new List<FlowEngine.OnsetIn>(job.Onsets.Count);

            for (var i = 0; i < job.Onsets.Count; i++)
            {
                var onset = job.Onsets[i];

                var candidate = new FlowEngine.OnsetIn
                {
                    Seconds = onset.beat * 60.0 / bpm,
                    Strength = onset.onset
                };

                if (job.Bands != null && i < job.Bands.Count)
                {
                    candidate.Kick = job.Bands[i].kick;
                    candidate.Snare = job.Bands[i].snare;
                    candidate.Hat = job.Bands[i].hat;
                }

                input.Add(candidate);
            }

            Func<double, double> snap = beat =>
            {
                if (settings.SnapDivision <= 0)
                    return beat;

                var json = ToJsonTime(map, (float)beat);

                return ToSongBpmTime(map,
                    (float)(Math.Round(
                        json * settings.SnapDivision) /
                        settings.SnapDivision));
            };

            var result = FlowEngine.Remap(
                timings, bpm, cfg, Start(0), Start(1),
                job.Samples, job.SampleRate, input, snap, !partial);

            if (result.Notes.Count != select.Count)
            {
                return Loc.F("Map: rhythm preservation failed ({0}/{1} notes). No objects changed.", result.Notes.Count, select.Count);
            }

            if (partial)
            {
                var endBeat = ToSongBpmTime(map, sectionEnd);

                result.Chains.RemoveAll(c =>
                    c.TailBeat > endBeat);
            }

            var placed = ToMapObjects(result, map);

            var generatedGroups = placed.OfType<BaseNote>()
                .GroupBy(n => n.JsonTime)
                .OrderBy(g => g.Key)
                .ToList();

            if (generatedGroups.Count != originalGroups.Count)
            {
                return "Map: timing count changed. No objects changed.";
            }

            for (var i = 0; i < originalGroups.Count; i++)
            {
                var oldGroup = originalGroups[i];
                var newGroup = generatedGroups[i];

                if (Math.Abs(oldGroup.Key - newGroup.Key) > 0.0001f ||
                    oldGroup.Count() != newGroup.Count())
                {
                    return Loc.F("Map: rhythm or double changed at beat {0:0.####}. No objects changed.", oldGroup.Key);
                }

                // Restore the exact original editor beat.
                foreach (var note in newGroup)
                    note.JsonTime = oldGroup.Key;
            }

            var removed = new List<BaseObject>(select);

            if (!partial)
            {
                removed.AddRange(Obstacles().MapObjects);
                removed.AddRange(existingArcs);
                removed.AddRange(existingChains);
            }
            else
            {
                removed.AddRange(existingArcs.Where(a =>
                    Inside(a.JsonTime) && Inside(a.TailJsonTime)));

                removed.AddRange(existingChains.Where(c =>
                    Inside(c.JsonTime) && Inside(c.TailJsonTime)));

                // Build the proposed full difficulty without
                // modifying any live map objects.
                var proposedNotes = allNotes
                    .Where(n => !select.Contains(n))
                    .Concat(placed.OfType<BaseNote>())
                    .OrderBy(n => n.JsonTime)
                    .ToList();

                var proposedArcs = existingArcs
                    .Where(a => !removed.Contains(a))
                    .Concat(placed.OfType<BaseArc>())
                    .ToList();

                var proposedChains = existingChains
                    .Where(c => !removed.Contains(c))
                    .Concat(placed.OfType<BaseChain>())
                    .ToList();

                var walls = Obstacles().MapObjects.ToList();

                var song = BeatSaberSongContainer.Instance;
                var diff = song.MapDifficultyInfo;

                MapCheck.Report CheckNotes(List<BaseNote> source)
                {
                    var inputNotes = source.Select(n =>
                    {
                        var beat = ToSongBpmTime(map, n.JsonTime);

                        return new MapCheck.N
                        {
                            Beat = beat,
                            Seconds = beat * 60.0 / bpm,
                            X = n.PosX,
                            Y = n.PosY,
                            Color = n.Type,
                            Dir = n.CutDirection
                        };
                    }).ToList();

                    return MapCheck.Run(
                        inputNotes,
                        song.LoadedSongLength,
                        diff?.NoteJumpSpeed ?? 0f,
                        diff?.NoteStartBeatOffset ?? 0f,
                        bpm,
                        difficulty);
                }

                var check = CheckNotes(proposedNotes);

                if (check.SeqCross > 0 ||
                    check.DoubleCross > 0 ||
                    check.ParityErrors > 0 ||
                    check.VisionBlocks > 0 ||
                    check.Overlaps > 0)
                {
                    return Loc.F("Map: section validation failed. Crossovers {0}, crossing doubles {1}, parity {2}, vision blocks {3}, overlaps {4}. No objects changed.", check.SeqCross, check.DoubleCross, check.ParityErrors, check.VisionBlocks, check.Overlaps);
                }

                // Conservative wall protection using explicit
                // JSON-to-song-beat conversion for proposed objects.
                var padding = 0.5 * bpm / 60.0;

                foreach (var w in walls)
                {
                    if (w.PosX >= 4 || w.PosX + w.Width <= 0)
                        continue;

                    var from = ToSongBpmTime(map, w.JsonTime)
                               - padding;

                    var to = ToSongBpmTime(
                        map, w.JsonTime + w.Duration) + padding;

                    foreach (var n in placed.OfType<BaseNote>())
                    {
                        var beat = ToSongBpmTime(map, n.JsonTime);

                        if (beat < from || beat > to)
                            continue;

                        var dx = n.CutDirection == 2 ||
                                 n.CutDirection == 3 ||
                                 (n.CutDirection >= 4 &&
                                  n.CutDirection <= 7)
                                 ? 1 : 0;

                        if (n.PosX - dx < w.PosX + w.Width &&
                            n.PosX + dx >= w.PosX)
                        {
                            return "Map: selected section conflicts with an existing wall. No objects changed.";
                        }
                    }

                    foreach (var a in placed.OfType<BaseArc>())
                    {
                        var head = ToSongBpmTime(map, a.JsonTime);
                        var tail = ToSongBpmTime(map, a.TailJsonTime);

                        if (tail < from || head > to)
                            continue;

                        var sameSide =
                            (a.Color == 0 && w.PosX < 2) ||
                            (a.Color == 1 && w.PosX + w.Width > 2);

                        var touchesLane =
                            Math.Min(a.PosX, a.TailPosX)
                                < w.PosX + w.Width &&
                            Math.Max(a.PosX, a.TailPosX)
                                >= w.PosX;

                        if (sameSide || touchesLane)
                            return "Map: generated arc conflicts with an existing wall. No objects changed.";
                    }

                    foreach (var c in placed.OfType<BaseChain>())
                    {
                        var head = ToSongBpmTime(map, c.JsonTime);
                        var tail = ToSongBpmTime(map, c.TailJsonTime);

                        if (tail < from || head > to)
                            continue;

                        var sameSide =
                            (c.Color == 0 && w.PosX < 2) ||
                            (c.Color == 1 && w.PosX + w.Width > 2);

                        var touchesLane =
                            Math.Min(c.PosX, c.TailPosX)
                                < w.PosX + w.Width &&
                            Math.Max(c.PosX, c.TailPosX)
                                >= w.PosX;

                        if (sameSide || touchesLane)
                            return "Map: generated chain conflicts with an existing wall. No objects changed.";
                    }
                }

                // Verify exact note attachments before Commit.
                bool HasNote(
                    double beat, int x, int y,
                    int color, int direction)
                {
                    return proposedNotes.Any(n =>
                        Math.Abs(n.JsonTime - beat) < 0.0001 &&
                        n.PosX == x &&
                        n.PosY == y &&
                        n.Type == color &&
                        n.CutDirection == direction);
                }

                foreach (var a in proposedArcs)
                {
                    if (a.TailJsonTime <= a.JsonTime ||
                        !HasNote(a.JsonTime, a.PosX, a.PosY,
                            a.Color, a.CutDirection) ||
                        !HasNote(a.TailJsonTime, a.TailPosX,
                            a.TailPosY, a.Color,
                            a.TailCutDirection))
                    {
                        return "Map: arc attachment validation failed. No objects changed.";
                    }
                }

                foreach (var c in proposedChains)
                {
                    if (c.TailJsonTime <= c.JsonTime ||
                        !HasNote(c.JsonTime, c.PosX, c.PosY,
                            c.Color, c.CutDirection))
                    {
                        return "Map: chain attachment validation failed. No objects changed.";
                    }
                }
            }

            var validationError = ValidateGeneratedAttachments(
                placed, removed);

            if (validationError != null)
                return validationError;

            Commit(placed, removed, "AutoMapper: Map");
            SelectionController.DeselectAll();
            foreach (var n in placed.OfType<BaseNote>()) SelectionController.Select(n, true, false, false);
            SelectionController.NotifySelectionChanged();

            var info = partial
                ? " " + Loc.T("Section only; walls and difficulty metadata preserved.")
                : AfterGenerate(settings, difficulty, result);

            return Loc.F("Map ({0}): {1} notes generated from {2} notes.", FlowEngine.DifficultyNames[difficulty], result.Notes.Count, select.Count) + info;
        }

        /// <summary>Engine result (song-BPM beats) -> ChroMapper objects (JsonTime).</summary>
        private static List<BaseObject> ToMapObjects(FlowEngine.Result result, BaseDifficulty map)
        {
            var objects = new List<BaseObject>();
            var byNote = new Dictionary<FlowEngine.Note, BaseNote>();
            foreach (var n in result.Notes)
            {
                var note = new BaseNote
                {
                    JsonTime = ToJsonTime(map, (float)n.Beat), PosX = n.X, PosY = n.Y, Color = n.Color,
                    CutDirection = n.Dir, AngleOffset = 0
                };
                byNote[n] = note;
                objects.Add(note);
            }

            foreach (var a in result.Arcs)
            {
                if (!byNote.TryGetValue(a.Head, out var head) || !byNote.TryGetValue(a.Tail, out var tail)) continue;
                objects.Add(new BaseArc(head, tail));
            }

            foreach (var c in result.Chains)
            {
                if (!byNote.TryGetValue(c.Head, out var head)) continue;
                var tail = new BaseNote
                {
                    JsonTime = ToJsonTime(map, (float)c.TailBeat), PosX = c.TailX, PosY = c.TailY,
                    Color = c.Head.Color, CutDirection = c.Head.Dir
                };
                var chain = new BaseChain(head, tail) { SliceCount = c.Slices, Squish = c.Squish };
                objects.Add(chain);
            }

            foreach (var w in result.Walls)
            {
                var start = ToJsonTime(map, (float)w.Beat);
                var end = ToJsonTime(map, (float)(w.Beat + w.Duration));
                var wall = new BaseObstacle { JsonTime = start, PosX = w.X, Width = w.Width };
                wall.Type = 0;          // full height
                wall.PosY = w.Y;
                wall.Height = w.Height;
                wall.Duration = Math.Max(0.05f, end - start);
                objects.Add(wall);
            }

            return objects;
        }

        /// <summary>
        /// After a generation: NJS / offset for a BSMG jump distance and the note count in this difficulty's
        /// _information. Only the open difficulty's entry is changed (in memory); ChroMapper writes Info.dat with every
        /// difficulty and characteristic when the map is saved.
        /// </summary>
        private static string LocalizedSummary(FlowEngine.Result result, double bpm)
        {
            var notes = result.Notes.Count;
            var inDoubles = result.Notes.Count(n => n.Double);

            var span = notes > 1
                ? (result.Notes[notes - 1].Beat - result.Notes[0].Beat) * 60.0 / bpm
                : 0;

            var nps = span > 0 ? notes / span : 0;
            var doubleShare = notes > 0 ? 100.0 * inDoubles / notes : 0;

            var target = result.TargetNps > 0
                ? Loc.F(" (target {0:0.00})", result.TargetNps)
                : "";

            return Loc.F(
                "{0} notes, {1:0}% in doubles, {2:0.00} NPS{3}, {4} dots, {5} arcs, {6} chains, {7} walls",
                notes,
                doubleShare,
                nps,
                target,
                result.Notes.Count(n => n.Dir == 8),
                result.Arcs.Count,
                result.Chains.Count,
                result.Walls.Count);
        }


        private static string AfterGenerate(AutoMapperSettings settings, int difficulty, FlowEngine.Result result)
        {
            var song = BeatSaberSongContainer.Instance;
            var info = song.MapDifficultyInfo;
            if (info == null) return "";
            var bpm = song.Info.BeatsPerMinute;
            var text = "";

            // Count after everything is placed (and thinned): the notes really in the difficulty now.
            var colorNotes = Notes().MapObjects.Count(n => n.Type != BombType);
            var times = Notes().MapObjects.Where(n => n.Type != BombType).Select(n => n.SongBpmTime).OrderBy(t => t).ToList();
            var nps = times.Count > 1 ? colorNotes / Math.Max(1.0, (times[times.Count - 1] - times[0]) * 60.0 / bpm) : 0;

            if (settings.SetNjsOffset)
            {
                var (njs, offset, jd) = JumpDistance.Recommend(difficulty, bpm, nps);
                info.NoteJumpSpeed = njs;
                info.NoteStartBeatOffset = offset;
                text += " " + Loc.F("NJS {0:0.##}, offset {1:0.###}, JD {2:0.0} m.", njs, offset, jd);
            }

            if (settings.WriteInfoText)
            {
                UpdateInformation(info, colorNotes, info.NoteJumpSpeed, info.NoteStartBeatOffset, bpm);
                text += " " + Loc.T("Info text updated (save the map to write Info.dat).");
            }

            return text;
        }

        private static readonly System.Text.RegularExpressions.Regex NotesLine =
            new System.Text.RegularExpressions.Regex(@"^\s*[\d'.,]+\s+notes\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        private static readonly System.Text.RegularExpressions.Regex NjsLine =
            new System.Text.RegularExpressions.Regex(@"^\s*NJS\s*:", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        private static readonly System.Text.RegularExpressions.Regex JdLine =
            new System.Text.RegularExpressions.Regex(@"^\s*JD\s*:", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        private static readonly System.Text.RegularExpressions.Regex RtLine =
            new System.Text.RegularExpressions.Regex(@"^\s*RT\s*:", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Updates the note-count / NJS / JD / RT lines of one difficulty; other lines stay as they are.</summary>
        internal static void UpdateInformation(InfoDifficulty info, int notes, float njs, float offset, float bpm)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var jd = JumpDistance.Distance(njs, bpm, offset);
            var rt = JumpDistance.ReactionMs(njs, bpm, offset);
            var lines = info.CustomInformation != null ? new List<string>(info.CustomInformation) : new List<string>();
            var hasNotes = false;
            var hasNjs = false;
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i] ?? "";
                if (NotesLine.IsMatch(line))
                {
                    lines[i] = string.Format(ci, "{0} notes | NJS {1:0.##} | JD {2:0.##} m", notes, njs, jd);
                    hasNotes = true;
                }
                else if (NjsLine.IsMatch(line)) { lines[i] = string.Format(ci, "NJS: {0:0.##}", njs); hasNjs = true; }
                else if (JdLine.IsMatch(line)) lines[i] = string.Format(ci, "JD: {0:0.##} m", jd);
                else if (RtLine.IsMatch(line)) lines[i] = string.Format(ci, "RT: {0:0} ms", rt);
            }

            if (!hasNotes)
                lines.Add(hasNjs ? string.Format(ci, "{0} notes", notes) : string.Format(ci, "{0} notes | NJS {1:0.##} | JD {2:0.##} m", notes, njs, jd));
            info.CustomInformation = lines;
        }

        // ------------------------------------------------------------------ Light

        internal static string Light()
        {
            var settings = SettingsStore.Current;
            settings.ApplyToOptions();
            var noteCollection = Notes();
            if (!noteCollection.MapObjects.Any()) return "Light: the difficulty has no notes.";

            List<BaseNote> notes = noteCollection.MapObjects.OrderBy(o => o.JsonTime).ToList();
            List<BaseNote> select = null;

            var selection = SelectionController.SelectedObjects;
            if (selection.Count > 0)
            {
                if (selection.All(x => x is BaseNote))
                {
                    select = selection.Cast<BaseNote>().OrderBy(o => o.JsonTime).ToList();
                    if (notes.Exists(o => o.JsonTime > select.First().JsonTime && o.JsonTime < select.Last().JsonTime && !select.Contains(o)))
                    {
                        return "Light: not a whole section selection. Notes might be missing.";
                    }
                }
                else
                {
                    return "Light: the selection must contain notes only.";
                }
            }
            else
            {
                select = notes;
            }

            select = select.OrderBy(o => o.JsonTime).ToList();
            var first = select.First().JsonTime;
            var last = select.Last().JsonTime;

            if (Options.Light.IgnoreBomb) select = select.Where(x => x.Type != BombType).ToList();
            if (select.Count == 0) return "Light: no notes to light.";
            var map = BeatSaberSongContainer.Instance.Map;
            var descriptor = GroupLighting.Descriptor();
            var ids = GroupLighting.GroupIds(descriptor);
            bool useGroups = settings.LightingMode == 2 || (settings.LightingMode == 0 && map.MajorVersion == 3 && ids.Length > 0);
            if (useGroups)
            {
                if (map.MajorVersion != 3 || ids.Length == 0)
                    throw new InvalidOperationException(Loc.T("GLS requires a V3 map and usable color groups."));
                var grid = UnityEngine.Object.FindFirstObjectByType<GLSGroupColorGridContainer>();
                if (grid == null) throw new InvalidOperationException(Loc.T("Open Color Lighting before generating GLS."));
                var existing = map.LightColorEventBoxGroups.Where(g => g.JsonTime >= first && g.JsonTime <= last).Cast<BaseObject>().ToList();
                var generated = GroupLighting.Generate(select, ids, map, last, settings);
                if (generated.Count == 0) return "Light: no notes to light.";
                foreach (var old in existing.Cast<BaseLightColorEventBoxGroup>()) grid.DeleteObject(old, false);
                if (existing.Count > 0) grid.DoPostObjectsDeleteWorkflow();
                foreach (var group in generated) grid.SpawnObject(group, false, false, true);
                grid.DoPostObjectsSpawnedWorkflow();
                int boosts = settings.LightUseBoostEvents ? GenerateBoost(first, last, settings) : 0;
                grid.RefreshPool(true);
                var manager = UnityEngine.Object.FindFirstObjectByType<GLSManager>();
                if (manager != null) { manager.Refresh(); manager.UpdateTime(); }
                return Loc.F("Light: {0} GLS groups generated, {1} replaced.", generated.Count, existing.Count) + " | " + Loc.T("Boost Events") + ": " + boosts;
            }
            if (!GroupLighting.HasBasic(descriptor))
                throw new InvalidOperationException(Loc.T("No compatible basic lights found."));

            List<BaseEvent> oldEvents = Events().MapObjects
                .Where(ev => Utils.EnvironmentEvent.IsEnvironmentEvent(ev) && ev.JsonTime >= first && ev.JsonTime <= last)
                .ToList();

            // Get new events (original generator)
            Helper.HandlePattern(notes);
            List<BaseEvent> newEvents = AutoMapper.Methods.Light.CreateLight(notes, select);

            if (newEvents.Count == 0)
                return "Light: no notes to light.";

            Commit(newEvents.Cast<BaseObject>().ToList(), oldEvents.Cast<BaseObject>().ToList(), "AutoMapper: Light");
            return Loc.F("Light: {0} events generated, {1} replaced.", newEvents.Count, oldEvents.Count);
        }

        private static int GenerateBoost(float first, float last, AutoMapperSettings settings)
        {
            var grid = UnityEngine.Object.FindObjectOfType<EventGridContainer>(true);
            if (grid == null) throw new InvalidOperationException("Boost event grid not found.");
            var map = BeatSaberSongContainer.Instance.Map;
            int expected = 1;
            var old = map.Events.Where(e => e.Type == 5 && e.JsonTime >= first && e.JsonTime <= last).ToList();
            foreach (var e in old) grid.DeleteObject(e, false);
            if (old.Count > 0) grid.DoPostObjectsDeleteWorkflow();
            float interval = Math.Max(2f, settings.LightColorBoostSwap);
            bool on = false;
            for (float at = first; at < last; at += interval)
            {
                expected++;
                on = !on;
                grid.SpawnObject(new BaseEvent { JsonTime = at, Type = 5, Value = on ? 1 : 0 }, false, false, true);
            }
            grid.SpawnObject(new BaseEvent { JsonTime = last, Type = 5, Value = 0 }, false, false, true);
            grid.DoPostObjectsSpawnedWorkflow();
            grid.RefreshPool(true);
            int actual = map.Events.Count(e => e.Type == 5 && e.JsonTime >= first && e.JsonTime <= last);
            if (actual != expected) throw new InvalidOperationException("Boost event count mismatch: " + actual + "/" + expected);
            return actual;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Uses the editor placement action for basic objects. Undo is not guaranteed.
        /// </summary>
        private static string ValidateGeneratedAttachments(
            List<BaseObject> placed,
            List<BaseObject> removed)
        {
            var notes = Notes().MapObjects
                .Where(n => !removed.Contains(n))
                .Concat(placed.OfType<BaseNote>())
                .ToList();

            var report = AttachmentCheck.Run(
                notes,
                placed.OfType<BaseArc>(),
                placed.OfType<BaseChain>());

            if (report.InvalidArcs > 0)
                return "Map: arc attachment validation failed. No objects changed.";

            if (report.InvalidChains > 0)
                return "Map: chain attachment validation failed. No objects changed.";

            return null;
        }

        private static string CollectReplacedAttachments(
            List<BaseObject> removed,
            float min, float max,
            bool fullMap = false)
        {
            var arcs = Arcs()?.MapObjects.ToList()
                ?? new List<BaseArc>();

            var chains = Chains()?.MapObjects.ToList()
                ?? new List<BaseChain>();

            if (fullMap)
            {
                removed.AddRange(arcs);
                removed.AddRange(chains);
                return null;
            }

            bool Inside(double beat)
            {
                return beat >= min && beat <= max;
            }

            bool CrossesBoundary(double head, double tail)
            {
                return head <= max && tail >= min &&
                    !(Inside(head) && Inside(tail));
            }

            if (arcs.Any(a =>
                CrossesBoundary(a.JsonTime, a.TailJsonTime)))
            {
                return "Map: an arc crosses the selection boundary. Expand the selection. No objects changed.";
            }

            if (chains.Any(c =>
                CrossesBoundary(c.JsonTime, c.TailJsonTime)))
            {
                return "Map: a chain crosses the selection boundary. Expand the selection. No objects changed.";
            }

            removed.AddRange(arcs.Where(a =>
                Inside(a.JsonTime) && Inside(a.TailJsonTime)));

            removed.AddRange(chains.Where(c =>
                Inside(c.JsonTime) && Inside(c.TailJsonTime)));

            return null;
        }

        private static void Commit(List<BaseObject> placed, List<BaseObject> removed, string comment)
        {
            if (placed.Count == 0 && removed.Count == 0) return;
            SelectionController.DeselectAll();
            SelectionController.NotifySelectionChanged();
            var action = new BeatmapObjectPlacementAction(placed, removed, comment);
            BeatmapActionContainer.AddAction(action, true);
        }

        private static List<(double beat, float onset)> Snap(List<(double beat, float onset)> onsets, int division, BaseDifficulty map)
        {
            if (division <= 0) return onsets.OrderBy(o => o.beat).ToList();

            var merged = new SortedDictionary<double, float>();
            foreach (var (beat, onset) in onsets)
            {
                var json = ToJsonTime(map, (float)beat);
                var snappedJson = Math.Round(json * division) / division;
                var snappedSong = ToSongBpmTime(map, (float)snappedJson);
                var key = Math.Round(snappedSong, 6);
                if (!merged.TryGetValue(key, out var existing) || onset > existing) merged[key] = onset;
            }

            return merged.Select(kv => (kv.Key, kv.Value)).ToList();
        }

        private static float ToJsonTime(BaseDifficulty map, float songBpmBeat) =>
            map?.SongBpmTimeToJsonTime(songBpmBeat) ?? songBpmBeat;

        private static float ToSongBpmTime(BaseDifficulty map, float jsonBeat) =>
            map?.JsonTimeToSongBpmTime(jsonBeat) ?? jsonBeat;

        private static NoteGridContainer Notes() =>
            BeatmapObjectContainerCollection.GetCollectionForType<NoteGridContainer>(ObjectType.Note);

        private static ObstacleGridContainer Obstacles() =>
            BeatmapObjectContainerCollection.GetCollectionForType<ObstacleGridContainer>(ObjectType.Obstacle);

        private static ArcGridContainer Arcs()
        {
            try { return BeatmapObjectContainerCollection.GetCollectionForType<ArcGridContainer>(ObjectType.Arc); }
            catch { return null; }
        }

        private static ChainGridContainer Chains()
        {
            try { return BeatmapObjectContainerCollection.GetCollectionForType<ChainGridContainer>(ObjectType.Chain); }
            catch { return null; }
        }

        private static EventGridContainer Events() =>
            BeatmapObjectContainerCollection.GetCollectionForType<EventGridContainer>(ObjectType.Event);
    }
}
