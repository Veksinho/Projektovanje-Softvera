using Microsoft.Extensions.Configuration;

namespace Server
{
    public sealed class InstrumentationConfig
    {
        private const string EnabledKey = "Instrumentation:Enabled";
        private const string FolderKey = "Instrumentation:Folder";

        public bool Enabled { get; }

        public string Folder { get; }

        private InstrumentationConfig(bool enabled, string folder)
        {
            Enabled = enabled;
            Folder = folder;
        }

        public static InstrumentationConfig Read(IConfiguration settings)
        {
            string? enabledValue = settings[EnabledKey];

            if (string.IsNullOrWhiteSpace(enabledValue))
            {
                return new InstrumentationConfig(false, "");
            }

            if (!bool.TryParse(enabledValue, out bool enabled))
            {
                throw new InvalidOperationException($"Podešavanje '{EnabledKey}' mora biti true ili false.");
            }

            if (!enabled)
            {
                return new InstrumentationConfig(false, "");
            }

            string? folder = settings[FolderKey];

            if (string.IsNullOrWhiteSpace(folder))
            {
                throw new InvalidOperationException($"Nedostaje podešavanje '{FolderKey}'.");
            }

            return new InstrumentationConfig(true, Path.GetFullPath(folder, AppContext.BaseDirectory));
        }
    }
}
