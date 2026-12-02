using Common.Domen;
using Common.Domen.Enumeracije;
using Common.Komunikacija;
using LoadTester.Brokers;
using LoadTester.Data;
using LoadTester.Protocol;

namespace LoadTester.Actions
{
    internal sealed class ActionCatalog
    {
        private const int MaxTicketsPerListing = 4;

        private readonly Manifest manifest;
        private readonly List<CatalogAction> searches;
        private readonly List<CatalogAction> all;

        public IReadOnlyList<ActionVariant> Variants { get; }

        public ActionCatalog(Manifest manifest)
        {
            this.manifest = manifest;

            searches = new List<CatalogAction>
            {
                new(35, Read(Operacija.VratiListuKarta, SearchTicketsAsync)),
                new(15, Read(Operacija.VratiListuListing, SearchListingsAsync)),
                new(10, Read(Operacija.VratiListuDogadjaj, SearchEventsAsync),
                        Read(Operacija.VratiListuKonsignator, SearchConsignorsAsync))
            };

            all = new List<CatalogAction>(searches)
            {
                new(25, Read(Operacija.PretraziKarta, OpenTicketAsync),
                        Read(Operacija.PretraziListing, OpenListingAsync),
                        Read(Operacija.PretraziDogadjaj, OpenEventAsync),
                        Read(Operacija.PretraziKonsignator, OpenConsignorAsync)),
                new(5, Change(Operacija.KreirajListing, CreateListingAsync, data => data.HasFreeTickets)),
                new(5, Change(Operacija.PromeniListing, ChangeListingAsync,
                    data => data.HasFreeTickets && data.HasEditableListings)),
                new(5, Change(Operacija.PromeniKarta, ChangeTicketAsync, data => data.HasFreeTickets))
            };

            Variants = all.SelectMany(a => a.Variants).ToList();
        }

        public ActionVariant Pick(Random random) => Pick(all, random);

        public async Task ExecuteAsync(ActionVariant variant, BrokerSession session)
        {
            if (variant.CanExecute(session.Data))
            {
                await variant.ExecuteAsync(session);
                return;
            }

            session.ReplacedAction = variant.Name;
            await Pick(searches, session.Random).ExecuteAsync(session);
        }

        private static ActionVariant Pick(List<CatalogAction> actions, Random random)
        {
            int value = random.Next(actions.Sum(a => a.Weight));

            foreach (CatalogAction action in actions)
            {
                if (value < action.Weight)
                    return action.Variants[random.Next(action.Variants.Length)];

                value -= action.Weight;
            }

            throw new InvalidOperationException("Akcija nije izabrana.");
        }

        private static ActionVariant Read(Operacija operation, Func<BrokerSession, Task> execute) =>
            new(operation.ToString(), execute, _ => true);

        private static ActionVariant Change(Operacija operation, Func<BrokerSession, Task> execute,
            Func<InstanceData, bool> canExecute) =>
            new(operation.ToString(), execute, canExecute);

        private Task SearchTicketsAsync(BrokerSession session) =>
            session.SendAsync<List<Karta>>(Operacija.VratiListuKarta, new Karta
            {
                Dogadjaj = new Dogadjaj { IdDogadjaj = PickId(manifest.Ids.Events, session.Random) },
                SamoSlobodne = true,
                Sektor = PickSample(manifest.Samples.Sectors, session.Random)
            });

        private Task SearchListingsAsync(BrokerSession session) =>
            session.SendAsync<List<Listing>>(Operacija.VratiListuListing, new Listing
            {
                Status = PickSample(Enum.GetValues<StatusListinga>(), session.Random),
                KriterijumDogadjaj = new Dogadjaj { IdDogadjaj = PickId(manifest.Ids.Events, session.Random) }
            });

        private Task SearchEventsAsync(BrokerSession session)
        {
            var criterion = new Dogadjaj();

            if (session.Random.Next(2) == 0)
                criterion.Naziv = PickSample(manifest.Samples.EventNames, session.Random);
            else
                criterion.Mesto = PickSample(manifest.Samples.Venues, session.Random);

            return session.SendAsync<List<Dogadjaj>>(Operacija.VratiListuDogadjaj, criterion);
        }

