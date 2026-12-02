namespace LoadTester.Scenarios
{
    internal sealed class CheckScenario : LoadScenario
    {
        public const string ScenarioName = "provera";

        private const int Clients = 2;

        public override string Name => ScenarioName;
        public override int MaxClients => Clients;
        public override bool RequiresAllActions => true;

        public CheckScenario(bool quick)
            : base(quick, new[] { new ScenarioPhase(PhaseNames.Steady, Clients, TimeSpan.FromMinutes(1)) })
        {
        }
    }
}
