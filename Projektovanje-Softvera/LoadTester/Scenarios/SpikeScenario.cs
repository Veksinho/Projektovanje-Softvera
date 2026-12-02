namespace LoadTester.Scenarios
{
    internal sealed class SpikeScenario : LoadScenario
    {
        public const string ScenarioName = "talas";

        private const int BaseClients = 10;
        private const int WaveClients = 100;

        public override string Name => ScenarioName;
        public override int MaxClients => WaveClients;

        public SpikeScenario(bool quick)
            : base(quick, new[]
            {
                new ScenarioPhase(PhaseNames.Baseline, BaseClients, TimeSpan.FromMinutes(2)),
                new ScenarioPhase(PhaseNames.Spike, WaveClients, TimeSpan.FromSeconds(5), Ramp: true),
                new ScenarioPhase(PhaseNames.Wave, WaveClients, TimeSpan.FromMinutes(2)),
                new ScenarioPhase(PhaseNames.Recovery, BaseClients, TimeSpan.FromMinutes(3))
            })
        {
        }
    }
}
