SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
USE [master];
GO
IF DB_ID(N'Seminarski-Softveri_Stres') IS NULL
BEGIN
    DECLARE @Podaci nvarchar(4000) = CAST(SERVERPROPERTY(N'InstanceDefaultDataPath') AS nvarchar(4000));
    DECLARE @Log nvarchar(4000) = CAST(SERVERPROPERTY(N'InstanceDefaultLogPath') AS nvarchar(4000));
    IF RIGHT(@Podaci, 1) <> N'\' SET @Podaci += N'\';
    IF RIGHT(@Log, 1) <> N'\' SET @Log += N'\';

    DECLARE @Sql nvarchar(max) = N'CREATE DATABASE [Seminarski-Softveri_Stres]
 CONTAINMENT = NONE
 ON  PRIMARY
( NAME = N''Seminarski-Softveri_Stres'', FILENAME = N''' + @Podaci + N'Seminarski-Softveri_Stres.mdf'' , SIZE = 8192KB , MAXSIZE = UNLIMITED, FILEGROWTH = 65536KB )
 LOG ON
( NAME = N''Seminarski-Softveri_Stres_log'', FILENAME = N''' + @Log + N'Seminarski-Softveri_Stres_log.ldf'' , SIZE = 8192KB , MAXSIZE = 2048GB , FILEGROWTH = 65536KB )
 COLLATE SQL_Latin1_General_CP1_CI_AS
 WITH CATALOG_COLLATION = DATABASE_DEFAULT';

    EXEC sys.sp_executesql @Sql;
    PRINT N'Napravljena baza Seminarski-Softveri_Stres.';
END
ELSE
    PRINT N'Baza Seminarski-Softveri_Stres već postoji; prave se samo objekti koji nedostaju.';
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET COMPATIBILITY_LEVEL = 150
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET ANSI_NULL_DEFAULT OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET ANSI_NULLS OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET ANSI_PADDING OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET ANSI_WARNINGS OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET ARITHABORT OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET AUTO_CLOSE OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET AUTO_SHRINK OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET AUTO_UPDATE_STATISTICS ON
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET CURSOR_CLOSE_ON_COMMIT OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET CURSOR_DEFAULT  GLOBAL
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET CONCAT_NULL_YIELDS_NULL OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET NUMERIC_ROUNDABORT OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET QUOTED_IDENTIFIER OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET RECURSIVE_TRIGGERS OFF
GO
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'Seminarski-Softveri_Stres' AND is_broker_enabled = 1)
    ALTER DATABASE [Seminarski-Softveri_Stres] SET  DISABLE_BROKER;
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET AUTO_UPDATE_STATISTICS_ASYNC OFF
GO
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'Seminarski-Softveri_Stres' AND is_date_correlation_on = 1)
    ALTER DATABASE [Seminarski-Softveri_Stres] SET DATE_CORRELATION_OPTIMIZATION OFF;
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET TRUSTWORTHY OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET ALLOW_SNAPSHOT_ISOLATION OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET PARAMETERIZATION SIMPLE
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET READ_COMMITTED_SNAPSHOT OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET HONOR_BROKER_PRIORITY OFF
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET RECOVERY SIMPLE
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET  MULTI_USER
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET PAGE_VERIFY CHECKSUM
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET DB_CHAINING OFF
GO
IF EXISTS (SELECT 1 FROM sys.database_filestream_options WHERE database_id = DB_ID(N'Seminarski-Softveri_Stres') AND non_transacted_access <> 0)
    ALTER DATABASE [Seminarski-Softveri_Stres] SET FILESTREAM( NON_TRANSACTED_ACCESS = OFF );
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET TARGET_RECOVERY_TIME = 60 SECONDS
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET DELAYED_DURABILITY = DISABLED
GO
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'Seminarski-Softveri_Stres' AND is_accelerated_database_recovery_on = 1)
    ALTER DATABASE [Seminarski-Softveri_Stres] SET ACCELERATED_DATABASE_RECOVERY = OFF;
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET QUERY_STORE = ON
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET QUERY_STORE (
    OPERATION_MODE = READ_WRITE,
    QUERY_CAPTURE_MODE = ALL,
    INTERVAL_LENGTH_MINUTES = 1,
    MAX_STORAGE_SIZE_MB = 4096,
    SIZE_BASED_CLEANUP_MODE = AUTO,
    DATA_FLUSH_INTERVAL_SECONDS = 60,
    CLEANUP_POLICY = (STALE_QUERY_THRESHOLD_DAYS = 30),
    MAX_PLANS_PER_QUERY = 200,
    WAIT_STATS_CAPTURE_MODE = ON
)
GO
ALTER DATABASE [Seminarski-Softveri_Stres] SET  READ_WRITE
GO
USE [Seminarski-Softveri_Stres];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID(N'dbo.BrKd', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[BrKd](
    	[idBroker] [int] NOT NULL,
    	[idKategorijaDogadjaja] [int] NOT NULL,
    	[datumSpecijalizacije] [date] NOT NULL,
     CONSTRAINT [PK_BrKd] PRIMARY KEY CLUSTERED 
    (
    	[idBroker] ASC,
    	[idKategorijaDogadjaja] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.BrKd.';
END
GO
IF OBJECT_ID(N'dbo.Broker', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Broker](
    	[idBroker] [int] IDENTITY(1,1) NOT NULL,
    	[korisnickoIme] [nvarchar](50) NOT NULL,
    	[sifraHash] [nvarchar](100) NOT NULL,
    	[ime] [nvarchar](50) NOT NULL,
    	[prezime] [nvarchar](50) NOT NULL,
    	[telefon] [nvarchar](30) NOT NULL,
     CONSTRAINT [PK_Broker] PRIMARY KEY CLUSTERED 
    (
    	[idBroker] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.Broker.';
END
GO
IF OBJECT_ID(N'dbo.Dogadjaj', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Dogadjaj](
    	[idDogadjaj] [int] IDENTITY(1,1) NOT NULL,
    	[naziv] [nvarchar](150) NOT NULL,
    	[datumOdrzavanja] [datetime2](7) NOT NULL,
    	[mesto] [nvarchar](150) NOT NULL,
     CONSTRAINT [PK_Dogadjaj] PRIMARY KEY CLUSTERED 
    (
    	[idDogadjaj] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.Dogadjaj.';
END
GO
IF OBJECT_ID(N'dbo.FizickoLice', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[FizickoLice](
    	[idKonsignator] [int] NOT NULL,
    	[jmbg] [nvarchar](13) NOT NULL,
    	[ime] [nvarchar](50) NOT NULL,
    	[prezime] [nvarchar](50) NOT NULL,
    	[brojLicneKarte] [nvarchar](20) NOT NULL,
     CONSTRAINT [PK_FizickoLice] PRIMARY KEY CLUSTERED 
    (
    	[idKonsignator] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.FizickoLice.';
END
GO
IF OBJECT_ID(N'dbo.Karta', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Karta](
    	[idKarta] [int] IDENTITY(1,1) NOT NULL,
    	[sektor] [nvarchar](50) NOT NULL,
    	[red] [nvarchar](10) NOT NULL,
    	[sediste] [nvarchar](10) NOT NULL,
    	[nominalnaCena] [decimal](10, 2) NOT NULL,
    	[tip] [nvarchar](20) NOT NULL,
    	[format] [nvarchar](20) NOT NULL,
    	[status] [nvarchar](20) NOT NULL,
    	[idListing] [int] NULL,
    	[idKonsignator] [int] NOT NULL,
    	[idDogadjaj] [int] NOT NULL,
     CONSTRAINT [PK_Karta] PRIMARY KEY CLUSTERED 
    (
    	[idKarta] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.Karta.';
END
GO
IF OBJECT_ID(N'dbo.KategorijaDogadjaja', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[KategorijaDogadjaja](
    	[idKategorijaDogadjaja] [int] IDENTITY(1,1) NOT NULL,
    	[naziv] [nvarchar](100) NOT NULL,
    	[opis] [nvarchar](500) NOT NULL,
     CONSTRAINT [PK_KategorijaDogadjaja] PRIMARY KEY CLUSTERED 
    (
    	[idKategorijaDogadjaja] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.KategorijaDogadjaja.';
END
GO
IF OBJECT_ID(N'dbo.Konsignator', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Konsignator](
    	[idKonsignator] [int] IDENTITY(1,1) NOT NULL,
    	[email] [nvarchar](100) NOT NULL,
    	[telefon] [nvarchar](30) NOT NULL,
    	[adresa] [nvarchar](200) NOT NULL,
    	[datumRegistracije] [datetime2](7) NOT NULL,
     CONSTRAINT [PK_Konsignator] PRIMARY KEY CLUSTERED 
    (
    	[idKonsignator] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.Konsignator.';
END
GO
IF OBJECT_ID(N'dbo.Listing', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Listing](
    	[idListing] [int] IDENTITY(1,1) NOT NULL,
    	[datumObjave] [datetime2](7) NOT NULL,
    	[datumIsteka] [datetime2](7) NOT NULL,
    	[status] [nvarchar](20) NOT NULL,
    	[cenaPoKarti] [decimal](10, 2) NOT NULL,
    	[split] [nvarchar](20) NOT NULL,
    	[minKolicina] [int] NOT NULL,
    	[procenatProvizije] [decimal](5, 2) NOT NULL,
    	[napomena] [nvarchar](1000) NULL,
    	[idBroker] [int] NOT NULL,
    	[idKonsignator] [int] NOT NULL,
     CONSTRAINT [PK_Listing] PRIMARY KEY CLUSTERED 
    (
    	[idListing] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.Listing.';
END
GO
IF OBJECT_ID(N'dbo.PravnoLice', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[PravnoLice](
    	[idKonsignator] [int] NOT NULL,
    	[pib] [nvarchar](9) NOT NULL,
    	[maticniBroj] [nvarchar](8) NOT NULL,
    	[naziv] [nvarchar](150) NOT NULL,
     CONSTRAINT [PK_PravnoLice] PRIMARY KEY CLUSTERED 
    (
    	[idKonsignator] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY];
    PRINT N'Napravljena tabela dbo.PravnoLice.';
END
GO
SET ANSI_PADDING ON;
GO
IF OBJECT_ID(N'dbo.UQ_Broker_korisnickoIme', N'UQ') IS NULL
BEGIN
    ALTER TABLE [dbo].[Broker] ADD  CONSTRAINT [UQ_Broker_korisnickoIme] UNIQUE NONCLUSTERED 
    (
    	[korisnickoIme] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];
    PRINT N'Napravljeno ograničenje UQ_Broker_korisnickoIme.';
END
GO
IF OBJECT_ID(N'dbo.UQ_FizickoLice_JMBG', N'UQ') IS NULL
BEGIN
    ALTER TABLE [dbo].[FizickoLice] ADD  CONSTRAINT [UQ_FizickoLice_JMBG] UNIQUE NONCLUSTERED 
    (
    	[jmbg] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];
    PRINT N'Napravljeno ograničenje UQ_FizickoLice_JMBG.';
END
GO
IF OBJECT_ID(N'dbo.UQ_KategorijaDogadjaja', N'UQ') IS NULL
BEGIN
    ALTER TABLE [dbo].[KategorijaDogadjaja] ADD  CONSTRAINT [UQ_KategorijaDogadjaja] UNIQUE NONCLUSTERED 
    (
    	[naziv] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];
    PRINT N'Napravljeno ograničenje UQ_KategorijaDogadjaja.';
END
GO
IF OBJECT_ID(N'dbo.UQ_Konsignator_email', N'UQ') IS NULL
BEGIN
    ALTER TABLE [dbo].[Konsignator] ADD  CONSTRAINT [UQ_Konsignator_email] UNIQUE NONCLUSTERED 
    (
    	[email] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];
    PRINT N'Napravljeno ograničenje UQ_Konsignator_email.';
END
GO
IF OBJECT_ID(N'dbo.UQ_PravnoLice_PIB', N'UQ') IS NULL
BEGIN
    ALTER TABLE [dbo].[PravnoLice] ADD  CONSTRAINT [UQ_PravnoLice_PIB] UNIQUE NONCLUSTERED 
    (
    	[pib] ASC
    )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];
    PRINT N'Napravljeno ograničenje UQ_PravnoLice_PIB.';
END
GO
IF OBJECT_ID(N'dbo.FK_BrKd_Broker', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[BrKd]  WITH CHECK ADD  CONSTRAINT [FK_BrKd_Broker] FOREIGN KEY([idBroker])
    REFERENCES [dbo].[Broker] ([idBroker])
    ON UPDATE CASCADE;
    PRINT N'Napravljeno ograničenje FK_BrKd_Broker.';
END
GO
ALTER TABLE [dbo].[BrKd] CHECK CONSTRAINT [FK_BrKd_Broker]
GO
IF OBJECT_ID(N'dbo.FK_BrKd_KategorijaDogadjaja', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[BrKd]  WITH CHECK ADD  CONSTRAINT [FK_BrKd_KategorijaDogadjaja] FOREIGN KEY([idKategorijaDogadjaja])
    REFERENCES [dbo].[KategorijaDogadjaja] ([idKategorijaDogadjaja])
    ON UPDATE CASCADE;
    PRINT N'Napravljeno ograničenje FK_BrKd_KategorijaDogadjaja.';
END
GO
ALTER TABLE [dbo].[BrKd] CHECK CONSTRAINT [FK_BrKd_KategorijaDogadjaja]
GO
IF OBJECT_ID(N'dbo.FK_FizickoLice_Konsignator', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[FizickoLice]  WITH CHECK ADD  CONSTRAINT [FK_FizickoLice_Konsignator] FOREIGN KEY([idKonsignator])
    REFERENCES [dbo].[Konsignator] ([idKonsignator])
    ON UPDATE CASCADE;
    PRINT N'Napravljeno ograničenje FK_FizickoLice_Konsignator.';
END
GO
ALTER TABLE [dbo].[FizickoLice] CHECK CONSTRAINT [FK_FizickoLice_Konsignator]
GO
IF OBJECT_ID(N'dbo.FK_Karta_Dogadjaj', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[Karta]  WITH CHECK ADD  CONSTRAINT [FK_Karta_Dogadjaj] FOREIGN KEY([idDogadjaj])
    REFERENCES [dbo].[Dogadjaj] ([idDogadjaj])
    ON UPDATE CASCADE;
    PRINT N'Napravljeno ograničenje FK_Karta_Dogadjaj.';
END
GO
ALTER TABLE [dbo].[Karta] CHECK CONSTRAINT [FK_Karta_Dogadjaj]
GO
IF OBJECT_ID(N'dbo.FK_Karta_Konsignator', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[Karta]  WITH CHECK ADD  CONSTRAINT [FK_Karta_Konsignator] FOREIGN KEY([idKonsignator])
    REFERENCES [dbo].[Konsignator] ([idKonsignator]);
    PRINT N'Napravljeno ograničenje FK_Karta_Konsignator.';
END
GO
ALTER TABLE [dbo].[Karta] CHECK CONSTRAINT [FK_Karta_Konsignator]
GO
IF OBJECT_ID(N'dbo.FK_Karta_Listing', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[Karta]  WITH CHECK ADD  CONSTRAINT [FK_Karta_Listing] FOREIGN KEY([idListing])
    REFERENCES [dbo].[Listing] ([idListing])
    ON UPDATE CASCADE;
    PRINT N'Napravljeno ograničenje FK_Karta_Listing.';
END
GO
ALTER TABLE [dbo].[Karta] CHECK CONSTRAINT [FK_Karta_Listing]
GO
IF OBJECT_ID(N'dbo.FK_Listing_Broker', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [FK_Listing_Broker] FOREIGN KEY([idBroker])
    REFERENCES [dbo].[Broker] ([idBroker])
    ON UPDATE CASCADE;
    PRINT N'Napravljeno ograničenje FK_Listing_Broker.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [FK_Listing_Broker]
GO
IF OBJECT_ID(N'dbo.FK_Listing_Konsignator', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [FK_Listing_Konsignator] FOREIGN KEY([idKonsignator])
    REFERENCES [dbo].[Konsignator] ([idKonsignator])
    ON UPDATE CASCADE;
    PRINT N'Napravljeno ograničenje FK_Listing_Konsignator.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [FK_Listing_Konsignator]
GO
IF OBJECT_ID(N'dbo.FK_PravnoLice_Konsignator', N'F') IS NULL
BEGIN
    ALTER TABLE [dbo].[PravnoLice]  WITH CHECK ADD  CONSTRAINT [FK_PravnoLice_Konsignator] FOREIGN KEY([idKonsignator])
    REFERENCES [dbo].[Konsignator] ([idKonsignator])
    ON UPDATE CASCADE;
    PRINT N'Napravljeno ograničenje FK_PravnoLice_Konsignator.';
END
GO
ALTER TABLE [dbo].[PravnoLice] CHECK CONSTRAINT [FK_PravnoLice_Konsignator]
GO
IF OBJECT_ID(N'dbo.CK_BrKd_idBroker', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[BrKd]  WITH CHECK ADD  CONSTRAINT [CK_BrKd_idBroker] CHECK  (([idBroker]>(0)));
    PRINT N'Napravljeno ograničenje CK_BrKd_idBroker.';
END
GO
ALTER TABLE [dbo].[BrKd] CHECK CONSTRAINT [CK_BrKd_idBroker]
GO
IF OBJECT_ID(N'dbo.CK_BrKd_idKatDog', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[BrKd]  WITH CHECK ADD  CONSTRAINT [CK_BrKd_idKatDog] CHECK  (([idKategorijaDogadjaja]>(0)));
    PRINT N'Napravljeno ograničenje CK_BrKd_idKatDog.';
END
GO
ALTER TABLE [dbo].[BrKd] CHECK CONSTRAINT [CK_BrKd_idKatDog]
GO
IF OBJECT_ID(N'dbo.CK_Broker_idBroker', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Broker]  WITH CHECK ADD  CONSTRAINT [CK_Broker_idBroker] CHECK  (([idBroker]>(0)));
    PRINT N'Napravljeno ograničenje CK_Broker_idBroker.';
END
GO
ALTER TABLE [dbo].[Broker] CHECK CONSTRAINT [CK_Broker_idBroker]
GO
IF OBJECT_ID(N'dbo.CK_Dogadjaj_idDogadjaj', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Dogadjaj]  WITH CHECK ADD  CONSTRAINT [CK_Dogadjaj_idDogadjaj] CHECK  (([idDogadjaj]>(0)));
    PRINT N'Napravljeno ograničenje CK_Dogadjaj_idDogadjaj.';
END
GO
ALTER TABLE [dbo].[Dogadjaj] CHECK CONSTRAINT [CK_Dogadjaj_idDogadjaj]
GO
IF OBJECT_ID(N'dbo.CK_FizickoLice_id', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[FizickoLice]  WITH CHECK ADD  CONSTRAINT [CK_FizickoLice_id] CHECK  (([idKonsignator]>(0)));
    PRINT N'Napravljeno ograničenje CK_FizickoLice_id.';
END
GO
ALTER TABLE [dbo].[FizickoLice] CHECK CONSTRAINT [CK_FizickoLice_id]
GO
IF OBJECT_ID(N'dbo.CK_Karta_format', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Karta]  WITH CHECK ADD  CONSTRAINT [CK_Karta_format] CHECK  (([format]=N'rfid' OR [format]=N'mobilna' OR [format]=N'pdf' OR [format]=N'papirna'));
    PRINT N'Napravljeno ograničenje CK_Karta_format.';
END
GO
ALTER TABLE [dbo].[Karta] CHECK CONSTRAINT [CK_Karta_format]
GO
IF OBJECT_ID(N'dbo.CK_Karta_id', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Karta]  WITH CHECK ADD  CONSTRAINT [CK_Karta_id] CHECK  (([idKarta]>(0)));
    PRINT N'Napravljeno ograničenje CK_Karta_id.';
END
GO
ALTER TABLE [dbo].[Karta] CHECK CONSTRAINT [CK_Karta_id]
GO
IF OBJECT_ID(N'dbo.CK_Karta_nominalnaCena', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Karta]  WITH CHECK ADD  CONSTRAINT [CK_Karta_nominalnaCena] CHECK  (([nominalnaCena]>=(0)));
    PRINT N'Napravljeno ograničenje CK_Karta_nominalnaCena.';
END
GO
ALTER TABLE [dbo].[Karta] CHECK CONSTRAINT [CK_Karta_nominalnaCena]
GO
IF OBJECT_ID(N'dbo.CK_Karta_status', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Karta]  WITH CHECK ADD  CONSTRAINT [CK_Karta_status] CHECK  (([status]=N'povucena' OR [status]=N'prodata' OR [status]=N'plasirana' OR [status]=N'u_inventaru'));
    PRINT N'Napravljeno ograničenje CK_Karta_status.';
END
GO
ALTER TABLE [dbo].[Karta] CHECK CONSTRAINT [CK_Karta_status]
GO
IF OBJECT_ID(N'dbo.CK_Karta_tip', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Karta]  WITH CHECK ADD  CONSTRAINT [CK_Karta_tip] CHECK  (([tip]=N'sky_box' OR [tip]=N'vip' OR [tip]=N'sedeca' OR [tip]=N'stajaca'));
    PRINT N'Napravljeno ograničenje CK_Karta_tip.';
END
GO
ALTER TABLE [dbo].[Karta] CHECK CONSTRAINT [CK_Karta_tip]
GO
IF OBJECT_ID(N'dbo.CK_KategorijaDogadjaja_id', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[KategorijaDogadjaja]  WITH CHECK ADD  CONSTRAINT [CK_KategorijaDogadjaja_id] CHECK  (([idKategorijaDogadjaja]>(0)));
    PRINT N'Napravljeno ograničenje CK_KategorijaDogadjaja_id.';
END
GO
ALTER TABLE [dbo].[KategorijaDogadjaja] CHECK CONSTRAINT [CK_KategorijaDogadjaja_id]
GO
IF OBJECT_ID(N'dbo.CK_Konsignator_email', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Konsignator]  WITH NOCHECK ADD  CONSTRAINT [CK_Konsignator_email] CHECK  (([email] like N'_%@_%._%'));
    PRINT N'Napravljeno ograničenje CK_Konsignator_email.';
END
GO
ALTER TABLE [dbo].[Konsignator] CHECK CONSTRAINT [CK_Konsignator_email]
GO
IF OBJECT_ID(N'dbo.CK_Konsignator_id', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Konsignator]  WITH CHECK ADD  CONSTRAINT [CK_Konsignator_id] CHECK  (([idKonsignator]>(0)));
    PRINT N'Napravljeno ograničenje CK_Konsignator_id.';
END
GO
ALTER TABLE [dbo].[Konsignator] CHECK CONSTRAINT [CK_Konsignator_id]
GO
IF OBJECT_ID(N'dbo.CK_Listing_cenaPoKarti', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [CK_Listing_cenaPoKarti] CHECK  (([cenaPoKarti]>=(0)));
    PRINT N'Napravljeno ograničenje CK_Listing_cenaPoKarti.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [CK_Listing_cenaPoKarti]
GO
IF OBJECT_ID(N'dbo.CK_Listing_datumIsteka', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [CK_Listing_datumIsteka] CHECK  (([datumIsteka]>[datumObjave]));
    PRINT N'Napravljeno ograničenje CK_Listing_datumIsteka.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [CK_Listing_datumIsteka]
GO
IF OBJECT_ID(N'dbo.CK_Listing_id', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [CK_Listing_id] CHECK  (([idListing]>(0)));
    PRINT N'Napravljeno ograničenje CK_Listing_id.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [CK_Listing_id]
GO
IF OBJECT_ID(N'dbo.CK_Listing_minKolicina', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [CK_Listing_minKolicina] CHECK  (([minKolicina]>(0)));
    PRINT N'Napravljeno ograničenje CK_Listing_minKolicina.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [CK_Listing_minKolicina]
GO
IF OBJECT_ID(N'dbo.CK_Listing_procenatProvizije', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [CK_Listing_procenatProvizije] CHECK  (([procenatProvizije]>=(0) AND [procenatProvizije]<=(100)));
    PRINT N'Napravljeno ograničenje CK_Listing_procenatProvizije.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [CK_Listing_procenatProvizije]
GO
IF OBJECT_ID(N'dbo.CK_Listing_split', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [CK_Listing_split] CHECK  (([split]=N'izbegni_usamljenu' OR [split]=N'min_kolicina' OR [split]=N'parne_kolicine' OR [split]=N'bilo_koja_kolicina' OR [split]=N'bez_splita'));
    PRINT N'Napravljeno ograničenje CK_Listing_split.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [CK_Listing_split]
GO
IF OBJECT_ID(N'dbo.CK_Listing_status', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[Listing]  WITH CHECK ADD  CONSTRAINT [CK_Listing_status] CHECK  (([status]=N'realizovan' OR [status]=N'povucen' OR [status]=N'objavljen' OR [status]=N'nacrt'));
    PRINT N'Napravljeno ograničenje CK_Listing_status.';
END
GO
ALTER TABLE [dbo].[Listing] CHECK CONSTRAINT [CK_Listing_status]
GO
IF OBJECT_ID(N'dbo.CK_PravnoLice_id', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[PravnoLice]  WITH CHECK ADD  CONSTRAINT [CK_PravnoLice_id] CHECK  (([idKonsignator]>(0)));
    PRINT N'Napravljeno ograničenje CK_PravnoLice_id.';
END
GO
ALTER TABLE [dbo].[PravnoLice] CHECK CONSTRAINT [CK_PravnoLice_id]
GO
SELECT
    (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0) AS BrojTabela,
    (SELECT COUNT(*) FROM sys.key_constraints WHERE type = N'PK') AS BrojPK,
    (SELECT COUNT(*) FROM sys.key_constraints WHERE type = N'UQ') AS BrojUQ,
    (SELECT COUNT(*) FROM sys.foreign_keys) AS BrojFK,
    (SELECT COUNT(*) FROM sys.check_constraints) AS BrojCHECK,
    (SELECT COUNT(*) FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
        WHERE i.type > 0 AND i.is_primary_key = 0 AND i.is_unique_constraint = 0) AS BrojOstalihIndeksa,
    qs.actual_state_desc AS QueryStoreStanje,
    qs.query_capture_mode_desc AS QueryStoreHvatanje,
    qs.interval_length_minutes AS QueryStoreIntervalMin,
    qs.max_storage_size_mb AS QueryStoreMaxMB
FROM sys.database_query_store_options qs;
GO
