using System.Globalization;

namespace GeneratorPodataka
{
    internal sealed record RehashArguments(int WorkFactor)
    {
        public const string Command = "--rehash-stress";

        private const int MinWorkFactor = 4;
        private const int MaxWorkFactor = 31;

        public static bool IsRequested(string[] args) => args.Contains(Command);

        public static RehashArguments Parse(string[] args)
        {
            int? workFactor = null;

            for (int i = 0; i < args.Length; i++)
            {
                string name = args[i];

                if (name == Command)
                    continue;

                if (name != "--work-factor")
                    throw new ArgumentException($"Uz {Command} je dozvoljen samo argument --work-factor, a zadat je {name}.");

                if (i + 1 >= args.Length)
                    throw new ArgumentException($"Argument {name} nema vrednost.");

                if (!int.TryParse(args[++i], NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                    || value < MinWorkFactor || value > MaxWorkFactor)
                    throw new ArgumentException($"Work factor mora biti ceo broj od {MinWorkFactor} do {MaxWorkFactor}.");

                workFactor = value;
            }

            if (workFactor == null)
                throw new ArgumentException($"Uz {Command} je obavezan argument --work-factor.");

            return new RehashArguments(workFactor.Value);
        }
    }
}
