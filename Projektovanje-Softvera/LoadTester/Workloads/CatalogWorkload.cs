using LoadTester.Actions;
using LoadTester.Brokers;
using System.Collections.Concurrent;

namespace LoadTester.Workloads
{
    internal sealed class CatalogWorkload : IWorkload
    {
        private const int RequiredVariantOffset = 5;

        private readonly WorkloadContext context;
        private readonly ActionCatalog catalog;
        private readonly ConcurrentDictionary<string, bool> executedVariants = new();

        public CatalogWorkload(WorkloadContext context)
        {
            this.context = context;
            catalog = new ActionCatalog(context.Manifest);
        }

        public IEnumerable<ActionVariant> RequiredFor(int instance)
        {
            if (!context.Scenario.RequiresAllActions)
                return Enumerable.Empty<ActionVariant>();

            int offset = instance * RequiredVariantOffset;
            return catalog.Variants.Select((_, i) => catalog.Variants[(i + offset) % catalog.Variants.Count]);
        }

        public List<string> GetMissingActions() => context.Scenario.RequiresAllActions
            ? catalog.Variants.Select(v => v.Name).Where(name => !executedVariants.ContainsKey(name)).ToList()
            : new List<string>();

        public async Task RunAsync(VirtualBroker broker, BrokerSession session)
        {
            if (!await session.EnsureLoggedInAsync(context.Manifest.StressBrokers.Password))
                return;

            ActionVariant variant = broker.RequiredVariants.TryDequeue(out ActionVariant? required)
                ? required
                : catalog.Pick(broker.Random);

            await catalog.ExecuteAsync(variant, session);

            if (!session.HasFailed && session.ReplacedAction == null)
                executedVariants.TryAdd(variant.Name, true);
        }
    }
}
