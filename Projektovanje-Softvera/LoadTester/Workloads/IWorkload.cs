using LoadTester.Actions;
using LoadTester.Brokers;
using LoadTester.Results;

namespace LoadTester.Workloads
{
    internal interface IWorkload
    {
        Task RunAsync(VirtualBroker broker, BrokerSession session);

        IEnumerable<ActionVariant> RequiredFor(int instance) => Enumerable.Empty<ActionVariant>();

        List<string> GetMissingActions() => new();

        void WriteResults(RunFolder folder)
        {
        }
    }
}
