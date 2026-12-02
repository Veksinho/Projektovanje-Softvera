using LoadTester.Protocol;
using System.Threading.Channels;

namespace LoadTester.Results
{
    internal sealed class RequestLog : IDisposable
    {
        private readonly Channel<RequestRow> channel = Channel.CreateUnbounded<RequestRow>(
            new UnboundedChannelOptions { SingleReader = true });
        private readonly SortedDictionary<string, SortedDictionary<string, int>> counts = new(StringComparer.Ordinal);
        private readonly RunWarnings warnings;
        private readonly StreamWriter writer;
        private readonly Thread thread;
        private bool writeFailed;

        public RequestLog(string path, RunWarnings warnings)
        {
            this.warnings = warnings;
            writer = CsvFormat.Create(path);
            writer.WriteLine(RequestRow.Header);
            writer.Flush();

            thread = new Thread(WriteRows) { IsBackground = true, Name = "RequestLog" };
            thread.Start();
        }

        public IReadOnlyDictionary<string, SortedDictionary<string, int>> Counts => counts;

        public int FailureCount => counts.Values
            .SelectMany(byStatus => byStatus)
            .Where(entry => entry.Key != StatusCodes.Ok)
            .Sum(entry => entry.Value);

        public void Write(in RequestRow row) => channel.Writer.TryWrite(row);

        public void Dispose()
        {
            if (!channel.Writer.TryComplete())
                return;

            thread.Join();

            try
            {
                writer.Dispose();
            }
            catch (IOException ex)
            {
                ReportFailure(ex);
            }
        }

        private void WriteRows()
        {
            while (channel.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
            {
                while (channel.Reader.TryRead(out RequestRow row))
                {
                    Count(row);
                    Try(() => writer.WriteLine(row.ToCsv()));
                }

                Try(writer.Flush);
            }
        }

        private void Count(in RequestRow row)
        {
            if (!counts.TryGetValue(row.Operation, out SortedDictionary<string, int>? byStatus))
                counts[row.Operation] = byStatus = new SortedDictionary<string, int>(StringComparer.Ordinal);

            byStatus[row.StatusCode] = byStatus.GetValueOrDefault(row.StatusCode) + 1;
        }

        private void Try(Action write)
        {
            if (writeFailed)
                return;

            try
            {
                write();
            }
            catch (IOException ex)
            {
                ReportFailure(ex);
            }
        }

        private void ReportFailure(IOException ex)
        {
            writeFailed = true;
            warnings.Add($"Upis u requests.csv nije uspeo: {ex.Message}");
        }
    }
}
