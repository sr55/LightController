using System;
using NAudio.Wave;
using NAudio.WaveFormRenderer;

namespace LightController.Win.Demo.LightModes
{
    internal sealed class FrameAlignedAveragePeakProvider : IPeakProvider
    {
        private readonly float scale;
        private ISampleProvider provider;
        private float[] buffer;

        public FrameAlignedAveragePeakProvider(float scale)
        {
            this.scale = scale;
        }

        public void Init(ISampleProvider reader, int samplesPerPixel)
        {
            this.provider = reader;
            int channels = reader.WaveFormat.Channels;
            int alignedSamples = samplesPerPixel - samplesPerPixel % channels;
            this.buffer = new float[Math.Max(channels, alignedSamples)];
        }

        public PeakInfo GetNextPeak()
        {
            int count = this.provider.Read(this.buffer, 0, this.buffer.Length);
            if (count == 0)
            {
                return new PeakInfo(0, 0);
            }

            float sum = 0;
            for (int i = 0; i < count; i++)
            {
                sum += Math.Abs(this.buffer[i]);
            }

            float average = sum / count;
            return new PeakInfo(-average * this.scale, average * this.scale);
        }
    }
}
