using System;
using System.Collections.Generic;
using NAudio.Wave;

namespace LightController.Win.Demo.LightModes.Patterns
{
    public sealed class MusicTimeline
    {
        private const double TargetWindowSeconds = 0.02;
        private readonly List<double> levels = new List<double>();
        private readonly List<double> pulses = new List<double>();
        private readonly double windowSeconds;

        public MusicTimeline(string path)
        {
            using (var audio = new AudioFileReader(path))
            {
                int windowFrames = Math.Max(1, (int)(audio.WaveFormat.SampleRate * TargetWindowSeconds));
                this.windowSeconds = (double)windowFrames / audio.WaveFormat.SampleRate;
                float[] buffer = new float[windowFrames * audio.WaveFormat.Channels];
                double envelope = 0;
                double average = 0;
                double lastOnset = double.NegativeInfinity;
                int count;
                while ((count = audio.Read(buffer, 0, buffer.Length)) > 0)
                {
                    double sum = 0;
                    for (int i = 0; i < count; i++)
                    {
                        sum += buffer[i] * buffer[i];
                    }

                    double rms = Math.Sqrt(sum / count);
                    double time = this.levels.Count * this.windowSeconds;
                    if (rms > 0.025 && rms > average * 1.6 && time - lastOnset >= 0.2)
                    {
                        lastOnset = time;
                    }

                    average += (rms - average) * 0.04;
                    double target = Math.Min(1, Math.Sqrt(rms) * (1 + 0.5 * rms));
                    envelope += (target - envelope) * (target > envelope ? 0.5 : 0.08);
                    this.levels.Add(envelope);
                    this.pulses.Add(Math.Exp(-(time - lastOnset) / 0.15));
                }
            }
        }

        public (double Level, double Pulse) At(double seconds)
        {
            if (this.levels.Count == 0 || seconds < 0 || seconds >= this.levels.Count * this.windowSeconds)
            {
                return (0, 0);
            }

            int index = (int)(seconds / this.windowSeconds);
            return (this.levels[index], this.pulses[index]);
        }
    }
}
