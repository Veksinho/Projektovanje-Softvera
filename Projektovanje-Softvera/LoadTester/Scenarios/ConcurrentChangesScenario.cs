using LoadTester.Workloads;

namespace LoadTester.Scenarios
{
    internal sealed class ConcurrentChangesScenario : LoadScenario
    {
        public const string ScenarioName = "konkurentno";

        private const int Clients = 20;

        private static readonly TimeSpan SteadyDuration = TimeSpan.FromMinutes(2);

        public override string Name => ScenarioName;
        public override int MaxClients => Clients;
        public override int? PauseMinMs => 0;
        public override int? PauseMaxMs => 200;

        public ConcurrentChangesScenario(bool quick)
            : base(quick, new[] { new ScenarioPhase(PhaseNames.Steady, Clients, SteadyDuration) })
        {
        }

        public override IWorkload CreateWorkload(WorkloadContext context) => new ContestedWorkload(context);
    }
}
