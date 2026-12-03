using LoadTester.Data;
using LoadTester.Results;
using LoadTester.Scenarios;
using System.Text;

namespace LoadTester
{
    internal static class Program
    {
        private const int ExitOk = 0;
        private const int ExitError = 1;
        private const int ExitCheckFailed = 2;

        private static async Task<int> Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            try
            {
                Arguments arguments = Arguments.Parse(args);
                LoadTesterConfig config = LoadTesterConfig.Load(arguments);
                return await RunAsync(arguments, config);
            }
            catch (ArgumentException ex)
            {
                Console.Error.WriteLine(ex.Message);
                Console.Error.WriteLine(Arguments.Usage);
                return ExitError;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Greška: {ex.Message}");
                return ExitError;
            }
        }

        private static async Task<int> RunAsync(Arguments arguments, LoadTesterConfig config)
        {
            LoadScenario definition = ScenarioCatalog.Create(arguments);

            Manifest manifest = Manifest.Load(config.ManifestPath);

            if (arguments.Size != null && manifest.Size != arguments.Size)
                throw new InvalidDataException(
                    $"Manifest je za veličinu {manifest.Size}, a --size je {arguments.Size}. Test nije pokrenut.");

            if (manifest.StressBrokers.Usernames.Count < definition.MaxClients)
                throw new InvalidDataException(
                    $"Manifest ima {manifest.StressBrokers.Usernames.Count} stres brokera, " +
                    $"a scenario traži {definition.MaxClients}.");

            DateTime startedUtc = DateTime.UtcNow;
            RunFolder folder = RunFolder.Create(config.ResultsFolder, startedUtc.ToLocalTime(), arguments);
            Console.WriteLine($"Rezultati: {folder.FolderPath}");

            var warnings = new RunWarnings();
            using var requestLog = new RequestLog(folder.RequestsFile, warnings);
            using var cpuMonitor = new CpuMonitor(folder.CpuFile, warnings);
            var runner = new ScenarioRunner(definition, config, manifest, requestLog, warnings);

            var metadata = new RunMetadata
            {
                Arguments = arguments,
                Configuration = config,
                Manifest = new ManifestSummary(manifest.Size, manifest.TicketCount, manifest.Seed),
                Scenario = runner.Summarize(),
                StartedUtc = startedUtc
            };

            if (arguments.Quick && !definition.Quick)
                warnings.Add(
                    $"Scenario {definition.Name} ignoriše --quick i traje puno vreme ({definition.Duration.TotalMinutes:0.#} min).");

            if (metadata.GitHash.EndsWith("-dirty", StringComparison.Ordinal) || metadata.GitHash == "unknown")
                warnings.Add($"LoadTester nije izgrađen iz čistog commit-a (git hash: {metadata.GitHash}).");

            try
            {
                runner.Run(folder.FolderPath);
            }
            catch (Exception ex)
            {
                metadata.Error = ex.ToString();
                metadata.ExitCode = ExitError;
                Console.Error.WriteLine($"Greška: {ex.Message}");
            }

            await runner.CloseAsync();
            requestLog.Dispose();
            cpuMonitor.Dispose();
            runner.WriteResults(folder);

            metadata.ScenarioStartedUtc = runner.StartedUtc;
            metadata.EndedUtc = DateTime.UtcNow;
            metadata.VirtualBrokerCount = runner.VirtualBrokerCount;
            metadata.IdleClosedConnectionCount = runner.IdleClosedCount;
            metadata.RequestCounts = requestLog.Counts;
            metadata.FailureCount = requestLog.FailureCount;
            metadata.MissingActions = runner.GetMissingActions();

            if (metadata.MissingActions.Count > 0)
                warnings.Add($"Nisu uspešno izvršene akcije: {string.Join(", ", metadata.MissingActions)}.");

            if (metadata.ExitCode == ExitOk && definition.RequiresAllActions
                && (metadata.FailureCount > 0 || (metadata.MissingActions.Count > 0 && !definition.Quick)))
                metadata.ExitCode = ExitCheckFailed;

            metadata.Warnings = warnings.ToList();
            metadata.Save(folder.MetadataFile);

            PrintSummary(metadata, folder);
            return metadata.ExitCode;
        }

        private static void PrintSummary(RunMetadata metadata, RunFolder folder)
        {
            Console.WriteLine();
            Console.WriteLine($"Neuspelih zahteva i pokušaja povezivanja: {metadata.FailureCount}");
            Console.WriteLine($"Upozorenja: {metadata.Warnings.Count}");
            Console.WriteLine($"Izlazni kôd: {metadata.ExitCode}");
            Console.WriteLine($"Rezultati: {folder.FolderPath}");
        }
    }
}
