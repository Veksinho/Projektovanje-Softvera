SET NOCOUNT ON;
SET XACT_ABORT ON;
GO
USE [Seminarski-Softveri];
GO
IF EXISTS (SELECT 1 FROM dbo.Broker WHERE korisnickoIme = N'vtonic')
BEGIN
    PRINT N'Baza Seminarski-Softveri već ima probne podatke (broker vtonic), pa ništa nije izmenjeno.';
    SET NOEXEC ON;
END;
GO
BEGIN TRANSACTION;

DECLARE @danas datetime2(0) = CAST(CAST(SYSDATETIME() AS date) AS datetime2(0));

DECLARE @datumDog1 datetime2(0) = DATEADD(HOUR, 20, DATEADD(DAY, 30, @danas));
DECLARE @datumDog2 datetime2(0) = DATEADD(HOUR, 18, DATEADD(DAY, -30, @danas));
DECLARE @datumDog3 datetime2(0) = DATEADD(MINUTE, 19 * 60 + 30, DATEADD(DAY, 60, @danas));

DECLARE @idBroker int;
DECLARE @idKat1 int, @idKat2 int, @idKat3 int;
DECLARE @idDog1 int, @idDog2 int, @idDog3 int;
DECLARE @idKons1 int, @idKons2 int;
DECLARE @idListing1 int, @idListing2 int, @idListing3 int;

INSERT INTO dbo.Broker (korisnickoIme, sifraHash, ime, prezime, telefon)
VALUES (N'vtonic', N'$2a$11$H4pgUXstlgqPaM7JNa4VEO0eMkv35/k9uHPmY3k.hvi.FJ.F9Qquy', N'Veljko', N'Tonić', N'0641234567');
SET @idBroker = SCOPE_IDENTITY();

INSERT INTO dbo.KategorijaDogadjaja (naziv, opis)
VALUES (N'Koncert', N'Muzički koncerti i nastupi izvođača');
SET @idKat1 = SCOPE_IDENTITY();

INSERT INTO dbo.KategorijaDogadjaja (naziv, opis)
VALUES (N'Sportski događaj', N'Utakmice i sportska takmičenja');
SET @idKat2 = SCOPE_IDENTITY();

INSERT INTO dbo.KategorijaDogadjaja (naziv, opis)
VALUES (N'Pozorišna predstava', N'Pozorišne i scenske predstave');
SET @idKat3 = SCOPE_IDENTITY();

INSERT INTO dbo.BrKd (idBroker, idKategorijaDogadjaja, datumSpecijalizacije)
VALUES
 (@idBroker, @idKat1, '2026-08-08'),
 (@idBroker, @idKat2, '2026-08-31'),
 (@idBroker, @idKat3, '2025-04-21');

INSERT INTO dbo.Dogadjaj (naziv, datumOdrzavanja, mesto)
VALUES (N'Koncert - Ekvinocijo Tribute Show', @datumDog1, N'Kombank Arena, Beograd');
SET @idDog1 = SCOPE_IDENTITY();

INSERT INTO dbo.Dogadjaj (naziv, datumOdrzavanja, mesto)
VALUES (N'FK Partizan - FK Crvena zvezda', @datumDog2, N'Stadion Partizana, Beograd');
SET @idDog2 = SCOPE_IDENTITY();

INSERT INTO dbo.Dogadjaj (naziv, datumOdrzavanja, mesto)
VALUES (N'Hamlet - Narodno pozorište', @datumDog3, N'Narodno pozorište, Beograd');
SET @idDog3 = SCOPE_IDENTITY();

INSERT INTO dbo.Konsignator (email, telefon, adresa, datumRegistracije)
VALUES (N'marko.markovic@gmail.com', N'0641112233', N'Bulevar Kralja Aleksandra 15, Beograd', '2026-01-10T09:00:00');
SET @idKons1 = SCOPE_IDENTITY();

INSERT INTO dbo.FizickoLice (idKonsignator, jmbg, ime, prezime, brojLicneKarte)
VALUES (@idKons1, N'0101990710025', N'Marko', N'Marković', N'012345678');

INSERT INTO dbo.Konsignator (email, telefon, adresa, datumRegistracije)
VALUES (N'office@eventtix.rs', N'0113456789', N'Kneza Miloša 44, Beograd', '2026-02-20T11:30:00');
SET @idKons2 = SCOPE_IDENTITY();

