using System;
using System.Collections.Generic;
using LightController.API.FrameData;

namespace LightController.Win.Demo.LightModes.Patterns
{
    public enum MusicEffect
    {
        Sparkle,
        Pulse,
        Chase,
        Meter
    }

    public sealed class RandomDensityState
    {
        private const int FramesPerSelection = 10;
        private int remainingFrames;
        private int previousLedCount;
        private int previousLedPercentage;
        private int enabledCount;
        private int offset;

        internal (int EnabledCount, int Offset) Next(int ledCount)
        {
            return this.Next(ledCount, 85);
        }

        internal (int EnabledCount, int Offset) Next(int ledCount, int ledPercentage)
        {
            ledPercentage = Math.Clamp(ledPercentage, 1, 100);
            if (this.remainingFrames == 0 || this.previousLedCount != ledCount || this.previousLedPercentage != ledPercentage)
            {
                int minimumCount = (int)((long)ledCount * ledPercentage / 100);
                this.enabledCount = ledPercentage == 100
                    ? ledCount
                    : (int)Random.Shared.NextInt64(minimumCount, (long)ledCount + 1);
                this.offset = Random.Shared.Next(ledCount);
                this.previousLedCount = ledCount;
                this.previousLedPercentage = ledPercentage;
                this.remainingFrames = FramesPerSelection;
            }

            this.remainingFrames--;
            return (this.enabledCount, this.offset);
        }
    }

    public static class MusicFrameGenerator
    {
        public const int MaxPalette = 14;

        public static List<Led> Generate(int ledCount, bool isRgbw, int palette, MusicEffect effect, double level, double pulse, double seconds, double beatsPerMinute, double beatOffsetSeconds)
        {
            return Generate(ledCount, isRgbw, palette, effect, level, pulse, seconds, beatsPerMinute, beatOffsetSeconds, 100);
        }

        public static List<Led> Generate(int ledCount, bool isRgbw, int palette, MusicEffect effect, double level, double pulse, double seconds, double beatsPerMinute, double beatOffsetSeconds, int ledPercentage)
        {
            if (ledCount <= 0) throw new ArgumentOutOfRangeException(nameof(ledCount));
            if (palette < 1 || palette > MaxPalette) throw new ArgumentOutOfRangeException(nameof(palette));
            if (!Enum.IsDefined(typeof(MusicEffect), effect)) throw new ArgumentOutOfRangeException(nameof(effect));
            if (ledPercentage < 0 || ledPercentage > 100) throw new ArgumentOutOfRangeException(nameof(ledPercentage));

            int enabledCount = (int)((long)ledCount * ledPercentage / 100);
            return GenerateFrame(ledCount, isRgbw, palette, effect, level, pulse, seconds, beatsPerMinute, beatOffsetSeconds, enabledCount, 0, false);
        }

        public static List<Led> GenerateRandomDensity(int ledCount, bool isRgbw, int palette, MusicEffect effect, double level, double pulse, double seconds, double beatsPerMinute, double beatOffsetSeconds)
        {
            return GenerateRandomDensity(ledCount, isRgbw, palette, effect, level, pulse, seconds, beatsPerMinute, beatOffsetSeconds, new RandomDensityState());
        }

        public static List<Led> GenerateRandomDensity(int ledCount, bool isRgbw, int palette, MusicEffect effect, double level, double pulse, double seconds, double beatsPerMinute, double beatOffsetSeconds, RandomDensityState densityState)
        {
            return GenerateRandomDensity(ledCount, isRgbw, palette, effect, level, pulse, seconds, beatsPerMinute, beatOffsetSeconds, densityState, 85);
        }

        public static List<Led> GenerateRandomDensity(int ledCount, bool isRgbw, int palette, MusicEffect effect, double level, double pulse, double seconds, double beatsPerMinute, double beatOffsetSeconds, RandomDensityState densityState, int ledPercentage)
        {
            if (ledCount <= 0) throw new ArgumentOutOfRangeException(nameof(ledCount));
            if (palette < 1 || palette > MaxPalette) throw new ArgumentOutOfRangeException(nameof(palette));
            if (!Enum.IsDefined(typeof(MusicEffect), effect)) throw new ArgumentOutOfRangeException(nameof(effect));
            if (ledPercentage < 0 || ledPercentage > 100) throw new ArgumentOutOfRangeException(nameof(ledPercentage));
            ArgumentNullException.ThrowIfNull(densityState);

            (int enabledCount, int offset) = densityState.Next(ledCount, ledPercentage);
            return GenerateFrame(ledCount, isRgbw, palette, effect, level, pulse, seconds, beatsPerMinute, beatOffsetSeconds, enabledCount, offset, true);
        }

