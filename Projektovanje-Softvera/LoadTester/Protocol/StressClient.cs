using Common.Komunikacija;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace LoadTester.Protocol
{
    internal sealed class StressClient : IDisposable
    {
        private readonly TcpClient tcpClient;
        private readonly StreamReader reader;
        private readonly StreamWriter writer;
        private readonly TimeSpan requestTimeout;

        public bool IsBroken { get; private set; }

        private StressClient(TcpClient tcpClient, TimeSpan requestTimeout)
        {
            this.tcpClient = tcpClient;
            this.requestTimeout = requestTimeout;

            NetworkStream stream = tcpClient.GetStream();
            reader = new StreamReader(stream);
            writer = new StreamWriter(stream) { AutoFlush = true };
        }

        public static async Task<StressClient> ConnectAsync(string address, int port,
            TimeSpan connectTimeout, TimeSpan requestTimeout)
        {
            var tcpClient = new TcpClient(AddressFamily.InterNetwork);

            try
            {
                using var cancellation = new CancellationTokenSource(connectTimeout);
                await tcpClient.ConnectAsync(address, port, cancellation.Token);
                return new StressClient(tcpClient, requestTimeout);
            }
            catch (OperationCanceledException)
            {
                tcpClient.Dispose();
                throw new IOException($"Isteklo je vreme povezivanja ({connectTimeout.TotalMilliseconds:0} ms).");
            }
            catch
            {
                tcpClient.Dispose();
                throw;
            }
        }

        public async Task<ProtocolResult<T>> SendAsync<T>(Operacija operation, object? payload) where T : class
        {
            string request = JsonSerializer.Serialize(new Zahtev(operation, payload), JsonNetworkSerializer.Options);

            DateTime startedUtc = DateTime.UtcNow;
            long started = Stopwatch.GetTimestamp();
            string? response;

            try
            {
                using var cancellation = new CancellationTokenSource(requestTimeout);
                await writer.WriteLineAsync(request.AsMemory(), cancellation.Token);
                response = await reader.ReadLineAsync(cancellation.Token);

                if (response == null)
                    throw new IOException("Veza je prekinuta.");
            }
            catch (OperationCanceledException)
            {
                return NetworkFailure<T>(startedUtc, started, 0,
                    $"Isteklo je vreme čekanja odgovora ({requestTimeout.TotalMilliseconds:0} ms).");
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
            {
                return NetworkFailure<T>(startedUtc, started, 0, ex.Message);
            }

            double durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            int responseSizeB = Encoding.UTF8.GetByteCount(response);

            try
            {
                Odgovor? answer = JsonSerializer.Deserialize<Odgovor>(response, JsonNetworkSerializer.Options);

                if (answer == null)
                    return NetworkFailure<T>(startedUtc, started, responseSizeB, "Primljena je prazna poruka.");

                if (!answer.Uspesno)
                    return new ProtocolResult<T>(StatusCodes.BusinessError, null, startedUtc, durationMs,
                        responseSizeB, answer.Greska);

                T? value = answer.Objekat is JsonElement element
                    ? element.Deserialize<T>(JsonNetworkSerializer.Options)
                    : null;

                if (value == null)
                    return NetworkFailure<T>(startedUtc, started, responseSizeB,
                        "Odgovor ne sadrži očekivani objekat.");

                return new ProtocolResult<T>(StatusCodes.Ok, value, startedUtc, durationMs, responseSizeB, null);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                return NetworkFailure<T>(startedUtc, started, responseSizeB, ex.Message);
            }
        }

        public void Dispose()
        {
            tcpClient.Dispose();
        }

        private ProtocolResult<T> NetworkFailure<T>(DateTime startedUtc, long started, int responseSizeB,
            string message) where T : class
        {
            IsBroken = true;
            double durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            return new ProtocolResult<T>(StatusCodes.NetworkError, null, startedUtc, durationMs, responseSizeB, message);
        }
    }
}
