# Skripte baze

Skripte za pravljenje baza projekta od nule, posle kloniranja repozitorijuma. Server se povezuje na `(localdb)\MSSQLLocalDB`, bazu `Seminarski-Softveri` (`Projektovanje-Softvera/Server/appsettings.json`).

| Skripta | Čemu služi |
|---|---|
| `CreateDatabase.sql` | Pravi razvojnu bazu `Seminarski-Softveri`: tabele, ključevi, `UNIQUE`, `FOREIGN KEY` i `CHECK` ograničenja, bez podataka. Fajlovi baze idu u podrazumevani folder instance, a kolacija je `SQL_Latin1_General_CP1_CI_AS`. Ako baza već postoji, javlja grešku i ništa ne menja. |
| `Dummy.sql` | Puni razvojnu bazu probnim podacima: broker `vtonic`, 3 kategorije i specijalizacije brokera, 3 događaja, 2 konsignatora (fizičko i pravno lice), 3 listinga u statusu `nacrt` i 10 karata (6 na listinzima, 4 u inventaru). Ako broker `vtonic` već postoji, ništa ne menja. |
| `CreateTestDatabase.sql` | Pravi test bazu `Seminarski-Softveri_Test` za integracione testove (`dotnet test`). |
| `MigrationPasswordHash.sql` | Samo za stare kopije razvojne baze sa kolonom `Broker.sifra`; nova baza je već ima kao `sifraHash` (`Projektovanje-Softvera/docs/HESIRANJE-SIFARA.md`). |
| `stres/` | Skripte za stres bazu `Seminarski-Softveri_Stres` na instanci `THINKVEKS\STRES`; nisu potrebne za pokretanje projekta (`stres/README.md`). |

## Redosled za novu razvojnu bazu

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i CreateDatabase.sql
```

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i Dummy.sql
```

Iz SSMS-a: otvori skriptu, poveži se na `(localdb)\MSSQLLocalDB` i izvrši je (F5), prvo `CreateDatabase.sql`, pa `Dummy.sql`.

Prijava u Klijent: korisničko ime `vtonic`, šifra iz `Projektovanje-Softvera/docs/SPECIFIKACIJA-TESTOVA.md`, odeljak 1. U bazi je samo BCrypt heš šifre (work factor 11).

## Napomene

- Datumi događaja i listinga u `Dummy.sql` računaju se od dana pokretanja: dva događaja su u budućnosti (za 30 i 60 dana), jedan je prošao (pre 30 dana). Tako se kreiranje listinga, koje traži budući događaj, može isprobati bez obzira na to kada je projekat kloniran.
- `Dummy.sql` unosi sve u jednoj transakciji, pa greška ne ostavlja delimično unete podatke. Id-jevi se čitaju sa `SCOPE_IDENTITY()`.
- Status svake karte odgovara listingu (`plasirana` na listingu u statusu `nacrt`, `u_inventaru` bez listinga), pa probni podaci prolaze provere iz `db/stres/IntegrityCheck.sql`.
- `CK_Konsignator_email` se u novoj bazi dodaje sa proverom postojećih redova (`WITH CHECK`). U postojećoj razvojnoj bazi je dodat naknadno sa `WITH NOCHECK`, pa je tamo označen kao nepouzdan (`is_not_trusted = 1`); pravilo je isto.
- Obe skripte su provereno izvršene jedna za drugom nad praznom instancom, i ponovno pokretanje ne menja ništa. Šema nove baze je ista kao u razvojnoj bazi, osim objekata za dijagrame koje pravi SSMS (`sysdiagrams` i procedure `sp_*diagram*`).
