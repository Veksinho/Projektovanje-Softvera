using System.Globalization;

namespace LoadTester.Results
{
    internal sealed class RunFolder
    {
        public string FolderPath { get; }

        public string RequestsFile => Path.Combine(FolderPath, "requests.csv");
        public string CpuFile => Path.Combine(FolderPath, "cpu-b.csv");
        public string MetadataFile => Path.Combine(FolderPath, "metadata.json");
        public string ContestedSummaryFile => Path.Combine(FolderPath, "contested-summary.csv");

        private RunFolder(string folderPath)
        {
            FolderPath = folderPath;
        }

        public static RunFolder Create(string resultsFolder, DateTime startedLocal, Arguments arguments)
        {
            string timestamp = startedLocal.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string qualifier = arguments.FolderQualifier == null ? "" : $"_{arguments.FolderQualifier}";
            string name = $"{timestamp}_{arguments.Scenario}{qualifier}_{arguments.Label}_r{arguments.Repetition}";
            string folderPath = Path.Combine(resultsFolder, name);

            if (Directory.Exists(folderPath))
                throw new IOException($"Folder rezultata već postoji: {folderPath}");

            Directory.CreateDirectory(folderPath);
            return new RunFolder(folderPath);
        }
    }
}
