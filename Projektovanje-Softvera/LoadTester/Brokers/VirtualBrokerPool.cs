using System.Collections.Concurrent;

namespace LoadTester.Brokers
{
    internal sealed class VirtualBrokerPool
    {
        private static readonly TimeSpan IdleLimit = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(5);

        private readonly ConcurrentDictionary<int, VirtualBroker> brokers = new();
        private readonly Func<int, VirtualBroker> create;
        private readonly CancellationTokenSource stopping = new();
        private readonly Task idleCheck;
        private int idleClosedCount;

        public int BrokerCount => brokers.Count;
        public int IdleClosedCount => Volatile.Read(ref idleClosedCount);

        public VirtualBrokerPool(Func<int, VirtualBroker> create)
        {
            this.create = create;
            idleCheck = Task.Run(CloseIdleConnectionsAsync);
        }

        public VirtualBroker Get(int instance) => brokers.GetOrAdd(instance, create);

        public async Task CloseAllAsync()
        {
            stopping.Cancel();
            await idleCheck;
            await Task.WhenAll(brokers.Values.Select(b => b.CloseAsync(CloseTimeout)));
        }

        private async Task CloseIdleConnectionsAsync()
        {
            using var timer = new PeriodicTimer(CheckInterval);

            try
            {
                while (await timer.WaitForNextTickAsync(stopping.Token))
                {
                    foreach (VirtualBroker broker in brokers.Values)
                    {
                        if (broker.CloseIfIdle(IdleLimit))
                            Interlocked.Increment(ref idleClosedCount);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
