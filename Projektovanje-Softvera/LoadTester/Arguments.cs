using LoadTester.Scenarios;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LoadTester
{
    internal sealed record Arguments(
        string Scenario,
        int Repetition,
        string Label,
        string? Address,
        string? ManifestPath,
        bool Quick)
    {
        private const string DefaultLabel = "unlabeled";

        private static readonly Regex LabelPattern = new("^[A-Za-z0-9._-]{1,50}$");

        public static string Usage =>
            "Upotreba:" + Environment.NewLine +
            "  LoadTester --scenario <naziv> [--repetition <broj>] [--label <oznaka>] [--address <adresa>]" +
            Environment.NewLine +
            "             [--manifest <putanja>] [--quick]" + Environment.NewLine +
            $"  Scenariji: {ScenarioCatalog.Names}";

        public static Arguments Parse(string[] args)
        {
            string? scenario = null;
            int repetition = 1;
            string label = DefaultLabel;
            string? address = null;
            string? manifestPath = null;
            bool quick = false;

            for (int i = 0; i < args.Length; i++)
            {
                string name = args[i];

                if (name == "--quick")
                {
                    quick = true;
                    continue;
                }

                if (name is not ("--scenario" or "--repetition" or "--label" or "--address" or "--manifest"))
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
                }
            }

            if (scenario == null)
                throw new ArgumentException("Argument --scenario je obavezan.");

            if (ScenarioCatalog.Find(scenario) == null)
                throw new ArgumentException($"Nepoznat scenario: {scenario}. Scenariji: {ScenarioCatalog.Names}.");

            return new Arguments(scenario, repetition, label, address, manifestPath, quick);
        }
    }
}
