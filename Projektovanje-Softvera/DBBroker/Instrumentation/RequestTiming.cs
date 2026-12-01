using System.Diagnostics;

namespace DatabaseBroker.Instrumentation
{
    public sealed class RequestTiming
    {
        private static readonly int PhaseCount = Enum.GetValues<RequestPhase>().Length;

        [ThreadStatic]
        private static RequestTiming? threadInstance;

        [ThreadStatic]
        private static RequestTiming? current;

        private readonly long[] elapsed = new long[PhaseCount];
        private readonly int[] counts = new int[PhaseCount];

        private long startTimestamp;

        private RequestTiming()
        {
        }

        public DateTime StartedAtUtc { get; private set; }

        public long TotalElapsed { get; private set; }

        public static RequestTiming Begin()
        {
            RequestTiming timing = threadInstance ??= new RequestTiming();

            timing.startTimestamp = Stopwatch.GetTimestamp();
            timing.StartedAtUtc = DateTime.UtcNow;
            timing.TotalElapsed = 0;
            Array.Clear(timing.elapsed);
            Array.Clear(timing.counts);

            current = timing;
            return timing;
        }

        public void End()
        {
            TotalElapsed = Stopwatch.GetTimestamp() - startTimestamp;
            current = null;
        }

        public static PhaseTimer Measure(RequestPhase phase) => new PhaseTimer(current, phase);

        public long GetElapsed(RequestPhase phase) => elapsed[(int)phase];

        public int GetCount(RequestPhase phase) => counts[(int)phase];

        public static double ToMilliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        public readonly ref struct PhaseTimer
        {
            private readonly RequestTiming? timing;
            private readonly RequestPhase phase;
            private readonly long start;

            internal PhaseTimer(RequestTiming? timing, RequestPhase phase)
            {
                this.timing = timing;
                this.phase = phase;
                start = timing == null ? 0 : Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                if (timing == null)
                {
                    return;
                }

                timing.elapsed[(int)phase] += Stopwatch.GetTimestamp() - start;
                timing.counts[(int)phase]++;
            }
        }
    }
}
