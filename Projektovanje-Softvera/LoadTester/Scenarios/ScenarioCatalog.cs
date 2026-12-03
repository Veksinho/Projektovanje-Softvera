namespace LoadTester.Scenarios
{
    internal static class ScenarioCatalog
    {
        private static readonly Dictionary<string, Func<Arguments, LoadScenario>> Factories = new()
        {
            [CheckScenario.ScenarioName] = _ => new CheckScenario(),
            [BaselineScenario.ScenarioName] = a => new BaselineScenario(a.Quick),
            [RampUpScenario.ScenarioName] = a => new RampUpScenario(a.Quick),
            [SpikeScenario.ScenarioName] = a => new SpikeScenario(a.Quick),
            [LoginWaveScenario.ScenarioName] = a => new LoginWaveScenario(a.Quick),
            [DataScalingScenario.ScenarioName] = a => new DataScalingScenario(a.Quick),
            [ConcurrentChangesScenario.ScenarioName] = a => new ConcurrentChangesScenario(a.Quick),
            [SoakScenario.ScenarioName] = a =>
                new SoakScenario(a.Quick, a.DurationMin ?? SoakScenario.DefaultDurationMin)
        };

        public static string Names => string.Join(", ", Factories.Keys);

        public static bool Exists(string name) => Factories.ContainsKey(name);

        public static LoadScenario Create(Arguments arguments) => Factories[arguments.Scenario](arguments);
    }
}
