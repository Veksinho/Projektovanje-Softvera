using LoadTester.Workloads;

namespace LoadTester.Scenarios
{
    internal sealed class DataScalingScenario : LoadScenario
    {
        public const string ScenarioName = "skaliranje";

        private const int Clients = 5;

        private static readonly TimeSpan SteadyDuration = TimeSpan.FromMinutes(2);

        public override string Name => ScenarioName;
        public override int MaxClients => Clients;
        public override int? PauseMinMs => 0;
        public override int? PauseMaxMs => 0;

        public DataScalingScenario(bool quick)
            : base(quick, new[] { new ScenarioPhase(PhaseNames.Steady, Clients, SteadyDuration) })
        {
        }

        public override IWorkload CreateWorkload(WorkloadContext context) => new ScalingWorkload(context);
    }
}
