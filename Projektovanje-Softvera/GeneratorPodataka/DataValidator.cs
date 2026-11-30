using Common.Domen;
using Common.Domen.Enumeracije;
using Common.Validacija;

namespace GeneratorPodataka
{
    internal sealed class DataValidator
    {
        public const decimal MinPrice = 1.00m;

        private readonly HashSet<string> categoryNames = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> usernames = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> emails = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> jmbgs = new(StringComparer.Ordinal);
        private readonly HashSet<string> pibs = new(StringComparer.Ordinal);
        private readonly HashSet<string> seats = new(StringComparer.Ordinal);
        private readonly HashSet<int> ticketsOnListing = new();

        public string? TryAcceptCategory(KategorijaDogadjaja kd)
        {
            string? error = First(PravilaKategorijaDogadjaja.Proveri(kd));
            if (error != null) return error;

            if (categoryNames.Contains(kd.Naziv))
                return "Kategorija događaja sa unetim nazivom već postoji.";

            categoryNames.Add(kd.Naziv);
            return null;
        }

        public string? TryAcceptBroker(Broker b, bool passwordRequired)
        {
            string? error = First(PravilaBroker.Proveri(b, sifraObavezna: passwordRequired));
            if (error != null) return error;

            if (usernames.Contains(b.KorisnickoIme))
                return "Broker sa unetim korisničkim imenom već postoji.";

            usernames.Add(b.KorisnickoIme);
            return null;
        }

        public static string? CheckSpecializations(Broker b, IReadOnlySet<int> categoryIds)
        {
            var seen = new HashSet<int>();

            foreach (BrokerKategorijaDogadjaja s in b.Specijalizacije)
            {
                int id = s.KategorijaDogadjaja.IdKategorijaDogadjaja;

                if (!categoryIds.Contains(id))
                    return $"Kategorija {id} ne postoji.";
                if (!seen.Add(id))
                    return $"Broker već ima specijalizaciju za kategoriju {id}.";
                if (s.DatumSpecijalizacije == default || s.DatumSpecijalizacije != s.DatumSpecijalizacije.Date)
                    return "Datum specijalizacije mora biti datum bez vremena.";
            }

            return null;
        }

        public static string? CheckEvent(Dogadjaj d, bool future) =>
            First(PravilaDogadjaj.Proveri(d, novi: future));

        public string? TryAcceptConsignor(Konsignator k)
        {
            string? error = First(PravilaKonsignator.Proveri(k));
            if (error != null) return error;

            if (emails.Contains(k.Email))
                return "Konsignator sa unetim e-mailom već postoji.";
            if (k is FizickoLice fl && jmbgs.Contains(fl.Jmbg))
                return "Konsignator sa unetim JMBG-om već postoji.";
            if (k is PravnoLice pl && pibs.Contains(pl.Pib))
                return "Konsignator sa unetim PIB-om već postoji.";

            emails.Add(k.Email);
            if (k is FizickoLice f) jmbgs.Add(f.Jmbg);
            if (k is PravnoLice p) pibs.Add(p.Pib);
            return null;
        }

        public string? TryAcceptTickets(IReadOnlyList<Karta> lot)
        {
            var keys = new List<string>();

            foreach (Karta ka in lot)
            {
                string? error = First(PravilaKarta.Proveri(ka, novi: false));
                if (error != null) return error;

                if (ka.NominalnaCena < MinPrice)
                    return "Nominalna cena karte mora biti najmanje 1,00.";

                string? key = SeatKey(ka);
                if (key == null) continue;

                if (seats.Contains(key) || keys.Contains(key))
                    return "Karta za to sedište na izabranom događaju već postoji.";

                keys.Add(key);
            }

            foreach (string key in keys)
                seats.Add(key);

            return null;
        }

        public string? TryAcceptListing(Listing l, bool futureEvent)
        {
            string? error = CheckListing(l, futureEvent);
            if (error != null) return error;

            foreach (Karta ka in l.Karte)
                if (ticketsOnListing.Contains(ka.IdKarta))
                    return "Karta se već nalazi na drugom listingu.";

            foreach (Karta ka in l.Karte)
                ticketsOnListing.Add(ka.IdKarta);

            return null;
        }

