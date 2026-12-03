using SistemskeOperacije.Bezbednost;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace GeneratorPodataka
{
    internal static class StressPasswordRehasher
    {
        public static int Run(RehashArguments args, DatabaseWriter writer)
        {
            Console.WriteLine($"Server:      {writer.DataSource}");
            Console.WriteLine($"Baza:        {writer.Database}");
            writer.CheckSchema();
            Console.WriteLine($"Work factor stres brokera pre izmene: {Describe(writer.ReadStressBrokerWorkFactors())}");

            var hashing = Stopwatch.StartNew();
            string hash = HashWithWorkFactor(DataGenerator.StressPassword, args.WorkFactor);
            hashing.Stop();

            if (!PasswordHasher.Verify(DataGenerator.StressPassword, hash) || WorkFactorOf(hash) != args.WorkFactor)
                throw new InvalidOperationException("Novi heš šifre stres brokera nije ispravan. Baza nije menjana.");

            int updated = writer.UpdateStressBrokerHashes(hash, DataGenerator.StressBrokerCount);

            Console.WriteLine($"Novi work factor: {args.WorkFactor}");
            Console.WriteLine($"Vreme jednog heširanja: {hashing.Elapsed.TotalMilliseconds.ToString("N0", CultureInfo.GetCultureInfo("sr-Latn-RS"))} ms");
            Console.WriteLine($"Izmenjeno stres brokera: {updated}");
            Console.WriteLine($"Work factor stres brokera posle izmene: {Describe(writer.ReadStressBrokerWorkFactors())}");
            Console.WriteLine($"Postavi isti work factor ({args.WorkFactor}) u Server/appsettings.Stres.json pre pokretanja servera.");
            return 0;
        }

        private static string HashWithWorkFactor(string password, int workFactor)
        {
            string settingsPath = Path.Combine(Path.GetTempPath(), $"GeneratorPodataka-{Guid.NewGuid():N}.json");

            try
            {
                File.WriteAllText(settingsPath,
                    $"{{\"PasswordHashing\":{{\"WorkFactor\":{workFactor.ToString(CultureInfo.InvariantCulture)}}}}}",
                    new UTF8Encoding(false));
                PasswordHashingConfig.FileName = settingsPath;

                if (PasswordHashingConfig.WorkFactor != workFactor)
                    throw new InvalidOperationException("Work factor nije učitan iz privremenog podešavanja.");

                return PasswordHasher.Hash(password);
            }
            finally
            {
                File.Delete(settingsPath);
            }
        }

        private static int WorkFactorOf(string hash)
        {
            string[] parts = hash.Split('$');

            return parts.Length > 3 && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                ? value
                : -1;
        }

        private static string Describe(List<string> workFactors) =>
            workFactors.Count == 0 ? "nema stres brokera" : string.Join(", ", workFactors);
    }
}
