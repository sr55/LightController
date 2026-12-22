using LightController.Win.Demo.LightModes.Patterns;

namespace LightController.Win.Demo.LightModes.Model
{
    public class CarolModel
    {
        public double TimeCode { get; set; }
        public int Mode { get; set; }
        public int? IntensityOverride { get; set; }
        public int? LedPercentageOverride { get; set; }
        public MusicEffect Effect { get; set; }
    }
}
