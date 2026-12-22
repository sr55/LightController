// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CarolDemoMode.cs" company="LightController Project (http://github.com/sr55/LightController)">
//   This file is part of the LightController source code - It may be used under the terms of the MIT License.
// </copyright>
// <summary>
//   Defines the Carol type.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;
using LightController.API;
using LightController.API.FrameData;
using LightController.API.Model;
using LightController.Helpers;
using LightController.Win.Demo.LightModes.Model;
using LightController.Win.Demo.LightModes.Patterns;
using LightController.Win.Demo.Services.Config.Model;
using NAudio.Utils;
using NAudio.Wave;
using NAudio.WaveFormRenderer;

namespace LightController.Win.Demo.LightModes
{
    public class CarolDemoMode
    {
        private readonly int ledCount;
        private readonly bool isRgbw;

        private readonly RealTime realTime;

        // State
        private Dictionary<double, CarolModel> timeCodes = new Dictionary<double, CarolModel>();

        public CarolDemoMode(int ledCount, bool isRGBW, RealTime realTime)
        {
            this.ledCount = ledCount;
            this.isRgbw = isRGBW;
            this.realTime = realTime;
        }

        private void RenderWaveForm(string path)
        {
            var settings = new StandardWaveFormRendererSettings();
            settings.Width = 768;
            settings.TopHeight = 64;
            settings.BottomHeight = 64;

            var averagePeakProvider = new FrameAlignedAveragePeakProvider(4);

            WaveFormRenderer renderer = new WaveFormRenderer();
            string filename = Path.GetFileNameWithoutExtension(path);

            try
            {
                using (var reader = new WaveFileReader(path))
                using (Image image = renderer.Render(reader, averagePeakProvider, settings))
                {
                    image.Save($"{filename}.png", ImageFormat.Png);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Unable to generate waveform. " + ex);
            }
        }

        public async Task Run(LoginResponse authResponse, ConfigOptions config, Mode modeService, string musicFile)
        {
            if (this.ledCount <= 0 || !double.IsFinite(config.BeatsPerMinute) || config.BeatsPerMinute < 0 ||
                !double.IsFinite(config.BeatOffsetSeconds) || config.BeatOffsetSeconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "LED count must be positive, and BPM and beat offset must be finite and non-negative.");
            }

            if (!config.SendHttpFrames && config.UdpFrameIntervalMs <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "UDP frame interval must be positive.");
            }

