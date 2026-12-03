using System.Globalization;

namespace GeneratorPodataka
{
    internal sealed record Arguments(int TicketCount, int Seed, string ManifestPath)
    {
        public const int DefaultSeed = 2026;

        private const string SolutionFileName = "Projektovanje-Softvera.sln";
        private static readonly int[] AllowedTicketCounts = { 1000, 10000, 50000, 200000 };

        public string SizeLabel => SizeLabelFor(TicketCount);

        public static string SizeLabelFor(int ticketCount) =>
            $"{ticketCount / 1000}k";

        public static Arguments Parse(string[] args)
        {
            int? ticketCount = null;
            int seed = DefaultSeed;
            string? manifestPath = null;

            for (int i = 0; i < args.Length; i++)
            {
                string name = args[i];

                if (i + 1 >= args.Length)
                    throw new ArgumentException($"Argument {name} nema vrednost.");

                string value = args[++i];

                switch (name)
                {
                    case "--karata":
                        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int count)
                            || !AllowedTicketCounts.Contains(count))
                            throw new ArgumentException(
                                $"Broj karata mora biti jedan od: {string.Join(", ", AllowedTicketCounts)}.");
                        ticketCount = count;
                        break;

                    case "--seed":
                        if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seed))
                            throw new ArgumentException("Seed mora biti ceo broj.");
                        break;

                    case "--manifest":
                        if (string.IsNullOrWhiteSpace(value))
                            throw new ArgumentException("Putanja manifesta nije zadata.");
                        manifestPath = value;
                        break;

                    default:
                        throw new ArgumentException($"Nepoznat argument: {name}.");
                }
            }

            if (ticketCount == null)
                throw new ArgumentException("Argument --karata je obavezan.");

            string path = Path.GetFullPath(manifestPath ?? DefaultManifestPath(ticketCount.Value));
            return new Arguments(ticketCount.Value, seed, path);
        }

        public static string Usage =>
            "Upotreba:" + Environment.NewLine +
            "  GeneratorPodataka --karata 1000|10000|50000|200000 [--seed <broj>] [--manifest <putanja>]" + Environment.NewLine +
            $"  Podrazumevani seed je {DefaultSeed}, a manifest ide u stres/manifest/manifest-<velicina>.json u folderu solution-a." + Environment.NewLine +
            "  GeneratorPodataka --rehash-stress --work-factor <4-31>" + Environment.NewLine +
            "  Ponovo hešira šifru stres brokera sa zadatim work factor-om (posle vraćanja backup-a).";

        private static string DefaultManifestPath(int ticketCount)
        {
            string root = FindSolutionDirectory() ?? Directory.GetCurrentDirectory();
            return Path.Combine(root, "stres", "manifest", $"manifest-{SizeLabelFor(ticketCount)}.json");
        }

        private static string? FindSolutionDirectory()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                DirectoryInfo? dir = new(start);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, SolutionFileName)))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            return null;
        }
    }
}
