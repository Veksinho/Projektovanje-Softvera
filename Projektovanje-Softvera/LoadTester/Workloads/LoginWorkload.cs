using LoadTester.Brokers;
using LoadTester.Results;

namespace LoadTester.Workloads
{
    internal sealed class LoginWorkload : IWorkload
    {
        private readonly WorkloadContext context;
        private int successCount;

        public LoginWorkload(WorkloadContext context)
        {
            this.context = context;
        }

        public async Task RunAsync(VirtualBroker broker, BrokerSession session)
        {
            if (!await session.EnsureConnectedAsync())
                return;

            if (await session.LoginAsync(context.Manifest.StressBrokers.Password))
                Interlocked.Increment(ref successCount);
        }

        public void WriteResults(RunFolder folder)
        {
            if (Volatile.Read(ref successCount) == 0)
                context.Warnings.Add("Nijedna prijava nije uspela. Proveri da baza odgovara manifestu i da je " +
                    "posle vraćanja backup-a pokrenut rehash stres brokera.");
        }
    }
}
