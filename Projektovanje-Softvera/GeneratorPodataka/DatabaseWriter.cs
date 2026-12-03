using Common.Domen;
using Microsoft.Data.SqlClient;
using System.Data;

namespace GeneratorPodataka
{
    internal sealed class DatabaseWriter
    {
        public const string StressDatabase = "Seminarski-Softveri_Stres";

        private const int TimeoutSeconds = 600;
        private const int BatchSize = 10000;
        private const string StressUsernamePattern = DataGenerator.StressUsernamePrefix + "[0-9][0-9][0-9]";

        private static readonly string[] DeleteOrder =
        {
            "Karta", "Listing", "BrKd", "FizickoLice", "PravnoLice", "Konsignator", "Broker", "Dogadjaj", "KategorijaDogadjaja"
        };

        public static readonly string[] InsertOrder =
        {
            "KategorijaDogadjaja", "Broker", "BrKd", "Dogadjaj", "Konsignator", "FizickoLice", "PravnoLice", "Listing", "Karta"
        };

        private static readonly string[] IdentityTables =
        {
            "KategorijaDogadjaja", "Broker", "Dogadjaj", "Konsignator", "Listing", "Karta"
        };

        private readonly string connectionString;

        public DatabaseWriter(string connectionString)
        {
            var csb = new SqlConnectionStringBuilder(connectionString);

            if (!string.Equals(csb.InitialCatalog, StressDatabase, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    $"Generator radi samo nad bazom {StressDatabase}, a u appsettings.json je {csb.InitialCatalog}. Baza nije menjana.");

            this.connectionString = csb.ConnectionString;
            DataSource = csb.DataSource;
            Database = csb.InitialCatalog;
        }

        public string DataSource { get; }
        public string Database { get; }

        public void CheckSchema()
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();

            foreach (string table in InsertOrder)
            {
                using var cmd = new SqlCommand("SELECT OBJECT_ID(@name, N'U')", connection);
                cmd.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = $"dbo.{table}";
                if (cmd.ExecuteScalar() is null or DBNull)
                    throw new InvalidOperationException(
                        $"Tabela dbo.{table} ne postoji. Prvo pokrenite ../db/stres/CreateStressDatabase.sql.");
            }
        }

        public void Write(GeneratedData data)
        {
            var tables = BuildTables(data);

            using var connection = new SqlConnection(connectionString);
            connection.Open();
            using SqlTransaction transaction = connection.BeginTransaction();

            foreach (string table in DeleteOrder)
                Execute(connection, transaction, $"DELETE FROM dbo.[{table}]");

            foreach ((string table, bool used) in IdentityUsage(connection, transaction))
                Execute(connection, transaction,
                    $"DBCC CHECKIDENT (N'dbo.{table}', RESEED, {(used ? 0 : 1)}) WITH NO_INFOMSGS");

            foreach (string table in InsertOrder)
            {
                using var bulk = new SqlBulkCopy(connection,
                    SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.CheckConstraints | SqlBulkCopyOptions.TableLock,
                    transaction)
                {
                    DestinationTableName = $"dbo.[{table}]",
                    BatchSize = BatchSize,
                    BulkCopyTimeout = TimeoutSeconds
                };

                DataTable dt = tables[table];
                foreach (DataColumn column in dt.Columns)
                    bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);

                bulk.WriteToServer(dt);
            }

            foreach (string table in IdentityTables)
                Execute(connection, transaction, $"DBCC CHECKIDENT (N'dbo.{table}', RESEED) WITH NO_INFOMSGS");

            transaction.Commit();
        }

        public int UpdateStressBrokerHashes(string hash, int expectedCount)
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();
            using SqlTransaction transaction = connection.BeginTransaction();

