using LoadTester.Scenarios;
using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LoadTester
{
    internal sealed record Arguments(
        string Scenario,
        int Repetition,
        string Label,
        string? Address,
        string? ManifestPath,
        bool Quick,
        int? DurationMin,
        int? WfLabel,
        string? Size)
    {
        public const int MinWorkFactor = 4;
        public const int MaxWorkFactor = 31;

        private const string DefaultLabel = "unlabeled";

        private static readonly Regex LabelPattern = new("^[A-Za-z0-9._-]{1,50}$");

        public static readonly string[] Sizes = { "1k", "10k", "50k", "200k" };

        public static string Usage =>
            "Upotreba:" + Environment.NewLine +
            "  LoadTester --scenario <naziv> [--repetition <broj>] [--label <oznaka>] [--address <adresa>]" +
            Environment.NewLine +
            "             [--manifest <putanja>] [--quick] [--duration-min <minuti>] [--wf-label <broj>]" +
            Environment.NewLine +
            $"             [--size {string.Join("|", Sizes)}]" + Environment.NewLine +
            $"  Scenariji: {ScenarioCatalog.Names}";

        [JsonIgnore]
        public string? FolderQualifier => Scenario switch
        {
            DataScalingScenario.ScenarioName => Size,
            LoginWaveScenario.ScenarioName => $"wf{WfLabel}",
            _ => null
        };

        public static Arguments Parse(string[] args)
        {
            string? scenario = null;
            int repetition = 1;
            string label = DefaultLabel;
            string? address = null;
            string? manifestPath = null;
            bool quick = false;
            int? durationMin = null;
            int? wfLabel = null;
            string? size = null;

            for (int i = 0; i < args.Length; i++)
            {
                string name = args[i];

                if (name == "--quick")
                {
                    quick = true;
                    continue;
                }

                if (name is not ("--scenario" or "--repetition" or "--label" or "--address" or "--manifest"
                    or "--duration-min" or "--wf-label" or "--size"))
                    throw new ArgumentException($"Nepoznat argument: {name}.");

                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith("--"))
                    throw new ArgumentException($"Argument {name} nema vrednost.");

                string value = args[++i];

                switch (name)
                {
                    case "--scenario":
                        scenario = value;
                        break;

                    case "--repetition":
                        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out repetition)
                            || repetition < 1)
                            throw new ArgumentException("Ponavljanje mora biti ceo broj veći od nule.");
                        break;

                    case "--label":
                        if (!LabelPattern.IsMatch(value))
                            throw new ArgumentException(
                                "Oznaka sme da sadrži samo slova engleske abecede, cifre, tačku, crticu i donju crtu " +
                                "(najviše 50 znakova).");
                        label = value;
                        break;

                    case "--address":
                        address = value;
                        break;

                    case "--manifest":
                        manifestPath = value;
                        break;

                    case "--duration-min":
                        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int minutes)
                            || minutes < 1)
                            throw new ArgumentException("Trajanje mora biti ceo broj minuta veći od nule.");
                        durationMin = minutes;
                        break;

                    case "--wf-label":
                        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int workFactor)
                            || workFactor < MinWorkFactor || workFactor > MaxWorkFactor)
                            throw new ArgumentException(
                                $"Oznaka work factor-a mora biti ceo broj od {MinWorkFactor} do {MaxWorkFactor}.");
                        wfLabel = workFactor;
                        break;

                    case "--size":
                        if (!Sizes.Contains(value))
                            throw new ArgumentException($"Veličina mora biti jedna od: {string.Join(", ", Sizes)}.");
                        size = value;
                        break;
                }
            }

            if (scenario == null)
                throw new ArgumentException("Argument --scenario je obavezan.");

            if (!ScenarioCatalog.Exists(scenario))
                throw new ArgumentException($"Nepoznat scenario: {scenario}. Scenariji: {ScenarioCatalog.Names}.");

            if (durationMin != null && scenario != SoakScenario.ScenarioName)
                throw new ArgumentException(
                    $"Argument --duration-min važi samo za scenario {SoakScenario.ScenarioName}.");

            RequireOnlyFor(wfLabel != null, "--wf-label", LoginWaveScenario.ScenarioName, scenario);
            RequireOnlyFor(size != null, "--size", DataScalingScenario.ScenarioName, scenario);

            return new Arguments(scenario, repetition, label, address, manifestPath, quick, durationMin, wfLabel, size);
        }

        private static void RequireOnlyFor(bool present, string name, string owner, string scenario)
        {
            if (present && scenario != owner)
                throw new ArgumentException($"Argument {name} važi samo za scenario {owner}.");

            if (!present && scenario == owner)
                throw new ArgumentException($"Za scenario {owner} argument {name} je obavezan.");
        }
    }
}
