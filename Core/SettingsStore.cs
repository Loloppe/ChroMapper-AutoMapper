using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace AutoMapper.Core
{
    /// <summary>
    /// Loads/saves the settings as JSON in "Plugins\AutoMapper\settings.json" next to AutoMapper.dll
    /// (i.e. only inside the ChroMapper Dev installation). Never throws to the caller.
    /// </summary>
    internal static class SettingsStore
    {
        internal static AutoMapperSettings Current { get; private set; } = new AutoMapperSettings();

        internal static string DataDirectory
        {
            get
            {
                var dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (string.IsNullOrEmpty(dllDir)) dllDir = Path.Combine(Directory.GetCurrentDirectory(), "Plugins");
                return Path.Combine(dllDir, "AutoMapper");
            }
        }

        internal static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

        internal static void Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    Current = new AutoMapperSettings();
                    Current.ApplyToOptions();
                    return;
                }

                var loaded = JsonUtility.FromJson<AutoMapperSettings>(File.ReadAllText(SettingsPath));
                Current = loaded ?? new AutoMapperSettings();
                Sanitize(Current);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{Plugin.LogPrefix}Could not read settings, using defaults: {e.Message}");
                Current = new AutoMapperSettings();
                Current.ApplyToOptions();
            }
        }

        internal static void Save()
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                var tmp = SettingsPath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Current, true));
                if (File.Exists(SettingsPath)) File.Delete(SettingsPath);
                File.Move(tmp, SettingsPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{Plugin.LogPrefix}Could not save settings: {e.Message}");
            }
        }

        internal static void ResetToDefaults()
        {
            Current = Current.DefaultsKeepingWindow();
            Current.ApplyToOptions();
            Save();
        }

        private static void Sanitize(AutoMapperSettings s)
        {
            if (s.SettingsVersion < 2)
            {
                // v0.1.0 stored only placeholder settings: start from the original defaults, keep the window.
                var keep = s;
                s = new AutoMapperSettings { HasWindowPosition = keep.HasWindowPosition, WindowX = keep.WindowX, WindowY = keep.WindowY };
                Current = s;
            }

            if (s.SettingsVersion < 3) { s.MinVolumeDb = -40f; s.MinOnsetStrength = 0.08f; s.TimingOffsetMs = 0f; s.SettingsVersion = 3; }
            if (s.SettingsVersion < 4)
            {
                s.Generator = 1; s.TargetDifficulty = 0; s.TargetNps = 0f; s.DoubleAmount = 1f; s.HorizontalPercent = 6f;
                s.UseDots = s.UseArcs = s.UseChains = s.UseWalls = true; s.SetNjsOffset = true; s.WriteInfoText = true;
                s.SettingsVersion = 4;
            }
            if (s.SettingsVersion < 5)
            {
                s.WallPlacement = 0;
                s.SettingsVersion = 5;
            }

            s.WallPlacement = Mathf.Clamp(s.WallPlacement, 0, AutoMapperSettings.WallPlacements.Length - 1);
            s.Generator = Mathf.Clamp(s.Generator, 0, AutoMapperSettings.Generators.Length - 1);
            s.TargetDifficulty = Mathf.Clamp(s.TargetDifficulty, 0, AutoMapperSettings.TargetDifficulties.Length - 1);
            s.TargetNps = float.IsNaN(s.TargetNps) || float.IsInfinity(s.TargetNps) ? 0f : Mathf.Clamp(s.TargetNps, 0f, 16f);
            s.DoubleAmount = float.IsNaN(s.DoubleAmount) || float.IsInfinity(s.DoubleAmount) ? 1f : Mathf.Clamp(s.DoubleAmount, 0f, 3f);
            s.HorizontalPercent = float.IsNaN(s.HorizontalPercent) || float.IsInfinity(s.HorizontalPercent) ? 6f : Mathf.Clamp(s.HorizontalPercent, 0f, 30f);
            s.MinVolumeDb = float.IsNaN(s.MinVolumeDb) ? -40f : Mathf.Clamp(s.MinVolumeDb, -90f, -10f);
            s.MinOnsetStrength = float.IsNaN(s.MinOnsetStrength) ? 0.08f : Mathf.Clamp01(s.MinOnsetStrength);
            s.TimingOffsetMs = float.IsNaN(s.TimingOffsetMs) ? 0f : Mathf.Clamp(s.TimingOffsetMs, -250f, 250f);
            s.GlsBrightness = float.IsNaN(s.GlsBrightness) || float.IsInfinity(s.GlsBrightness) ? 1f : Mathf.Clamp01(s.GlsBrightness);
            s.LightingMode = Mathf.Clamp(s.LightingMode, 0, 2);
            s.AudioMode = Mathf.Clamp(s.AudioMode, 0, AutoMapperSettings.AudioModes.Length - 1);
            s.SnapIndex = Mathf.Clamp(s.SnapIndex, 0, AutoMapperSettings.SnapLabels.Length - 1);
            if (float.IsNaN(s.WindowX) || float.IsNaN(s.WindowY)) s.HasWindowPosition = false;
            if (float.IsNaN(s.WindowWidth) || float.IsInfinity(s.WindowWidth) || s.WindowWidth <= 0f || float.IsNaN(s.WindowHeight) || float.IsInfinity(s.WindowHeight) || s.WindowHeight <= 0f) s.HasWindowSize = false;
            s.ApplyToOptions();
        }
    }
}
