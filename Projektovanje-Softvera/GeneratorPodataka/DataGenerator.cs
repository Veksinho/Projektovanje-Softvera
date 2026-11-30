using Bogus;
using Common.Domen;
using Common.Domen.Enumeracije;
using Common.Validacija;

namespace GeneratorPodataka
{
    internal sealed class DataGenerator
    {
        public const string StressPassword = "Stres2026!";
        public const string RegularPassword = "Broker2026!";
        public const string StressUsernamePrefix = "stres";
        public const int StressBrokerCount = 250;
        public const int RegularBrokerCount = 30;
        public const int CategoryCount = 15;
        public const int ContestedConsignorCount = 5;
        public const int ContestedFreePerConsignor = 8;
        public const double MinFutureFreeShare = 0.70;

        private const int MaxAttempts = 20;
        private const int VenueCount = 40;
        private const int MinEventCount = 20;
        private const int MinTicketsPerEvent = 10;
        private const int MinContestedEventTickets = 80;
        private const double FutureEventShare = 0.8;
        private const double NaturalPersonShare = 0.7;
        private const double ZipfExponent = 0.8;
        private const double FutureListedShare = 0.20;
        private const double PastListedShare = 0.45;
        private const int SeatsPerRow = 25;
        private const int RowsPerSector = 30;

        private static readonly DateTime FutureFrom = new(2027, 6, 1);
        private static readonly DateTime FutureTo = new(2028, 5, 31);
        private static readonly DateTime PastFrom = new(2025, 1, 1);
        private static readonly DateTime PastTo = new(2026, 10, 31);
        private static readonly DateTime FuturePublishFrom = new(2026, 9, 1);
        private static readonly DateTime FuturePublishTo = new(2026, 11, 20);
        private static readonly DateTime RegistrationFrom = new(2022, 1, 1);
        private static readonly DateTime RegistrationTo = new(2026, 10, 31);
        private static readonly DateTime SpecializationFrom = new(2024, 1, 1);
        private static readonly DateTime SpecializationTo = new(2026, 10, 31);
        private static readonly DateTime BirthFrom = new(1950, 1, 1);
        private static readonly DateTime BirthTo = new(2005, 12, 31);

        private static readonly string[] VenueKinds = { "Arena", "Hall", "Stadium", "Theatre", "Center" };
        private static readonly string[] CompanyMailboxes = { "office", "info", "sales", "tickets" };

        private static readonly int[] LotSizes = { 1, 2, 3, 4, 5, 6, 8, 10, 12 };
        private static readonly float[] LotSizeWeights = { 8, 22, 10, 20, 6, 12, 10, 6, 6 };
        private static readonly int[] ListingSizes = { 1, 2, 3, 4, 5, 6, 7, 8 };
        private static readonly float[] ListingSizeWeights = { 15, 30, 10, 25, 5, 8, 2, 5 };

        private static readonly FormatKarte[] Formats = { FormatKarte.mobilna, FormatKarte.pdf, FormatKarte.papirna, FormatKarte.rfid };
        private static readonly float[] FormatWeights = { 40, 35, 15, 10 };

        private static readonly StatusListinga[] ListingStatuses =
            { StatusListinga.objavljen, StatusListinga.nacrt, StatusListinga.povucen, StatusListinga.realizovan };
        private static readonly float[] FutureStatusWeights = { 75, 15, 7, 3 };
        private static readonly float[] PastStatusWeights = { 15, 0, 25, 60 };

        private readonly Faker f;
        private readonly int ticketCount;
        private readonly DataValidator validator = new();
        private readonly GeneratedData data = new();
        private readonly List<string> venues = new();
        private int nextTicketId = 1;
        private int nextListingId = 1;

        public DataGenerator(int ticketCount, int seed)
        {
            this.ticketCount = ticketCount;
            f = new Faker("en") { Random = new Randomizer(seed) };
        }

        public GeneratedData Generate(string stressHash, string regularHash)
        {
            GenerateCategories();
            GenerateBrokers(stressHash, regularHash);
            GenerateVenues();
            GenerateEvents();
            GenerateConsignors();
            GenerateTicketsAndListings();
            CheckFutureFreeShare();
            return data;
        }

        private T Create<T>(string what, Func<T> create, Func<T, string?> accept)
        {
            string? lastError = null;

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                T item = create();
                lastError = accept(item);
                if (lastError == null)
                    return item;
                string reason = $"{what}: {lastError}";
                data.RegeneratedRows[reason] = data.RegeneratedRows.GetValueOrDefault(reason) + 1;
            }

