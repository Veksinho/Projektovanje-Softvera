using LoadTester.Data;
using LoadTester.Results;
using LoadTester.Scenarios;

namespace LoadTester.Workloads
{
    internal sealed record WorkloadContext(
        LoadScenario Scenario,
        LoadTesterConfig Config,
        Manifest Manifest,
        RunWarnings Warnings);
}
