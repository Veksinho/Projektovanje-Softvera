using Common.Domen;
using Common.Domen.Enumeracije;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace GeneratorPodataka
{
    internal static class ManifestBuilder
    {
        public const int Version = 1;

        private const int MaxEventNames = 200;
        private const int MaxLastNames = 200;
        private const int MaxCompanyNames = 100;

        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = null,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = false
        };

        public static Manifest Build(GeneratedData data, Arguments args)
        {
            ContestedGroup contested = data.Contested;
            var contestedListings = contested.ListingIds.ToHashSet();

            var stressBrokers = new StressBrokersInfo(
                DataGenerator.StressPassword,
                data.StressUsernames.ToList(),
                new[] { data.StressBrokerFirstId, data.StressBrokerLastId });

            var ids = new IdSpansInfo(
                IdRanges.Span(data.Categories.Select(x => x.IdKategorijaDogadjaja)),
                IdRanges.Span(data.Brokers.Select(x => x.IdBroker)),
                IdRanges.Span(data.Events.Select(x => x.IdDogadjaj)),
                IdRanges.Span(data.Consignors.Select(x => x.IdKonsignator)),
                IdRanges.Span(data.Listings.Select(x => x.IdListing)),
                IdRanges.Span(data.Tickets.Select(x => x.IdKarta)));

            var consignors = new ConsignorsInfo(
                IdRanges.Compress(data.Consignors.OfType<FizickoLice>().Select(x => x.IdKonsignator)),
                IdRanges.Compress(data.Consignors.OfType<PravnoLice>().Select(x => x.IdKonsignator)));

            Dictionary<int, List<Karta>> ticketsByEvent = data.Tickets
                .GroupBy(t => t.Dogadjaj!.IdDogadjaj)
                .ToDictionary(g => g.Key, g => g.ToList());
            Dictionary<int, List<Listing>> listingsByEvent = data.Listings
                .GroupBy(l => l.Karte[0].Dogadjaj!.IdDogadjaj)
                .ToDictionary(g => g.Key, g => g.ToList());

            var futureEvents = new List<FutureEventInfo>();
            foreach (Dogadjaj d in data.Events.Where(e => data.IsFuture(e) && e.IdDogadjaj != contested.EventId))
            {
                List<ConsignorTicketsInfo> free = ticketsByEvent.GetValueOrDefault(d.IdDogadjaj, new())
                    .Where(t => t.Listing == null)
                    .GroupBy(t => t.Konsignator!.IdKonsignator)
                    .OrderBy(g => g.Key)
                    .Select(g => new ConsignorTicketsInfo(g.Key, IdRanges.Compress(g.Select(t => t.IdKarta))))
                    .ToList();

                List<int[]> editable = IdRanges.Compress(listingsByEvent.GetValueOrDefault(d.IdDogadjaj, new())
                    .Where(l => l.Status is StatusListinga.nacrt or StatusListinga.objavljen)
                    .Select(l => l.IdListing));

                futureEvents.Add(new FutureEventInfo(d.IdDogadjaj, d.DatumOdrzavanja, free, editable));
            }

            var byStatus = new Dictionary<string, List<int[]>>();
            foreach (StatusListinga status in Enum.GetValues<StatusListinga>())
                byStatus[status.ToString()] = IdRanges.Compress(data.Listings
                    .Where(l => l.Status == status && !contestedListings.Contains(l.IdListing))
                    .Select(l => l.IdListing));

            var contestedInfo = new ContestedGroupInfo(
                contested.EventId,
                contested.ListingIds.ToList(),
                contested.Consignors
                    .Select(c => new ContestedConsignorInfo(c.ConsignorId, c.ListingId, c.ListedTicketIds, c.FreeTicketIds))
                    .ToList());

            return new Manifest(Version, args.SizeLabel, args.TicketCount, args.Seed,
                stressBrokers, ids, consignors, futureEvents, byStatus, BuildSamples(data), contestedInfo);
        }

        public static long Write(Manifest manifest, string path)
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(path, JsonSerializer.Serialize(manifest, Options) + "\n",
                new System.Text.UTF8Encoding(false));
            return new FileInfo(path).Length;
        }

        private static SamplesInfo BuildSamples(GeneratedData data)
        {
            List<string> venues = data.Events.Select(e => e.Mesto).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            List<string> eventNames = Spread(data.Events.Select(e => e.Naziv).Distinct().ToList(), MaxEventNames);
            List<string> sectors = data.Tickets.Select(t => t.Sektor).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();

            List<string> lastNames = data.Consignors.OfType<FizickoLice>().Select(x => x.Prezime).Distinct().ToList();
            List<string> withApostrophe = lastNames.Where(x => x.Contains('\'')).OrderBy(x => x, StringComparer.Ordinal).ToList();
            List<string> others = lastNames.Where(x => !x.Contains('\'')).ToList();
            List<string> lastNameSample = withApostrophe
                .Take(MaxLastNames)
                .Concat(Spread(others, Math.Max(0, MaxLastNames - withApostrophe.Count)))
                .ToList();

            List<string> companies = Spread(
                data.Consignors.OfType<PravnoLice>().Select(x => x.NazivFirme).Distinct().ToList(), MaxCompanyNames);

            return new SamplesInfo(venues, eventNames, sectors, lastNameSample, companies);
        }

        private static List<string> Spread(List<string> items, int max)
        {
            if (items.Count <= max)
                return items;

            var result = new List<string>(max);
            for (int i = 0; i < max; i++)
                result.Add(items[(int)((long)i * items.Count / max)]);
            return result;
        }
    }
}
