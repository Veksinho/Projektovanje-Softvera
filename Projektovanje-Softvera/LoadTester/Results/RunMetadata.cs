using LoadTester.Scenarios;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace LoadTester.Results
{
    internal sealed class RunMetadata
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public string LoadTesterVersion { get; } = AssemblyVersion(typeof(RunMetadata).Assembly);
        public string GitHash { get; } = ReadGitHash();
        public string NBomberVersion { get; } = AssemblyVersion(typeof(NBomber.CSharp.NBomberRunner).Assembly);
        public string DotNetVersion { get; } = RuntimeInformation.FrameworkDescription;
        public string OperatingSystem { get; } = RuntimeInformation.OSDescription;
        public string MachineName { get; } = Environment.MachineName;
        public int ProcessorCount { get; } = Environment.ProcessorCount;

        public required Arguments Arguments { get; init; }
        public required LoadTesterConfig Configuration { get; init; }
        public required ManifestSummary Manifest { get; init; }
        public required ScenarioSummary Scenario { get; init; }
        public required DateTime StartedUtc { get; init; }

        public DateTime? ScenarioStartedUtc { get; set; }
        public DateTime? EndedUtc { get; set; }
        public int VirtualBrokerCount { get; set; }
        public int IdleClosedConnectionCount { get; set; }
        public IReadOnlyDictionary<string, SortedDictionary<string, int>>? RequestCounts { get; set; }
        public int FailureCount { get; set; }
        public List<string> MissingActions { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public string? Error { get; set; }
        public int ExitCode { get; set; }

        public void Save(string path) =>
            File.WriteAllText(path, JsonSerializer.Serialize(this, Options), CsvFormat.Encoding);

        private static string AssemblyVersion(Assembly assembly) =>
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "unknown";

        private static string ReadGitHash() =>
            typeof(RunMetadata).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "GitHash")?.Value
            ?? "unknown";
    }

    internal sealed record ManifestSummary(string Size, int TicketCount, int Seed);

    internal sealed record ScenarioSummary(
        string Name,
        int MaxClients,
        int PauseMinMs,
        int PauseMaxMs,
        bool Quick,
        TimeSpan WarmUp,
        IReadOnlyList<ScenarioPhase> Phases);
}
