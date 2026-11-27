SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
USE [master];
GO
DECLARE @Velicina nvarchar(20) = N'$(Velicina)';

IF @Velicina NOT IN (N'1k', N'10k', N'50k', N'200k')
BEGIN
    RAISERROR(N'Veličina mora biti 1k, 10k, 50k ili 200k (zadato: %s). sqlcmd: -v Velicina=50k; Invoke-Sqlcmd: -Variable Velicina=50k; SSMS: SQLCMD Mode i :setvar Velicina 50k.', 16, 1, @Velicina);
    RETURN;
END;

DECLARE @Folder nvarchar(4000) = CAST(SERVERPROPERTY(N'InstanceDefaultBackupPath') AS nvarchar(4000));
IF RIGHT(@Folder, 1) <> N'\' SET @Folder += N'\';
DECLARE @Putanja nvarchar(4000) = @Folder + N'Stres_' + @Velicina + N'.bak';

IF NOT EXISTS (SELECT 1 FROM sys.dm_os_file_exists(@Putanja) WHERE file_exists = 1)
BEGIN
    RAISERROR(N'Backup ne postoji: %s', 16, 1, @Putanja);
    RETURN;
END;

DECLARE @Podaci nvarchar(4000) = CAST(SERVERPROPERTY(N'InstanceDefaultDataPath') AS nvarchar(4000));
DECLARE @Log nvarchar(4000) = CAST(SERVERPROPERTY(N'InstanceDefaultLogPath') AS nvarchar(4000));
IF RIGHT(@Podaci, 1) <> N'\' SET @Podaci += N'\';
IF RIGHT(@Log, 1) <> N'\' SET @Log += N'\';
DECLARE @Mdf nvarchar(4000) = @Podaci + N'Seminarski-Softveri_Stres.mdf';
DECLARE @Ldf nvarchar(4000) = @Log + N'Seminarski-Softveri_Stres_log.ldf';

BEGIN TRY
    IF DB_ID(N'Seminarski-Softveri_Stres') IS NOT NULL
    BEGIN
        ALTER DATABASE [Seminarski-Softveri_Stres] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
        PRINT N'Postojeće konekcije prema bazi Seminarski-Softveri_Stres su prekinute.';
    END;

    RESTORE DATABASE [Seminarski-Softveri_Stres]
        FROM DISK = @Putanja
        WITH REPLACE, CHECKSUM, STATS = 25,
             MOVE N'Seminarski-Softveri_Stres' TO @Mdf,
             MOVE N'Seminarski-Softveri_Stres_log' TO @Ldf;

    ALTER DATABASE [Seminarski-Softveri_Stres] SET MULTI_USER;
END TRY
BEGIN CATCH
    IF DB_ID(N'Seminarski-Softveri_Stres') IS NOT NULL
       AND DATABASEPROPERTYEX(N'Seminarski-Softveri_Stres', N'UserAccess') = N'SINGLE_USER'
        ALTER DATABASE [Seminarski-Softveri_Stres] SET MULTI_USER;
    THROW;
END CATCH;

PRINT CONCAT(N'Baza Seminarski-Softveri_Stres je vraćena iz ', @Putanja, N'.');
GO
SELECT
    d.name AS Baza,
    d.user_access_desc AS Pristup,
    d.state_desc AS Stanje,
    (SELECT COUNT(*) FROM [Seminarski-Softveri_Stres].dbo.Karta) AS Karata,
    (SELECT COUNT(*) FROM [Seminarski-Softveri_Stres].dbo.Listing) AS Listinga,
    (SELECT COUNT(*) FROM [Seminarski-Softveri_Stres].dbo.Dogadjaj) AS Dogadjaja,
    (SELECT COUNT(*) FROM [Seminarski-Softveri_Stres].dbo.Konsignator) AS Konsignatora,
    (SELECT COUNT(*) FROM [Seminarski-Softveri_Stres].dbo.Broker) AS Brokera,
    qs.actual_state_desc AS QueryStoreStanje
FROM sys.databases d
CROSS JOIN [Seminarski-Softveri_Stres].sys.database_query_store_options qs
WHERE d.name = N'Seminarski-Softveri_Stres';
GO