            using var cmd = new SqlCommand(
                "UPDATE dbo.Broker SET sifraHash = @hash WHERE korisnickoIme LIKE @pattern", connection, transaction)
            {
                CommandTimeout = TimeoutSeconds
            };
            cmd.Parameters.Add("@hash", SqlDbType.NVarChar, 100).Value = hash;
            cmd.Parameters.Add("@pattern", SqlDbType.NVarChar, 50).Value = StressUsernamePattern;

            int updated = cmd.ExecuteNonQuery();

            if (updated != expectedCount)
            {
                transaction.Rollback();
                throw new InvalidOperationException(
                    $"Očekivano je {expectedCount} stres brokera, a pronađeno {updated}. Baza nije menjana.");
            }

            transaction.Commit();
            return updated;
        }

        public List<string> ReadStressBrokerWorkFactors()
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();

            using var cmd = new SqlCommand(
                "SELECT SUBSTRING(sifraHash, 5, 2) AS workFactor, COUNT(*) AS brokers FROM dbo.Broker " +
                "WHERE korisnickoIme LIKE @pattern GROUP BY SUBSTRING(sifraHash, 5, 2) ORDER BY workFactor", connection);
            cmd.Parameters.Add("@pattern", SqlDbType.NVarChar, 50).Value = StressUsernamePattern;

            var result = new List<string>();
            using SqlDataReader reader = cmd.ExecuteReader();

            while (reader.Read())
                result.Add($"{reader.GetString(0)} ({reader.GetInt32(1)} brokera)");

            return result;
        }

        public List<(string Table, int Rows)> CountRows()
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();

            var result = new List<(string, int)>();
            foreach (string table in InsertOrder)
            {
                using var cmd = new SqlCommand($"SELECT COUNT(*) FROM dbo.[{table}]", connection);
                result.Add((table, (int)cmd.ExecuteScalar()));
            }

            return result;
        }

        private static List<(string Table, bool Used)> IdentityUsage(SqlConnection connection, SqlTransaction transaction)
        {
            var result = new List<(string, bool)>();

            foreach (string table in IdentityTables)
            {
                using var cmd = new SqlCommand(
                    "SELECT CASE WHEN last_value IS NULL THEN 0 ELSE 1 END FROM sys.identity_columns " +
                    "WHERE object_id = OBJECT_ID(@name)", connection, transaction);
                cmd.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = $"dbo.{table}";
                result.Add((table, Convert.ToInt32(cmd.ExecuteScalar()) == 1));
            }

            return result;
        }

        private static void Execute(SqlConnection connection, SqlTransaction transaction, string sql)
        {
            using var cmd = new SqlCommand(sql, connection, transaction) { CommandTimeout = TimeoutSeconds };
            cmd.ExecuteNonQuery();
        }

        private static Dictionary<string, DataTable> BuildTables(GeneratedData data)
        {
            var categories = NewTable(("idKategorijaDogadjaja", typeof(int)), ("naziv", typeof(string)), ("opis", typeof(string)));
            foreach (KategorijaDogadjaja kd in data.Categories)
                categories.Rows.Add(kd.IdKategorijaDogadjaja, kd.Naziv, kd.Opis);

            var brokers = NewTable(("idBroker", typeof(int)), ("korisnickoIme", typeof(string)), ("sifraHash", typeof(string)),
                ("ime", typeof(string)), ("prezime", typeof(string)), ("telefon", typeof(string)));
            foreach (Broker b in data.Brokers)
                brokers.Rows.Add(b.IdBroker, b.KorisnickoIme, b.SifraHash, b.Ime, b.Prezime, b.Telefon);

            var specializations = NewTable(("idBroker", typeof(int)), ("idKategorijaDogadjaja", typeof(int)),
                ("datumSpecijalizacije", typeof(DateTime)));
            foreach (BrokerKategorijaDogadjaja s in data.Specializations)
                specializations.Rows.Add(s.Broker.IdBroker, s.KategorijaDogadjaja.IdKategorijaDogadjaja, s.DatumSpecijalizacije);

            var events = NewTable(("idDogadjaj", typeof(int)), ("naziv", typeof(string)),
                ("datumOdrzavanja", typeof(DateTime)), ("mesto", typeof(string)));
            foreach (Dogadjaj d in data.Events)
                events.Rows.Add(d.IdDogadjaj, d.Naziv, d.DatumOdrzavanja, d.Mesto);

            var consignors = NewTable(("idKonsignator", typeof(int)), ("email", typeof(string)), ("telefon", typeof(string)),
                ("adresa", typeof(string)), ("datumRegistracije", typeof(DateTime)));
            var naturalPersons = NewTable(("idKonsignator", typeof(int)), ("jmbg", typeof(string)), ("ime", typeof(string)),
                ("prezime", typeof(string)), ("brojLicneKarte", typeof(string)));
            var legalEntities = NewTable(("idKonsignator", typeof(int)), ("pib", typeof(string)),
                ("maticniBroj", typeof(string)), ("naziv", typeof(string)));

            foreach (Konsignator k in data.Consignors)
            {
                consignors.Rows.Add(k.IdKonsignator, k.Email, k.Telefon, k.Adresa, k.DatumRegistracije);

                if (k is FizickoLice fl)
                    naturalPersons.Rows.Add(fl.IdKonsignator, fl.Jmbg, fl.Ime, fl.Prezime, fl.BrojLicneKarte);
                else if (k is PravnoLice pl)
                    legalEntities.Rows.Add(pl.IdKonsignator, pl.Pib, pl.MaticniBroj, pl.NazivFirme);
            }

            var listings = NewTable(("idListing", typeof(int)), ("datumObjave", typeof(DateTime)), ("datumIsteka", typeof(DateTime)),
                ("status", typeof(string)), ("cenaPoKarti", typeof(decimal)), ("split", typeof(string)),
                ("minKolicina", typeof(int)), ("procenatProvizije", typeof(decimal)), ("napomena", typeof(string)),
                ("idBroker", typeof(int)), ("idKonsignator", typeof(int)));
            foreach (Listing l in data.Listings)
                listings.Rows.Add(l.IdListing, l.DatumObjave, l.DatumIsteka, l.Status.ToString(), l.CenaPoKarti,
                    l.Split.ToString(), l.MinKolicina, l.ProcenatProvizije, (object?)l.Napomena ?? DBNull.Value,
                    l.Broker!.IdBroker, l.Konsignator!.IdKonsignator);

            var tickets = NewTable(("idKarta", typeof(int)), ("sektor", typeof(string)), ("red", typeof(string)),
                ("sediste", typeof(string)), ("nominalnaCena", typeof(decimal)), ("tip", typeof(string)),
                ("format", typeof(string)), ("status", typeof(string)), ("idListing", typeof(int)),
                ("idKonsignator", typeof(int)), ("idDogadjaj", typeof(int)));
            foreach (Karta ka in data.Tickets)
                tickets.Rows.Add(ka.IdKarta, ka.Sektor, ka.Red, ka.Sediste, ka.NominalnaCena, ka.Tip.ToString(),
                    ka.Format.ToString(), ka.Status.ToString(), (object?)ka.Listing?.IdListing ?? DBNull.Value,
                    ka.Konsignator!.IdKonsignator, ka.Dogadjaj!.IdDogadjaj);

            return new Dictionary<string, DataTable>
            {
                ["KategorijaDogadjaja"] = categories,
                ["Broker"] = brokers,
                ["BrKd"] = specializations,
                ["Dogadjaj"] = events,
                ["Konsignator"] = consignors,
                ["FizickoLice"] = naturalPersons,
                ["PravnoLice"] = legalEntities,
                ["Listing"] = listings,
                ["Karta"] = tickets
            };
        }

        private static DataTable NewTable(params (string Name, Type Type)[] columns)
        {
            var dt = new DataTable();
            foreach ((string name, Type type) in columns)
                dt.Columns.Add(name, type);
            return dt;
        }
    }
}
