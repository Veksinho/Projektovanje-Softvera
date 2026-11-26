using DatabaseBroker;
using SistemskeOperacije.Bezbednost;

namespace Server
{
    internal static class Program
    {
        private static readonly string[] AllowedArguments = { "--stres", "--start" };

        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();

            if (args.Any(arg => !AllowedArguments.Contains(arg, StringComparer.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Nepoznati argumenti, server nije pokrenut.",
                    "Greška", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            bool stress = args.Contains("--stres", StringComparer.OrdinalIgnoreCase);
            bool autoStart = args.Contains("--start", StringComparer.OrdinalIgnoreCase);
            string settingsFile = stress ? "appsettings.Stres.json" : "appsettings.json";

            DBConfig.FileName = settingsFile;
            PasswordHashingConfig.FileName = settingsFile;

            Application.Run(new FrmServer(stress ? "Stres" : "razvoj", settingsFile, autoStart));
        }
    }
}
