using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Beatmap.Base;
using Beatmap.Enums;
using UnityEngine;

namespace AutoMapper.Core
{
    /// <summary>
    /// Read-only statistics of the currently loaded difficulty. Never modifies map data.
    /// </summary>
    internal static class MapStatistics
    {
        private const int BombType = 3; // Beatmap.Enums.NoteType.Bomb

        internal static bool IsMapLoaded =>
            BeatSaberSongContainer.Instance != null && BeatSaberSongContainer.Instance.Map != null;

        internal static string Build()
        {
            if (!IsMapLoaded) return Loc.T("No map loaded.");

            var song = BeatSaberSongContainer.Instance;
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();

            var bpm = song.Info != null ? song.Info.BeatsPerMinute : 0f;
            var length = song.LoadedSongLength;
            var version = Settings.Instance.MapVersion;

            var diff = song.MapDifficultyInfo;
            if (diff != null) sb.AppendLine($"{Loc.T("Difficulty")} : {diff.Characteristic} / {diff.Difficulty}  (NJS {diff.NoteJumpSpeed.ToString("0.##", ci)})");
            sb.AppendLine($"{Loc.T("Beatmap version")} : V{version}   BPM: {bpm.ToString("0.###", ci)}   {Loc.T("Length")} : {FormatTime(length)}");
            sb.AppendLine($"{Loc.T("BPM changes")} : {song.Map.BpmEvents.Count}");

            if (song.LoadedSong != null)
            {
                var clip = song.LoadedSong;
                sb.AppendLine($"{Loc.T("Audio")} : {clip.frequency} Hz, {clip.channels} {Loc.T("channels")}, {clip.samples:N0} {Loc.T("samples")}, {Loc.T("load type")} {clip.loadType}");
            }

            var notes = GetObjects<NoteGridContainer, BaseNote>(ObjectType.Note);
            var colorNotes = notes.Where(n => n.Type != BombType).ToList();
            var bombs = notes.Count - colorNotes.Count;
            var wallObjects = GetObjects<ObstacleGridContainer, BaseObstacle>(ObjectType.Obstacle);
            var obstacles = wallObjects.Count;
            var dots = colorNotes.Count(n => n.CutDirection == 8);
            var insideWalls = wallObjects.Count(w =>
                w.PosX < 4 && w.PosX + w.Width > 0);
            var outsideWalls = obstacles - insideWalls;

            sb.AppendLine($"{Loc.T("Notes")} : {colorNotes.Count}  ({Loc.T("red")} {colorNotes.Count(n => n.Type == 0)}, {Loc.T("blue")} {colorNotes.Count(n => n.Type == 1)})   {Loc.T("Bombs")} : {bombs}   {Loc.T("Walls")} : {obstacles}");
            sb.AppendLine($"{Loc.T("Dots")}: {dots}");
            sb.AppendLine($"{Loc.T("Walls")} - {Loc.T("Inside Grid")}: {insideWalls} | {Loc.T("Outside Grid")}: {outsideWalls}");

            if (version >= 3)
            {
                var arcs = GetObjects<ArcGridContainer, BaseArc>(ObjectType.Arc).Count;
                var chains = GetObjects<ChainGridContainer, BaseChain>(ObjectType.Chain).Count;
                sb.AppendLine($"{Loc.T("Arcs")} : {arcs}   {Loc.T("Chains")} : {chains}");
            }
            else
            {
                sb.AppendLine(Loc.T("Arcs/Chains: not available in V2 maps"));
            }

            sb.AppendLine($"{Loc.T("Boost Events")} : {song.Map.Events.Count(e => e.Type == 5)}");
            if (version == 3) sb.AppendLine($"{Loc.T("GLS Color Groups")} : {song.Map.LightColorEventBoxGroups.Count()}");
            if (colorNotes.Count > 0 && bpm > 0f)
            {
                var times = colorNotes.Select(n => n.SongBpmTime * 60f / bpm).OrderBy(t => t).ToList();
                var mapped = times[times.Count - 1] - times[0];
                var npsSong = length > 0f ? colorNotes.Count / length : 0f;
                var npsMapped = mapped > 0f ? colorNotes.Count / mapped : 0f;
                sb.AppendLine($"{Loc.T("NPS (song length)")} : {npsSong.ToString("0.00", ci)}   {Loc.T("NPS (first-last note)")} : {npsMapped.ToString("0.00", ci)}");
                sb.Append($"{Loc.T("Peak NPS (2 s window)")} : {PeakNps(times, 2f).ToString("0.00", ci)}");
            }
            else
            {
                sb.Append("NPS: -");
            }

            return sb.ToString();
        }

        /// <summary>Quality check of the open difficulty (crossovers, doubles, parity, vision blocks, NPS, JD).</summary>
        internal static string BuildCheck(bool log)
        {
            if (!IsMapLoaded) return Loc.T("No map loaded.");
            var song = BeatSaberSongContainer.Instance;
            var bpm = song.Info != null ? song.Info.BeatsPerMinute : 0f;
            if (bpm <= 0f) return Loc.T("Check: invalid BPM.");
            var diff = song.MapDifficultyInfo;
            var notes = GetObjects<NoteGridContainer, BaseNote>(ObjectType.Note)
                .Where(n => n.Type != BombType)
                .Select(n => new MapCheck.N
                {
                    Beat = n.SongBpmTime, Seconds = n.SongBpmTime * 60.0 / bpm, X = n.PosX, Y = n.PosY, Color = n.Type, Dir = n.CutDirection
                })
                .ToList();
            var difficulty = JumpDistance.DifficultyIndex(diff?.Difficulty);
            var report = MapCheck.Run(notes, song.LoadedSongLength, diff?.NoteJumpSpeed ?? 0f, diff?.NoteStartBeatOffset ?? 0f, bpm, difficulty);
            var text = MapCheck.Format(report, Loc.T);

            var wallNotes =
                GetObjects<NoteGridContainer, BaseNote>(ObjectType.Note);

            var wallArcs =
                GetObjects<ArcGridContainer, BaseArc>(ObjectType.Arc);

            var wallChains =
                GetObjects<ChainGridContainer, BaseChain>(ObjectType.Chain);

            var wallObstacles =
                GetObjects<ObstacleGridContainer, BaseObstacle>(ObjectType.Obstacle);

            var wallReport = WallCheck.Run(
                wallNotes,
                wallArcs,
                wallChains,
                wallObstacles,
                bpm);

            var attachmentReport = AttachmentCheck.Run(
                wallNotes, wallArcs, wallChains);

            text += "\n\n" + AttachmentCheck.Format(
                attachmentReport, Loc.T);

            text += "\n\n" + WallCheck.Format(wallReport, Loc.T);

            if (log)
            {
                try
                {
                    var plain = System.Text.RegularExpressions.Regex.Replace(MapCheck.Format(report) + "\n\n" + AttachmentCheck.Format(attachmentReport) + "\n\n" + WallCheck.Format(wallReport), "<[^>]+>", "");
                    var header = $"=== {DateTime.Now:yyyy-MM-dd HH:mm:ss}  {song.Info.SongName} | {diff?.Characteristic} / {diff?.Difficulty} | notes {report.Notes}";
                    System.IO.Directory.CreateDirectory(SettingsStore.DataDirectory);
                    System.IO.File.AppendAllText(System.IO.Path.Combine(SettingsStore.DataDirectory, "check-log.txt"),
                        header + Environment.NewLine + plain + Environment.NewLine + Environment.NewLine);
                    Debug.Log($"{Plugin.LogPrefix}Check\n{header}\n{plain}");
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"{Plugin.LogPrefix}Could not write check-log.txt: {e.Message}");
                }
            }

            return text;
        }

        private static System.Collections.Generic.List<TObj> GetObjects<TColl, TObj>(ObjectType type)
            where TColl : BeatmapObjectContainerCollection<TObj> where TObj : BaseObject
        {
            try
            {
                var collection = BeatmapObjectContainerCollection.GetCollectionForType<TColl>(type);
                return collection != null ? collection.MapObjects : new System.Collections.Generic.List<TObj>();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{Plugin.LogPrefix}Could not read {type}: {e.Message}");
                return new System.Collections.Generic.List<TObj>();
            }
        }

        private static float PeakNps(System.Collections.Generic.List<float> sortedSeconds, float window)
        {
            var best = 0;
            var start = 0;
            for (var end = 0; end < sortedSeconds.Count; end++)
            {
                while (sortedSeconds[end] - sortedSeconds[start] > window) start++;
                best = Math.Max(best, end - start + 1);
            }

            return best / window;
        }

        private static string FormatTime(float seconds)
        {
            if (seconds <= 0f) return "-";
            var t = TimeSpan.FromSeconds(seconds);
            return $"{(int)t.TotalMinutes}:{t.Seconds:00}";
        }
    }
}
