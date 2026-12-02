namespace LoadTester.Scenarios
{
    internal sealed class RampUpScenario : LoadScenario
    {
        public const string ScenarioName = "postepeno";

        private static readonly int[] Levels = { 10, 25, 50, 100, 200 };
        private static readonly TimeSpan RampDuration = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(3);

        public override string Name => ScenarioName;
        public override int MaxClients => Levels[^1];

        public RampUpScenario(bool quick)
            : base(quick, CreatePhases())
        {
        }

        private static IEnumerable<ScenarioPhase> CreatePhases() =>
            Levels.SelectMany(clients => new[]
            {
                new ScenarioPhase(PhaseNames.Ramp(clients), clients, RampDuration, Ramp: true),
                new ScenarioPhase(PhaseNames.Level(clients), clients, HoldDuration)
            });
    }
}
