using System.Globalization;
using System.Text;

namespace LoadTester.Results
{
    internal static class CsvFormat
    {
        public static readonly Encoding Encoding = new UTF8Encoding(false);

        public static StreamWriter Create(string path) =>
            new(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), Encoding);

        public static string Timestamp(DateTime utc) =>
            utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        public static string Number(double value) =>
            value.ToString("0.000", CultureInfo.InvariantCulture);

        public static string Text(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            string text = value.Replace('\r', ' ').Replace('\n', ' ');

            if (text.Length > maxLength)
                text = text[..maxLength];

            return text.Contains(',') || text.Contains('"')
                ? $"\"{text.Replace("\"", "\"\"")}\""
                : text;
        }
    }
}
