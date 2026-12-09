using System;
using System.Collections.Generic;
using System.Linq;
using AutoMapper.Audio;
using AutoMapper.Items;
using AutoMapper.Methods;
using Beatmap.Base;
using Beatmap.Enums;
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
            internal List<(double beat, float onset)> Onsets;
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
                IndistinguishableRange = Options.Mapper.IndistinguishableRange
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
                var detected = EnhancedOnsetDetector.Detect(job.Samples, job.SampleRate, job.Sensitivity,
                    job.IndistinguishableRange, progress, job.MinVolumeDb, job.MinOnsetStrength);
                job.Onsets = detected.Onsets.Select(o => (Math.Max(0, o.seconds + job.TimingOffsetMs / 1000.0) * job.Bpm / 60.0, o.strength)).ToList();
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

            Commit(generated.Cast<BaseObject>().ToList(), removed, "AutoMapper: Map");

            // Original: the new notes are selected afterwards.
            SelectionController.DeselectAll();
            foreach (var n in generated) SelectionController.Select(n, true, false, false);
            SelectionController.NotifySelectionChanged();

            return Loc.F("Map: {0} notes generated from {1} notes.", generated.Count, toDelete.Count);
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

        private static EventGridContainer Events() =>
            BeatmapObjectContainerCollection.GetCollectionForType<EventGridContainer>(ObjectType.Event);
    }
}