        public static string? CheckListing(Listing l, bool futureEvent)
        {
            string? error = First(PravilaListing.Proveri(l, novi: false));
            if (error != null) return error;

            bool createdAsNew = futureEvent
                && (l.Status == StatusListinga.nacrt || l.Status == StatusListinga.objavljen);
            if (createdAsNew)
            {
                error = First(PravilaListing.Proveri(l, novi: true));
                if (error != null) return error;
            }

            if (l.CenaPoKarti < MinPrice)
                return "Cena po karti listinga mora biti najmanje 1,00.";

            if (l.DatumIsteka <= l.DatumObjave)
                return "Datum isteka listinga mora biti posle datuma objave.";

            Dogadjaj dogadjaj = l.Karte[0].Dogadjaj!;

            foreach (Karta ka in l.Karte)
            {
                if (ka.Konsignator!.IdKonsignator != l.Konsignator!.IdKonsignator)
                    return "Sve karte listinga moraju pripadati istom konsignatoru.";
                if (ka.Dogadjaj!.IdDogadjaj != dogadjaj.IdDogadjaj)
                    return "Sve karte listinga moraju biti za isti događaj.";
                if (ka.Listing != l)
                    return "Karta listinga nije vezana za taj listing.";
                if (ka.Status != TicketStatusFor(l.Status!.Value))
                    return "Status karte ne odgovara statusu listinga.";
            }

            if (l.DatumIsteka.Date > dogadjaj.DatumOdrzavanja.Date)
                return "Datum isteka listinga ne može biti posle datuma održavanja događaja.";

            if (createdAsNew && dogadjaj.DatumOdrzavanja.Date <= DateTime.Today)
                return "Listing se može kreirati samo za događaj koji se održava posle današnjeg dana.";

            return null;
        }

        public static StatusKarte TicketStatusFor(StatusListinga status) => status switch
        {
            StatusListinga.realizovan => StatusKarte.prodata,
            StatusListinga.povucen => StatusKarte.povucena,
            _ => StatusKarte.plasirana
        };

        public static void ValidateAll(GeneratedData data)
        {
            var v = new DataValidator();
            var errors = new List<string>();

            void Add(string what, string? error)
            {
                if (error != null) errors.Add($"{what}: {error}");
            }

            var categoryIds = data.Categories.Select(c => c.IdKategorijaDogadjaja).ToHashSet();

            foreach (KategorijaDogadjaja kd in data.Categories)
                Add($"kategorija {kd.IdKategorijaDogadjaja}", v.TryAcceptCategory(kd));

            foreach (Broker b in data.Brokers)
            {
                Add($"broker {b.IdBroker}", v.TryAcceptBroker(b, passwordRequired: false));
                Add($"broker {b.IdBroker}", CheckSpecializations(b, categoryIds));
                if (string.IsNullOrEmpty(b.SifraHash) || b.Sifra != null)
                    errors.Add($"broker {b.IdBroker}: šifra nije heširana.");
            }

            foreach (Dogadjaj d in data.Events)
                Add($"događaj {d.IdDogadjaj}", CheckEvent(d, data.IsFuture(d)));

            foreach (Konsignator k in data.Consignors)
                Add($"konsignator {k.IdKonsignator}", v.TryAcceptConsignor(k));

            foreach (Karta ka in data.Tickets)
            {
                Add($"karta {ka.IdKarta}", v.TryAcceptTickets(new[] { ka }));

                if (ka.Listing == null && ka.Status != StatusKarte.u_inventaru)
                    errors.Add($"karta {ka.IdKarta}: slobodna karta nije u inventaru.");
                if (ka.Listing != null && !ka.Listing.Karte.Contains(ka))
                    errors.Add($"karta {ka.IdKarta}: listing ne sadrži kartu.");
            }

            foreach (Listing l in data.Listings)
                Add($"listing {l.IdListing}", v.TryAcceptListing(l, data.IsFuture(l.Karte[0].Dogadjaj!)));

            for (int i = 0; i < data.Tickets.Count; i++)
                if (data.Tickets[i].IdKarta != i + 1)
                    errors.Add($"karta na mestu {i + 1} ima id {data.Tickets[i].IdKarta}.");

            if (errors.Count > 0)
                throw new InvalidOperationException(
                    $"Završna provera podataka nije prošla ({errors.Count} grešaka). Prva: {errors[0]}");
        }

        private static string? SeatKey(Karta ka)
        {
            string sektor = ka.Sektor.Trim();
            string red = ka.Red.Trim();
            string sediste = ka.Sediste.Trim();

            if (sektor == "-" || red == "-" || sediste == "-")
                return null;

            return $"{ka.Dogadjaj!.IdDogadjaj}|{sektor.ToUpperInvariant()}|{red.ToUpperInvariant()}|{sediste.ToUpperInvariant()}";
        }

        private static string? First(List<GreskaValidacije> errors) =>
            errors.Count == 0 ? null : errors[0].Poruka;
    }
}
