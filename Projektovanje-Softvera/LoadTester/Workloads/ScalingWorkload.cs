using Common.Domen;
using Common.Domen.Enumeracije;
using Common.Komunikacija;
using LoadTester.Brokers;
using LoadTester.Data;
using LoadTester.Protocol;
using System.Collections.Concurrent;
using System.Globalization;

namespace LoadTester.Workloads
{
    internal sealed class ScalingWorkload : IWorkload
    {
        public const string TicketsByEventStep = "VratiListuKarta-event";
        public const string TicketsBySectorStep = "VratiListuKarta-sector";

        private const double TimeoutWarningShare = 0.5;

        private readonly WorkloadContext context;
        private readonly Manifest manifest;
        private readonly List<ScalingOperation> operations;
        private readonly ConcurrentDictionary<int, int> positions = new();

        public ScalingWorkload(WorkloadContext context)
        {
            this.context = context;
            manifest = context.Manifest;

            operations = new List<ScalingOperation>
            {
                new(TicketsByEventStep, session => SendAsync<List<Karta>>(session, Operacija.VratiListuKarta,
                    new Karta { Dogadjaj = new Dogadjaj { IdDogadjaj = PickEvent(session) } }, TicketsByEventStep)),
                new(TicketsBySectorStep, session => SendAsync<List<Karta>>(session, Operacija.VratiListuKarta,
                    new Karta
                    {
                        Dogadjaj = new Dogadjaj { IdDogadjaj = PickEvent(session) },
                        Sektor = Pick(manifest.Samples.Sectors, session.Random)
                    }, TicketsBySectorStep)),
                new(nameof(Operacija.VratiListuListing), session => SendAsync<List<Listing>>(session,
                    Operacija.VratiListuListing, new Listing { Status = StatusListinga.objavljen })),
                new(nameof(Operacija.VratiListuDogadjaj), session => SendAsync<List<Dogadjaj>>(session,
                    Operacija.VratiListuDogadjaj, new Dogadjaj { Mesto = Pick(manifest.Samples.Venues, session.Random) })),
                new(nameof(Operacija.VratiListuKonsignator), session => SendAsync<List<Konsignator>>(session,
                    Operacija.VratiListuKonsignator,
                    new Konsignator { NazivKriterijum = Pick(manifest.Samples.LastNames, session.Random) })),
                new(nameof(Operacija.PretraziKarta), session => SendAsync<Karta>(session, Operacija.PretraziKarta,
                    new Karta { IdKarta = PickId(manifest.Ids.Tickets, session.Random) }))
            };
        }

        public async Task RunAsync(VirtualBroker broker, BrokerSession session)
        {
            if (!await session.EnsureLoggedInAsync(manifest.StressBrokers.Password))
                return;

            int position = positions.AddOrUpdate(broker.Instance, broker.Instance % operations.Count,
                (_, previous) => (previous + 1) % operations.Count);
            ScalingOperation operation = operations[position];

            double durationMs = await operation.ExecuteAsync(session);

            if (durationMs > context.Config.RequestTimeoutMs * TimeoutWarningShare)
                context.Warnings.Add($"{operation.StepName} je trajala " +
                    $"{durationMs.ToString("0", CultureInfo.InvariantCulture)} ms, više od polovine " +
                    $"RequestTimeoutMs ({context.Config.RequestTimeoutMs} ms).");
        }

        private int PickEvent(BrokerSession session) => PickId(manifest.Ids.Events, session.Random);

        private static async Task<double> SendAsync<T>(BrokerSession session, Operacija operation, object payload,
            string? stepName = null) where T : class
        {
            ProtocolResult<T> result = await session.SendAsync<T>(operation, payload, stepName);
            return result.DurationMs;
        }

        private static int PickId(int[] span, Random random) => random.Next(span[0], span[1] + 1);

        private static T Pick<T>(IList<T> items, Random random) => items[random.Next(items.Count)];
    }

    internal sealed record ScalingOperation(string StepName, Func<BrokerSession, Task<double>> ExecuteAsync);
}
