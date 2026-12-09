using System;
using System.Collections.Generic;

namespace AutoMapper.Audio
{
    /// <summary>
    /// Enhanced onset detection for mapping (AutoMapper's improvement over the original single-band spectral flux).
    ///
    /// - Mono audio is decimated to ~22 kHz, analysed with a Hann-windowed 2048-point FFT and a 256-sample hop (~11.6 ms).
    /// - Log-compressed spectral flux is measured separately in four bands: Kick (30-150 Hz), Snare/Body (150-3500 Hz),
    ///   Hats (6-11 kHz) and Full (30-11 kHz). Each band is normalised by its 95th percentile and weighted, so kicks and
    ///   snares dominate and noisy hi-hats or pads do not create note spam.
    /// - Adaptive threshold: local mean (+-0.25 s) x Onset Sensitivity. Peaks must be local maxima.
    /// - The original "Indistinguishable Range" keeps its meaning (same immunity period as the original algorithm).
    /// - Times are calibrated to the real attack (+-3 ms on test signals; the original was ~5-16 ms off and used a fixed 0.05 beat shift).
    /// - Strength is normalised to 0..1 by the strongest peak, like the original, so "Double Threshold" works the same way.
    ///
    /// Pure managed code: no Unity calls, safe to run on a worker thread.
    /// </summary>
    internal static class EnhancedOnsetDetector
    {
        internal sealed class Result
        {
            /// <summary>Onset time in seconds and strength 0..1, sorted by time.</summary>
            internal readonly List<(double seconds, float strength)> Onsets = new List<(double, float)>();

            /// <summary>Kick / snare / hat share of each onset (0..1 each), same order as <see cref="Onsets"/>.</summary>
            internal readonly List<(float kick, float snare, float hat)> Bands = new List<(float, float, float)>();

            internal float FrameSeconds;
        }

        private const int N = 2048;
        private const int Hop = 256;
        private const double AttackPosition = 0.80; // calibrated, see Detect()

        // Kick, Snare/Body, Hats, Full
        private static readonly float[,] BandHz = { { 30f, 150f }, { 150f, 3500f }, { 6000f, 11000f }, { 30f, 11000f } };
        private static readonly float[] BandWeight = { 1.0f, 0.9f, 0.45f, 0.6f };

        internal static Result Detect(float[] mono, int sampleRate, float sensitivity, float indistinguishableRange,
            Action<float> progress = null, float minVolumeDb = -40f, float minStrength = 0.08f)
        {
            if (mono == null || mono.Length == 0) throw new ArgumentException("No audio samples.");
            if (sampleRate <= 0) throw new ArgumentException("Invalid sample rate.");
            if (sensitivity <= 0f) sensitivity = 1.3f;
            if (indistinguishableRange <= 0f) indistinguishableRange = 0.003f;

            // 1) Decimate to ~22 kHz (simple averaging is enough below 11 kHz for flux detection).
            var factor = Math.Max(1, (int)Math.Round(sampleRate / 22050.0));
            var rate = sampleRate / (float)factor;
            var count = mono.Length / factor;
            var x = new float[count];
            for (var i = 0; i < count; i++)
            {
                double sum = 0;
                var o = i * factor;
                for (var k = 0; k < factor; k++)
                {
                    var v = mono[o + k];
                    if (!float.IsNaN(v) && !float.IsInfinity(v)) sum += v;
                }

                x[i] = (float)(sum / factor);
            }

            var result = new Result { FrameSeconds = Hop / rate };
            if (count < N * 2) return result;

            var frames = 1 + (count - N) / Hop;
            var half = N / 2;
            const int bandCount = 4;
            var lo = new int[bandCount];
            var hi = new int[bandCount];
            for (var b = 0; b < bandCount; b++)
            {
                lo[b] = Math.Max(1, Math.Min(half, (int)Math.Ceiling(BandHz[b, 0] * N / rate)));
                hi[b] = Math.Max(lo[b] + 1, Math.Min(half + 1, (int)Math.Ceiling(BandHz[b, 1] * N / rate)));
            }

            var flux = new float[bandCount][];
            for (var b = 0; b < bandCount; b++) flux[b] = new float[frames];

            // 2) STFT + log spectral flux per band.
            var fft = new RadixTwoFft(N);
            var window = new float[N];
            for (var n = 0; n < N; n++) window[n] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * n / (N - 1)));
            var re = new float[N];
            var im = new float[N];
            var prev = new float[half + 1];
            var progressStep = Math.Max(1, frames / 50);

            for (var f = 0; f < frames; f++)
            {
                var start = f * Hop;
                for (var n = 0; n < N; n++)
                {
                    re[n] = x[start + n] * window[n];
                    im[n] = 0f;
                }

                fft.Forward(re, im);

                for (var k = 0; k <= half; k++)
                {
                    var mag = (float)Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
                    var l = (float)Math.Log(1.0 + 10.0 * mag);
                    var d = f == 0 ? 0f : Math.Max(0f, l - prev[k]);
                    prev[k] = l;
                    if (d <= 0f) continue;
                    for (var b = 0; b < bandCount; b++)
                        if (k >= lo[b] && k < hi[b]) flux[b][f] += d;
                }

                if (progress != null && f % progressStep == 0) progress(0.8f * f / frames);
            }

