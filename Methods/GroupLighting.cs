using System;
using System.Collections.Generic;
using System.Linq;
using Beatmap.Base;
using Beatmap.Base.Customs;
using Beatmap.Enums;
using UnityEngine;

namespace AutoMapper.Core
{
    // Color-only GLS generator. Uses the environment/group API demonstrated by AutoLighterPlus.
    internal static class GroupLighting
    {
        internal static EnvironmentDescriptor Descriptor()
        {
            string environment = EnvironmentInfoHelper.GetCurrentEnvironment();
            return UnityEngine.Object.FindObjectsOfType<EnvironmentDescriptor>(true)
                .FirstOrDefault(d => d.gameObject.scene.isLoaded && d.gameObject.activeInHierarchy &&
                    (string.Equals(d.ID, environment, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(d.gameObject.scene.name, environment, StringComparison.OrdinalIgnoreCase)));
        }

        internal static int[] GroupIds(EnvironmentDescriptor descriptor) =>
            descriptor?.LightColorGroupEffectManager?.IdToEffect?.Where(g => g.Value != null && g.Value.Count > 0).Select(g => g.Key).OrderBy(id => id).ToArray()
                ?? Array.Empty<int>();

        internal static bool HasBasic(EnvironmentDescriptor descriptor) => descriptor != null &&
            descriptor.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<LightController>(true))
                .Any(light => light.Kind == LightController.LightKind.Basic);

        internal static List<BaseLightColorEventBoxGroup> Generate(List<BaseNote> notes, int[] ids, BaseDifficulty map, float end, AutoMapperSettings settings)
        {
            var groups = new List<BaseLightColorEventBoxGroup>();
            if (notes.Count == 0 || ids.Length == 0) return groups;
            float start = notes.Min(n => n.JsonTime);
            float interval = settings.LightNerfStrobes ? 2f : 1f;
            float swap = Math.Max(interval, settings.LightColorSwap);
            // Connected color states, rather than an on/off flash for every note.
            // One box per group per eight beats, with a sequence of brightness targets.
            var buckets = notes.GroupBy(n => (int)Math.Floor((n.JsonTime - start) / interval))
                .ToDictionary(g => g.Key, g => g.Count());
            int count = Math.Max(1, (int)Math.Ceiling((end - start) / interval));
            for (int lane = 0; lane < ids.Length; lane++)
            {
                int color = 0;
                for (int i = 0; i <= count; i += 8)
                {
                    float beat = start + i * interval;
                    if (beat > end) break;
                    var group = new BaseLightColorEventBoxGroup { JsonTime = beat, ID = ids[lane] };
                    var box = new BaseLightColorEventBox
                    {
                        IndexFilter = new BaseIndexFilter { Type = (int)IndexFilterType.Division, Param0 = 1, Param1 = 0 },
                        BeatDistribution = 0f, BeatDistributionType = (int)DistributionType.Wave, BrightnessDistribution = 0f
                    };
                    var points = new List<BaseLightColorBase>();
                    for (int j = i; j < i + 8 && start + j * interval <= end; j++)
                    {
                        float at = start + j * interval;
                        buckets.TryGetValue(j, out int density);
                        color = ((int)Math.Floor((at - start + settings.LightColorOffset) / swap) % 2 + 2 + lane % 2) % 2;
                        float brightness = Mathf.Clamp(.28f + density * .075f + ((j + lane) % 4 == 0 ? .18f : 0f), .25f, 1f) * settings.GlsBrightness;
                        points.Add(new BaseLightColorBase { JsonTime = at, RelativeJsonTime = at - beat, Color = color, Brightness = brightness, Frequency = 0, UsePrevious = 0, Easing = j == 0 || !settings.GlsSmooth ? (int)EaseType.None : (int)EaseType.Linear });
                    }
                    if (i + 8 > count && end > points.Last().JsonTime)
                        points.Add(new BaseLightColorBase { JsonTime = end, RelativeJsonTime = end - beat, Color = color, Brightness = .25f * settings.GlsBrightness, Frequency = 0, UsePrevious = 0, Easing = (int)EaseType.Linear });
                    box.Events = points.ToArray();
                    group.Boxes.Add(box);
                    foreach (var evt in box.Events) { evt.EventBoxData = box; evt.EventBoxGroupData = group; evt.BoxIndex = 0; }
                    group.ResortOrderedEvents(); group.SetMap(map); group.RecomputeSongBpmTime();
                    groups.Add(group);
                }
            }
            return groups.OrderBy(g => g.JsonTime).ThenBy(g => g.ID).ToList();
        }
    }
}
