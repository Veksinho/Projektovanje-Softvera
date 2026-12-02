using Common.Validacija;

namespace LoadTester.Actions
{
    internal static class PriceRule
    {
        private const decimal MinPrice = 1.00m;
        private const decimal MinFactor = 0.9m;
        private const decimal FactorRange = 0.2m;

        public static decimal Next(decimal oldPrice, Random random) =>
            Apply(oldPrice, MinFactor + FactorRange * (decimal)random.NextDouble());

        public static decimal Apply(decimal oldPrice, decimal factor)
        {
            decimal price = Round(oldPrice * factor);

            return price < MinPrice || price > Ogranicenja.MaxIznos
                ? Round(oldPrice * (2m - factor))
                : price;
        }

        private static decimal Round(decimal value) =>
            Math.Round(value, Ogranicenja.BrojDecimala, MidpointRounding.AwayFromZero);
    }
}
