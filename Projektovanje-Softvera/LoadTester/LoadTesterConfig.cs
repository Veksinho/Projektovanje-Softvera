using System.Text.Json;
using System.Text.Json.Serialization;

namespace LoadTester
{
    internal sealed record LoadTesterConfig
    {
        private const string FileName = "loadtester.json";
        private const string SolutionFileName = "Projektovanje-Softvera.sln";

        private static readonly JsonSerializerOptions Options = new()
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };

        public required string ServerAddress { get; init; }
        public required int Port { get; init; }
        public required string ManifestPath { get; init; }
        public required string ResultsFolder { get; init; }
        public required int PauseMinMs { get; init; }
        public required int PauseMaxMs { get; init; }
        public required int Seed { get; init; }
        public required int ConnectTimeoutMs { get; init; }
        public required int RequestTimeoutMs { get; init; }

        [JsonIgnore]
        public TimeSpan ConnectTimeout => TimeSpan.FromMilliseconds(ConnectTimeoutMs);

        [JsonIgnore]
        public TimeSpan RequestTimeout => TimeSpan.FromMilliseconds(RequestTimeoutMs);

        public static LoadTesterConfig Load(Arguments arguments)
        {
            string path = Path.Combine(AppContext.BaseDirectory, FileName);

            LoadTesterConfig config = JsonSerializer.Deserialize<LoadTesterConfig>(File.ReadAllText(path), Options)
                ?? throw new InvalidDataException($"{FileName} je prazan.");

            config.Check();

            string baseFolder = FindSolutionFolder() ?? AppContext.BaseDirectory;

            return config with
            {
                ServerAddress = arguments.Address ?? config.ServerAddress,
                ManifestPath = arguments.ManifestPath != null
                    ? Path.GetFullPath(arguments.ManifestPath)
                    : Path.GetFullPath(ManifestForSize(config.ManifestPath, arguments.Size), baseFolder),
                ResultsFolder = Path.GetFullPath(config.ResultsFolder, baseFolder)
            };
        }

        private static string ManifestForSize(string configuredPath, string? size) =>
            size == null
                ? configuredPath
                : Path.Combine(Path.GetDirectoryName(configuredPath) ?? "", $"manifest-{size}.json");

        private void Check()
        {
            Require(!string.IsNullOrWhiteSpace(ServerAddress), nameof(ServerAddress), "je obavezan");
            Require(Port is > 0 and <= 65535, nameof(Port), "mora biti između 1 i 65535");
            Require(!string.IsNullOrWhiteSpace(ManifestPath), nameof(ManifestPath), "je obavezan");
            Require(!string.IsNullOrWhiteSpace(ResultsFolder), nameof(ResultsFolder), "je obavezan");
            Require(PauseMinMs >= 0, nameof(PauseMinMs), "ne može biti negativan");
            Require(PauseMaxMs >= PauseMinMs, nameof(PauseMaxMs), $"ne može biti manji od {nameof(PauseMinMs)}");
            Require(ConnectTimeoutMs > 0, nameof(ConnectTimeoutMs), "mora biti veći od nule");
            Require(RequestTimeoutMs > 0, nameof(RequestTimeoutMs), "mora biti veći od nule");
        }

        private static void Require(bool valid, string key, string message)
        {
            if (!valid)
                throw new InvalidDataException($"{FileName}: {key} {message}.");
        }

        private static string? FindSolutionFolder()
        {
            DirectoryInfo? folder = new(AppContext.BaseDirectory);

            while (folder != null)
            {
                if (File.Exists(Path.Combine(folder.FullName, SolutionFileName)))
                    return folder.FullName;

                folder = folder.Parent;
            }

            return null;
        }
    }
}
