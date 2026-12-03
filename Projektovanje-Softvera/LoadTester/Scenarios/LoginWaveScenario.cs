using LoadTester.Workloads;

namespace LoadTester.Scenarios
{
    internal sealed class LoginWaveScenario : LoadScenario
    {
        public const string ScenarioName = "prijave";

        private const int Clients = 50;

        private static readonly TimeSpan SteadyDuration = TimeSpan.FromMinutes(3);

        public override string Name => ScenarioName;
        public override int MaxClients => Clients;
        public override int? PauseMinMs => 0;
        public override int? PauseMaxMs => 0;

        public LoginWaveScenario(bool quick)
            : base(quick, new[] { new ScenarioPhase(PhaseNames.Steady, Clients, SteadyDuration) })
        {
        }

        public override IWorkload CreateWorkload(WorkloadContext context) => new LoginWorkload(context);
    }
}
