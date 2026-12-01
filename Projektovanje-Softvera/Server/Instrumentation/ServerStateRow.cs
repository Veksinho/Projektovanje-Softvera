using System.Globalization;
using System.Text;

namespace Server
{
    public readonly record struct ServerStateRow
    {
        public const string Header =
            "timestampUtc,clientCount,threadCount,workingSetB,gc0,gc1,gc2,requestCount";

        public DateTime TimestampUtc { get; init; }
        public int ClientCount { get; init; }
        public int ThreadCount { get; init; }
        public long WorkingSet { get; init; }
        public int Gen0Collections { get; init; }
        public int Gen1Collections { get; init; }
        public int Gen2Collections { get; init; }
        public int RequestCount { get; init; }

        public void AppendTo(StringBuilder builder)
        {
            builder.Append(CultureInfo.InvariantCulture, $"{TimestampUtc:yyyy-MM-dd'T'HH:mm:ss.fff'Z'},{ClientCount},");
            builder.Append(CultureInfo.InvariantCulture, $"{ThreadCount},{WorkingSet},");
            builder.Append(CultureInfo.InvariantCulture, $"{Gen0Collections},{Gen1Collections},{Gen2Collections},");
            builder.Append(CultureInfo.InvariantCulture, $"{RequestCount}");
        }
    }
}