        private static List<Led> GenerateFrame(int ledCount, bool isRgbw, int palette, MusicEffect effect, double level, double pulse, double seconds, double beatsPerMinute, double beatOffsetSeconds, int enabledCount, int offset, bool keepEnabledVisible)
        {
            level = Math.Clamp(level, 0, 1);
            pulse = Math.Clamp(pulse, 0, 1);
            double beats = beatsPerMinute > 0 ? Math.Max(0, seconds - beatOffsetSeconds) * beatsPerMinute / 60 : seconds / 2;
            if (beatsPerMinute > 0 && seconds >= beatOffsetSeconds)
            {
                pulse = Math.Max(pulse, Math.Exp(-(beats % 1) * 60 / beatsPerMinute / 0.15));
            }

            int step = Math.Max(1, (int)(ledCount * 0.618));
            while (GreatestCommonDivisor(step, ledCount) != 1) step++;

            var leds = new List<Led>(ledCount);
            for (int i = 0; i < ledCount; i++)
            {
                double position = (double)i / ledCount;
                double brightness;
                switch (effect)
                {
                    case MusicEffect.Pulse:
                        brightness = level * (0.45 + 0.55 * pulse);
                        break;
                    case MusicEffect.Chase:
                        double distance = Math.Abs(position - (beats % 1));
                        distance = Math.Min(distance, 1 - distance);
                        brightness = level * (0.25 + 0.75 * Math.Exp(-distance * 12));
                        break;
                    case MusicEffect.Meter:
                        brightness = position < level ? 0.55 + 0.45 * pulse : 0;
                        break;
                    default:
                        // Stable variation changes slowly enough to look like a pattern rather than random noise.
                        double sparkle = ((i * 73 + (int)(beats * 2) * 37) % 101) / 100.0;
                        brightness = level * (sparkle > 0.72 - pulse * 0.25 ? 0.9 : 0.25);
                        break;
                }

                bool enabled = ((long)i * step + offset) % ledCount < enabledCount;
                if (!enabled)
                {
                    brightness = 0;
                }
                else if (keepEnabledVisible && level > 0)
                {
                    brightness = Math.Max(brightness, 1.0 / 128);
                }

                Led colour = Colour(palette, i, isRgbw);
                leds.Add(new Led((int)Math.Round(colour.Red * brightness), (int)Math.Round(colour.Green * brightness),
                    (int)Math.Round(colour.Blue * brightness), (int)Math.Round(colour.White * brightness)));
            }

            return leds;
        }

        private static int GreatestCommonDivisor(int a, int b)
        {
            while (b != 0)
            {
                int remainder = a % b;
                a = b;
                b = remainder;
            }

            return a;
        }

        private static Led Colour(int palette, int index, bool isRgbw)
        {
            switch (palette)
            {
                case 1: return new Led(255, 255, 255, 0);
                case 2: return new Led(0, 0, 255, 0);
                case 3: return index % 2 == 0 ? new Led(0, 0, 255, 0) : new Led(255, 255, 255, 0);
                case 4: return index % 2 == 0 ? new Led(128, 0, 128, 0) : new Led(255, 255, 255, 0);
                case 5: return index % 2 == 0 ? new Led(255, 0, 0, 0) : new Led(255, 255, 0, 0);
                case 6: return isRgbw ? new Led(0, 0, 0, 255) : new Led(255, 180, 100, 0);
                case 7: return index % 2 == 0 ? new Led(255, 0, 0, 0) : new Led(0, 255, 0, 0);
                case 8: return index % 2 == 0 ? new Led(255, 0, 0, 0) : new Led(255, 255, 255, 0);
                case 9: return index % 2 == 0 ? new Led(0, 0, 255, 0) : new Led(0, 255, 255, 0);
                case 10: return index % 2 == 0 ? new Led(255, 0, 128, 0) : new Led(128, 0, 255, 0);
                case 11: return index % 2 == 0 ? new Led(255, 120, 0, 0) : new Led(0, 255, 0, 0);
                case 12: return index % 3 == 0 ? new Led(255, 0, 0, 0) : index % 3 == 1 ? new Led(0, 255, 0, 0) : new Led(255, 180, 0, 0);
                case 13: return index % 3 == 0 ? new Led(0, 0, 255, 0) : index % 3 == 1 ? new Led(0, 255, 255, 0) : new Led(255, 255, 255, 0);
                case 14:
                    switch (index % 6)
                    {
                        case 0: return new Led(255, 0, 0, 0);
                        case 1: return new Led(255, 128, 0, 0);
                        case 2: return new Led(255, 255, 0, 0);
                        case 3: return new Led(0, 255, 0, 0);
                        case 4: return new Led(0, 0, 255, 0);
                        default: return new Led(128, 0, 255, 0);
                    }
                default: throw new ArgumentOutOfRangeException(nameof(palette));
            }
        }
    }
}
