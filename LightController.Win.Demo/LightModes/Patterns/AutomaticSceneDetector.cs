using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LightController.Win.Demo.LightModes.Model;
using NAudio.Dsp;
using NAudio.Wave;

namespace LightController.Win.Demo.LightModes.Patterns
{
    public static class AutomaticSceneDetector
    {
        private const int FftSize = 2048;
        private const int FftBits = 11;
        private const int ComparisonSeconds = 3;
        private const int MinimumSceneSeconds = 6;
        private const double MinimumChange = 0.045;

        public static List<CarolModel> Generate(string path, Random random, double sensitivity = 1.0)
        {
            ArgumentNullException.ThrowIfNull(random);
            if (!double.IsFinite(sensitivity) || sensitivity < 0.1 || sensitivity > 10.0)
            {
                throw new ArgumentOutOfRangeException(nameof(sensitivity), "Scene detection sensitivity must be between 0.1 and 10.0.");
            }

            double minimumChange = MinimumChange / sensitivity;
            List<double[]> features = ReadFeatures(path, out double featureSeconds);
            var scores = new List<(int Index, double Score)>();
            for (int time = ComparisonSeconds; time + ComparisonSeconds <= features.Count; time++)
            {
                double score = 0;
                for (int feature = 0; feature < 4; feature++)
                {
                    double before = 0;
                    double after = 0;
                    for (int offset = 0; offset < ComparisonSeconds; offset++)
                    {
                        before += features[time - offset - 1][feature];
                        after += features[time + offset][feature];
                    }

                    score += Math.Abs(after - before) / ComparisonSeconds * (feature == 3 ? 0.1 : 0.3);
                }

                scores.Add((time, score));
            }

            var candidates = new List<(int Index, double Score)>();
            for (int i = 0; i < scores.Count; i++)
            {
                if (scores[i].Score >= minimumChange &&
                    (i == 0 || scores[i].Score > scores[i - 1].Score) &&
                    (i == scores.Count - 1 || scores[i].Score >= scores[i + 1].Score))
                {
                    candidates.Add(scores[i]);
                }
            }

            var boundaries = new List<double> { 0 };
            foreach (var candidate in candidates.OrderByDescending(c => c.Score))
            {
                double seconds = candidate.Index * featureSeconds;
                if (seconds < MinimumSceneSeconds || features.Count - candidate.Index < ComparisonSeconds ||
                    boundaries.Any(b => Math.Abs(b - seconds) < MinimumSceneSeconds))
                {
                    continue;
                }

                boundaries.Add(seconds);
            }

            boundaries.Sort();
            var scenes = new List<CarolModel>();
            int previousPalette = 0;
            int previousEffect = -1;
            MusicEffect[] effects = Enum.GetValues<MusicEffect>();
            foreach (double time in boundaries)
            {
                int palette = random.Next(1, MusicFrameGenerator.MaxPalette + (previousPalette == 0 ? 1 : 0));
                if (palette >= previousPalette && previousPalette != 0) palette++;
                int effectIndex = random.Next(effects.Length - (previousEffect < 0 ? 0 : 1));
                if (previousEffect >= 0 && effectIndex >= previousEffect) effectIndex++;

                scenes.Add(new CarolModel { TimeCode = time, Mode = palette, Effect = effects[effectIndex] });
                previousPalette = palette;
                previousEffect = effectIndex;
            }

            return scenes;
        }

        public static string SaveProfile(string musicPath, IReadOnlyList<CarolModel> scenes)
        {
            string path = Path.GetFullPath($"{Path.GetFileNameWithoutExtension(musicPath)}.generated-{Guid.NewGuid():N}.txt");
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            using (var writer = new StreamWriter(stream))
            {
                foreach (CarolModel scene in scenes)
                {
                    writer.WriteLine(FormattableString.Invariant($"{scene.TimeCode:R},{scene.Mode},-1,{scene.Effect}"));
                }
            }

            return path;
        }

        private static List<double[]> ReadFeatures(string path, out double featureSeconds)
        {
            var features = new List<double[]>();
            using (var audio = new AudioFileReader(path))
            {
                int channels = audio.WaveFormat.Channels;
                int sampleRate = audio.WaveFormat.SampleRate;
                featureSeconds = Math.Ceiling((double)sampleRate / FftSize) * FftSize / sampleRate;
                float[] samples = new float[FftSize * channels];
                var spectrum = new Complex[FftSize];
                var bandEnergy = new double[3];
                double previousRms = 0;
                int onsets = 0;
                int framesInSecond = 0;
                int blocks = 0;
                int count;
                while ((count = audio.Read(samples, 0, samples.Length)) > 0)
                {
                    int frames = count / channels;
                    double sum = 0;
                    for (int channel = 0; channel < channels; channel++)
                    {
                        Array.Clear(spectrum, 0, spectrum.Length);
                        for (int i = 0; i < frames; i++)
                        {
                            float sample = samples[i * channels + channel];
                            sum += sample * sample;
                            spectrum[i].X = (float)(sample * FastFourierTransform.HannWindow(i, FftSize));
                        }

                        FastFourierTransform.FFT(true, FftBits, spectrum);
                        for (int i = 1; i < FftSize / 2; i++)
                        {
                            double frequency = (double)i * sampleRate / FftSize;
                            int band = frequency < 250 ? 0 : frequency < 2000 ? 1 : 2;
                            bandEnergy[band] += (spectrum[i].X * spectrum[i].X + spectrum[i].Y * spectrum[i].Y) / channels;
                        }
                    }

                    double rms = Math.Sqrt(sum / count);
                    if (rms > 0.025 && rms > previousRms * 1.6)
                    {
                        onsets++;
                    }

                    previousRms = rms;
                    framesInSecond += frames;
                    blocks++;
                    if (framesInSecond >= sampleRate)
                    {
                        AddFeatures(features, bandEnergy, blocks, onsets, (double)framesInSecond / sampleRate);
                        Array.Clear(bandEnergy, 0, bandEnergy.Length);
                        framesInSecond = 0;
                        blocks = 0;
                        onsets = 0;
                    }
                }

                if (blocks > 0)
                {
                    AddFeatures(features, bandEnergy, blocks, onsets, (double)framesInSecond / sampleRate);
                }
            }

            return features;
        }

        private static void AddFeatures(List<double[]> features, double[] energy, int blocks, int onsets, double seconds)
        {
            var values = new double[4];
            for (int band = 0; band < 3; band++)
            {
                double decibels = 10 * Math.Log10(Math.Max(1e-8, energy[band] / blocks));
                values[band] = Math.Clamp((decibels + 80) / 80, 0, 1);
            }

            values[3] = Math.Min(1, onsets / seconds / 4);
            features.Add(values);
        }
    }
}
