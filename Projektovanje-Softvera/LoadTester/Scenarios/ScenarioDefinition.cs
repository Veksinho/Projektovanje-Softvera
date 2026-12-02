namespace LoadTester.Scenarios
{
    internal sealed record ScenarioDefinition(
        string Name,
        int MaxClients,
        IReadOnlyList<ScenarioPhase> Phases,
        int? PauseMinMs = null,
        int? PauseMaxMs = null,
        bool RequiresAllActions = false)
    {
        private const int QuickDivisor = 10;

        public TimeSpan Duration => Phases.Aggregate(TimeSpan.Zero, (sum, phase) => sum + phase.Duration);

        public ScenarioDefinition ToQuick() => this with
        {
            Phases = Phases.Select(p => p with { Duration = p.Duration / QuickDivisor }).ToList()
        };

        public string PhaseAt(TimeSpan elapsed)
        {
            TimeSpan end = TimeSpan.Zero;

            foreach (ScenarioPhase phase in Phases)
            {
                end += phase.Duration;

                if (elapsed < end)
                    return phase.Name;
            }

            return Phases[^1].Name;
        }
    }

    internal sealed record ScenarioPhase(string Name, int Clients, TimeSpan Duration, bool Ramp = false);
}
