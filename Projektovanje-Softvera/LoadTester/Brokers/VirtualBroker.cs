using LoadTester.Actions;
using LoadTester.Protocol;

namespace LoadTester.Brokers
{
    internal sealed class VirtualBroker
    {
        private readonly SemaphoreSlim gate = new(1, 1);
        private long lastUsedTicks = Environment.TickCount64;

        public int Instance { get; }
        public string Username { get; }
        public InstanceData Data { get; }
        public Random Random { get; }
        public Queue<ActionVariant> RequiredVariants { get; }

        public StressClient? Client { get; private set; }
        public int BrokerId { get; private set; }

        public bool IsConnected => Client is { IsBroken: false };
        public bool IsLoggedIn => IsConnected && BrokerId > 0;

        public VirtualBroker(int instance, string username, InstanceData data, Random random,
            IEnumerable<ActionVariant> requiredVariants)
        {
            Instance = instance;
            Username = username;
            Data = data;
            Random = random;
            RequiredVariants = new Queue<ActionVariant>(requiredVariants);
        }

        public async Task UseAsync(Func<Task> work)
        {
            await gate.WaitAsync();

            try
            {
                await work();
            }
            finally
            {
                if (Client is { IsBroken: true })
                    CloseConnection();

                lastUsedTicks = Environment.TickCount64;
                gate.Release();
            }
        }

        public void SetConnection(StressClient client)
        {
            CloseConnection();
            Client = client;
        }

        public void SetLoggedIn(int brokerId) => BrokerId = brokerId;

        public bool CloseIfIdle(TimeSpan idleLimit)
        {
            if (!gate.Wait(0))
                return false;

            try
            {
                if (Client == null || Environment.TickCount64 - lastUsedTicks < idleLimit.TotalMilliseconds)
                    return false;

                CloseConnection();
                return true;
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task CloseAsync(TimeSpan timeout)
        {
            bool entered = await gate.WaitAsync(timeout);

            try
            {
                CloseConnection();
            }
            finally
            {
                if (entered)
                    gate.Release();
            }
        }

        private void CloseConnection()
        {
            Client?.Dispose();
            Client = null;
            BrokerId = 0;
        }
    }
}
