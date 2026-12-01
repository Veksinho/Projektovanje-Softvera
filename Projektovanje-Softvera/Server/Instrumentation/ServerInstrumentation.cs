using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Channels;

namespace Server
{
    public sealed class ServerInstrumentation
    {
        private const int BufferSize = 64 * 1024;

        private readonly Channel<RequestRow> channel = Channel.CreateUnbounded<RequestRow>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

        private readonly ManualResetEventSlim stopRequested = new ManualResetEventSlim();
        private readonly StringBuilder line = new StringBuilder(256);
        private readonly Func<int> getClientCount;
        private readonly Process process = Process.GetCurrentProcess();
        private readonly StreamWriter measurementsWriter;
        private readonly StreamWriter serverStateWriter;
        private readonly Thread writerThread;

        private volatile Exception? failure;

        public string MeasurementsPath { get; }

        public string ServerStatePath { get; }

        public Exception? Failure => failure;

        public ServerInstrumentation(string folder, Func<int> getClientCount)
        {
            this.getClientCount = getClientCount;

            Directory.CreateDirectory(folder);
            string startTime = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            MeasurementsPath = Path.Combine(folder, $"measurements-{startTime}.csv");
            ServerStatePath = Path.Combine(folder, $"server-state-{startTime}.csv");

            measurementsWriter = CreateWriter(MeasurementsPath);
            try
            {
                serverStateWriter = CreateWriter(ServerStatePath);
            }
            catch
            {
                measurementsWriter.Dispose();
                throw;
            }

            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            writerThread = new Thread(Run)
            {
                IsBackground = true,
                Name = "Instrumentation"
            };
            writerThread.Start();
        }

        public void Record(in RequestRow row)
        {
            channel.Writer.TryWrite(row);
        }

        public void Stop()
        {
            channel.Writer.TryComplete();
            stopRequested.Set();

            if (Thread.CurrentThread != writerThread)
            {
                writerThread.Join();
            }

            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        }

        private static StreamWriter CreateWriter(string path)
        {
            FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, bufferSize: 0);
            return new StreamWriter(stream, new UTF8Encoding(false), BufferSize);
        }

        private void Run()
        {
            try
            {
                using (measurementsWriter)
                using (serverStateWriter)
                {
                    measurementsWriter.WriteLine(RequestRow.Header);
                    serverStateWriter.WriteLine(ServerStateRow.Header);
                    Flush();

                    long nextTick = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
                    bool stopping;

                    do
                    {
                        stopping = stopRequested.Wait(GetRemaining(nextTick));
                        WriteServerState(WritePendingRows());
                        Flush();
                        nextTick = GetNextTick(nextTick);
                    }
                    while (!stopping);
                }
            }
            catch (Exception ex)
            {
                failure = ex;
                channel.Writer.TryComplete();
                Debug.WriteLine(ex.Message);
            }
        }

        private static TimeSpan GetRemaining(long nextTick)
        {
            long now = Stopwatch.GetTimestamp();
            return now >= nextTick ? TimeSpan.Zero : Stopwatch.GetElapsedTime(now, nextTick);
        }

        private static long GetNextTick(long previousTick)
        {
            long now = Stopwatch.GetTimestamp();
            long nextTick = previousTick + Stopwatch.Frequency;
            return nextTick > now ? nextTick : now + Stopwatch.Frequency;
        }

        private int WritePendingRows()
        {
            int count = 0;

            while (channel.Reader.TryRead(out RequestRow row))
            {
                row.AppendTo(line);
                WriteLine(measurementsWriter);
                count++;
            }

            return count;
        }

        private void WriteServerState(int requestCount)
        {
            process.Refresh();

            ServerStateRow row = new ServerStateRow
            {
                TimestampUtc = DateTime.UtcNow,
                ClientCount = getClientCount(),
                ThreadCount = process.Threads.Count,
                WorkingSet = process.WorkingSet64,
                Gen0Collections = GC.CollectionCount(0),
                Gen1Collections = GC.CollectionCount(1),
                Gen2Collections = GC.CollectionCount(2),
                RequestCount = requestCount
            };

            row.AppendTo(line);
            WriteLine(serverStateWriter);
        }

        private void WriteLine(StreamWriter writer)
        {
            writer.WriteLine(line);
            line.Clear();
        }

        private void Flush()
        {
            measurementsWriter.Flush();
            serverStateWriter.Flush();
        }

        private void OnProcessExit(object? sender, EventArgs e) => Stop();

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e) => Stop();
    }
}
