SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
USE [Seminarski-Softveri_Stres];
GO
IF OBJECT_ID(N'tempdb..#Rezultat') IS NOT NULL DROP TABLE #Rezultat;
IF OBJECT_ID(N'tempdb..#Prekrsaj') IS NOT NULL DROP TABLE #Prekrsaj;
IF OBJECT_ID(N'tempdb..#KarteListinga') IS NOT NULL DROP TABLE #KarteListinga;

CREATE TABLE #Rezultat (Rb int NOT NULL PRIMARY KEY, Naziv nvarchar(200) NOT NULL, BrojPrekrsaja int NOT NULL, Primeri nvarchar(max) NULL);
CREATE TABLE #Prekrsaj (Rb int NOT NULL, Kljuc int NOT NULL, Opis nvarchar(400) NOT NULL);

SELECT
    l.idListing,
    l.status,
    l.split,
    l.minKolicina,
    l.idKonsignator,
    l.datumObjave,
    l.datumIsteka,
    ISNULL(k.brojKarata, 0) AS brojKarata,
    ISNULL(k.brojDogadjaja, 0) AS brojDogadjaja,
    k.danDogadjaja
INTO #KarteListinga
FROM dbo.Listing l
LEFT JOIN (
    SELECT
        ka.idListing,
        COUNT(*) AS brojKarata,
        COUNT(DISTINCT ka.idDogadjaj) AS brojDogadjaja,
        MIN(CAST(d.datumOdrzavanja AS date)) AS danDogadjaja
    FROM dbo.Karta ka
    JOIN dbo.Dogadjaj d ON d.idDogadjaj = ka.idDogadjaj
    WHERE ka.idListing IS NOT NULL
    GROUP BY ka.idListing
) k ON k.idListing = l.idListing;

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 1, ka.idKarta, CONCAT(N'karta ', ka.idKarta, N' status ', ka.status)
FROM dbo.Karta ka
WHERE ka.idListing IS NULL AND ka.status <> N'u_inventaru';

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 2, ka.idKarta, CONCAT(N'karta ', ka.idKarta, N' status ', ka.status, N', listing ', l.idListing, N' status ', l.status)
FROM dbo.Karta ka
JOIN dbo.Listing l ON l.idListing = ka.idListing
WHERE ka.status <> CASE l.status
                      WHEN N'realizovan' THEN N'prodata'
                      WHEN N'povucen' THEN N'povucena'
                      ELSE N'plasirana'
                  END;

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 3, kl.idListing, CONCAT(N'listing ', kl.idListing, N' status ', kl.status)
FROM #KarteListinga kl
WHERE kl.brojKarata = 0;

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 4, kl.idListing,
       CONCAT(N'listing ', kl.idListing, N' split ', kl.split, N', minKolicina ', kl.minKolicina, N', karata ', kl.brojKarata)
FROM #KarteListinga kl
WHERE kl.brojKarata > 0
  AND (   kl.minKolicina <= 0
       OR kl.minKolicina > kl.brojKarata
       OR (kl.split = N'bez_splita' AND kl.minKolicina <> kl.brojKarata)
       OR (kl.split = N'bilo_koja_kolicina' AND kl.minKolicina <> 1)
       OR (kl.split = N'parne_kolicine' AND (kl.brojKarata % 2 <> 0 OR kl.minKolicina % 2 <> 0))
       OR (kl.split = N'min_kolicina' AND kl.minKolicina <= 1)
       OR (kl.split = N'izbegni_usamljenu' AND (kl.minKolicina <> 1 OR kl.brojKarata < 2)));

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 5, ka.idKarta,
       CONCAT(N'karta ', ka.idKarta, N' konsignator ', ka.idKonsignator, N', listing ', l.idListing, N' konsignator ', l.idKonsignator)
FROM dbo.Karta ka
JOIN dbo.Listing l ON l.idListing = ka.idListing
WHERE ka.idKonsignator <> l.idKonsignator;

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 6, kl.idListing, CONCAT(N'listing ', kl.idListing, N' ima karte za ', kl.brojDogadjaja, N' događaja')
FROM #KarteListinga kl
WHERE kl.brojDogadjaja > 1;

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 7, kl.idListing,
       CONCAT(N'listing ', kl.idListing, N' ističe ', CONVERT(nvarchar(10), CAST(kl.datumIsteka AS date), 23),
              N', događaj ', CONVERT(nvarchar(10), kl.danDogadjaja, 23))
