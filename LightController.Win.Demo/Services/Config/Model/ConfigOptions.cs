// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ConfigOptions.cs" company="LightController Project (http://github.com/sr55/LightController)">
//   This file is part of the LightController source code - It may be used under the terms of the MIT License.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace LightController.Win.Demo.Services.Config.Model
{
    public class ConfigOptions
    {
        public ConfigOptions()
        {
        }

        public ConfigOptions(string lightsUrl, bool isRgbwSet, int setLedCount)
        {
            this.LightsUrl = lightsUrl;
            this.IsRGBWSet = isRgbwSet;
            this.LedCount = setLedCount;
            this.Mode = 1;
        }

        public string LightsUrl { get; set; }
        public bool IsRGBWSet { get; set; }
        public int LedCount { get; set; }

        public int Mode { get; set; }

        public bool SendHttpFrames { get; set; }
        public int UdpFrameIntervalMs { get; set; } = 80;
        public int UdpProtocolVersion { get; set; } = 1;

        public bool DebugMode { get; set; }
        public bool AutoDetectScenes { get; set; }
        public double SceneDetectionSensitivity { get; set; } = 1.0;
        public double BeatsPerMinute { get; set; }
        public double BeatOffsetSeconds { get; set; }
        public double EffectIntensity { get; set; } = 1.25;
        public int LedPercentage { get; set; } = 85;
    }
}
