using LoadTester.Actions;
using LoadTester.Brokers;
using LoadTester.Data;
using LoadTester.Results;
using NBomber.Contracts;
using NBomber.Contracts.Stats;
using NBomber.CSharp;
using System.Collections.Concurrent;

namespace LoadTester.Scenarios
{
    internal sealed class ScenarioRunner
    {
        private const string ReportFileName = "nbomber";
        private const string WarmUpPhase = "warmup";
        private const int InstanceSeedFactor = 7919;
        private const int RequiredVariantOffset = 5;

        private static readonly TimeSpan CompletionReserve = TimeSpan.FromSeconds(10);

        private readonly ScenarioDefinition definition;
        private readonly LoadTesterConfig config;
        private readonly Manifest manifest;
        private readonly RequestLog requestLog;
        private readonly RunWarnings warnings;
        private readonly ActionCatalog catalog;
        private readonly VirtualBrokerPool pool;
        private readonly ConcurrentDictionary<string, bool> executedVariants = new();
        private readonly int pauseMinMs;
        private readonly int pauseMaxMs;
        private long startedTicks;

        public DateTime? StartedUtc => startedTicks == 0 ? null : new DateTime(startedTicks, DateTimeKind.Utc);
        public int VirtualBrokerCount => pool.BrokerCount;
        public int IdleClosedCount => pool.IdleClosedCount;

        public ScenarioRunner(ScenarioDefinition definition, LoadTesterConfig config, Manifest manifest,
            RequestLog requestLog, RunWarnings warnings)
        {
            this.definition = definition;
            this.config = config;
            this.manifest = manifest;
            this.requestLog = requestLog;
            this.warnings = warnings;
            pauseMinMs = definition.PauseMinMs ?? config.PauseMinMs;
            pauseMaxMs = definition.PauseMaxMs ?? config.PauseMaxMs;
            catalog = new ActionCatalog(manifest);
            pool = new VirtualBrokerPool(CreateBroker);
        }

        public List<string> GetMissingActions() => definition.RequiresAllActions
            ? catalog.Variants.Select(v => v.Name).Where(name => !executedVariants.ContainsKey(name)).ToList()
            : new List<string>();

        public ScenarioSummary Summarize(bool quick) => new(definition.Name, definition.MaxClients,
            pauseMinMs, pauseMaxMs, quick, definition.Phases);

        public void Run(string folder)
        {
            ScenarioProps scenario = Scenario.Create(definition.Name, RunIterationAsync)
                .WithoutWarmUp()
                .WithRestartIterationOnFail(false)
                .WithMaxFailCount(int.MaxValue)
                .WithClean(_ => pool.CloseAllAsync())
                .WithLoadSimulations(definition.Phases.Select(ToSimulation).ToArray());

            NBomberRunner
                .RegisterScenarios(scenario)
                .WithTestSuite("stres")
                .WithTestName(definition.Name)
                .WithScenarioCompletionTimeout(CompletionTimeout())
                .WithReportFolder(folder)
                .WithReportFileName(ReportFileName)
                .WithReportFormats(ReportFormat.Html, ReportFormat.Csv, ReportFormat.Md)
                .Run();
        }

        public Task CloseAsync() => pool.CloseAllAsync();

        private static LoadSimulation ToSimulation(ScenarioPhase phase) => phase.Ramp
            ? Simulation.RampingConstant(phase.Clients, phase.Duration)
            : Simulation.KeepConstant(phase.Clients, phase.Duration);

        private TimeSpan CompletionTimeout() =>
            (config.ConnectTimeout + config.RequestTimeout) * 3 + CompletionReserve;

        private VirtualBroker CreateBroker(int instance)
        {
            List<string> usernames = manifest.StressBrokers.Usernames;

            if (instance >= definition.MaxClients)
                warnings.Add($"Broj instance {instance} nije manji od najvećeg broja klijenata " +
                    $"({definition.MaxClients}), pa instanca nema svoje podatke za izmene.");

            int offset = instance * RequiredVariantOffset;
            IEnumerable<ActionVariant> required = definition.RequiresAllActions
                ? catalog.Variants.Select((_, i) => catalog.Variants[(i + offset) % catalog.Variants.Count])
                : Enumerable.Empty<ActionVariant>();

            return new VirtualBroker(
                instance,
                usernames[instance % usernames.Count],
                new InstanceData(manifest, definition.MaxClients, instance),
                new Random(unchecked(config.Seed * InstanceSeedFactor + instance)),
                required);
        }

        private async Task<IResponse> RunIterationAsync(IScenarioContext context)
        {
            Interlocked.CompareExchange(ref startedTicks, DateTime.UtcNow.Ticks, 0);

            VirtualBroker broker = pool.Get(context.ScenarioInfo.InstanceNumber);
            var session = new BrokerSession(context, broker, config, requestLog, definition.Name, GetPhase(context));

            await broker.UseAsync(() => RunActionAsync(broker, session));
            await PauseAsync(broker, context);

            return Response.Ok();
        }

        private async Task RunActionAsync(VirtualBroker broker, BrokerSession session)
        {
            if (!await session.EnsureLoggedInAsync(manifest.StressBrokers.Password))
                return;

            ActionVariant variant = broker.RequiredVariants.TryDequeue(out ActionVariant? required)
                ? required
                : catalog.Pick(broker.Random);

            await catalog.ExecuteAsync(variant, session);

            if (!session.HasFailed && session.ReplacedAction == null)
                executedVariants.TryAdd(variant.Name, true);
        }

        private async Task PauseAsync(VirtualBroker broker, IScenarioContext context)
        {
            int pauseMs = broker.Random.Next(pauseMinMs, pauseMaxMs + 1);

            if (pauseMs == 0)
                return;

            try
            {
                await Task.Delay(pauseMs, context.ScenarioCancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private string GetPhase(IScenarioContext context) =>
            context.ScenarioInfo.ScenarioOperation == ScenarioOperation.WarmUp
                ? WarmUpPhase
                : definition.PhaseAt(context.GetScenarioTimerTime());
    }
}
