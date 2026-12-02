using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace LoadTester.Results
{
    internal sealed class CpuMonitor : IDisposable
    {
        private const double OverloadPercent = 75;
        private const string Header = "timestampUtc,totalCpuPercent,processCpuPercent,threadCount";

        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan OverloadLimit = TimeSpan.FromSeconds(10);

        private readonly StreamWriter writer;
        private readonly RunWarnings warnings;
        private readonly ManualResetEventSlim stopping = new();
        private readonly Thread thread;
        private DateTime? overloadStartUtc;
        private double overloadMaxPercent;
        private bool overloadReported;
        private int disposed;

        public CpuMonitor(string path, RunWarnings warnings)
        {
            this.warnings = warnings;
            writer = CsvFormat.Create(path);
            writer.WriteLine(Header);
            writer.Flush();

            thread = new Thread(Run)
            {
                IsBackground = true,
                Name = "CpuMonitor",
                Priority = ThreadPriority.AboveNormal
            };
            thread.Start();
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            stopping.Set();
            thread.Join();
            writer.Dispose();
        }

        private void Run()
        {
            try
            {
                Sample previous = Sample.Take();

                while (!stopping.Wait(Interval))
                {
                    Sample current = Sample.Take();
                    double totalPercent = current.TotalPercentSince(previous);
                    double processPercent = current.ProcessPercentSince(previous);
                    DateTime previousUtc = previous.TimestampUtc;
                    previous = current;

                    writer.WriteLine(string.Join(',',
                        CsvFormat.Timestamp(current.TimestampUtc),
                        CsvFormat.Number(totalPercent),
                        CsvFormat.Number(processPercent),
                        current.ThreadCount.ToString(CultureInfo.InvariantCulture)));
                    writer.Flush();

                    CheckOverload(previousUtc, current.TimestampUtc, totalPercent);
                }

                EndOverload(DateTime.UtcNow);
            }
            catch (Exception ex) when (ex is IOException or Win32Exception)
            {
                warnings.Add($"Praćenje procesora je prekinuto: {ex.Message}");
            }
        }

        private void CheckOverload(DateTime fromUtc, DateTime toUtc, double totalPercent)
        {
            if (totalPercent <= OverloadPercent)
            {
                EndOverload(fromUtc);
                return;
            }

            overloadStartUtc ??= fromUtc;
            overloadMaxPercent = Math.Max(overloadMaxPercent, totalPercent);

            if (overloadReported || toUtc - overloadStartUtc.Value <= OverloadLimit)
                return;

            overloadReported = true;
            warnings.Add($"Ukupno opterećenje procesora računara B je preko {OverloadPercent:0}% duže od " +
                $"{OverloadLimit.TotalSeconds:0} s (od {CsvFormat.Timestamp(overloadStartUtc.Value)}).");
        }

        private void EndOverload(DateTime endUtc)
        {
            if (overloadReported)
                warnings.Add($"Preopterećenje računara B od {CsvFormat.Timestamp(overloadStartUtc!.Value)} trajalo je " +
                    $"{(endUtc - overloadStartUtc.Value).TotalSeconds:0} s, najviše {overloadMaxPercent:0}%.");

            overloadStartUtc = null;
            overloadMaxPercent = 0;
            overloadReported = false;
        }

        private readonly record struct Sample(
            DateTime TimestampUtc,
            long Timestamp,
            long IdleTicks,
            long BusyAndIdleTicks,
            TimeSpan ProcessTime,
            int ThreadCount)
        {
            public static Sample Take()
            {
                if (!GetSystemTimes(out long idle, out long kernel, out long user))
                    throw new Win32Exception();

                using Process process = Process.GetCurrentProcess();

                return new Sample(DateTime.UtcNow, Stopwatch.GetTimestamp(), idle, kernel + user,
                    process.TotalProcessorTime, process.Threads.Count);
            }

            public double TotalPercentSince(Sample previous)
            {
                long all = BusyAndIdleTicks - previous.BusyAndIdleTicks;
                long idle = IdleTicks - previous.IdleTicks;
                return all <= 0 ? 0 : Math.Clamp(100.0 * (all - idle) / all, 0, 100);
            }

            public double ProcessPercentSince(Sample previous)
            {
                double elapsedMs = Stopwatch.GetElapsedTime(previous.Timestamp, Timestamp).TotalMilliseconds;
                double usedMs = (ProcessTime - previous.ProcessTime).TotalMilliseconds;
                return elapsedMs <= 0 ? 0 : Math.Clamp(100.0 * usedMs / (elapsedMs * Environment.ProcessorCount), 0, 100);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);
    }
}
