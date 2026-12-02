using LoadTester.Data;

namespace LoadTester.Actions
{
    internal sealed class InstanceData
    {
        private readonly List<OwnEvent> events;

        public InstanceData(Manifest manifest, int maxClients, int instance)
        {
            events = manifest.FutureEvents
                .Where(e => e.Id % maxClients == instance)
                .Select(e => new OwnEvent(e))
                .ToList();
        }

        public bool HasFreeTickets => events.Any(e => e.Stock.Count > 0);

        public bool HasEditableListings => events.Any(e => e.EditableListings.Count > 0);

        public TicketSelection TakeTickets(int maxCount, Random random)
        {
            OwnEvent ownEvent = PickEventWithFreeTickets(random);
            ConsignorStock stock = Pick(ownEvent.Stock, random);

            int count = random.Next(1, Math.Min(maxCount, stock.Tickets.Count) + 1);
            int start = random.Next(stock.Tickets.Count - count + 1);
            List<int> ticketIds = stock.Tickets.GetRange(start, count);
            stock.Tickets.RemoveRange(start, count);

            if (stock.Tickets.Count == 0)
                ownEvent.Stock.Remove(stock);

            return new TicketSelection(ownEvent, stock.ConsignorId, ticketIds);
        }

        public int PickFreeTicket(Random random) =>
            Pick(Pick(PickEventWithFreeTickets(random).Stock, random).Tickets, random);

        public int PickEditableListing(Random random) =>
            Pick(Pick(events.Where(e => e.EditableListings.Count > 0).ToList(), random).EditableListings, random);

        public static IEnumerable<int> Expand(IEnumerable<int[]> ranges) =>
            ranges.SelectMany(r => Enumerable.Range(r[0], r[1] - r[0] + 1));

        private OwnEvent PickEventWithFreeTickets(Random random) =>
            Pick(events.Where(e => e.Stock.Count > 0).ToList(), random);

        private static T Pick<T>(List<T> items, Random random) =>
            items[random.Next(items.Count)];
    }

    internal sealed class OwnEvent
    {
        public DateTime Date { get; }
        public List<ConsignorStock> Stock { get; }
        public List<int> EditableListings { get; }

        public OwnEvent(FutureEventInfo info)
        {
            Date = info.Date;
            Stock = info.FreeTickets
                .Select(t => new ConsignorStock(t.ConsignorId, InstanceData.Expand(t.Tickets).ToList()))
                .Where(s => s.Tickets.Count > 0)
                .ToList();
            EditableListings = InstanceData.Expand(info.EditableListings).ToList();
        }
    }

    internal sealed record ConsignorStock(int ConsignorId, List<int> Tickets);

    internal sealed record TicketSelection(OwnEvent Event, int ConsignorId, List<int> TicketIds);
}
