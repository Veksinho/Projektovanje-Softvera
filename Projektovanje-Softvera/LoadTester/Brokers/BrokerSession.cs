using Common.Domen;
using Common.Komunikacija;
using LoadTester.Actions;
using LoadTester.Protocol;
using LoadTester.Results;
using NBomber.Contracts;
using NBomber.CSharp;
using System.Diagnostics;
using System.Net.Sockets;

namespace LoadTester.Brokers
{
    internal sealed class BrokerSession
    {
        public const string ConnectOperation = "Connect";

        private const int MaxConnectAttempts = 3;
        private static readonly TimeSpan ConnectRetryPause = TimeSpan.FromSeconds(1);

        private readonly IScenarioContext context;
        private readonly VirtualBroker broker;
        private readonly LoadTesterConfig config;
        private readonly RequestLog requestLog;
        private readonly string scenario;
        private readonly string phase;

        public InstanceData Data => broker.Data;
        public Random Random => broker.Random;
        public int BrokerId => broker.BrokerId;

        public string? ReplacedAction { get; set; }
        public bool HasFailed { get; private set; }

        public BrokerSession(IScenarioContext context, VirtualBroker broker, LoadTesterConfig config,
            RequestLog requestLog, string scenario, string phase)
        {
            this.context = context;
            this.broker = broker;
            this.config = config;
            this.requestLog = requestLog;
            this.scenario = scenario;
            this.phase = phase;
        }

        public async Task<bool> EnsureLoggedInAsync(string password)
        {
            if (!broker.IsConnected && !await ConnectAsync())
                return false;

            if (broker.IsLoggedIn)
                return true;

            ProtocolResult<Broker> result = await SendAsync<Broker>(Operacija.PrijaviBroker,
                new Broker { KorisnickoIme = broker.Username, Sifra = password });

            if (!result.Success)
                return false;

            broker.SetLoggedIn(result.Value!.IdBroker);
            return true;
        }

        public async Task<ProtocolResult<T>> SendAsync<T>(Operacija operation, object payload) where T : class
        {
            StressClient client = broker.Client
                ?? throw new InvalidOperationException("Virtuelni broker nije povezan.");
            ProtocolResult<T>? result = null;

            await Step.Run(operation.ToString(), context, async () =>
            {
                result = await client.SendAsync<T>(operation, payload);

                return result.Success
                    ? Response.Ok(result.StatusCode, result.ResponseSizeB, "", result.DurationMs)
                    : Response.Fail(result.StatusCode, result.Error ?? "", result.ResponseSizeB, result.DurationMs);
            });

            if (result == null)
                throw new InvalidOperationException($"Operacija {operation} nije izvršena.");

            HasFailed |= !result.Success;

            requestLog.Write(new RequestRow(result.StartedUtc, scenario, phase, broker.Instance,
                operation.ToString(), result.DurationMs, result.StatusCode, result.Error, result.ResponseSizeB,
                null, ReplacedAction));

            return result;
        }

        private async Task<bool> ConnectAsync()
        {
            long started = Stopwatch.GetTimestamp();

            await Step.Run(ConnectOperation, context, async () =>
            {
                string? error = null;

                for (int attempt = 1; attempt <= MaxConnectAttempts; attempt++)
                {
                    if (attempt > 1)
                        await Task.Delay(ConnectRetryPause);

                    error = await TryConnectAsync(attempt);

                    if (error == null)
                        break;
                }

                double durationMs = ElapsedMs(started);

                return error == null
                    ? Response.Ok(StatusCodes.Ok, 0, "", durationMs)
                    : Response.Fail(StatusCodes.ConnectionRefused, error, 0, durationMs);
            });

            HasFailed |= !broker.IsConnected;
            return broker.IsConnected;
        }

        private async Task<string?> TryConnectAsync(int attempt)
        {
            DateTime startedUtc = DateTime.UtcNow;
            long started = Stopwatch.GetTimestamp();
            string statusCode = StatusCodes.Ok;
            string? error = null;

            try
            {
                broker.SetConnection(await StressClient.ConnectAsync(config.ServerAddress, config.Port,
                    config.ConnectTimeout, config.RequestTimeout));
            }
            catch (Exception ex) when (ex is SocketException or IOException)
            {
                error = ex.Message;
                statusCode = attempt == MaxConnectAttempts
                    ? StatusCodes.ConnectionRefused
                    : StatusCodes.NetworkError;
            }

            requestLog.Write(new RequestRow(startedUtc, scenario, phase, broker.Instance, ConnectOperation,
                ElapsedMs(started), statusCode, error, 0, attempt, null));

            return error;
        }

        private static double ElapsedMs(long started) => Stopwatch.GetElapsedTime(started).TotalMilliseconds;
    }
}