INSERT INTO dbo.PravnoLice (idKonsignator, pib, maticniBroj, naziv)
VALUES (@idKons2, N'109876543', N'20654321', N'EventTix DOO Beograd');

INSERT INTO dbo.Listing (datumObjave, datumIsteka, status, cenaPoKarti, split, minKolicina, procenatProvizije, napomena, idBroker, idKonsignator)
VALUES (DATEADD(HOUR, 10, DATEADD(DAY, -1, @danas)), CAST(CAST(@datumDog1 AS date) AS datetime2(0)),
        N'nacrt', 1000.00, N'bilo_koja_kolicina', 1, 5.00, NULL, @idBroker, @idKons1);
SET @idListing1 = SCOPE_IDENTITY();

INSERT INTO dbo.Listing (datumObjave, datumIsteka, status, cenaPoKarti, split, minKolicina, procenatProvizije, napomena, idBroker, idKonsignator)
VALUES (DATEADD(HOUR, 10, DATEADD(DAY, -10, CAST(CAST(@datumDog2 AS date) AS datetime2(0)))), CAST(CAST(@datumDog2 AS date) AS datetime2(0)),
        N'nacrt', 2700.00, N'bilo_koja_kolicina', 1, 10.00, NULL, @idBroker, @idKons2);
SET @idListing2 = SCOPE_IDENTITY();

INSERT INTO dbo.Listing (datumObjave, datumIsteka, status, cenaPoKarti, split, minKolicina, procenatProvizije, napomena, idBroker, idKonsignator)
VALUES (DATEADD(HOUR, 10, DATEADD(DAY, -1, @danas)), CAST(CAST(@datumDog3 AS date) AS datetime2(0)),
        N'nacrt', 2000.00, N'bilo_koja_kolicina', 1, 12.00, NULL, @idBroker, @idKons1);
SET @idListing3 = SCOPE_IDENTITY();

INSERT INTO dbo.Karta (sektor, red, sediste, nominalnaCena, tip, format, status, idListing, idKonsignator, idDogadjaj)
VALUES
 (N'Sever',   N'A', N'12', 4500.00,  N'sedeca',  N'pdf',     N'plasirana',   @idListing1, @idKons1, @idDog1),
 (N'Sever',   N'A', N'13', 4500.00,  N'sedeca',  N'pdf',     N'plasirana',   @idListing1, @idKons1, @idDog1),
 (N'Parter',  N'-', N'-',  3000.00,  N'stajaca', N'mobilna', N'u_inventaru', NULL,        @idKons1, @idDog1),
 (N'VIP',     N'1', N'5',  15000.00, N'vip',     N'papirna', N'u_inventaru', NULL,        @idKons2, @idDog1),
 (N'Istok',   N'C', N'22', 2500.00,  N'sedeca',  N'pdf',     N'plasirana',   @idListing2, @idKons2, @idDog2),
 (N'Istok',   N'C', N'23', 2500.00,  N'sedeca',  N'pdf',     N'plasirana',   @idListing2, @idKons2, @idDog2),
 (N'Sky Box', N'-', N'2',  20000.00, N'sky_box', N'rfid',    N'u_inventaru', NULL,        @idKons2, @idDog2),
 (N'Zapad',   N'F', N'8',  1800.00,  N'sedeca',  N'mobilna', N'plasirana',   @idListing3, @idKons1, @idDog3),
 (N'Zapad',   N'F', N'9',  1800.00,  N'sedeca',  N'mobilna', N'plasirana',   @idListing3, @idKons1, @idDog3),
 (N'Balkon',  N'G', N'3',  1200.00,  N'sedeca',  N'papirna', N'u_inventaru', NULL,        @idKons2, @idDog3);

COMMIT TRANSACTION;
PRINT N'Probni podaci su uneti.';
GO
SELECT idBroker, korisnickoIme, ime, prezime, telefon FROM dbo.Broker;
SELECT * FROM dbo.KategorijaDogadjaja;
SELECT * FROM dbo.BrKd;
SELECT * FROM dbo.Dogadjaj;
SELECT * FROM dbo.Konsignator;
SELECT * FROM dbo.FizickoLice;
SELECT * FROM dbo.PravnoLice;
SELECT * FROM dbo.Listing;
SELECT * FROM dbo.Karta;
GO
SET NOEXEC OFF;
GO