FROM #KarteListinga kl
WHERE kl.brojDogadjaja = 1
  AND CAST(kl.datumIsteka AS date) > kl.danDogadjaja;

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 8, kl.idListing,
       CONCAT(N'listing ', kl.idListing, N' objavljen ', CONVERT(nvarchar(10), CAST(kl.datumObjave AS date), 23),
              N', ističe ', CONVERT(nvarchar(10), CAST(kl.datumIsteka AS date), 23))
FROM #KarteListinga kl
WHERE CAST(kl.datumIsteka AS date) <= CAST(kl.datumObjave AS date);

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 9, MIN(ka.idKarta),
       CONCAT(N'događaj ', ka.idDogadjaj, N' ', ka.sektor, N'/', ka.red, N'/', ka.sediste, N': karte ',
              STRING_AGG(CAST(ka.idKarta AS nvarchar(20)), N',') WITHIN GROUP (ORDER BY ka.idKarta))
FROM dbo.Karta ka
WHERE LTRIM(RTRIM(ka.sektor)) <> N'-' AND LTRIM(RTRIM(ka.red)) <> N'-' AND LTRIM(RTRIM(ka.sediste)) <> N'-'
GROUP BY ka.idDogadjaj, ka.sektor, ka.red, ka.sediste
HAVING COUNT(*) > 1;

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 10, l.idListing, CONCAT(N'listing ', l.idListing, N' cenaPoKarti ', l.cenaPoKarti)
FROM dbo.Listing l
WHERE l.cenaPoKarti < 1.00 OR l.cenaPoKarti > 99999999.99;

INSERT #Prekrsaj (Rb, Kljuc, Opis)
SELECT 11, ka.idKarta, CONCAT(N'karta ', ka.idKarta, N' nominalnaCena ', ka.nominalnaCena)
FROM dbo.Karta ka
WHERE ka.nominalnaCena < 1.00 OR ka.nominalnaCena > 99999999.99;

INSERT #Rezultat (Rb, Naziv, BrojPrekrsaja, Primeri)
SELECT n.Rb, n.Naziv,
       (SELECT COUNT(*) FROM #Prekrsaj p WHERE p.Rb = n.Rb),
       (SELECT STRING_AGG(t.Opis, N'; ') WITHIN GROUP (ORDER BY t.Kljuc)
          FROM (SELECT TOP (10) p.Opis, p.Kljuc FROM #Prekrsaj p WHERE p.Rb = n.Rb ORDER BY p.Kljuc) t)
FROM (VALUES
    (1,  N'Slobodna karta nema status u_inventaru'),
    (2,  N'Status karte ne odgovara statusu listinga'),
    (3,  N'Listing bez karata'),
    (4,  N'Minimalna količina ne odgovara načinu prodaje i broju karata'),
    (5,  N'Karta listinga pripada drugom konsignatoru'),
    (6,  N'Karte listinga su za više događaja'),
    (7,  N'Datum isteka listinga je posle dana događaja'),
    (8,  N'Datum isteka listinga nije posle datuma objave'),
    (9,  N'Isto sedište više puta na istom događaju'),
    (10, N'Cena po karti listinga van opsega [1,00, 99.999.999,99]'),
    (11, N'Nominalna cena karte van opsega [1,00, 99.999.999,99]')
) n (Rb, Naziv);

SELECT Rb, Naziv, BrojPrekrsaja, Primeri FROM #Rezultat ORDER BY Rb;

DECLARE @Ukupno int = (SELECT SUM(BrojPrekrsaja) FROM #Rezultat);
IF @Ukupno = 0
    PRINT N'Sve provere ispravnosti su prošle.';
ELSE
    PRINT CONCAT(N'Broj prekršaja ukupno: ', @Ukupno, N'.');

DROP TABLE #Prekrsaj;
DROP TABLE #KarteListinga;
DROP TABLE #Rezultat;
GO
