using System;
using UnityEngine;

namespace AutoMapper.Core
{
    /// <summary>
    /// Provides the song's audio as mono PCM, read from the AudioClip that ChroMapper has already loaded
    /// (BeatSaberSongContainer.Instance.LoadedSong). Works for every audio format ChroMapper can open and needs no
    /// external decoder. Must be called on Unity's main thread (AudioClip.GetData). The result is cached per clip.
    /// </summary>
    internal static class SongAudio
    {
        internal readonly struct MonoAudio
        {
            internal MonoAudio(float[] samples, int sampleRate)
            {
                Samples = samples;
                SampleRate = sampleRate;
            }

            internal float[] Samples { get; }
            internal int SampleRate { get; }
            internal float LengthSeconds => SampleRate > 0 && Samples != null ? (float)Samples.Length / SampleRate : 0f;
        }

        private static AudioClip cachedClip;
        private static MonoAudio cached;

        internal static MonoAudio GetMono()
        {
            var container = BeatSaberSongContainer.Instance;
            var clip = container != null ? container.LoadedSong : null;
            if (clip == null) throw new InvalidOperationException("No song audio is loaded in ChroMapper.");

            if (clip == cachedClip && cached.Samples != null) return cached;

            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();

            var channels = Math.Max(1, clip.channels);
            var frames = clip.samples;
            var interleaved = new float[frames * channels];
            if (!clip.GetData(interleaved, 0))
                throw new InvalidOperationException("ChroMapper's AudioClip did not return sample data.");

            // Average all channels (the original plugin averaged left and right the same way).
            var mono = new float[frames];
            if (channels == 1)
            {
                Array.Copy(interleaved, mono, frames);
            }
            else
            {
                var inv = 1f / channels;
                for (var i = 0; i < frames; i++)
                {
                    var sum = 0f;
                    var offset = i * channels;
                    for (var c = 0; c < channels; c++) sum += interleaved[offset + c];
                    mono[i] = sum * inv;
                }
            }

            cachedClip = clip;
            cached = new MonoAudio(mono, clip.frequency);
            return cached;
        }

        internal static void ClearCache()
        {
            cachedClip = null;
            cached = default;
        }
    }
}
