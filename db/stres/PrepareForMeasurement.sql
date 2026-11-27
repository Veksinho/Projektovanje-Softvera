SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
USE [Seminarski-Softveri_Stres];
GO
DECLARE @QueryStore nvarchar(20) = UPPER(N'$(QueryStore)');

IF @QueryStore = UPPER(N'$' + N'(QueryStore)')
    SET @QueryStore = N'ON';

IF @QueryStore NOT IN (N'ON', N'OFF')
BEGIN
    RAISERROR(N'QueryStore mora biti ON ili OFF (zadato: %s). sqlcmd: -v QueryStore=OFF; Invoke-Sqlcmd: -Variable QueryStore=OFF; SSMS: SQLCMD Mode i :setvar QueryStore OFF.', 16, 1, @QueryStore);
    RETURN;
END;

ALTER DATABASE SCOPED CONFIGURATION CLEAR PROCEDURE_CACHE;
PRINT N'Obrisan keš planova baze Seminarski-Softveri_Stres.';

ALTER DATABASE [Seminarski-Softveri_Stres] SET QUERY_STORE CLEAR;

IF @QueryStore = N'ON'
BEGIN
    ALTER DATABASE [Seminarski-Softveri_Stres] SET QUERY_STORE (OPERATION_MODE = READ_WRITE);
    PRINT N'Query Store je ispražnjen i u režimu READ_WRITE.';
END
ELSE
BEGIN
    ALTER DATABASE [Seminarski-Softveri_Stres] SET QUERY_STORE (OPERATION_MODE = READ_ONLY);
    PRINT N'Query Store je ispražnjen i u režimu READ_ONLY: upiti se tokom merenja ne beleže.';
END;
GO
USE [master];
GO
SELECT
    SYSDATETIME() AS Vreme,
    qs.actual_state_desc AS QueryStoreStanje,
    qs.current_storage_size_mb AS QueryStoreMB,
    (SELECT COUNT(*) FROM [Seminarski-Softveri_Stres].sys.query_store_query) AS QueryStoreUpita,
    (SELECT COUNT(*)
       FROM sys.dm_exec_cached_plans cp
       CROSS APPLY sys.dm_exec_plan_attributes(cp.plan_handle) pa
      WHERE pa.attribute = N'dbid'
        AND CAST(pa.value AS int) = DB_ID(N'Seminarski-Softveri_Stres')) AS PlanovaUKesu
FROM [Seminarski-Softveri_Stres].sys.database_query_store_options qs;
GO
