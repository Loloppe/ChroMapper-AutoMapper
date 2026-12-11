using System;
using AutoMapper.Items;

namespace AutoMapper.Core
{
    /// <summary>
    /// All user settings, stored as JSON (UnityEngine.JsonUtility: public fields of [Serializable] types).
    /// The "original" fields mirror Loloppe's AutoMapper 1.1.14 options with the same defaults;
    /// they are pushed into <see cref="Options"/> (the ported static option class) by <see cref="ApplyToOptions"/>.
    /// </summary>
    [Serializable]
    public class AutoMapperSettings
    {
        public int SettingsVersion = 5;

        // ---- Original: Light
        public float LightColorSwap = 4.0f;       // "Speed"
        public float LightColorOffset = 0.0f;     // "Offset"
        public float LightColorBoostSwap = 8.0f;  // "Boost"
        public bool LightUseChroma = true;
        public bool LightIgnoreBombs = false;
        public bool LightNerfStrobes = false;
        public bool LightUseBoostEvents = false;

        // ---- Original: Audio
        public float MaxSpeed = 0.125f;
        public float MaxDoubleSpeed = 1f / 3f;
        public float DoubleThreshold = 0.2f;
        public float OnsetSensitivity = 1.3f;
        public float IndistinguishableRange = 0.003f;
        public float AudioRangeMin = 0f;
        public float AudioRangeMax = 100000f;

        // ---- Original: Map
        public bool WristLimiter = true;
        public bool TimingOnly = false;
        public bool BottomRowOnly = false;
        public bool UpDownOnly = false;
        public bool RandomizeLine = false;
        public bool FusedOnly = false;

        // ---- AutoMapper improvements
        public float MinVolumeDb = -40f;
        public float MinOnsetStrength = 0.08f;
        public float TimingOffsetMs = 0f;
        public bool GlsSmooth = true;
        public float GlsBrightness = 1f;
        public int LightingMode = 0; // 0 Auto, 1 Basic, 2 GLS
        internal static readonly string[] LightingModes = { "Automatic", "V2 Basic", "V3 GLS" };
        public int AudioMode = 1;                 // 0 = Original, 1 = Enhanced
        public int SnapIndex = 3;                 // index into SnapOptions (1/4)
        public bool KeepWallsOutsideRange = true; // Map button: original deleted every wall of the map

        // ---- Generator (0.4): improved pattern engine, see Methods/FlowEngine.cs
        public int Generator = 1;                 // 0 = Original (1.1.14), 1 = Improved
        public int TargetDifficulty = 0;          // 0 = from the open difficulty, 1..5 = Easy..Expert+
        public float TargetNps = 0f;              // 0 = automatic (BSMG range of the difficulty, shaped by the song)
        public float DoubleAmount = 1f;           // multiplier of the difficulty's double share (0 = no doubles)
        public float HorizontalPercent = 6f;      // maximum share of horizontal swings
        public bool UseDots = true;
        public bool UseArcs = true;
        public bool UseChains = true;
        public bool UseWalls = true;
        public int WallPlacement = 0;
        internal static readonly string[] WallPlacements =
            { "Outside Grid", "Inside Grid", "Mixed" };
        public bool SetNjsOffset = true;          // NJS + offset so the JD is inside the BSMG range
        public bool WriteInfoText = true;         // note count / NJS / JD lines in this difficulty's _information
        internal static readonly string[] Generators = { "Original (1.1.14)", "Improved" };
        internal static readonly string[] TargetDifficulties = { "From open difficulty", "Easy", "Normal", "Hard", "Expert", "Expert+" };

        // ---- Window (stored here instead of PlayerPrefs: PlayerPrefs are shared with ChroMapper Stable)
        public bool HasWindowPosition;
        public float WindowX;
        public float WindowY;
        public bool HasWindowSize;
        public float WindowWidth;
        public float WindowHeight;

        internal static readonly string[] AudioModes = { "Original (1.1.14)", "Enhanced" };

        internal static readonly string[] SnapLabels = { "Off", "1/1", "1/2", "1/4", "1/8", "1/16", "1/3", "1/6", "1/12" };
        internal static readonly int[] SnapDivisions = { 0, 1, 2, 4, 8, 16, 3, 6, 12 };

        internal int SnapDivision => SnapDivisions[Math.Max(0, Math.Min(SnapDivisions.Length - 1, SnapIndex))];

        /// <summary>Copies the values into the ported option class (its setters validate like the original).</summary>
        internal void ApplyToOptions()
        {
            Options.Light.ColorSwap = LightColorSwap;
            Options.Light.ColorOffset = LightColorOffset;
            Options.Light.ColorBoostSwap = LightColorBoostSwap;
            Options.Light.Chroma = LightUseChroma;
            Options.Light.IgnoreBomb = LightIgnoreBombs;
            Options.Light.NerfStrobes = LightNerfStrobes;
            Options.Light.UseBoostColor = LightUseBoostEvents;

            Options.Mapper.MaxSpeed = MaxSpeed;
            Options.Mapper.MaxDoubleSpeed = MaxDoubleSpeed;
            Options.Mapper.DoubleThreshold = DoubleThreshold;
            Options.Mapper.OnsetSensitivity = OnsetSensitivity;
            Options.Mapper.IndistinguishableRange = IndistinguishableRange;
            Options.Mapper.MinRange = AudioRangeMin;
            Options.Mapper.MaxRange = AudioRangeMax;

            Options.Mapper.Limiter = WristLimiter;
            Options.Mapper.GenerateAsTiming = TimingOnly;
            Options.Mapper.BottomRowOnly = BottomRowOnly;
            Options.Mapper.UpDownOnly = UpDownOnly;
            Options.Mapper.RandomizeLine = RandomizeLine;
            Options.Mapper.GenerateFused = FusedOnly;

            // Read the validated values back so the UI and the file show what is really used.
            LightColorSwap = Options.Light.ColorSwap;
            LightColorOffset = Options.Light.ColorOffset;
            LightColorBoostSwap = Options.Light.ColorBoostSwap;
            MaxSpeed = (float)Options.Mapper.MaxSpeed;
            MaxDoubleSpeed = (float)Options.Mapper.MaxDoubleSpeed;
            DoubleThreshold = Options.Mapper.DoubleThreshold;
            OnsetSensitivity = Options.Mapper.OnsetSensitivity;
            IndistinguishableRange = Options.Mapper.IndistinguishableRange;
            AudioRangeMin = Options.Mapper.MinRange;
            AudioRangeMax = Options.Mapper.MaxRange;
        }

        /// <summary>Returns defaults but keeps the window position.</summary>
        internal AutoMapperSettings DefaultsKeepingWindow() => new AutoMapperSettings
        {
            HasWindowPosition = HasWindowPosition,
            WindowX = WindowX,
            WindowY = WindowY,
            HasWindowSize = HasWindowSize,
            WindowWidth = WindowWidth,
            WindowHeight = WindowHeight
        };
    }
}
