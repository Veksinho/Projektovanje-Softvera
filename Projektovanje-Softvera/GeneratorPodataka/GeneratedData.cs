using Common.Domen;

namespace GeneratorPodataka
{
    internal sealed class GeneratedData
    {
        public List<KategorijaDogadjaja> Categories { get; } = new();
        public List<Broker> Brokers { get; } = new();
        public List<BrokerKategorijaDogadjaja> Specializations { get; } = new();
        public List<Dogadjaj> Events { get; } = new();
        public HashSet<int> FutureEventIds { get; } = new();
        public List<Konsignator> Consignors { get; } = new();
        public List<Listing> Listings { get; } = new();
        public List<Karta> Tickets { get; } = new();
        public List<string> StressUsernames { get; } = new();
        public int StressBrokerFirstId { get; set; }
        public int StressBrokerLastId { get; set; }
        public ContestedGroup Contested { get; set; } = null!;
        public SortedDictionary<string, int> RegeneratedRows { get; } = new(StringComparer.Ordinal);

        public bool IsFuture(Dogadjaj d) => FutureEventIds.Contains(d.IdDogadjaj);
    }

    internal sealed record ContestedConsignor(
        int ConsignorId, int ListingId, List<int> ListedTicketIds, List<int> FreeTicketIds);

    internal sealed record ContestedGroup(int EventId, List<ContestedConsignor> Consignors)
    {
        public IEnumerable<int> ListingIds => Consignors.Select(c => c.ListingId);
    }
}
