namespace LoadTester.Scenarios
{
    internal sealed class BaselineScenario : LoadScenario
    {
        public const string ScenarioName = "osnovno";

        private const int Clients = 20;

        private static readonly TimeSpan SteadyDuration = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan WarmUpDuration = TimeSpan.FromSeconds(30);

        public override string Name => ScenarioName;
        public override int MaxClients => Clients;

        public BaselineScenario(bool quick)
            : base(quick, new[] { new ScenarioPhase(PhaseNames.Steady, Clients, SteadyDuration) }, WarmUpDuration)
        {
        }
    }
}