            throw new InvalidOperationException(
                $"Nije moguće napraviti ispravan red ({what}) ni posle {MaxAttempts} pokušaja: {lastError}");
        }

        private void GenerateCategories()
        {
            for (int id = 1; id <= CategoryCount; id++)
            {
                int attempt = 0;
                KategorijaDogadjaja kd = Create("kategorija događaja", () =>
                {
                    attempt++;
                    return new KategorijaDogadjaja
                    {
                        IdKategorijaDogadjaja = id,
                        Naziv = attempt <= MaxAttempts / 2 ? f.Music.Genre() : f.Commerce.Categories(1)[0],
                        Opis = f.Lorem.Sentence()
                    };
                }, validator.TryAcceptCategory);

                data.Categories.Add(kd);
            }
        }

        private void GenerateBrokers(string stressHash, string regularHash)
        {
            int id = 1;

            for (int i = 0; i < RegularBrokerCount; i++, id++)
            {
                int brokerId = id;
                Broker b = Create("broker", () =>
                {
                    string first = f.Name.FirstName();
                    string last = f.Name.LastName();
                    return NewBroker(brokerId, f.Internet.UserName(first, last), first, last, RegularPassword);
                }, b => validator.TryAcceptBroker(b, passwordRequired: true));

                AddBroker(b, regularHash);
            }

            data.StressBrokerFirstId = id;

            for (int n = 1; n <= StressBrokerCount; n++, id++)
            {
                int brokerId = id;
                string username = $"{StressUsernamePrefix}{n:000}";
                Broker b = Create("stres broker", () =>
                    NewBroker(brokerId, username, f.Name.FirstName(), f.Name.LastName(), StressPassword),
                    b => validator.TryAcceptBroker(b, passwordRequired: true));

                AddBroker(b, stressHash);
                data.StressUsernames.Add(username);
            }

            data.StressBrokerLastId = id - 1;
        }

        private Broker NewBroker(int id, string username, string first, string last, string password) => new()
        {
            IdBroker = id,
            KorisnickoIme = username,
            Sifra = password,
            Ime = first,
            Prezime = last,
            Telefon = NewPhone()
        };

        private void AddBroker(Broker b, string hash)
        {
            b.Sifra = null;
            b.SifraHash = hash;

            IReadOnlySet<int> categoryIds = data.Categories.Select(c => c.IdKategorijaDogadjaja).ToHashSet();
            int count = f.Random.Int(1, 3);

            foreach (KategorijaDogadjaja kd in f.PickRandom(data.Categories, count).OrderBy(c => c.IdKategorijaDogadjaja))
            {
                b.Specijalizacije.Add(new BrokerKategorijaDogadjaja
                {
                    Broker = b,
                    KategorijaDogadjaja = kd,
                    DatumSpecijalizacije = RandomDate(SpecializationFrom, SpecializationTo)
                });
            }

            string? error = DataValidator.CheckSpecializations(b, categoryIds);
            if (error != null)
                throw new InvalidOperationException($"Specijalizacije brokera {b.IdBroker}: {error}");

            data.Brokers.Add(b);
            data.Specializations.AddRange(b.Specijalizacije);
        }

