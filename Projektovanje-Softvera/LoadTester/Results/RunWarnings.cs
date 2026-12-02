namespace LoadTester.Results
{
    internal sealed class RunWarnings
    {
        private readonly List<string> messages = new();

        public void Add(string message)
        {
            lock (messages)
            {
                if (messages.Contains(message))
                    return;

                messages.Add(message);
            }

            Console.WriteLine($"UPOZORENJE: {message}");
        }

        public List<string> ToList()
        {
            lock (messages)
            {
                return messages.ToList();
            }
        }
    }
}
