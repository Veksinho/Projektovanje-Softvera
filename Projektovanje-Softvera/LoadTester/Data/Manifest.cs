using System.Text.Json;

namespace LoadTester.Data
{
    internal sealed record Manifest(
        int Version,
        string Size,
        int TicketCount,
        int Seed,
        StressBrokersInfo StressBrokers,
        IdSpansInfo Ids,
        List<FutureEventInfo> FutureEvents,
        SamplesInfo Samples,
        ContestedGroupInfo ContestedGroup)
    {
        private const int SupportedVersion = 1;

        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public static Manifest Load(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Manifest ne postoji: {path}");

            Manifest manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(path), Options)
                ?? throw new InvalidDataException("Manifest je prazan.");

            if (manifest.Version != SupportedVersion)
                throw new InvalidDataException(
                    $"Verzija manifesta je {manifest.Version}, a podržana je {SupportedVersion}.");

            if (manifest.StressBrokers?.Usernames is not { Count: > 0 } || manifest.Ids == null
                || manifest.FutureEvents == null || manifest.Samples == null || manifest.ContestedGroup == null)
                throw new InvalidDataException("Manifest nije potpun.");

            if (manifest.FutureEvents.Any(e => e.Id == manifest.ContestedGroup.EventId))
                throw new InvalidDataException("Sporni događaj je među budućim događajima manifesta.");

            return manifest;
        }
    }

    internal sealed record StressBrokersInfo(string Password, List<string> Usernames);

    internal sealed record IdSpansInfo(
        int[] Events,
        int[] Consignors,
        int[] Listings,
        int[] Tickets);

    internal sealed record FutureEventInfo(
        int Id,
        DateTime Date,
        List<ConsignorTicketsInfo> FreeTickets,
        List<int[]> EditableListings);

    internal sealed record ConsignorTicketsInfo(int ConsignorId, List<int[]> Tickets);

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
