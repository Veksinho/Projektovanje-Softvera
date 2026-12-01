using Common.Komunikacija;
using DatabaseBroker.Instrumentation;
using System.Globalization;
using System.Text;

namespace Server
{
    public readonly record struct RequestRow
    {
        public const string Header =
            "timestampUtc,clientId,operation,success,totalMs,deserializationMs,soMs,connectionOpenMs,databaseMs," +
            "queryCount,commitMs,serializationMs,sendingMs,requestSizeB,responseSizeB";

        public DateTime TimestampUtc { get; init; }
        public int ClientId { get; init; }
        public Operacija Operation { get; init; }
        public bool Success { get; init; }
        public long TotalTicks { get; init; }
        public long DeserializationTicks { get; init; }
        public long SystemOperationTicks { get; init; }
        public long ConnectionOpenTicks { get; init; }
        public long DatabaseTicks { get; init; }
        public int QueryCount { get; init; }
        public long CommitTicks { get; init; }
        public long SerializationTicks { get; init; }
        public long SendingTicks { get; init; }
        public int RequestSize { get; init; }
        public int ResponseSize { get; init; }

        public static RequestRow Create(RequestTiming timing, int clientId, Operacija operation, bool success,
            int requestSize, int responseSize)
        {
            return new RequestRow
            {
                TimestampUtc = timing.StartedAtUtc,
                ClientId = clientId,
                Operation = operation,
                Success = success,
                TotalTicks = timing.TotalElapsed,
                DeserializationTicks = timing.GetElapsed(RequestPhase.Deserialization),
                SystemOperationTicks = timing.GetElapsed(RequestPhase.SystemOperation),
                ConnectionOpenTicks = timing.GetElapsed(RequestPhase.ConnectionOpen),
                DatabaseTicks = timing.GetElapsed(RequestPhase.Database),
                QueryCount = timing.GetCount(RequestPhase.Database),
                CommitTicks = timing.GetElapsed(RequestPhase.Commit),
                SerializationTicks = timing.GetElapsed(RequestPhase.Serialization),
                SendingTicks = timing.GetElapsed(RequestPhase.Sending),
                RequestSize = requestSize,
                ResponseSize = responseSize
            };
        }

        public void AppendTo(StringBuilder builder)
        {
            builder.Append(CultureInfo.InvariantCulture, $"{TimestampUtc:yyyy-MM-dd'T'HH:mm:ss.fff'Z'},{ClientId},");
            builder.Append(Operation.ToString());
            builder.Append(Success ? ",1," : ",0,");
            AppendMilliseconds(builder, TotalTicks);
            AppendMilliseconds(builder, DeserializationTicks);
            AppendMilliseconds(builder, SystemOperationTicks);
            AppendMilliseconds(builder, ConnectionOpenTicks);
            AppendMilliseconds(builder, DatabaseTicks);
            builder.Append(CultureInfo.InvariantCulture, $"{QueryCount},");
            AppendMilliseconds(builder, CommitTicks);
            AppendMilliseconds(builder, SerializationTicks);
            AppendMilliseconds(builder, SendingTicks);
            builder.Append(CultureInfo.InvariantCulture, $"{RequestSize},{ResponseSize}");
        }

        private static void AppendMilliseconds(StringBuilder builder, long ticks)
        {
            builder.Append(CultureInfo.InvariantCulture, $"{RequestTiming.ToMilliseconds(ticks):F3},");
        }
    }
}
