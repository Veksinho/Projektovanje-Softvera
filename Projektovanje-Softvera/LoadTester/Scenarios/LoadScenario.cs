using LoadTester.Workloads;
using NBomber.Contracts;
using NBomber.CSharp;

namespace LoadTester.Scenarios
{
    internal abstract class LoadScenario
    {
        private const int QuickDivisor = 10;

        private static readonly TimeSpan MinSimulationDuration = TimeSpan.FromSeconds(1);

        public abstract string Name { get; }
        public abstract int MaxClients { get; }
        public virtual bool RequiresAllActions => false;
        public virtual int? PauseMinMs => null;
        public virtual int? PauseMaxMs => null;

        public bool Quick { get; }
        public IReadOnlyList<ScenarioPhase> Phases { get; }
        public TimeSpan WarmUp { get; }

        public TimeSpan Duration => Phases.Aggregate(TimeSpan.Zero, (sum, phase) => sum + phase.Duration);

        protected LoadScenario(bool quick, IEnumerable<ScenarioPhase> phases, TimeSpan warmUp = default)
        {
            Quick = quick;
            Phases = phases.Select(p => p with { Duration = Shorten(p.Duration) }).ToList();
            WarmUp = Shorten(warmUp);
        }

        public virtual IWorkload CreateWorkload(WorkloadContext context) => new CatalogWorkload(context);

        public ScenarioProps Create(Func<IScenarioContext, Task<IResponse>> run, Func<Task> clean)
        {
            ScenarioProps scenario = Scenario.Create(Name, run)
                .WithRestartIterationOnFail(false)
                .WithMaxFailCount(int.MaxValue)
                .WithClean(_ => clean())
                .WithLoadSimulations(Phases.Select(ToSimulation).ToArray());

            return WarmUp > TimeSpan.Zero
                ? scenario.WithWarmUpDuration(WarmUp)
                : scenario.WithoutWarmUp();
        }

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

        private TimeSpan Shorten(TimeSpan duration) =>
            Quick && duration > TimeSpan.Zero ? Max(duration / QuickDivisor, MinSimulationDuration) : duration;

        private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

        private static LoadSimulation ToSimulation(ScenarioPhase phase) => phase.Ramp
            ? Simulation.RampingConstant(phase.Clients, phase.Duration)
            : Simulation.KeepConstant(phase.Clients, phase.Duration);
    }

    internal sealed record ScenarioPhase(string Name, int Clients, TimeSpan Duration, bool Ramp = false);
}