        private void GenerateVenues()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            while (venues.Count < VenueCount)
            {
                string venue = $"{f.Name.LastName()} {f.PickRandom(VenueKinds)}, {f.Address.City()}";
                if (venue.Length <= Ogranicenja.DogadjajMesto && seen.Add(venue))
                    venues.Add(venue);
            }
        }

        private void GenerateEvents()
        {
            int eventCount = Math.Max(MinEventCount, ticketCount / 100);
            int futureCount = (int)Math.Round(eventCount * FutureEventShare);
            var drafts = new List<(Dogadjaj Event, bool Future)>();

            for (int i = 0; i < eventCount; i++)
            {
                bool future = i < futureCount;
                Dogadjaj d = Create("događaj", () => NewEvent(future), d => DataValidator.CheckEvent(d, future));
                drafts.Add((d, future));
            }

            int id = 1;
            foreach ((Dogadjaj d, bool future) in drafts.OrderBy(x => x.Event.DatumOdrzavanja))
            {
                d.IdDogadjaj = id++;
                data.Events.Add(d);
                if (future)
                    data.FutureEventIds.Add(d.IdDogadjaj);
            }
        }

        private Dogadjaj NewEvent(bool future)
        {
            DateTime day = future ? RandomDate(FutureFrom, FutureTo) : RandomDate(PastFrom, PastTo);
            DateTime date = day.AddHours(f.Random.Int(17, 21)).AddMinutes(f.Random.Bool() ? 0 : 30);
            string genre = f.PickRandom(data.Categories).Naziv;

            string name = f.Random.Int(0, 2) switch
            {
                0 => $"{genre} Night: {f.Name.FullName()}",
                1 => $"{f.Address.City()} {genre} Festival",
                _ => Capitalize(f.Company.CatchPhrase())
            };

            return new Dogadjaj
            {
                Naziv = $"{name} {date.Year}",
                DatumOdrzavanja = date,
                Mesto = f.PickRandom(venues)
            };
        }

        private void GenerateConsignors()
        {
            int consignorCount = ticketCount / 20;
            int naturalCount = (int)Math.Round(consignorCount * NaturalPersonShare);
            List<bool> natural = f.Random
                .Shuffle(Enumerable.Range(0, consignorCount).Select(i => i < naturalCount))
                .ToList();

            for (int i = 0; i < consignorCount; i++)
            {
                int id = i + 1;
                bool isNatural = natural[i];
                Konsignator k = Create<Konsignator>("konsignator",
                    () => isNatural ? NewNaturalPerson(id) : NewLegalEntity(id),
                    validator.TryAcceptConsignor);
                data.Consignors.Add(k);
            }
        }

        private FizickoLice NewNaturalPerson(int id)
        {
            string first = f.Name.FirstName();
            string last = f.Name.LastName();

            return new FizickoLice
            {
                IdKonsignator = id,
                Ime = first,
                Prezime = last,
                Jmbg = NewJmbg(),
                BrojLicneKarte = f.Random.ReplaceNumbers("#########"),
                Email = $"{EmailLocalPart(f.Internet.UserName(first, last))}{id}@{f.Internet.DomainName()}",
                Telefon = NewPhone(),
                Adresa = NewAddress(),
                DatumRegistracije = RandomDate(RegistrationFrom, RegistrationTo)
            };
        }

        private PravnoLice NewLegalEntity(int id) => new()
        {
            IdKonsignator = id,
            NazivFirme = f.Company.CompanyName(),
            Pib = $"{f.Random.Int(1, 9)}{f.Random.ReplaceNumbers("########")}",
            MaticniBroj = $"{f.Random.Int(1, 9)}{f.Random.ReplaceNumbers("#######")}",
            Email = $"{f.PickRandom(CompanyMailboxes)}.{id}@{f.Internet.DomainName()}",
            Telefon = NewPhone(),
            Adresa = NewAddress(),
            DatumRegistracije = RandomDate(RegistrationFrom, RegistrationTo)
        };

        private string NewJmbg()
        {
            DateTime birth = RandomDate(BirthFrom, BirthTo);
            return $"{birth:ddMM}{birth.Year % 1000:000}{f.Random.Int(70, 89):00}{f.Random.Int(0, 999):000}{f.Random.Int(0, 9)}";
        }

        private string NewPhone() =>
            f.Random.Bool() ? f.Random.ReplaceNumbers("+3816########") : f.Random.ReplaceNumbers("06########");

        private string NewAddress() => $"{f.Address.StreetAddress()}, {f.Address.City()}";

        private static string EmailLocalPart(string username)
        {
            var chars = username.ToLowerInvariant()
                .Where(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '\'')
                .ToArray();
            string local = new string(chars);

            while (local.Contains(".."))
                local = local.Replace("..", ".");

            local = local.Trim('.');
            return local.Length == 0 ? "user" : local;
        }

        private void GenerateTicketsAndListings()
        {
            int[] counts = DistributeTickets();
            int contestedIndex = PickContestedEvent(counts);

            for (int i = 0; i < data.Events.Count; i++)
            {
                Dogadjaj d = data.Events[i];
                bool future = data.IsFuture(d);
                var layout = new EventLayout(f, counts[i]);
                int remaining = counts[i];

                if (i == contestedIndex)
                    remaining -= GenerateContestedGroup(d, layout);

                int target = (int)Math.Round(remaining * (future ? FutureListedShare : PastListedShare));
                int listed = 0;

                while (remaining > 0)
                {
                    int size = Math.Min(remaining, Weighted(LotSizes, LotSizeWeights));
                    Konsignator k = f.PickRandom(data.Consignors);
                    List<Karta> lot = CreateLot(d, layout, k, size, whole: false);
                    int before = remaining;
                    remaining -= lot.Count;

                    if (listed >= target)
                        continue;

                    double probability = Math.Min(1.0, (target - listed) / (double)before * 2.2);
                    if (!f.Random.Bool((float)probability))
                        continue;

                    int listingSize = Math.Min(lot.Count, Weighted(ListingSizes, ListingSizeWeights));
                    listingSize = Math.Min(listingSize, target - listed);
                    CreateListing(d, future, lot.Take(listingSize).ToList(), k, null, null);
                    listed += listingSize;
                }
            }
        }

        private int[] DistributeTickets()
        {
            int eventCount = data.Events.Count;
            int[] counts = Enumerable.Repeat(MinTicketsPerEvent, eventCount).ToArray();
            int remaining = ticketCount - MinTicketsPerEvent * eventCount;

            List<int> ranks = f.Random.Shuffle(Enumerable.Range(1, eventCount)).ToList();
            double[] weights = ranks.Select(r => 1.0 / Math.Pow(r, ZipfExponent)).ToArray();
            double sum = weights.Sum();

            var fractions = new double[eventCount];
            int assigned = 0;

            for (int i = 0; i < eventCount; i++)
            {
                double exact = remaining * weights[i] / sum;
                int whole = (int)Math.Floor(exact);
                counts[i] += whole;
                assigned += whole;
                fractions[i] = exact - whole;
            }

            foreach (int i in Enumerable.Range(0, eventCount)
                         .OrderByDescending(i => fractions[i]).ThenBy(i => i)
                         .Take(remaining - assigned))
                counts[i]++;

            return counts;
        }

        private int PickContestedEvent(int[] counts)
        {
            List<int> future = Enumerable.Range(0, data.Events.Count)
                .Where(i => data.IsFuture(data.Events[i]))
                .OrderBy(i => counts[i]).ThenBy(i => i)
                .ToList();

            int contested = future[future.Count / 2];

            if (counts[contested] < MinContestedEventTickets)
            {
                int donor = Enumerable.Range(0, counts.Length)
                    .Where(i => i != contested)
                    .OrderByDescending(i => counts[i]).ThenBy(i => i)
                    .First();
                int moved = MinContestedEventTickets - counts[contested];

                if (counts[donor] - moved < MinTicketsPerEvent)
                    throw new InvalidOperationException("Nema dovoljno karata za spornu grupu.");

                counts[donor] -= moved;
                counts[contested] += moved;
            }

            return contested;
        }

        private int GenerateContestedGroup(Dogadjaj d, EventLayout layout)
        {
            var members = new List<ContestedConsignor>();
            int used = 0;

            foreach (Konsignator k in f.PickRandom(data.Consignors, ContestedConsignorCount).ToList())
            {
                int listedCount = f.Random.Int(2, 4);
                List<Karta> listedLot = CreateLot(d, layout, k, listedCount, whole: true);
                Listing l = CreateListing(d, true, listedLot, k,
                    StatusListinga.objavljen, (TipSplita.bilo_koja_kolicina, 1));
                List<Karta> freeLot = CreateLot(d, layout, k, ContestedFreePerConsignor, whole: true);

                if (listedLot.Count != listedCount || freeLot.Count != ContestedFreePerConsignor)
                    throw new InvalidOperationException("Sporna grupa nema očekivani broj karata.");

                members.Add(new ContestedConsignor(k.IdKonsignator, l.IdListing,
                    listedLot.Select(t => t.IdKarta).ToList(),
                    freeLot.Select(t => t.IdKarta).ToList()));
                used += listedLot.Count + freeLot.Count;
            }

            data.Contested = new ContestedGroup(d.IdDogadjaj, members);
            return used;
        }

        private List<Karta> CreateLot(Dogadjaj d, EventLayout layout, Konsignator k, int size, bool whole)
        {
            List<Karta> lot = Create("karta", () =>
            {
                (SeatBlock block, List<(string Row, string Seat)> seats) = layout.TakeSeats(size, whole);
                FormatKarte format = Weighted(Formats, FormatWeights);

                return seats.Select((s, i) => new Karta
                {
                    IdKarta = nextTicketId + i,
                    Sektor = block.Sector,
                    Red = s.Row,
                    Sediste = s.Seat,
                    NominalnaCena = block.Price,
                    Tip = block.Type,
                    Format = format,
                    Status = StatusKarte.u_inventaru,
                    Konsignator = k,
                    Dogadjaj = d
                }).ToList();
            }, validator.TryAcceptTickets);

            data.Tickets.AddRange(lot);
            nextTicketId += lot.Count;
            return lot;
        }

        private Listing CreateListing(Dogadjaj d, bool future, List<Karta> tickets, Konsignator k,
            StatusListinga? fixedStatus, (TipSplita Split, int Min)? fixedSplit)
        {
            Listing listing = Create("listing", () =>
            {
                StatusListinga status = fixedStatus
                    ?? Weighted(ListingStatuses, future ? FutureStatusWeights : PastStatusWeights);
                (TipSplita split, int min) = fixedSplit ?? PickSplit(tickets.Count);
                (DateTime published, DateTime expires) = ListingDates(d, future);

                decimal price = Math.Round(tickets[0].NominalnaCena * (decimal)f.Random.Double(0.8, 2.5), 2);
                price = Math.Clamp(price, DataValidator.MinPrice, Ogranicenja.MaxIznos);

                var l = new Listing
                {
                    IdListing = nextListingId,
                    DatumObjave = published,
                    DatumIsteka = expires,
                    Status = status,
                    CenaPoKarti = price,
                    Split = split,
                    MinKolicina = min,
                    ProcenatProvizije = f.Random.Int(500, 2000) / 100m,
                    Napomena = f.Random.Bool(0.3f) ? f.Lorem.Sentence() : null,
                    Broker = f.PickRandom(data.Brokers),
                    Konsignator = k,
                    Karte = tickets.ToList()
                };

                foreach (Karta t in tickets)
                {
                    t.Listing = l;
                    t.Status = DataValidator.TicketStatusFor(status);
                }

                return l;
            }, l => validator.TryAcceptListing(l, future));

            data.Listings.Add(listing);
            nextListingId++;
            return listing;
        }

        private (TipSplita Split, int Min) PickSplit(int count)
        {
            var splits = new List<TipSplita> { TipSplita.bilo_koja_kolicina, TipSplita.bez_splita };
            var weights = new List<float> { 35, 20 };

            if (count >= 2)
            {
                splits.Add(TipSplita.min_kolicina);
                weights.Add(15);
                splits.Add(TipSplita.izbegni_usamljenu);
                weights.Add(15);

                if (count % 2 == 0)
                {
                    splits.Add(TipSplita.parne_kolicine);
                    weights.Add(15);
                }
            }

            TipSplita split = Weighted(splits.ToArray(), weights.ToArray());

            int min = split switch
            {
                TipSplita.bez_splita => count,
                TipSplita.parne_kolicine => 2 * f.Random.Int(1, count / 2),
                TipSplita.min_kolicina => f.Random.Int(2, count),
                _ => 1
            };

            return (split, min);
        }

        private (DateTime Published, DateTime Expires) ListingDates(Dogadjaj d, bool future)
        {
            DateTime eventDay = d.DatumOdrzavanja.Date;
            DateTime published;
            DateTime expiresDay;

            if (future)
            {
                published = RandomDate(FuturePublishFrom, FuturePublishTo)
                    .AddHours(f.Random.Int(8, 22)).AddMinutes(f.Random.Int(0, 59));
                expiresDay = eventDay.AddDays(-f.Random.Int(0, 14));
            }
            else
            {
                published = eventDay.AddDays(-f.Random.Int(2, 90))
                    .AddHours(f.Random.Int(8, 22)).AddMinutes(f.Random.Int(0, 59));
                expiresDay = published.Date.AddDays(f.Random.Int(1, (eventDay - published.Date).Days));
            }

            return (published, expiresDay.AddHours(f.Random.Int(8, 20)));
        }

        private void CheckFutureFreeShare()
        {
            int total = 0;
            int free = 0;

            foreach (Karta t in data.Tickets)
            {
                if (!data.IsFuture(t.Dogadjaj!)) continue;
                total++;
                if (t.Listing == null) free++;
            }

            if (total == 0 || free < MinFutureFreeShare * total)
                throw new InvalidOperationException(
                    $"Slobodno je samo {free} od {total} karata budućih događaja; potrebno je bar {MinFutureFreeShare:P0}.");
        }

        private T Weighted<T>(T[] items, float[] weights)
        {
            double total = weights.Sum(w => (double)w);
            double roll = f.Random.Double() * total;

            for (int i = 0; i < items.Length; i++)
            {
                roll -= weights[i];
                if (roll < 0)
                    return items[i];
            }

            return items[Array.FindLastIndex(weights, w => w > 0)];
        }

        private DateTime RandomDate(DateTime from, DateTime to) =>
            from.AddDays(f.Random.Int(0, (to - from).Days));

        private static string Capitalize(string text) =>
            text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

        private sealed class EventLayout
        {
            private readonly Faker f;

            public List<SeatBlock> Regular { get; } = new();
            public SeatBlock Vip { get; }
            public SeatBlock? SkyBox { get; }
            public SeatBlock Floor { get; }

            public EventLayout(Faker f, int ticketCount)
            {
                this.f = f;
                decimal basePrice = f.Random.Int(8, 50) * 100m;
                int sectors = Math.Max(2, (int)Math.Ceiling(ticketCount * 1.5 / (RowsPerSector * SeatsPerRow)));

                for (int i = 0; i < sectors; i++)
                    Regular.Add(new SeatBlock(SectorName(i), RowsPerSector, SeatsPerRow, TipKarte.sedeca,
                        RoundPrice(basePrice * (decimal)f.Random.Double(0.8, 1.6))));

                Vip = new SeatBlock("VIP", 5, 20, TipKarte.vip, RoundPrice(basePrice * 3));
                SkyBox = ticketCount >= 500
                    ? new SeatBlock("Sky Box", 4, 12, TipKarte.sky_box, RoundPrice(basePrice * 6))
                    : null;
                Floor = new SeatBlock("Floor", 0, 0, TipKarte.stajaca, RoundPrice(basePrice * 0.7m));
            }

            public (SeatBlock Block, List<(string Row, string Seat)> Seats) TakeSeats(int size, bool whole)
            {
                double roll = f.Random.Double();
                SeatBlock? preferred = roll < 0.12 ? Floor : roll < 0.17 ? Vip : roll < 0.18 ? SkyBox : null;

                if (preferred != null && preferred.Take(size, whole) is { } preferredSeats)
                    return (preferred, AfterTake(preferred, preferredSeats));

                foreach (SeatBlock block in Regular)
                    if (block.Take(size, whole) is { } seats)
                        return (block, AfterTake(block, seats));

                return (Floor, Floor.Take(size, whole)!);
            }

            private List<(string Row, string Seat)> AfterTake(SeatBlock block, List<(string Row, string Seat)> seats)
            {
                if (f.Random.Bool(0.25f))
                    block.Skip(f.Random.Int(1, 3));
                return seats;
            }

            private static string SectorName(int index)
            {
                string name = "";
                index++;
                while (index > 0)
                {
                    index--;
                    name = (char)('A' + index % 26) + name;
                    index /= 26;
                }
                return name;
            }

            private static decimal RoundPrice(decimal price) =>
                Math.Clamp(Math.Round(price / 50m) * 50m, 500m, 30000m);
        }

        private sealed class SeatBlock
        {
            private int row = 1;
            private int nextSeat = 1;

            public SeatBlock(string sector, int rows, int seatsPerRow, TipKarte type, decimal price)
            {
                Sector = sector;
                Rows = rows;
                SeatsPerRow = seatsPerRow;
                Type = type;
                Price = price;
            }

            public string Sector { get; }
            public int Rows { get; }
            public int SeatsPerRow { get; }
            public TipKarte Type { get; }
            public decimal Price { get; }

            private bool Standing => Rows == 0;
            private bool Exhausted => !Standing && row > Rows;

            public List<(string Row, string Seat)>? Take(int size, bool whole)
            {
                if (Standing)
                    return Enumerable.Repeat(("-", "-"), size).ToList();

                if (Exhausted || size > SeatsPerRow && whole)
                    return null;

                int left = SeatsPerRow - nextSeat + 1;
                if (whole && left < size)
                {
                    NextRow();
                    if (Exhausted) return null;
                    left = SeatsPerRow;
                }

                int take = Math.Min(size, left);
                var seats = new List<(string Row, string Seat)>(take);
                for (int i = 0; i < take; i++)
                    seats.Add((row.ToString(), (nextSeat + i).ToString()));

                Advance(take);
                return seats;
            }

            public void Skip(int seats)
            {
                if (!Standing && !Exhausted)
                    Advance(seats);
            }

            private void Advance(int seats)
            {
                nextSeat += seats;
                if (nextSeat > SeatsPerRow)
                    NextRow();
            }

            private void NextRow()
            {
                row++;
                nextSeat = 1;
            }
        }
    }
}
