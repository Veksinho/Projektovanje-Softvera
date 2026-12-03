using Common.Domen;
using Common.Domen.Enumeracije;
using Common.Komunikacija;
using LoadTester.Actions;
using LoadTester.Brokers;
using LoadTester.Data;
using LoadTester.Protocol;
using LoadTester.Results;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace LoadTester.Workloads
{
    internal sealed class ContestedWorkload : IWorkload
    {
        private const int MaxTicketsPerListing = 4;
        private const string SummaryHeader = "operation,statusCode,errorMessage,count";
        private const string LostUpdateStatus = "lost_update";

        private readonly WorkloadContext context;
        private readonly ContestedGroupInfo group;
        private readonly List<int> listings;
        private readonly ConcurrentDictionary<OutcomeKey, int> outcomes = new();
        private readonly ConcurrentBag<SavedChange> savedChanges = new();
        private readonly object sync = new();
        private DateTime? eventDate;

        public ContestedWorkload(WorkloadContext context)
        {
            this.context = context;
            group = context.Manifest.ContestedGroup;

            if (group.ListingIds is not { Count: > 0 } || group.Consignors is not { Count: > 0 }
                || group.Consignors.Any(c => c.ListedTicketIds.Count + c.FreeTicketIds.Count == 0))
                throw new InvalidDataException("Sporna grupa u manifestu nije potpuna.");

            listings = new List<int>(group.ListingIds);
        }

        public async Task RunAsync(VirtualBroker broker, BrokerSession session)
        {
            if (!await session.EnsureLoggedInAsync(context.Manifest.StressBrokers.Password))
                return;

            DateTime? date = await GetEventDateAsync(session);

            if (date == null)
                return;

            if (session.Random.Next(2) == 0)
                await ChangeListingAsync(session);
            else
                await CreateListingAsync(session, date.Value);
        }

        public void WriteResults(RunFolder folder)
        {
            List<KeyValuePair<OutcomeKey, int>> rows = outcomes
                .OrderBy(o => o.Key.Operation, StringComparer.Ordinal)
                .ThenBy(o => o.Key.StatusCode == StatusCodes.Ok ? 0 : 1)
                .ThenByDescending(o => o.Value)
                .ThenBy(o => o.Key.ErrorMessage, StringComparer.Ordinal)
                .ToList();
            LostUpdateSummary lostUpdates = CountLostUpdates();

            try
            {
                using StreamWriter writer = CsvFormat.Create(folder.ContestedSummaryFile);
                writer.WriteLine(SummaryHeader);

                foreach ((OutcomeKey key, int count) in rows)
                    writer.WriteLine(string.Join(',', key.Operation, key.StatusCode,
                        CsvFormat.Text(key.ErrorMessage, int.MaxValue), count.ToString(CultureInfo.InvariantCulture)));

                writer.WriteLine(string.Join(',', nameof(Operacija.PromeniListing), LostUpdateStatus, "",
                    lostUpdates.Lost.ToString(CultureInfo.InvariantCulture)));
            }
            catch (IOException ex)
            {
                context.Warnings.Add($"Upis u contested-summary.csv nije uspeo: {ex.Message}");
            }

            PrintSummary(rows, lostUpdates);
        }

        private async Task<DateTime?> GetEventDateAsync(BrokerSession session)
        {
            lock (sync)
            {
                if (eventDate != null)
                    return eventDate;
            }

            ProtocolResult<Dogadjaj> result = await session.SendAsync<Dogadjaj>(Operacija.PretraziDogadjaj,
                new Dogadjaj { IdDogadjaj = group.EventId });

            if (!result.Success)
                return null;

            lock (sync)
            {
                eventDate ??= result.Value!.DatumOdrzavanja;
                return eventDate;
            }
        }

        private async Task ChangeListingAsync(BrokerSession session)
        {
            int listingId;

            lock (sync)
            {
                listingId = listings[session.Random.Next(listings.Count)];
            }

            long loadStarted = Stopwatch.GetTimestamp();
            ProtocolResult<Listing> loaded = await session.SendAsync<Listing>(Operacija.PretraziListing,
                new Listing { IdListing = listingId });

            if (!loaded.Success)
                return;

            Listing listing = loaded.Value!;
            listing.CenaPoKarti = PriceRule.Next(listing.CenaPoKarti, session.Random);

            ProtocolResult<Listing> changed = await session.SendAsync<Listing>(Operacija.PromeniListing, listing);
            long saved = Stopwatch.GetTimestamp();
            Record(Operacija.PromeniListing, changed);

            if (changed.Success)
                savedChanges.Add(new SavedChange(listingId, loadStarted, saved));
        }

        private async Task CreateListingAsync(BrokerSession session, DateTime date)
        {
            Random random = session.Random;
            ContestedConsignorInfo consignor = group.Consignors[random.Next(group.Consignors.Count)];
            List<int> candidates = consignor.ListedTicketIds.Concat(consignor.FreeTicketIds).ToList();
            int count = random.Next(1, Math.Min(MaxTicketsPerListing, candidates.Count) + 1);
            List<int> ticketIds = candidates.OrderBy(_ => random.Next()).Take(count).OrderBy(id => id).ToList();

            ProtocolResult<Listing> result = await session.SendAsync<Listing>(Operacija.KreirajListing, new Listing
            {
                Broker = new Broker { IdBroker = session.BrokerId },
                Konsignator = new Konsignator { IdKonsignator = consignor.ConsignorId },
                Karte = ticketIds.Select(id => new Karta { IdKarta = id }).ToList(),
                Status = StatusListinga.objavljen,
                Split = TipSplita.bilo_koja_kolicina,
                MinKolicina = 1,
                DatumIsteka = date.Date.AddDays(-1),
                CenaPoKarti = random.Next(100_000, 1_000_001) / 100m,
                ProcenatProvizije = random.Next(500, 2_001) / 100m
            });

            Record(Operacija.KreirajListing, result);

            if (!result.Success)
                return;

            lock (sync)
            {
                listings.Add(result.Value!.IdListing);
            }
        }

        private void Record<T>(Operacija operation, ProtocolResult<T> result) where T : class =>
            outcomes.AddOrUpdate(new OutcomeKey(operation.ToString(), result.StatusCode, result.Error ?? ""), 1,
                (_, count) => count + 1);

        private LostUpdateSummary CountLostUpdates()
        {
            int lost = 0;

            foreach (IGrouping<int, SavedChange> listing in savedChanges.GroupBy(c => c.ListingId))
            {
                long? previousSaved = null;

                foreach (SavedChange change in listing.OrderBy(c => c.Saved))
                {
                    if (previousSaved > change.LoadStarted)
                        lost++;

                    previousSaved = change.Saved;
                }
            }

            return new LostUpdateSummary(lost, savedChanges.Count);
        }

        private static void PrintSummary(List<KeyValuePair<OutcomeKey, int>> rows, LostUpdateSummary lostUpdates)
        {
            Console.WriteLine();
            Console.WriteLine("Konkurentne izmene, ishodi po operaciji:");

            foreach (IGrouping<string, KeyValuePair<OutcomeKey, int>> operation in rows.GroupBy(r => r.Key.Operation))
            {
                int ok = operation.Where(r => r.Key.StatusCode == StatusCodes.Ok).Sum(r => r.Value);
                int rejected = operation.Where(r => r.Key.StatusCode == StatusCodes.BusinessError).Sum(r => r.Value);
                int network = operation.Sum(r => r.Value) - ok - rejected;

                Console.WriteLine($"  {operation.Key}: uspešno {ok}, odbijeno {rejected}, mrežne greške {network}");

                foreach ((OutcomeKey key, int count) in operation.Where(r => r.Key.StatusCode != StatusCodes.Ok))
                    Console.WriteLine($"    {count,6}  {key.StatusCode}: {key.ErrorMessage}");
            }

            Console.WriteLine($"  {Operacija.PromeniListing}, izgubljene izmene (procena): {lostUpdates.Lost} " +
                $"od {lostUpdates.Successful} uspešnih");
        }

        private readonly record struct OutcomeKey(string Operation, string StatusCode, string ErrorMessage);

        private readonly record struct SavedChange(int ListingId, long LoadStarted, long Saved);

        private readonly record struct LostUpdateSummary(int Lost, int Successful);
    }
}
