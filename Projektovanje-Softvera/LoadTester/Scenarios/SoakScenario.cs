namespace LoadTester.Scenarios
{
    internal sealed class SoakScenario : LoadScenario
    {
        public const string ScenarioName = "dugotrajno";
        public const int DefaultDurationMin = 120;

        private const int Clients = 25;

        private static readonly TimeSpan WarmUpDuration = TimeSpan.FromSeconds(30);

        public override string Name => ScenarioName;
        public override int MaxClients => Clients;

        public SoakScenario(bool quick, int durationMin)
            : base(quick,
                new[] { new ScenarioPhase(PhaseNames.Steady, Clients, TimeSpan.FromMinutes(durationMin)) },
                WarmUpDuration)
        {
        }
    }
}
