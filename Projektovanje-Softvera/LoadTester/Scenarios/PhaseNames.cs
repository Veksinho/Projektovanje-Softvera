namespace LoadTester.Scenarios
{
    internal static class PhaseNames
    {
        public const string WarmUp = "warmup";
        public const string Steady = "steady";
        public const string Baseline = "baseline";
        public const string Spike = "spike";
        public const string Wave = "wave";
        public const string Recovery = "recovery";

        public static string Ramp(int clients) => $"ramp-{clients}";

        public static string Level(int clients) => $"level-{clients}";
    }
}
