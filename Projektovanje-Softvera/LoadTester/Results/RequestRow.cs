using LoadTester.Protocol;
using System.Globalization;

namespace LoadTester.Results
{
    internal readonly record struct RequestRow(
        DateTime TimestampUtc,
        string Scenario,
        string Phase,
        int Instance,
        string Operation,
        double DurationMs,
        string StatusCode,
        string? ErrorMessage,
        int ResponseSizeB,
        int? ConnectionAttempt,
        string? ReplacedAction)
    {
        public const string Header =
            "timestampUtc,scenario,phase,instance,operation,durationMs,success,statusCode,errorMessage," +
            "responseSizeB,connectionAttempt,replacedAction";

        private const int MaxErrorLength = 200;

        public bool Success => StatusCode == StatusCodes.Ok;

        public string ToCsv() => string.Join(',',
            CsvFormat.Timestamp(TimestampUtc),
            Scenario,
            Phase,
            Instance.ToString(CultureInfo.InvariantCulture),
            Operation,
            CsvFormat.Number(DurationMs),
            Success ? "1" : "0",
            StatusCode,
            CsvFormat.Text(ErrorMessage, MaxErrorLength),
            ResponseSizeB.ToString(CultureInfo.InvariantCulture),
            ConnectionAttempt?.ToString(CultureInfo.InvariantCulture) ?? "",
            ReplacedAction ?? "");
    }
}