        private Task SearchConsignorsAsync(BrokerSession session) =>
            session.SendAsync<List<Konsignator>>(Operacija.VratiListuKonsignator, new Konsignator
            {
                NazivKriterijum = session.Random.Next(2) == 0
                    ? PickSample(manifest.Samples.LastNames, session.Random)
                    : PickSample(manifest.Samples.CompanyNames, session.Random)
            });

        private Task OpenTicketAsync(BrokerSession session) =>
            LoadTicketAsync(session, PickId(manifest.Ids.Tickets, session.Random));

        private Task OpenListingAsync(BrokerSession session) =>
            LoadListingAsync(session, PickId(manifest.Ids.Listings, session.Random));

        private Task OpenEventAsync(BrokerSession session) =>
            session.SendAsync<Dogadjaj>(Operacija.PretraziDogadjaj,
                new Dogadjaj { IdDogadjaj = PickId(manifest.Ids.Events, session.Random) });

        private Task OpenConsignorAsync(BrokerSession session) =>
            session.SendAsync<Konsignator>(Operacija.PretraziKonsignator,
                new Konsignator { IdKonsignator = PickId(manifest.Ids.Consignors, session.Random) });

        private async Task CreateListingAsync(BrokerSession session)
        {
            Random random = session.Random;
            TicketSelection selection = session.Data.TakeTickets(MaxTicketsPerListing, random);

            ProtocolResult<Listing> result = await session.SendAsync<Listing>(Operacija.KreirajListing, new Listing
            {
                Broker = new Broker { IdBroker = session.BrokerId },
                Konsignator = new Konsignator { IdKonsignator = selection.ConsignorId },
                Karte = selection.TicketIds.Select(id => new Karta { IdKarta = id }).ToList(),
                Status = StatusListinga.objavljen,
                Split = TipSplita.bilo_koja_kolicina,
                MinKolicina = 1,
                DatumIsteka = selection.Event.Date.Date.AddDays(-1),
                CenaPoKarti = random.Next(100_000, 1_000_001) / 100m,
                ProcenatProvizije = random.Next(500, 2_001) / 100m
            });

            if (result.Success)
                selection.Event.EditableListings.Add(result.Value!.IdListing);
        }

        private async Task ChangeListingAsync(BrokerSession session)
        {
            int listingId = session.Data.PickEditableListing(session.Random);
            ProtocolResult<Listing> loaded = await LoadListingAsync(session, listingId);

            if (!loaded.Success)
                return;

            Listing listing = loaded.Value!;
            listing.CenaPoKarti = PriceRule.Next(listing.CenaPoKarti, session.Random);
            await session.SendAsync<Listing>(Operacija.PromeniListing, listing);
        }

        private async Task ChangeTicketAsync(BrokerSession session)
        {
            int ticketId = session.Data.PickFreeTicket(session.Random);
            ProtocolResult<Karta> loaded = await LoadTicketAsync(session, ticketId);

            if (!loaded.Success)
                return;

            Karta ticket = loaded.Value!;
            ticket.NominalnaCena = PriceRule.Next(ticket.NominalnaCena, session.Random);
            await session.SendAsync<Karta>(Operacija.PromeniKarta, ticket);
        }

        private static Task<ProtocolResult<Karta>> LoadTicketAsync(BrokerSession session, int ticketId) =>
            session.SendAsync<Karta>(Operacija.PretraziKarta, new Karta { IdKarta = ticketId });

        private static Task<ProtocolResult<Listing>> LoadListingAsync(BrokerSession session, int listingId) =>
            session.SendAsync<Listing>(Operacija.PretraziListing, new Listing { IdListing = listingId });

        private static int PickId(int[] span, Random random) => random.Next(span[0], span[1] + 1);

        private static T PickSample<T>(IList<T> items, Random random) => items[random.Next(items.Count)];
    }

    internal sealed class CatalogAction
    {
        public int Weight { get; }
        public ActionVariant[] Variants { get; }

        public CatalogAction(int weight, params ActionVariant[] variants)
        {
            Weight = weight;
            Variants = variants;
        }
    }

    internal sealed record ActionVariant(
        string Name,
        Func<BrokerSession, Task> ExecuteAsync,
        Func<InstanceData, bool> CanExecute);
}