            // 3) Normalise each band and combine.
            var novelty = new float[frames];
            var share = new float[3][];
            for (var b = 0; b < 3; b++) share[b] = new float[frames];
            for (var b = 0; b < bandCount; b++)
            {
                var reference = Math.Max(1e-6f, Percentile(flux[b], 0.95f));
                for (var f = 0; f < frames; f++)
                {
                    var v = Math.Min(3f, flux[b][f] / reference) * BandWeight[b];
                    novelty[f] += v;
                    if (b < 3) share[b][f] = v;
                }
            }

            // 4) Adaptive threshold (local mean +-0.25 s) and peak picking.
            var radius = Math.Max(1, (int)Math.Round(0.25f / result.FrameSeconds));
            var prefix = new double[frames + 1];
            for (var f = 0; f < frames; f++) prefix[f + 1] = prefix[f] + novelty[f];

            // Same immunity period as the original: floor(window / range) windows of 1024 samples at the source rate.
            var originalWindow = 1024.0 / sampleRate;
            var immunitySeconds = Math.Floor(originalWindow / indistinguishableRange) * originalWindow;
            var immunityFrames = Math.Max(1, (int)Math.Round(immunitySeconds / result.FrameSeconds));

            var peaks = new List<(int frame, float height)>();
            var lastFrame = -1000000; // not int.MinValue: f - lastFrame would overflow
            for (var f = 1; f < frames - 1; f++)
            {
                var a = Math.Max(0, f - radius);
                var e = Math.Min(frames, f + radius + 1);
                var mean = (float)((prefix[e] - prefix[a]) / (e - a));
                var height = novelty[f] - mean * sensitivity;
                if (height <= 0f) continue;
                if (novelty[f] < novelty[f - 1] || novelty[f] < novelty[f + 1]) continue;

                if (f - lastFrame < immunityFrames)
                {
                    // Keep the stronger of two peaks inside the immunity period.
                    if (peaks.Count > 0 && height > peaks[peaks.Count - 1].height)
                    {
                        peaks[peaks.Count - 1] = (f, height);
                        lastFrame = f;
                    }

                    continue;
                }

                peaks.Add((f, height));
                lastFrame = f;
            }

            if (peaks.Count == 0) return result;

            var max = 0f;
            foreach (var p in peaks) max = Math.Max(max, p.height);
            max = Math.Max(max, 1e-6f);

            foreach (var (frame, height) in peaks)
            {
                // Frames move forward over the attack, so a new sound enters each window at its END. With log-compressed
                // flux the largest rise happens while the attack is still in the late part of the window: measured on
                // kick / snare / hat / piano test signals (44.1 and 48 kHz) at ~0.8 N after the window start (+-3 ms).
                var seconds = (frame * Hop + AttackPosition * N) / rate;
                if (height / max < minStrength) continue;
                // Gate on short local RMS, not the normalized spectral flux.
                int center = (int)(seconds * rate);
                int span = Math.Max(1, (int)(rate * 0.012f));
                int start = Math.Max(0, center - span), end = Math.Min(count, center + span);
                double power = 0;
                for (int k = start; k < end; k++) power += x[k] * (double)x[k];
                double rms = Math.Sqrt(power / Math.Max(1, end - start));
                if (rms < Math.Pow(10, minVolumeDb / 20.0)) continue;
                result.Onsets.Add((seconds, Math.Max(0.01f, height / max)));

                var total = Math.Max(1e-6f, share[0][frame] + share[1][frame] + share[2][frame]);
                result.Bands.Add((share[0][frame] / total, share[1][frame] / total, share[2][frame] / total));
            }

            progress?.Invoke(1f);
            return result;
        }

        private static float Percentile(float[] values, float q)
        {
            if (values.Length == 0) return 0f;
            var sorted = (float[])values.Clone();
            Array.Sort(sorted);
            return sorted[(int)((sorted.Length - 1) * q)];
        }
    }

    /// <summary>In-place iterative radix-2 complex FFT with precomputed twiddles and bit reversal.</summary>
    internal sealed class RadixTwoFft
    {
        private readonly int size;
        private readonly int[] reverse;
        private readonly float[] cos;
        private readonly float[] sin;

        internal RadixTwoFft(int n)
        {
            if (n < 2 || (n & (n - 1)) != 0) throw new ArgumentException("FFT size must be a power of two.");
            size = n;
            var bits = 0;
            while ((1 << bits) < n) bits++;
            reverse = new int[n];
            for (var i = 0; i < n; i++)
            {
                int r = 0, v = i;
                for (var b = 0; b < bits; b++)
                {
                    r = (r << 1) | (v & 1);
                    v >>= 1;
                }

                reverse[i] = r;
            }

            cos = new float[n / 2];
            sin = new float[n / 2];
            for (var k = 0; k < n / 2; k++)
            {
                cos[k] = (float)Math.Cos(-2 * Math.PI * k / n);
                sin[k] = (float)Math.Sin(-2 * Math.PI * k / n);
            }
        }

        internal void Forward(float[] re, float[] im)
        {
            for (var i = 0; i < size; i++)
            {
                var j = reverse[i];
                if (j <= i) continue;
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }

            for (var len = 2; len <= size; len <<= 1)
            {
                var halfLen = len >> 1;
                var step = size / len;
                for (var i = 0; i < size; i += len)
                {
                    for (var j = 0; j < halfLen; j++)
                    {
                        var wr = cos[j * step];
                        var wi = sin[j * step];
                        var a = i + j;
                        var b = a + halfLen;
                        var tr = wr * re[b] - wi * im[b];
                        var ti = wr * im[b] + wi * re[b];
                        re[b] = re[a] - tr;
                        im[b] = im[a] - ti;
                        re[a] += tr;
                        im[a] += ti;
                    }
                }
            }
        }
    }
}
