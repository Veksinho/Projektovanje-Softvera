using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DatabaseBroker
{
    public static class DBConfig
    {
        private static string fileName = "appsettings.json";

        public static string FileName
        {
            get => fileName;
            set
            {
                if (cs.IsValueCreated)
                    throw new InvalidOperationException("Konekcioni string je već učitan, pa se fajl podešavanja više ne može promeniti.");

                fileName = value;
            }
        }

        private static readonly Lazy<string> cs = new(() =>
            new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile(FileName, optional: false)
                .Build()
                .GetConnectionString("SeminarskiSoftveri")
            ?? throw new InvalidOperationException("Nedostaje konekcioni string 'SeminarskiSoftveri'."));

        public static string ConnectionString => cs.Value;
    }
}
