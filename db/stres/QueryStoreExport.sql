SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
USE [master];
GO
IF OBJECT_ID(N'tempdb..#Stat') IS NOT NULL DROP TABLE #Stat;
IF OBJECT_ID(N'tempdb..#Obrasci') IS NOT NULL DROP TABLE #Obrasci;

SELECT
    q.query_hash,
    q.query_id,
    q.query_text_id,
    rs.plan_id,
    rs.execution_type,
    rs.count_executions,
    rs.avg_duration * rs.count_executions AS trajanje_us,
    rs.avg_cpu_time * rs.count_executions AS cpu_us,
    rs.avg_logical_io_reads * rs.count_executions AS citanja
INTO #Stat
FROM [Seminarski-Softveri_Stres].sys.query_store_runtime_stats rs
JOIN [Seminarski-Softveri_Stres].sys.query_store_plan p ON p.plan_id = rs.plan_id
JOIN [Seminarski-Softveri_Stres].sys.query_store_query q ON q.query_id = p.query_id
WHERE q.is_internal_query = 0;

WITH PoVarijanti AS (
    SELECT query_hash, query_text_id,
           ROW_NUMBER() OVER (PARTITION BY query_hash ORDER BY SUM(count_executions) DESC, MIN(query_id)) AS rb
    FROM #Stat
    GROUP BY query_hash, query_id, query_text_id
),
PoObrascu AS (
    SELECT
        query_hash,
        SUM(count_executions) AS BrojIzvrsavanja,
        SUM(CASE WHEN execution_type <> 0 THEN count_executions ELSE 0 END) AS BrojPrekinutih,
        SUM(trajanje_us) AS TrajanjeUs,
        SUM(cpu_us) AS CpuUs,
        SUM(citanja) AS Citanja,
        COUNT(DISTINCT plan_id) AS BrojPlanova,
        COUNT(DISTINCT query_id) AS BrojVarijanti
    FROM #Stat
    GROUP BY query_hash
)
SELECT
    o.query_hash,
    LEFT(REPLACE(REPLACE(REPLACE(qt.query_sql_text, NCHAR(13), N' '), NCHAR(10), N' '), NCHAR(9), N' '), 300) AS Tekst,
    o.BrojIzvrsavanja,
    o.BrojPrekinutih,
    CAST(o.TrajanjeUs / NULLIF(o.BrojIzvrsavanja, 0) / 1000.0 AS decimal(18, 3)) AS ProsecnoTrajanjeMs,
    CAST(o.TrajanjeUs / 1000.0 AS decimal(18, 3)) AS UkupnoTrajanjeMs,
    CAST(o.CpuUs / NULLIF(o.BrojIzvrsavanja, 0) / 1000.0 AS decimal(18, 3)) AS ProsecanCpuMs,
    CAST(o.CpuUs / 1000.0 AS decimal(18, 3)) AS UkupanCpuMs,
    CAST(o.Citanja / NULLIF(o.BrojIzvrsavanja, 0) AS decimal(18, 1)) AS ProsecnaLogickaCitanja,
    CAST(o.Citanja AS decimal(18, 0)) AS UkupnaLogickaCitanja,
    o.BrojPlanova,
    o.BrojVarijanti
INTO #Obrasci
FROM PoObrascu o
JOIN PoVarijanti v ON v.query_hash = o.query_hash AND v.rb = 1
JOIN [Seminarski-Softveri_Stres].sys.query_store_query_text qt ON qt.query_text_id = v.query_text_id;

SELECT TOP (30)
    N'cpu' AS Lista,
    ROW_NUMBER() OVER (ORDER BY UkupanCpuMs DESC, BrojIzvrsavanja DESC) AS Rang,
    CONVERT(nvarchar(18), query_hash, 1) AS QueryHash,
    Tekst, BrojIzvrsavanja, BrojPrekinutih, ProsecnoTrajanjeMs, UkupnoTrajanjeMs, ProsecanCpuMs, UkupanCpuMs,
    ProsecnaLogickaCitanja, UkupnaLogickaCitanja, BrojPlanova, BrojVarijanti
FROM #Obrasci
ORDER BY Rang;

SELECT TOP (30)
    N'izvrsavanja' AS Lista,
    ROW_NUMBER() OVER (ORDER BY BrojIzvrsavanja DESC, UkupanCpuMs DESC) AS Rang,
    CONVERT(nvarchar(18), query_hash, 1) AS QueryHash,
    Tekst, BrojIzvrsavanja, BrojPrekinutih, ProsecnoTrajanjeMs, UkupnoTrajanjeMs, ProsecanCpuMs, UkupanCpuMs,
    ProsecnaLogickaCitanja, UkupnaLogickaCitanja, BrojPlanova, BrojVarijanti
FROM #Obrasci
ORDER BY Rang;

DROP TABLE #Stat;
DROP TABLE #Obrasci;
GO
