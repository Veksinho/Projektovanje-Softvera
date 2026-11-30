namespace GeneratorPodataka
{
    internal static class IdRanges
    {
        public static List<int[]> Compress(IEnumerable<int> ids)
        {
            var ranges = new List<int[]>();
            int? start = null;
            int end = 0;

            foreach (int id in ids.Distinct().OrderBy(x => x))
            {
                if (start != null && id == end + 1)
                {
                    end = id;
                    continue;
                }

                if (start != null)
                    ranges.Add(new[] { start.Value, end });

                start = id;
                end = id;
            }

            if (start != null)
                ranges.Add(new[] { start.Value, end });

            return ranges;
        }

        public static int[] Span(IEnumerable<int> ids)
        {
            List<int> list = ids.ToList();
            return list.Count == 0 ? Array.Empty<int>() : new[] { list.Min(), list.Max() };
        }
    }
}
