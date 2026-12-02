namespace LoadTester.Scenarios
{
    internal static class ScenarioCatalog
    {
        private const int CheckMaxClients = 2;

        private static readonly List<ScenarioDefinition> Definitions = new()
        {
            new ScenarioDefinition(
                "provera",
                CheckMaxClients,
                new[] { new ScenarioPhase("steady", CheckMaxClients, TimeSpan.FromMinutes(1)) },
                RequiresAllActions: true)
        };

        public static string Names => string.Join(", ", Definitions.Select(d => d.Name));

        public static ScenarioDefinition? Find(string name) =>
            Definitions.FirstOrDefault(d => d.Name == name);
    }
}
