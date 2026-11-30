namespace GeneratorPodataka
{
    internal sealed record Manifest(
        int Version,
        string Size,
        int TicketCount,
        int Seed,
        StressBrokersInfo StressBrokers,
        IdSpansInfo Ids,
        ConsignorsInfo Consignors,
        List<FutureEventInfo> FutureEvents,
        Dictionary<string, List<int[]>> ListingsByStatus,
        SamplesInfo Samples,
        ContestedGroupInfo ContestedGroup);

    internal sealed record StressBrokersInfo(
        string Password,
        List<string> Usernames,
        int[] BrokerIds);

    internal sealed record IdSpansInfo(
        int[] Categories,
        int[] Brokers,
        int[] Events,
        int[] Consignors,
        int[] Listings,
        int[] Tickets);

    internal sealed record ConsignorsInfo(
        List<int[]> NaturalPersons,
        List<int[]> LegalEntities);

    internal sealed record FutureEventInfo(
        int Id,
        DateTime Date,
        List<ConsignorTicketsInfo> FreeTickets,
        List<int[]> EditableListings);

    internal sealed record ConsignorTicketsInfo(
        int ConsignorId,
        List<int[]> Tickets);

    internal sealed record SamplesInfo(
        List<string> Venues,
        List<string> EventNames,
        List<string> Sectors,
        List<string> LastNames,
        List<string> CompanyNames);

    internal sealed record ContestedGroupInfo(
        int EventId,
        List<int> ListingIds,
        List<ContestedConsignorInfo> Consignors);

    internal sealed record ContestedConsignorInfo(
        int ConsignorId,
        int ListingId,
        List<int> ListedTicketIds,
        List<int> FreeTicketIds);
}
