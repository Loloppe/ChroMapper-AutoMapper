using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using AutoMapper.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AutoMapper.UI
{
    /// <summary>
    /// The AutoMapper window: a non-modal, draggable panel on ChroMapper's editor canvas.
    /// Top: original AutoMapper controls in separate sections. Below: additions and statistics.
    /// - Drag it by its title bar; it always stays inside the visible area.
    /// - Position is stored in Plugins\AutoMapper\settings.json (survives restarts).
    /// - Settings and reset buttons live in a scrollable area; status remains fixed.
    /// Built from ChroMapper's own plugin UI prefabs (PersistentUI) so it matches the editor's look.
    /// </summary>
    internal sealed class AutoMapperWindow
    {
        private const float Width = 440f;


        private const float MaxHeight = 640f;
        private const float MinHeight = 260f;
        private const float TitleHeight = 28f;
        private const float FooterHeight = 86f;
        private const float MinWidth = 320f;
        private const float RowHeight = 28f;

        private static readonly Color WindowColor = new Color(0.16f, 0.16f, 0.16f, 1f);
        private static readonly Color TitleColor = new Color(0.12f, 0.12f, 0.12f, 1f);
        private static readonly Color HeaderColor = new Color(0.55f, 0.80f, 1f, 1f);

        private GameObject root;
        private RectTransform rootRect;
        private WindowBehaviour behaviour;
        private Canvas canvas;
        private TMP_FontAsset font;
        private RectTransform content;
        private TextMeshProUGUI statsText;
        private TextMeshProUGUI statusText;
        private Image progressFill;
        private bool built;
        private string builtLanguage;
        private bool positioned;
        private bool busy;
        private Button audioButton;
        private Button mapButton;
        private Button lightButton;
        private JobRunner runner;

        private static AutoMapperSettings S => SettingsStore.Current;

        internal bool IsOpen => root != null && behaviour.IsShowing;

        internal void Toggle()
        {
            if (IsOpen)
            {
                Close();
                return;
            }

            if (root == null && !TryCreateRoot()) return;
            if (!built || (!busy && builtLanguage != Loc.Code)) Build();
            ApplySize();
            if (!positioned)
            {
                RestoreOrDefaultPosition();
                positioned = true;
            }

            WindowDragHandle.ClampToParent(rootRect);
            rootRect.SetAsLastSibling();
            behaviour.Show();
        }

        /// <summary>Called when the editor scene changes; the window is destroyed with the scene.</summary>
        internal void Forget()
        {
            root = null;
            rootRect = null;
            behaviour = null;
            content = null;
            statsText = null;
            statusText = null;
            progressFill = null;
            audioButton = mapButton = lightButton = null;
            runner = null;
            busy = false;
            built = false;
            positioned = false;
        }

        private void Close()
        {
            pendingAction = null;
            behaviour.Hide();
            SettingsStore.Save();
        }

        // ------------------------------------------------------------------ creation

        private bool TryCreateRoot()
        {
            // Use the editor main UI canvas, as AutoLighterPlus does, not the extension toolbar.
            var mapEditorUI = UnityEngine.Object.FindFirstObjectByType<MapEditorUI>(FindObjectsInactive.Include);
            var parent = mapEditorUI != null ? mapEditorUI.MainUIGroup[5] : null;
            canvas = parent != null ? parent.GetComponentInParent<Canvas>()?.rootCanvas : null;
            if (canvas == null)
            {
                Debug.LogError($"{Plugin.LogPrefix}Could not find ChroMapper's editor canvas; window not created.");
                return false;
            }

            font = PersistentUI.Instance.ButtonPrefab.Text.font;

            root = new GameObject("AutoMapper Window", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            rootRect = (RectTransform)root.transform;
            rootRect.SetParent(canvas.transform, false);
            rootRect.SetAsLastSibling();
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.localRotation = Quaternion.identity;
            rootRect.anchoredPosition3D = Vector3.zero;
            rootRect.sizeDelta = new Vector2(Width, MaxHeight);

            // The background blocks raycasts, so clicks/scrolls on the window never reach the grid behind it.
            var background = root.GetComponent<Image>();
            background.sprite = PersistentUI.Instance.Sprites.Background;
            background.type = Image.Type.Sliced;
            background.color = WindowColor;
            background.raycastTarget = true;

            // Polls background work even while the window is hidden; destroyed with the editor scene.
            var runnerGo = new GameObject("AutoMapper Job Runner");
            runnerGo.transform.SetParent(canvas.transform, false);
            runner = runnerGo.AddComponent<JobRunner>();
            runner.OnProgress = SetProgress;

            behaviour = root.AddComponent<WindowBehaviour>();
            behaviour.Group = root.GetComponent<CanvasGroup>();
            behaviour.Group.ignoreParentGroups = true;
            behaviour.Group.alpha = 1f;
            behaviour.Group.interactable = true;
            behaviour.Group.blocksRaycasts = true;
            behaviour.OnTick = () => { if (built && !busy && IsOpen && builtLanguage != Loc.Code) Build(); };
            behaviour.OnCanvasResized = () =>
            {
                if (rootRect == null) return;
                ApplySize();
                WindowDragHandle.ClampToParent(rootRect);
            };

            root.SetActive(false);
            return true;
        }

        private void ApplySize()
        {
            if (!(rootRect.parent is RectTransform parent)) return;
            var maxWidth = Mathf.Max(1f, parent.rect.width);
            var maxHeight = Mathf.Max(1f, parent.rect.height);
            rootRect.sizeDelta = new Vector2(
                Mathf.Clamp(S.HasWindowSize ? S.WindowWidth : Width, Mathf.Min(MinWidth, maxWidth), maxWidth),
                Mathf.Clamp(S.HasWindowSize ? S.WindowHeight : Mathf.Min(MaxHeight, Mathf.Max(MinHeight, parent.rect.height - 20f)), Mathf.Min(MinHeight, maxHeight), maxHeight));
        }

        private void RestoreOrDefaultPosition()
        {
            if (S.HasWindowPosition) rootRect.anchoredPosition = new Vector2(S.WindowX, S.WindowY);
            else PlaceDefault();
            WindowDragHandle.ClampToParent(rootRect);
        }

        /// <summary>Default: right half of the screen, left of the extension toolbar.</summary>
        private void PlaceDefault()
        {
            var parent = (RectTransform)rootRect.parent;
            rootRect.anchoredPosition = new Vector2(parent.rect.width / 2f - rootRect.rect.width / 2f - 90f, 0f);
            WindowDragHandle.ClampToParent(rootRect);
        }

        private void StorePosition()
        {
            S.HasWindowPosition = true;
            S.WindowX = rootRect.anchoredPosition.x;
            S.WindowY = rootRect.anchoredPosition.y;
            SettingsStore.Save();
        }

        private void ResetWindowPosition()
        {
            S.HasWindowPosition = false;
            S.HasWindowSize = false;
            ApplySize();
            PlaceDefault();
            SettingsStore.Save();
            SetStatus("Window size and position reset.");
        }

        // ------------------------------------------------------------------ layout

        private void Build()
        {
            for (var i = rootRect.childCount - 1; i >= 0; i--)
                {
                var child = rootRect.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }

            BuildTitleBar();
            BuildScrollArea();
            BuildFooter();
            BuildSettings();
            BuildResizeHandles();
            builtLanguage = Loc.Code;
            built = true;
        }

        private void BuildTitleBar()
        {
            var bar = new GameObject("Title Bar", typeof(RectTransform), typeof(Image), typeof(WindowDragHandle));
            var barRect = (RectTransform)bar.transform;
            barRect.SetParent(rootRect, false);
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.sizeDelta = new Vector2(0f, TitleHeight);
            barRect.anchoredPosition = Vector2.zero;

            var image = bar.GetComponent<Image>();
            image.sprite = PersistentUI.Instance.Sprites.Background;
            image.type = Image.Type.Sliced;
            image.color = TitleColor;

            var drag = bar.GetComponent<WindowDragHandle>();
            drag.Window = rootRect;
            drag.OnMoved = StorePosition;

            var title = CreateText(barRect, $"AutoMapper  <size=11><color=#9a9a9a>v{Plugin.Version} (Dev)</color></size>", 15f,
                TextAlignmentOptions.MidlineLeft);
            Stretch(title.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-40f, 0f));

            var close = UnityEngine.Object.Instantiate(PersistentUI.Instance.ButtonPrefab, barRect);
            close.name = "Close";
            Stretch((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            var closeRect = (RectTransform)close.transform;
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.sizeDelta = new Vector2(26f, 22f);
            closeRect.anchoredPosition = new Vector2(-4f, 0f);
            close.SetText("X");
            close.Text.enableAutoSizing = false;
            close.Text.fontSize = 13f;
            close.Button.onClick.AddListener(Close);
            AddTooltip(close.gameObject, "Close the AutoMapper window");
        }

        private void BuildScrollArea()
        {
            var view = new GameObject("Scroll View", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            var viewRect = (RectTransform)view.transform;
            viewRect.SetParent(rootRect, false);
            Stretch(viewRect, Vector2.zero, Vector2.one, new Vector2(6f, FooterHeight), new Vector2(-16f, -TitleHeight - 4f));
            var viewImage = view.GetComponent<Image>();
            viewImage.color = new Color(0f, 0f, 0f, 0f); // invisible, but catches the mouse wheel

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content = (RectTransform)contentGo.transform;
            content.SetParent(viewRect, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;

            var layout = contentGo.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 3f;
            layout.padding = new RectOffset(4, 4, 4, 8);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = view.GetComponent<ScrollRect>();
            scroll.viewport = viewRect;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            // Thin vertical scrollbar on the right edge.
            var bar = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            var barRect = (RectTransform)bar.transform;
            barRect.SetParent(rootRect, false);
            Stretch(barRect, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-12f, FooterHeight), new Vector2(-4f, -TitleHeight - 4f));
            bar.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

            var area = new GameObject("Sliding Area", typeof(RectTransform));
            var areaRect = (RectTransform)area.transform;
            areaRect.SetParent(barRect, false);
            Stretch(areaRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            var handleRect = (RectTransform)handle.transform;
            handleRect.SetParent(areaRect, false);
            Stretch(handleRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handleImage = handle.GetComponent<Image>();
            handleImage.color = new Color(0.6f, 0.6f, 0.6f, 0.9f);

            var scrollbar = bar.GetComponent<Scrollbar>();
            scrollbar.handleRect = handleRect;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private void BuildFooter()
        {
            var footer = new GameObject("Footer", typeof(RectTransform));
            var footerRect = (RectTransform)footer.transform;
            footerRect.SetParent(rootRect, false);
            footerRect.anchorMin = new Vector2(0f, 0f);
            footerRect.anchorMax = new Vector2(1f, 0f);
            footerRect.pivot = new Vector2(0.5f, 0f);
            footerRect.sizeDelta = new Vector2(0f, FooterHeight);
            footerRect.anchoredPosition = Vector2.zero;

            // Progress bar
            var track = new GameObject("Progress", typeof(RectTransform), typeof(Image));
            var trackRect = (RectTransform)track.transform;
            trackRect.SetParent(footerRect, false);
            Stretch(trackRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(8f, -12f), new Vector2(-8f, -6f));
            track.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            var fillRect = (RectTransform)fill.transform;
            fillRect.SetParent(trackRect, false);
            Stretch(fillRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            progressFill = fill.GetComponent<Image>();
            progressFill.color = new Color(0.35f, 0.65f, 1f, 1f);
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillAmount = 0f;

            statusText = CreateText(footerRect, "Ready.", 11f, TextAlignmentOptions.MidlineLeft);
            Stretch(statusText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(8f, -80f), new Vector2(-8f, -14f));
            statusText.textWrappingMode = TextWrappingModes.Normal;
            statusText.overflowMode = TextOverflowModes.Truncate;
            statusText.fontSizeMin = 9f;

        }

        private void BuildResizeHandles()
        {
            foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                var go = new GameObject("Resize Corner", typeof(RectTransform), typeof(Image), typeof(WindowResizeHandle));
                var rect = (RectTransform)go.transform;
                rect.SetParent(rootRect, false);
                rect.anchorMin = rect.anchorMax = (corner + Vector2.one) * 0.5f;
                rect.pivot = rect.anchorMin;
                rect.sizeDelta = new Vector2(10f, 10f);
                rect.anchoredPosition = Vector2.zero;
                go.GetComponent<Image>().color = new Color(0.55f, 0.55f, 0.55f, 0.8f);
                var handle = go.GetComponent<WindowResizeHandle>();
                handle.Window = rootRect;
                handle.Corner = corner;
                handle.Minimum = new Vector2(MinWidth, MinHeight);
                handle.OnResized = () =>
                {
                    S.HasWindowSize = true;
                    S.WindowWidth = rootRect.rect.width;
                    S.WindowHeight = rootRect.rect.height;
                    StorePosition();
                };
            }
        }

        private void BuildSettings()
        {
            BuildClassicPanel();

            Header("AutoMapper Additions");
            Dropdown("Audio Analysis", AutoMapperSettings.AudioModes, S.AudioMode, i =>
            {
                S.AudioMode = i;
                Changed();
                Build();
            }, "Original: the onset detection of AutoMapper 1.1.14.\nEnhanced: multi-band detection (kick / snare / hats) with exact timing, "
               + "better for mapping. Both use the Audio options above.");
            if (S.AudioMode == 1)
            {
                Numeric("Minimum Volume (dBFS)", () => S.MinVolumeDb, v => S.MinVolumeDb = Mathf.Clamp(v, -90f, -10f), "Minimum Volume (dBFS)");
                Numeric("Minimum Onset Strength (0–1)", () => S.MinOnsetStrength, v => S.MinOnsetStrength = Mathf.Clamp01(v), "Minimum Onset Strength (0–1)");
                Numeric("Timing Offset (ms)", () => S.TimingOffsetMs, v => S.TimingOffsetMs = Mathf.Clamp(v, -250f, 250f), "Timing Offset (ms)");
            }
            Dropdown("Snap to Beat Grid", AutoMapperSettings.SnapLabels, S.SnapIndex, i =>
            {
                S.SnapIndex = i;
                Changed();
            }, "Moves generated notes onto the editor's beat grid (respects BPM changes). Off = original behaviour.");
            Toggle("Keep Walls Outside Range", S.KeepWallsOutsideRange, v => S.KeepWallsOutsideRange = v,
                "Map button: only remove walls inside the regenerated range.\nOff = original behaviour (removes every wall of the map).");

            Header("Generator");
            Dropdown("Generator", AutoMapperSettings.Generators, S.Generator, i =>
            {
                S.Generator = i;
                Changed();
                Build();
            }, "Original: note generator of AutoMapper 1.1.14 (Audio / Map buttons).\nImproved: rhythm from the song's onsets, density per difficulty, "
               + "doubles only on loud or accented sounds, no crossovers or vision blocks, BSMG rules.");
            if (S.Generator == 1)
            {
                Dropdown("Difficulty", AutoMapperSettings.TargetDifficulties, S.TargetDifficulty, i =>
                {
                    S.TargetDifficulty = i;
                    Changed();
                }, "Rules and density used for generation. 'From open difficulty' uses the difficulty open in the editor.");
                Numeric("Target NPS (0 = Auto)", () => S.TargetNps, v => S.TargetNps = Mathf.Clamp(v, 0f, 16f),
                    "Average notes per second. 0 = automatic: inside the BSMG range of the difficulty, calm songs thinner, busy songs denser.\n"
                    + "BSMG: Easy 0.8-2.3, Normal 1.1-3.4, Hard 1.7-5.2, Expert 2.4-7.8, Expert+ 3.2-10.7. Notes are only placed on audible onsets, "
                    + "so a song with few sounds can stay below the target.");
                Numeric("Double Amount (x)", () => S.DoubleAmount, v => S.DoubleAmount = Mathf.Clamp(v, 0f, 3f),
                    "Multiplier of the difficulty's double share (Hard ~18 %, Expert ~22 % of the notes). 0 = no doubles. "
                    + "Doubles always go to the loudest / most accented sounds, the same sound gets the same weight.");
                Numeric("Max Horizontal (%)", () => S.HorizontalPercent, v => S.HorizontalPercent = Mathf.Clamp(v, 0f, 30f),
                    "Maximum share of left/right swings. Forehand swings go inward, backhand swings outward (never palm-out).");
                Toggle("Dots", S.UseDots, v => S.UseDots = v, "Dot notes for weak, unaccented sounds.");
                Toggle("Arcs", S.UseArcs, v => S.UseArcs = v, "Arcs between two swings of one hand over a sustained sound (held notes, vocals). V3 maps only.");
                Toggle("Chains", S.UseChains, v => S.UseChains = v, "Chains for short, fast after-hits (Hard: 2 segments, Expert: 3, Expert+: 4). V3 maps only.");
                Toggle("Walls", S.UseWalls, v => S.UseWalls = v,
                    "Generate walls in high-energy sections. V3 maps only.");
                Dropdown("Wall Placement", AutoMapperSettings.WallPlacements, S.WallPlacement, i =>
                {
                    S.WallPlacement = i;
                    Changed();
                }, "Outside Grid: decorative side walls.\nInside Grid: single-lane obstacles where sufficient clearance exists.\nMixed: combines both modes. Inside walls require a full-song Audio run.");
                Toggle("Set NJS / Offset (BSMG JD)", S.SetNjsOffset, v => S.SetNjsOffset = v,
                    "After generating: set NJS and offset of the open difficulty so the jump distance is inside the BSMG range "
                    + "(Hard 23-30 m, Expert 21-27 m ...). Written to Info.dat when you save the map.");
                Toggle("Update Info Text", S.WriteInfoText, v => S.WriteInfoText = v,
                    "After generating: write the real note count (and NJS / JD) into this difficulty's information lines. "
                    + "Other lines, difficulties and characteristics are not touched.");
                Info("Improved generator: Max Speed, Max Double Speed, Double Threshold and the Map Settings toggles above only apply to the Original generator.");
            }
            Info("Press the same button again within 8 seconds. Existing objects may be replaced. Undo is not supported.");

            Header("Statistics");
            Button("Refresh Statistics", RefreshStatistics, "Read-only statistics of the current difficulty.");
            Button("Check Map", OnCheck, "Quality check of the open difficulty: crossovers, doubles, parity, vision blocks, "
                + "NPS and JD against the BSMG ranges. The result is also appended to Plugins\\AutoMapper\\check-log.txt.");
            statsText = CreateText(content, "Press 'Refresh Statistics'.", 11f, TextAlignmentOptions.TopLeft);
            statsText.enableAutoSizing = false;
            statsText.textWrappingMode = TextWrappingModes.Normal;
            statsText.overflowMode = TextOverflowModes.Overflow;
            RefreshStatistics();
            Button("Reset Settings", OnResetSettings, "Reset all options to the original AutoMapper defaults (window size and position are kept).");
            Button("Reset Window", ResetWindowPosition, "Restore the default window size and position.");
        }

        // ------------------------------------------------------------------ classic panel (1:1 original layout)

        /// <summary>
        /// Original AutoMapper controls, arranged in separate layout rows.
        /// </summary>
        private void BuildClassicPanel()
        {
            Header("Algorithm");
            audioButton = ActionButton("Audio", OnAudio,
                "Generate the map from the audio (inside the Audio Range).");
            mapButton = ActionButton("Map", OnMap,
                "Remap the existing notes, or the selected notes (whole section).");
            lightButton = ActionButton("Light", OnLight,
                "Generate lights from the existing notes, or the selected notes.");
            Header("Audio Settings");
            Numeric("Max Speed", () => S.MaxSpeed, v => S.MaxSpeed = v,
                "Minimum distance between two generated notes (beats). Default 0.125.");
            Numeric("Max Double Speed", () => S.MaxDoubleSpeed, v => S.MaxDoubleSpeed = v,
                "Removes doubles (gallops) when a single note is closer than this (beats). Default 0.333.");
            Numeric("Double Threshold", () => S.DoubleThreshold, v => S.DoubleThreshold = v,
                "Onset strength (0-1) above which a double note is generated. Default 0.2.");
            Numeric("Onset Sensitivity", () => S.OnsetSensitivity, v => S.OnsetSensitivity = v,
                "Threshold multiplier of the onset average. Higher = fewer notes. Default 1.3.");
            Numeric("Indistinguishable Range", () => S.IndistinguishableRange,
                v => S.IndistinguishableRange = v,
                "Immunity period after an onset. Higher = shorter immunity = more onsets. Default 0.003.");
            Header("Audio Range");
            Numeric("Min", () => S.AudioRangeMin, v => S.AudioRangeMin = v,
                "Audio Range start (beat). Notes are only generated / replaced inside the range.");
            Numeric("Max", () => S.AudioRangeMax, v => S.AudioRangeMax = v,
                "Audio Range end (beat).");
            Header("Map Settings");
            Toggle("Wrist Limiter", S.WristLimiter, v => S.WristLimiter = v,
                "Removes extreme wrist rotation.");
            Toggle("Timing Only", S.TimingOnly, v => S.TimingOnly = v,
                "Only dot notes, all bottom left (timing only).");
            Toggle("Bottom Row Only", S.BottomRowOnly, v => S.BottomRowOnly = v,
                "All notes are generated on the bottom row.");
            Toggle("Up and Down Only", S.UpDownOnly, v => S.UpDownOnly = v,
                "Only up and down cut directions (still with flow).");
            Toggle("Randomize Line", S.RandomizeLine, v => S.RandomizeLine = v,
                "Randomises the line index of each note.");
            Toggle("Fused Only", S.FusedOnly, v => S.FusedOnly = v,
                "Double notes are generated on the same line and layer.");
            Header("Light");
            Dropdown("Lighting Mode", AutoMapperSettings.LightingModes, S.LightingMode, i => { S.LightingMode = i; Changed(); Build(); }, "Auto selects GLS color groups when available; V2 uses basic lights. GLS uses connected color states.");
            Numeric("Speed", () => S.LightColorSwap, v => S.LightColorSwap = v,
                "Light: colour switches every x beats. Default 4.");
            Numeric("Offset", () => S.LightColorOffset, v => S.LightColorOffset = v,
                "Light: offset of the colour switch from the first note (beats). Default 0.");
            Numeric("Boost", () => S.LightColorBoostSwap, v => S.LightColorBoostSwap = v,
                "Light: boost turns on/off every x beats. Default 8.");
            bool gls = S.LightingMode == 2 || (S.LightingMode == 0 && BeatSaberSongContainer.Instance.Map.MajorVersion == 3 && GroupLighting.GroupIds(GroupLighting.Descriptor()).Length > 0);
            if (gls)
            {
                Toggle("Smooth Transitions", S.GlsSmooth, v => S.GlsSmooth = v, "Smooth Transitions");
                Numeric("GLS Brightness (0–1)", () => S.GlsBrightness, v => S.GlsBrightness = Mathf.Clamp01(v), "GLS Brightness (0–1)");
            }
            else Toggle("Use Chroma", S.LightUseChroma, v => S.LightUseChroma = v,
                "Generate Chroma light colours from the audio onsets.");
            Toggle("Ignore Bombs", S.LightIgnoreBombs, v => S.LightIgnoreBombs = v,
                "Skip bombs while generating lights.");
            Toggle("Nerf Strobes", S.LightNerfStrobes, v => S.LightNerfStrobes = v,
                "Reduce fast colour swaps and strobe spam.");
            Toggle("Use Boost Events", S.LightUseBoostEvents, v => S.LightUseBoostEvents = v,
                "Toggle boost events (every 'Boost' beats).");
        }

        private Button ActionButton(string text, Action onClick, string tooltip)
        {
            var row = Row(28f);
            var button = UnityEngine.Object.Instantiate(PersistentUI.Instance.ButtonPrefab, row);
            Stretch((RectTransform)button.transform, Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
            button.name = text;
            button.SetText(Loc.T(text));
            button.Text.enableAutoSizing = true;
            button.Text.fontSizeMin = 9f;
            button.Text.fontSizeMax = 12f;
            button.Text.overflowMode = TextOverflowModes.Ellipsis;
            button.Text.fontSize = 12f;
            button.Button.onClick.AddListener(() => onClick());
            AddTooltip(button.gameObject, tooltip);
            return button.Button;
        }

        private void Numeric(string text, Func<float> get, Action<float> set, string tooltip)
        {
            var row = Row(28f);
            RowLabel(row, text, tooltip);

            var input = UnityEngine.Object.Instantiate(PersistentUI.Instance.TextInputPrefab, row);
            Stretch((RectTransform)input.transform, new Vector2(0.65f, 0f), Vector2.one, new Vector2(4f, 2f), new Vector2(-4f, -2f));
            var image = input.GetComponent<Image>();
            if (image != null) image.pixelsPerUnitMultiplier = 3f;

            AddTooltip(input.gameObject, tooltip);
            var field = input.InputField;
            field.SetTextWithoutNotify(Format(get(), false));
            field.onFocusSelectAll = false;
            if (field.textComponent != null)
            {
                field.textComponent.alignment = TextAlignmentOptions.Left;
                field.textComponent.fontSize = 10f;
            }

            // Like the original, valid values apply while typing; they are validated and saved when editing ends.
            field.onValueChanged.AddListener(t =>
            {
                if (TryParse(t, out var v))
                {
                    set(v);
                    S.ApplyToOptions();
                }
            });
            field.onEndEdit.AddListener(_ =>
            {
                S.ApplyToOptions();
                Changed();
                field.SetTextWithoutNotify(Format(get(), false));
            });

            if (field.GetComponent<DisableActionsField>() == null) field.gameObject.AddComponent<DisableActionsField>();
        }

        // ------------------------------------------------------------------ actions

        private string pendingAction;
        private float pendingUntil;
        private bool Confirm(string action)
        {
            if (pendingAction == action && Time.unscaledTime <= pendingUntil)
            {
                pendingAction = null;
                return true;
            }
            pendingAction = action;
            pendingUntil = Time.unscaledTime + 8f;
            SetStatus("Press the same button again within 8 seconds. Existing objects may be replaced. Undo is not supported.");
            return false;
        }

        private void OnAudio()
        {
            if (busy || !Confirm("Audio")) return;
            MappingActions.AudioJob job;
            try
            {
                job = MappingActions.BeginAudio();
            }
            catch (Exception e)
            {
                Fail("Audio", e);
                return;
            }

            SetBusy(true, "Analysing audio...");
            var progress = 0f;
            var task = Task.Run(() => MappingActions.AnalyseAudio(job, p => progress = p));
            runner.Watch(task, () => progress, () =>
            {
                try
                {
                    if (task.IsFaulted) throw task.Exception?.GetBaseException() ?? new Exception("Audio analysis failed.");
                    SetStatus(MappingActions.FinishAudio(job));
                    RefreshStatistics(false);
                }
                catch (Exception e)
                {
                    Fail("Audio", e);
                }
                finally
                {
                    SetBusy(false, null);
                }
            });
        }

        private void OnMap() => RunNow("Map", MappingActions.Map);

        private void OnLight() => RunNow("Light", MappingActions.Light);

        private void RunNow(string name, Func<string> action)
        {
            if (busy || !Confirm(name)) return;
            try
            {
                SetStatus(action());
                RefreshStatistics(false);
            }
            catch (Exception e)
            {
                Fail(name, e);
            }
        }

        private void Fail(string name, Exception e)
        {
            Debug.LogError($"{Plugin.LogPrefix}{name} failed: {e}");
            SetStatus(Loc.F("{0} failed: {1}", Loc.T(name), Loc.T(e.Message)));
            SetProgress(0f);
        }

        private void SetBusy(bool value, string status)
        {
            busy = value;
            foreach (var b in new[] { audioButton, mapButton, lightButton })
                if (b != null) b.interactable = !value;
            if (status != null) SetStatus(status);
            SetProgress(value ? 0f : 1f);
        }

        private void OnResetSettings()
        {
            if (busy) return;
            SettingsStore.ResetToDefaults();
            Build();
            SetStatus("Settings reset to the original defaults.");
        }

        private void RefreshStatistics() => RefreshStatistics(true);

        private void OnCheck()
        {
            if (statsText == null) return;
            try
            {
                statsText.text = MapStatistics.Build() + ("\n\n<b>" + Loc.T("Check") + "</b>\n") + MapStatistics.BuildCheck(true);
                SetStatus("Check done (also written to check-log.txt).");
            }
            catch (Exception e)
            {
                Debug.LogError($"{Plugin.LogPrefix}Check failed: {e}");
                SetStatus("Check failed - see the ChroMapper log.");
            }
        }

        private void RefreshStatistics(bool updateStatus)
        {
            if (statsText == null) return;
            try
            {
                statsText.text = MapStatistics.Build();
                if (!updateStatus && S.Generator == 1) statsText.text += ("\n\n<b>" + Loc.T("Check") + "</b>\n") + MapStatistics.BuildCheck(false);
                if (updateStatus) SetStatus("Statistics updated.");
            }
            catch (Exception e)
            {
                Debug.LogError($"{Plugin.LogPrefix}Statistics failed: {e}");
                statsText.text = Loc.T("Statistics failed - see the ChroMapper log.");
            }
        }

        internal void SetStatus(string text)
        {
            if (statusText != null) statusText.text = Loc.T(text);
        }

        internal void SetProgress(float value)
        {
            if (progressFill != null) progressFill.fillAmount = Mathf.Clamp01(value);
        }

        private static void Changed() => SettingsStore.Save();

        // ------------------------------------------------------------------ controls

        private RectTransform Row(float height = RowHeight)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(LayoutElement));
            var rect = (RectTransform)go.transform;
            rect.SetParent(content, false);
            var element = go.GetComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            return rect;
        }

        private TextMeshProUGUI RowLabel(RectTransform row, string text, string tooltip)
        {
            var label = CreateText(row, text, 12f, TextAlignmentOptions.MidlineLeft);
            label.textWrappingMode = TextWrappingModes.Normal;
            Stretch(label.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(4f, 0f), new Vector2(-4f, 0f));
            if (!string.IsNullOrEmpty(tooltip))
            {
                label.raycastTarget = true;
                AddTooltip(label.gameObject, tooltip);
            }

            return label;
        }

        private void Header(string text)
        {
            var row = Row(24f);
            var label = CreateText(row, text, 14f, TextAlignmentOptions.BottomLeft);
            label.color = HeaderColor;
            label.fontStyle = FontStyles.Bold;
            Stretch(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 0f), Vector2.zero);
        }

        private void Info(string text)
        {
            var label = CreateText(content, text, 11f, TextAlignmentOptions.TopLeft);
            label.color = new Color(0.75f, 0.75f, 0.75f);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.enableAutoSizing = false;
            label.overflowMode = TextOverflowModes.Overflow;
        }

        private void Button(string text, Action onClick, string tooltip)
        {
            var row = Row(28f);
            var button = UnityEngine.Object.Instantiate(PersistentUI.Instance.ButtonPrefab, row);
            Stretch((RectTransform)button.transform, Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
            button.name = text;
            button.SetText(Loc.T(text));
            button.Text.enableAutoSizing = true;
            button.Text.fontSizeMin = 9f;
            button.Text.fontSizeMax = 12f;
            button.Text.overflowMode = TextOverflowModes.Ellipsis;
            button.Text.fontSize = 12f;
            button.Button.onClick.AddListener(() => onClick());
            AddTooltip(button.gameObject, tooltip);
        }

        private void Dropdown(string label, IList<string> options, int index, Action<int> onChanged, string tooltip)
        {
            var row = Row();
            RowLabel(row, label, tooltip);
            var dropdown = UnityEngine.Object.Instantiate(PersistentUI.Instance.DropdownPrefab, row);
            Stretch((RectTransform)dropdown.transform, new Vector2(0.65f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            AddTooltip(dropdown.gameObject, tooltip);
            dropdown.SetOptions(new List<string>(System.Linq.Enumerable.Select(options, Loc.T)));
            dropdown.Dropdown.SetValueWithoutNotify(Mathf.Clamp(index, 0, options.Count - 1));
            dropdown.Dropdown.onValueChanged.AddListener(i => onChanged(i));
        }

        private void Toggle(string label, bool value, Action<bool> onChanged, string tooltip, bool enabled = true)
        {
            var row = Row();
            var text = RowLabel(row, label, tooltip);
            if (!enabled) text.color = new Color(0.5f, 0.5f, 0.5f);

            var toggle = CreateToggle(row);
            AddTooltip(toggle.gameObject, tooltip);
            var rect = (RectTransform)toggle.transform;
            rect.localScale = Vector3.one;
            rect.anchorMin = rect.anchorMax = new Vector2(0.65f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(16f, 16f);
            rect.anchoredPosition = Vector2.zero; // left edge of the control column

            toggle.SetIsOnWithoutNotify(value && enabled);
            toggle.interactable = enabled;
            toggle.onValueChanged.AddListener(v =>
            {
                onChanged(v);
                S.ApplyToOptions();
                Changed();
            });
        }

        /// <summary>
        /// Creates a compact checkbox without inherited labels or listeners.
        /// </summary>
        private Toggle CreateToggle(RectTransform parent)
        {
            var go = new GameObject("Toggle", typeof(RectTransform), typeof(Image), typeof(Toggle));
            go.transform.SetParent(parent, false);
            var background = go.GetComponent<Image>();
            background.sprite = PersistentUI.Instance.Sprites.Background;
            background.type = Image.Type.Sliced;
            background.color = Color.white;

            var mark = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            var markRect = (RectTransform)mark.transform;
            markRect.SetParent(go.transform, false);
            Stretch(markRect, new Vector2(0.25f, 0.25f), new Vector2(0.75f, 0.75f), Vector2.zero, Vector2.zero);
            var markImage = mark.GetComponent<Image>();
            markImage.color = new Color(0.2f, 0.2f, 0.2f);

            var toggle = go.GetComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.graphic = markImage;
            return toggle;
        }

        // ------------------------------------------------------------------ helpers

        private TextMeshProUGUI CreateText(Transform parent, string text, float size, TextAlignmentOptions align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9f;
            tmp.fontSizeMax = size;
            tmp.raycastTarget = false;
            tmp.richText = true;
            tmp.text = Loc.T(text);
            return tmp;
        }

        private static void AddTooltip(GameObject go, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var tooltip = go.GetComponent<Tooltip>();
            if (tooltip == null) tooltip = go.AddComponent<Tooltip>();
            tooltip.TooltipOverride = Loc.T(text);
        }

        private static void Stretch(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.localScale = Vector3.one;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static string Format(float value, bool integer) =>
            integer
                ? Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture)
                : value.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Accepts "1.5" and "1,5".</summary>
        private static bool TryParse(string text, out float value) =>
            float.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value);
    }
}
