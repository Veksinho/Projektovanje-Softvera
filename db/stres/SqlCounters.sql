SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
USE [master];
GO
DECLARE @Baza int = DB_ID(N'Seminarski-Softveri_Stres');

IF @Baza IS NULL
BEGIN
    RAISERROR(N'Baza Seminarski-Softveri_Stres ne postoji na ovoj instanci.', 16, 1);
    RETURN;
END;

WITH Brojaci AS (
    SELECT
        MAX(CASE WHEN RTRIM(pc.counter_name) = N'Batch Requests/sec' THEN pc.cntr_value END) AS BatchRequests,
        MAX(CASE WHEN RTRIM(pc.counter_name) = N'SQL Compilations/sec' THEN pc.cntr_value END) AS SqlCompilations,
        MAX(CASE WHEN RTRIM(pc.counter_name) = N'SQL Re-Compilations/sec' THEN pc.cntr_value END) AS SqlRecompilations
    FROM sys.dm_os_performance_counters pc
    WHERE pc.object_name LIKE N'%:SQL Statistics%'
      AND RTRIM(pc.counter_name) IN (N'Batch Requests/sec', N'SQL Compilations/sec', N'SQL Re-Compilations/sec')
),
Planovi AS (
    SELECT
        SUM(CASE WHEN cp.objtype = N'Adhoc' THEN 1 ELSE 0 END) AS AdhocBroj,
        SUM(CASE WHEN cp.objtype = N'Adhoc' THEN CAST(cp.size_in_bytes AS bigint) ELSE 0 END) / 1024 AS AdhocKB,
        SUM(CASE WHEN cp.objtype = N'Prepared' THEN 1 ELSE 0 END) AS PreparedBroj,
        SUM(CASE WHEN cp.objtype = N'Prepared' THEN CAST(cp.size_in_bytes AS bigint) ELSE 0 END) / 1024 AS PreparedKB,
        SUM(CASE WHEN cp.objtype = N'Proc' THEN 1 ELSE 0 END) AS ProcBroj,
        SUM(CASE WHEN cp.objtype = N'Proc' THEN CAST(cp.size_in_bytes AS bigint) ELSE 0 END) / 1024 AS ProcKB
    FROM sys.dm_exec_cached_plans cp
),
Sesije AS (
    SELECT
        COUNT(*) AS SesijeUkupno,
        COUNT(r.session_id) AS SesijeAktivne
    FROM sys.dm_exec_sessions s
    LEFT JOIN (SELECT DISTINCT session_id FROM sys.dm_exec_requests) r ON r.session_id = s.session_id
    WHERE s.database_id = @Baza
      AND s.is_user_process = 1
      AND s.session_id <> @@SPID
)
SELECT
    SYSDATETIME() AS Vreme,
    b.BatchRequests,
    b.SqlCompilations,
    b.SqlRecompilations,
    ISNULL(p.AdhocBroj, 0) AS AdhocBroj,
    ISNULL(p.AdhocKB, 0) AS AdhocKB,
    ISNULL(p.PreparedBroj, 0) AS PreparedBroj,
    ISNULL(p.PreparedKB, 0) AS PreparedKB,
    ISNULL(p.ProcBroj, 0) AS ProcBroj,
    ISNULL(p.ProcKB, 0) AS ProcKB,
    ISNULL(s.SesijeUkupno, 0) AS SesijeUkupno,
    ISNULL(s.SesijeAktivne, 0) AS SesijeAktivne
FROM Brojaci b
CROSS JOIN Planovi p
CROSS JOIN Sesije s;
GO
