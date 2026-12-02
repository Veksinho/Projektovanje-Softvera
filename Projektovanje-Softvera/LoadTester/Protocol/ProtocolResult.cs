namespace LoadTester.Protocol
{
    internal sealed record ProtocolResult<T>(
        string StatusCode,
        T? Value,
        DateTime StartedUtc,
        double DurationMs,
        int ResponseSizeB,
        string? Error) where T : class
    {
        public bool Success => StatusCode == StatusCodes.Ok;
    }
}
