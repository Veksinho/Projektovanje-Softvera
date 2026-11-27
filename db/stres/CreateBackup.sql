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

IF DB_ID(N'Seminarski-Softveri_Stres') IS NULL
BEGIN
    RAISERROR(N'Baza Seminarski-Softveri_Stres ne postoji na ovoj instanci.', 16, 1);
    RETURN;
END;

DECLARE @Ocekivano int = CASE @Velicina WHEN N'1k' THEN 1000 WHEN N'10k' THEN 10000 WHEN N'50k' THEN 50000 ELSE 200000 END;
DECLARE @BrojKarata int;
EXEC sys.sp_executesql N'SELECT @n = COUNT(*) FROM [Seminarski-Softveri_Stres].dbo.Karta;', N'@n int OUTPUT', @n = @BrojKarata OUTPUT;

PRINT CONCAT(N'Broj karata u bazi: ', @BrojKarata, N' (očekivano za ', @Velicina, N': ', @Ocekivano, N').');
IF @BrojKarata < @Ocekivano * 0.9 OR @BrojKarata > @Ocekivano * 1.1
    PRINT N'Upozorenje: broj karata se razlikuje od veličine za više od 10%.';

DECLARE @BrojStatistika int, @BrojNovih int;
EXEC [Seminarski-Softveri_Stres].sys.sp_executesql
    N'DECLARE @Nove nvarchar(max);
      SELECT @Nove = STRING_AGG(CONVERT(nvarchar(max),
                 N''CREATE STATISTICS '' + QUOTENAME(c.name) + N'' ON '' + QUOTENAME(s.name) + N''.'' + QUOTENAME(t.name)
                 + N'' ('' + QUOTENAME(c.name) + N'') WITH FULLSCAN;''), N'' '')
                 WITHIN GROUP (ORDER BY t.name, c.column_id),
             @novih = COUNT(*)
        FROM sys.tables t
        JOIN sys.schemas s ON s.schema_id = t.schema_id
        JOIN sys.columns c ON c.object_id = t.object_id
       WHERE s.name = N''dbo''
         AND t.is_ms_shipped = 0
         AND c.is_computed = 0
         AND TYPE_NAME(c.system_type_id) NOT IN (N''xml'', N''image'', N''text'', N''ntext'', N''geometry'', N''geography'', N''hierarchyid'', N''sql_variant'', N''timestamp'')
         AND NOT EXISTS (SELECT 1 FROM sys.stats_columns sc
                          WHERE sc.object_id = c.object_id AND sc.column_id = c.column_id AND sc.stats_column_id = 1)
         AND NOT EXISTS (SELECT 1 FROM sys.stats st WHERE st.object_id = c.object_id AND st.name = c.name);
      IF @Nove IS NOT NULL
          EXEC sys.sp_executesql @Nove;

      DECLARE @Naredbe nvarchar(max) =
          (SELECT STRING_AGG(CONVERT(nvarchar(max),
                      N''UPDATE STATISTICS '' + QUOTENAME(s.name) + N''.'' + QUOTENAME(t.name) + N'' WITH FULLSCAN;''), N'' '')
                  WITHIN GROUP (ORDER BY t.name)
             FROM sys.tables t
             JOIN sys.schemas s ON s.schema_id = t.schema_id
            WHERE s.name = N''dbo'' AND t.is_ms_shipped = 0);
      EXEC sys.sp_executesql @Naredbe;

      SELECT @n = COUNT(*)
        FROM sys.stats st
        JOIN sys.tables t ON t.object_id = st.object_id
        JOIN sys.schemas s ON s.schema_id = t.schema_id
       WHERE s.name = N''dbo'' AND t.is_ms_shipped = 0;',
    N'@n int OUTPUT, @novih int OUTPUT', @n = @BrojStatistika OUTPUT, @novih = @BrojNovih OUTPUT;
PRINT CONCAT(N'Statistike tabela dbo: napravljeno novih ', @BrojNovih, N', ažurirano sa FULLSCAN ukupno ', @BrojStatistika, N'.');

DECLARE @Folder nvarchar(4000) = CAST(SERVERPROPERTY(N'InstanceDefaultBackupPath') AS nvarchar(4000));
IF RIGHT(@Folder, 1) <> N'\' SET @Folder += N'\';
DECLARE @Putanja nvarchar(4000) = @Folder + N'Stres_' + @Velicina + N'.bak';
DECLARE @Naziv nvarchar(128) = N'Seminarski-Softveri_Stres ' + @Velicina;

BACKUP DATABASE [Seminarski-Softveri_Stres]
    TO DISK = @Putanja
    WITH INIT, FORMAT, NAME = @Naziv, COMPRESSION, CHECKSUM, STATS = 25;

RESTORE VERIFYONLY FROM DISK = @Putanja WITH CHECKSUM;

PRINT CONCAT(N'Backup je napravljen: ', @Putanja);
GO
