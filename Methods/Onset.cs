using AutoMapper.Items;
using AutoMapper.Onset;
using Beatmap.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AutoMapper.Methods
{
    internal class Onset
    {
        static public AudioAnalysis audioAnalysis = new AudioAnalysis();

        static public List<(float, float)> GetOnsets(float[] monoSamples, int sampleRate, float bpm)
        {
            var results = new List<(float beat, float onset)>();

            try
            {
                AnalyseSong(monoSamples, sampleRate, 0);
                var onsets = audioAnalysis.GetOnsets().ToList();

                int number = 0;
                // Original: 0.125 for .mp3, else 0.05. ChroMapper songs are .ogg/.egg, so the original always used 0.05.
                double offset = 0.05;
                double milisec = audioAnalysis.GetTimePerSample();

                foreach (var onset in onsets)
                {
                    number++;
                    if (onset >= 0.01)
                    {
                        double time = number * milisec; // Get the time for the current onset
                        double beat = (time * bpm / 60) - offset; // Convert the time into beat
                        results.Add(((float)beat, onset));
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[AutoMapper] Onset analysis failed: " + e);
            }
            finally
            {
                audioAnalysis.DisposeAudioAnalysis();
            }

            return results;
        }

        /// <summary>
        /// Original 1:1 audio-to-map path (Loloppe 1.1.14): onsets of the whole song -> timings -> NoteGenerator.
        /// Returned note times are in song-BPM beats (the caller converts them to JsonTime for BPM changes).
        /// </summary>
        static public List<BaseNote> GetMap(float[] monoSamples, int sampleRate, float bpm)
        {
            return GetMapFromOnsets(GetMapOnsets(monoSamples, sampleRate, bpm), bpm);
        }

        /// <summary>Original onset list used by GetMap (song-BPM beats, strength normalized min..max).</summary>
        static public List<(double beat, float onset)> GetMapOnsets(float[] monoSamples, int sampleRate, float bpm)
        {
            var onsets = new List<(double beat, float onset)>();

            // Original: 0.125 for .mp3, else 0.05. ChroMapper songs are .ogg/.egg, so the original always used 0.05.
            double offset = 0.05;

            try
            {
                // 0 = Average between 0 and Max. 1 = Average between Min and Max
                // indistinguishableRange = Modify the number of set of samples to ignore after an onset
                AnalyseSong(monoSamples, sampleRate, 1);

                // Convert SampleSize and SampleRate into time
                double milisec = audioAnalysis.GetTimePerSample();
                int number = 0;
                foreach (float onset in audioAnalysis.GetOnsets())
                {
                    number++;
                    if (onset >= 0.01)
                    {
                        double time = number * milisec; // Get the time for the current onset
                        onsets.Add(((time * bpm / 60) - offset, onset)); // Convert the time into beat
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[AutoMapper] Onset analysis failed: " + e);
                return new List<(double beat, float onset)>();
            }
            finally
            {
                audioAnalysis.DisposeAudioAnalysis();
            }

            return onsets;
        }

        /// <summary>
        /// The original timing selection (Max Speed, Double Threshold, Max Double Speed) followed by the original
        /// NoteGenerator. Shared by the Original and the Enhanced audio analysis.
        /// </summary>
        /// <param name="onsets">Onsets in song-BPM beats with a strength of 0..1, sorted by beat.</param>
        static public List<BaseNote> GetMapFromOnsets(List<(double beat, float onset)> onsets, float bpm)
        {
            List<float> timings = new List<float>();
            double lastBeat = -1;
            double lastOnset = -1;
            bool wasDouble = false;

            try
            {
                foreach (var (beat, onset) in onsets)
                {
                    // If it match, get timing and create a new note with it
                    if (onset >= 0.01)
                    {
                        if (beat - lastBeat >= Options.Mapper.MaxSpeed)
                        {
                            // Add a new timing
                            timings.Add((float)beat);

                            if (onset >= Options.Mapper.DoubleThreshold)
                            {
                                // Add another timing to create a double note on same beat
                                timings.Add((float)beat);
                                wasDouble = true;
                            }
                            else
                            {
                                // New timing wasn't a double
                                wasDouble = false;
                            }

                            lastBeat = beat;
                            lastOnset = onset;
                        }
                        else
                        {
                            if (onset > lastOnset) // Higher onset take priority
                            {
                                // Modify the timing of the last note
                                timings.Remove(timings.Last());
                                timings.Add((float)beat);

                                if (wasDouble)
                                {
                                    // Modify the timing of the last double note to match the current new timing
                                    timings[timings.Count - 2] = (float)beat;
                                }
                                else if (onset >= Options.Mapper.DoubleThreshold)
                                {
                                    // Add a new timing to create a double since last timing wasn't a double
                                    timings.Add((float)beat);
                                    wasDouble = true;
                                }

                                lastBeat = beat;
                                lastOnset = onset;
                            }
                        }
                    }
                }

                // Find double on same beat with note closer than DOUBLE_LIMITER before or after the double and remove a note of the double (to fix burst issue)
                for (int i = 2; i < timings.Count - 1; i++)
                {
                    if (timings[i - 1] == timings[i] && (timings[i - 1] - timings[i - 2] <= Options.Mapper.MaxDoubleSpeed || timings[i + 1] - timings[i] <= Options.Mapper.MaxDoubleSpeed))
                    {
                        timings.RemoveAt(i);
                        i--;
                    }
                }

                if (timings.Count == 0) return new List<BaseNote>();

                // Method to generate the map pattern
                return NoteGenerator.AutoMapper(timings, bpm, 1, null, null);
            }
            catch (Exception e)
            {
                Debug.LogError("[AutoMapper] Note generation failed: " + e);
                return new List<BaseNote>();
            }
        }

        static void AnalyseSong(float[] monoSamples, int sampleRate, int type)
        {
            // Load the audio data (provided by ChroMapper's loaded AudioClip)
            audioAnalysis.LoadAudioFromSamples(monoSamples, sampleRate);
            // Find the onsets
            audioAnalysis.DetectOnsets(Options.Mapper.OnsetSensitivity, Options.Mapper.IndistinguishableRange);
            // Normalize the intensity of the onsets
            audioAnalysis.NormalizeOnsets(type);
        }
    }
}
