using Common.Domen;
using Common.Validacija;
using DatabaseBroker;
using SistemskeOperacije.Bezbednost;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace GeneratorPodataka
{
    internal static class Program
    {
        private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("sr-Latn-RS");

        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            if (RehashArguments.IsRequested(args))
                return RunRehash(args);

            Arguments arguments;
            try
            {
                arguments = Arguments.Parse(args);
            }
            catch (ArgumentException ex)
            {
                Console.Error.WriteLine(ex.Message);
                Console.Error.WriteLine(Arguments.Usage);
                return 1;
            }

            try
            {
                return Run(arguments);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Greška: {ex.Message}");
                return 1;
            }
        }

        private static int RunRehash(string[] args)
        {
            RehashArguments arguments;
            try
            {
                arguments = RehashArguments.Parse(args);
            }
            catch (ArgumentException ex)
            {
                Console.Error.WriteLine(ex.Message);
                Console.Error.WriteLine(Arguments.Usage);
                return 1;
            }

            try
            {
                return StressPasswordRehasher.Run(arguments, new DatabaseWriter(DBConfig.ConnectionString));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Greška: {ex.Message}");
                return 1;
            }
        }

        private static int Run(Arguments args)
        {
            foreach (string password in new[] { DataGenerator.StressPassword, DataGenerator.RegularPassword })
                if (!Provera.JeIspravnaSifra(password))
                    throw new InvalidOperationException("Šifra brokera iz generatora ne zadovoljava pravila za šifru.");

            var writer = new DatabaseWriter(DBConfig.ConnectionString);
            Console.WriteLine($"Server:   {writer.DataSource}");
            Console.WriteLine($"Baza:     {writer.Database}");
            Console.WriteLine($"Veličina: {args.SizeLabel} ({args.TicketCount} karata), seed {args.Seed}");
            writer.CheckSchema();

            var total = Stopwatch.StartNew();

            var generation = Stopwatch.StartNew();
            string stressHash = PasswordHasher.Hash(DataGenerator.StressPassword);
            string regularHash = PasswordHasher.Hash(DataGenerator.RegularPassword);
            GeneratedData data = new DataGenerator(args.TicketCount, args.Seed).Generate(stressHash, regularHash);
            DataValidator.ValidateAll(data);
            generation.Stop();
            Console.WriteLine($"Generisanje i provera: {Seconds(generation)}");

            var insert = Stopwatch.StartNew();
            writer.Write(data);
            insert.Stop();
            Console.WriteLine($"Upis u bazu (SqlBulkCopy, jedna transakcija): {Seconds(insert)}");

            Manifest manifest = ManifestBuilder.Build(data, args);
            long manifestBytes = ManifestBuilder.Write(manifest, args.ManifestPath);
            total.Stop();

            Console.WriteLine();
            Console.WriteLine("Redova po tabeli:");
            foreach ((string table, int rows) in writer.CountRows())
                Console.WriteLine($"  {table,-20} {rows.ToString("N0", Culture),10}");

            PrintStatistics(data);

            Console.WriteLine();
            Console.WriteLine($"Manifest: {args.ManifestPath} ({(manifestBytes / 1024.0).ToString("N1", Culture)} KB)");
            Console.WriteLine($"Ukupno vreme punjenja: {Seconds(total)}");
            return 0;
        }

        private static void PrintStatistics(GeneratedData data)
        {
            List<Karta> future = data.Tickets.Where(t => data.IsFuture(t.Dogadjaj!)).ToList();
            int futureFree = future.Count(t => t.Listing == null);
            int listed = data.Tickets.Count(t => t.Listing != null);
            List<string> lastNames = data.Consignors.OfType<FizickoLice>().Select(x => x.Prezime)
                .Concat(data.Brokers.Select(b => b.Prezime))
                .ToList();
            int apostrophes = lastNames.Count(x => x.Contains('\''));

            Console.WriteLine();
            Console.WriteLine($"Budućih događaja: {data.FutureEventIds.Count}, prošlih: {data.Events.Count - data.FutureEventIds.Count}");
            Console.WriteLine($"Karata na listinzima: {Percent(listed, data.Tickets.Count)}");
            Console.WriteLine($"Slobodnih karata budućih događaja: {Percent(futureFree, future.Count)}");
            Console.WriteLine($"Prezimena sa apostrofom: {apostrophes} od {lastNames.Count} ({Percent(apostrophes, lastNames.Count)})");
            Console.WriteLine($"Listinzi po statusu: {string.Join(", ", data.Listings.GroupBy(l => l.Status).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"))}");
            Console.WriteLine($"Sporna grupa: događaj {data.Contested.EventId}, listinzi {string.Join(", ", data.Contested.ListingIds)}, " +
                $"slobodnih karata {data.Contested.Consignors.Sum(c => c.FreeTicketIds.Count)}");
            Console.WriteLine($"Odbačenih i ponovo generisanih redova: {data.RegeneratedRows.Values.Sum()}");
            foreach ((string reason, int count) in data.RegeneratedRows)
                Console.WriteLine($"  {count,6}  {reason}");
        }

        private static string Percent(int part, int whole) =>
            whole == 0 ? "0 %" : ((double)part / whole).ToString("P1", Culture);

        private static string Seconds(Stopwatch sw) =>
            $"{sw.Elapsed.TotalSeconds.ToString("N2", Culture)} s";
    }
}