            if (!double.IsFinite(config.EffectIntensity) || config.EffectIntensity < 0.1 || config.EffectIntensity > 3.0)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "Effect intensity must be between 0.1 and 3.0.");
            }

            if (config.LedPercentage < 1 || config.LedPercentage > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "LED percentage must be between 1 and 100.");
            }

            string path = Path.GetFullPath(musicFile);
            Console.WriteLine("  - Analysing music: " + path);
            var timeline = new MusicTimeline(path);
            if (config.AutoDetectScenes)
            {
                List<CarolModel> scenes = AutomaticSceneDetector.Generate(path, Random.Shared, config.SceneDetectionSensitivity);
                string generatedPath = AutomaticSceneDetector.SaveProfile(path, scenes);
                Console.WriteLine($"  - Generated {scenes.Count} scenes: {generatedPath}");
                this.LoadProfile(generatedPath);
            }
            else
            {
                string profilePath = Path.ChangeExtension(path, ".txt");
                Console.WriteLine("  - Loading profile: " + profilePath);
                this.LoadProfile(profilePath);
            }

            RenderWaveForm(path);

            using (var audioFile = new AudioFileReader(path))
            using (var outputDevice = new WaveOutEvent())
            {
                outputDevice.Init(audioFile);
                if (modeService.SetMode(authResponse, "rt")?.Code != 1000)
                {
                    throw new InvalidOperationException("Unable to enter realtime mode for playback.");
                }

                outputDevice.Play();
                int frameCounter = 0;
                var densityState = new RandomDensityState();
                List<Led> previousLedSet = null;

                while (outputDevice.PlaybackState == PlaybackState.Playing)
                {
                    double seconds = outputDevice.GetPositionTimeSpan().TotalSeconds;
                    var audio = timeline.At(seconds);
                    CarolModel profile = this.timeCodes.OrderByDescending(o => o.Key)
                        .Where(o => seconds >= o.Key).Select(o => o.Value).FirstOrDefault();
                    double level = profile?.IntensityOverride is int intensity ? intensity / 100.0 : audio.Level;
                    level = Math.Clamp(level * config.EffectIntensity, 0, 1);
                    int palette = profile?.Mode ?? 1;
                    int ledPercentage = profile?.LedPercentageOverride ?? config.LedPercentage;
                    MusicEffect effect = profile?.Effect ?? MusicEffect.Sparkle;
                    List<Led> ledSet = MusicFrameGenerator.GenerateRandomDensity(this.ledCount, this.isRgbw, palette, effect,
                        level, audio.Pulse, seconds, config.BeatsPerMinute, config.BeatOffsetSeconds, densityState, ledPercentage);
                    ledSet = this.SmoothFrame(ledSet, previousLedSet);
                    previousLedSet = ledSet;

                    frameCounter++;
                    if (config.SendHttpFrames)
                    {
                        this.realTime.SendFrameHttp(authResponse, ledSet, config.DebugMode, frameCounter);
                    }
                    else
                    {
                        this.realTime.SendFrame(authResponse, ledSet, config.DebugMode, frameCounter, seconds);
                    }

                    await Task.Delay(config.SendHttpFrames ? 40 : config.UdpFrameIntervalMs);
                }
            }
        }

        private List<Led> SmoothFrame(List<Led> ledSet, List<Led> previousLedSet)
        {
            if (previousLedSet == null || previousLedSet.Count != ledSet.Count)
            {
                return ledSet;
            }

            const double blend = 0.35;
            var blended = new List<Led>(ledSet.Count);
            for (int i = 0; i < ledSet.Count; i++)
            {
                Led next = ledSet[i];
                Led previous = previousLedSet[i];
                blended.Add(new Led(
                    (int)Math.Round(previous.Red + (next.Red - previous.Red) * blend),
                    (int)Math.Round(previous.Green + (next.Green - previous.Green) * blend),
                    (int)Math.Round(previous.Blue + (next.Blue - previous.Blue) * blend),
                    (int)Math.Round(previous.White + (next.White - previous.White) * blend)));
            }

            return blended;
        }

        private void LoadProfile(string profilePath)
        {
            this.timeCodes.Clear();
            using (StreamReader reader = new StreamReader(profilePath))
            {
                string line;
                int lineNumber = 0;
                while ((line = reader.ReadLine()) != null)
                {
                    lineNumber++;
                    line = line.Split('#')[0].Trim();
                    if (line.Length == 0) continue;

                    string[] items = line.Split(',');
                    MusicEffect effect = MusicEffect.Sparkle;
                    int ledPercentage = 100;
                    if (items.Length < 3 || items.Length > 5 ||
                        !double.TryParse(items[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) ||
                        !double.IsFinite(seconds) || seconds < 0 ||
                        !int.TryParse(items[1].Trim(), out int mode) || mode < 1 || mode > MusicFrameGenerator.MaxPalette ||
                        !int.TryParse(items[2].Trim(), out int intensity) || intensity < -1 || intensity > 100 ||
                        (items.Length >= 4 && (!Enum.TryParse(items[3].Trim(), true, out effect) || !Enum.IsDefined(typeof(MusicEffect), effect))) ||
                        (items.Length == 5 && (!int.TryParse(items[4].Trim(), out ledPercentage) || ledPercentage < 0 || ledPercentage > 100)) ||
                        this.timeCodes.ContainsKey(seconds))
                    {
                        throw new FormatException($"Invalid profile entry at {profilePath}:{lineNumber}: {line}");
                    }

                    this.timeCodes.Add(seconds, new CarolModel
                    {
                        TimeCode = seconds,
                        Mode = mode,
                        IntensityOverride = intensity > 0 ? intensity : null,
                        LedPercentageOverride = items.Length == 5 ? ledPercentage : null,
                        Effect = effect
                    });
                }
            }
        }
    }
}
