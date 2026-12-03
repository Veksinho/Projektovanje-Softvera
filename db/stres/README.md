# SQL skripte za stres bazu

Skripte rade nad bazom `Seminarski-Softveri_Stres` na instanci `THINKVEKS\STRES` (SQL Server 2025 Standard Developer, Windows autentifikacija). Izvor istine za stres testiranje je `Projektovanje-Softvera/docs/SPECIFIKACIJA-STRES-TESTA.md`.

Sve skripte smeju da se pokreću više puta. Sačuvane su kao UTF-8 sa BOM-om, pa ih SSMS, `sqlcmd` i `Invoke-Sqlcmd` čitaju ispravno (sa č, ć, ž, š, đ u porukama).

## Skripte

| Skripta | Čemu služi | Menja bazu |
|---|---|---|
| `CreateStressDatabase.sql` | Pravi bazu i šemu bez podataka i uključuje Query Store. Ako baza postoji, pravi samo objekte koji nedostaju. | da |
| `PrepareForMeasurement.sql` | Briše keš planova samo za ovu bazu (`ALTER DATABASE SCOPED CONFIGURATION CLEAR PROCEDURE_CACHE`), prazni Query Store i postavlja ga u `READ_WRITE` ili, sa `QueryStore=OFF`, u `READ_ONLY`. Ne radi `DBCC DROPCLEANBUFFERS`. | Query Store i keš |
| `SqlCounters.sql` | Jedan red sa trenutnim stanjem: kumulativni SQL brojači, planovi u kešu po vrsti (za celu instancu) i sesije prema bazi. | ne |
| `QueryStoreExport.sql` | Top 30 obrazaca upita po ukupnom vremenu procesora i top 30 po broju izvršavanja. | ne |
| `IntegrityCheck.sql` | Provere invarijanti posle scenarija konkurentnih izmena; svaka provera vraća naziv, broj prekršaja i najviše 10 primera. | ne |
| `CreateBackup.sql` | Pravi i ažurira statistike svih tabela (`FULLSCAN`), pa pravi backup baze u `Stres_<velicina>.bak` u podrazumevanom backup folderu instance. | statistike |
| `RestoreBackup.sql` | Vraća bazu iz `Stres_<velicina>.bak`, prekida postojeće konekcije i vraća `MULTI_USER`. | da (zamenjuje bazu) |

## Redosled

Jednom, pri postavljanju računara A:

1. `CreateStressDatabase.sql`
2. `GeneratorPodataka` puni bazu za jednu veličinu i piše manifest u `Projektovanje-Softvera/stres/manifest/` (pokretanje, odnosi i format manifesta: `Projektovanje-Softvera/GeneratorPodataka/README.md`). Odmah posle generisanja `IntegrityCheck.sql` ne nalazi prekršaje.
3. `CreateBackup.sql` sa tom veličinom. Koraci 2 i 3 se ponavljaju za 1k, 10k, 50k i 200k.

Pri svakom merenju (jedno pokretanje scenarija):

1. Zaustavi Server (da ne zauzme bazu dok je u režimu `SINGLE_USER`).
2. `RestoreBackup.sql` sa veličinom scenarija (50k osim za skaliranje podataka).
   Za talas prijava (`prijave`) posle vraćanja ide `GeneratorPodataka -- --rehash-stress --work-factor N` i isti N u `Server/appsettings.Stres.json` (`Projektovanje-Softvera/LoadTester/README.md`, „Talas prijava i work factor“).
3. Pokreni Server.
4. `PrepareForMeasurement.sql` sa `QueryStore=ON` (redovno merenje) ili `QueryStore=OFF` (merenje troška Query Store-a u Fazi 5).
5. `SqlCounters.sql`: početno stanje.
6. Scenario. `SqlCounters.sql` svakih 5 s tokom scenarija.
7. `SqlCounters.sql`: završno stanje. Razlike (zahtevi/s, kompilacije/s) računa skripta za merenje iz dva reda i razlike kolone `Vreme`.
8. `QueryStoreExport.sql`
9. `IntegrityCheck.sql`: obavezno posle scenarija 6, a korisno i posle ostalih. Rezultat se čuva u folderu rezultata scenarija kao `integrity-check.txt` (`sqlcmd … -f o:65001 -o …`, `Projektovanje-Softvera/LoadTester/README.md`, „Konkurentne izmene“).

`QueryStoreExport.sql` ide pre `IntegrityCheck.sql` jer Query Store hvata sve upite u bazi, pa bi upiti provere ušli u izvoz. `SqlCounters.sql`, `QueryStoreExport.sql` i završni upit `PrepareForMeasurement.sql` rade iz konteksta `master`, pa ne ulaze u Query Store stres baze.

## Pokretanje iz PowerShell-a

```powershell
sqlcmd -S "THINKVEKS\STRES" -E -b -i CreateStressDatabase.sql
```

```powershell
sqlcmd -S "THINKVEKS\STRES" -E -b -i RestoreBackup.sql -v Velicina=50k
```

```powershell
sqlcmd -S "THINKVEKS\STRES" -E -b -i PrepareForMeasurement.sql -v QueryStore=ON
```

```powershell
Invoke-Sqlcmd -ServerInstance "THINKVEKS\STRES" -InputFile PrepareForMeasurement.sql -Variable "QueryStore=OFF"
```

```powershell
Invoke-Sqlcmd -ServerInstance "THINKVEKS\STRES" -InputFile SqlCounters.sql
```

```powershell
Invoke-Sqlcmd -ServerInstance "THINKVEKS\STRES" -InputFile QueryStoreExport.sql | Export-Csv QueryStore.csv -NoTypeInformation -Encoding UTF8
```

```powershell
Invoke-Sqlcmd -ServerInstance "THINKVEKS\STRES" -InputFile CreateBackup.sql -Variable "Velicina=50k" -QueryTimeout 600
```

- `-b` prekida izvršavanje na prvoj grešci i vraća izlazni kod 1, što skripta za merenje može da proveri.
- `Invoke-Sqlcmd` ima podrazumevani timeout upita 30 s; za backup i vraćanje 200k dodaj `-QueryTimeout`.
- `QueryStoreExport.sql` vraća dva skupa redova sa istim kolonama; kolona `Lista` (`cpu`, `izvrsavanja`) ih razlikuje, pa `Invoke-Sqlcmd` oba skupa izvozi u isti CSV.

## Pokretanje iz SSMS-a

Skripte se otvaraju i izvršavaju (F5) uz konekciju na `THINKVEKS\STRES`. Izuzetak su `CreateBackup.sql` i `RestoreBackup.sql`, koje čitaju veličinu iz promenljive `$(Velicina)`: uključi *Query → SQLCMD Mode* i na vrh skripte dodaj red `:setvar Velicina 50k`. Bez toga skripta javlja grešku sa uputstvom i ništa ne menja. `PrepareForMeasurement.sql` radi i bez SQLCMD Mode (tada je `QueryStore=ON`); za `OFF` uključi SQLCMD Mode i dodaj red `:setvar QueryStore OFF`.

## Napomene po skriptama

### CreateStressDatabase.sql

- Tabele, ključevi, `FOREIGN KEY` i `CHECK` ograničenja i opcije baze preuzeti su iz `db/CreateDatabase.sql` (UTF-16), bez podataka i bez `CREATE DATABASE` putanja razvojne baze. Fajlovi baze idu u podrazumevane foldere instance (`Seminarski-Softveri_Stres.mdf` i `_log.ldf`).
- Šema obuhvata i četiri `UNIQUE` ograničenja iz razvojne baze: `UQ_FizickoLice_JMBG` (`jmbg`), `UQ_KategorijaDogadjaja` (`naziv`), `UQ_Konsignator_email` (`email`), `UQ_PravnoLice_PIB` (`pib`), i `CK_Konsignator_email` kao `LIKE N'_%@_%._%'`; od tada ih ima i `db/CreateDatabase.sql`.
- Jedina namerna razlika u odnosu na `db/CreateDatabase.sql`: `CK_Konsignator_email` se dodaje `WITH NOCHECK`, kao u postojećoj razvojnoj bazi (`is_not_trusted = 1`), da optimizator stres baze radi sa istim ograničenjima kao razvojna baza.
- Kolacija baze je eksplicitno `SQL_Latin1_General_CP1_CI_AS`, kao u razvojnoj bazi, a nivo kompatibilnosti je 150 kao u razvojnoj bazi na LocalDB (SQL Server 2019), iako SQL Server 2025 podrazumeva 170. Tako optimizator na obe baze radi po istim pravilima.
- Nema indeksa osim onih iz primarnih ključeva i `UNIQUE` ograničenja, kao u razvojnoj bazi. Indeksi su kandidat za optimizaciju u Fazi 6.
- Četiri opcije baze (`DISABLE_BROKER`, `DATE_CORRELATION_OPTIMIZATION OFF`, `FILESTREAM (NON_TRANSACTED_ACCESS = OFF)`, `ACCELERATED_DATABASE_RECOVERY = OFF`) traže isključiv pristup bazi. Izvršavaju se samo kad stanje nije već takvo, pa ponovno pokretanje ne čeka na otvorene konekcije.
- Query Store: `OPERATION_MODE = READ_WRITE`, `QUERY_CAPTURE_MODE = ALL`, `INTERVAL_LENGTH_MINUTES = 1`, `MAX_STORAGE_SIZE_MB = 4096`, `SIZE_BASED_CLEANUP_MODE = AUTO`, `DATA_FLUSH_INTERVAL_SECONDS = 60`.
  - Procena za `MAX_STORAGE_SIZE_MB`: sistem šalje upite sa literalima, pa skoro svaki upit ima svoj tekst i plan. Probno merenje na ovoj instanci (3000 upita nad kartom sa pet spojenih tabela i različitim literalima) zauzelo je 21 MB, oko 7 KB po upitu. Dugotrajan rad (25 klijenata, pauza 1–3 s, 2 h) daje reda veličine 150–200 hiljada upita, oko 1–1,5 GB. 4096 MB ostavlja oko tri puta više prostora, i za veće planove listinga.
  - Stanje i zauzeće Query Store-a vraća `PrepareForMeasurement.sql` (kolone `QueryStoreStanje`, `QueryStoreMB`). Ako je posle dugotrajnog rada pokrenutog sa `QueryStore=ON` stanje `READ_ONLY`, prostor je bio premali.
- Posle izvršavanja vraća jedan red sa brojem tabela, ograničenja, dodatnih indeksa i podešavanjima Query Store-a.

Poređenje sa razvojnom bazom `Seminarski-Softveri` (LocalDB) posle izvršavanja: tabele, kolone (tip, dužina, NULL, IDENTITY, kolacija), primarni ključevi, `UNIQUE`, `FOREIGN KEY` (sa `ON UPDATE`/`ON DELETE`), `CHECK` (definicija i `is_not_trusted`), indeksi i opcije baze su isti. Jedina razlika su objekti za dijagrame koje pravi SSMS i koji postoje samo u razvojnoj bazi: tabela `sysdiagrams`, funkcija `fn_diagramobjects` i procedure `sp_alterdiagram`, `sp_creatediagram`, `sp_dropdiagram`, `sp_helpdiagramdefinition`, `sp_helpdiagrams`, `sp_renamediagram`, `sp_upgraddiagrams`. Sistem ih ne koristi, pa nisu preneti.

### PrepareForMeasurement.sql

- Briše samo planove ove baze; keš podataka (buffer pool) ostaje, pa merenje počinje sa „toplom“ bazom kao u stvarnom radu.
- SQLCMD promenljiva `QueryStore` (`ON` ili `OFF`, velika ili mala slova) određuje režim Query Store-a posle `QUERY_STORE CLEAR`:
  - `ON` (podrazumevano): `OPERATION_MODE = READ_WRITE`. Vraća i Query Store koji je prethodno prešao u `READ_ONLY` zbog popunjenosti.
  - `OFF`: `OPERATION_MODE = READ_ONLY`. Query Store ostaje uključen, ali tokom merenja ne beleži upite ni statistiku izvršavanja, pa se poređenjem istog scenarija sa `ON` i `OFF` u Fazi 5 meri trošak Query Store-a. `QueryStoreExport.sql` posle takvog merenja ne vraća redove.
  - Druga vrednost je greška, pre bilo kakve izmene.
- „Podrazumevano ON“ važi kad promenljiva nije zadata u SSMS-u bez SQLCMD Mode i u `sqlcmd` bez `-b`. `sqlcmd -b`, `Invoke-Sqlcmd` i SSMS u SQLCMD Mode prekidaju skriptu pre izvršavanja ako promenljiva nije definisana („'QueryStore' scripting variable not defined.“), pa se tamo uvek zadaje (`-v QueryStore=ON`, `-Variable "QueryStore=ON"`, `:setvar QueryStore ON`). Podrazumevana vrednost ne može da se upiše u skriptu sa `:setvar`, jer `:setvar` iz skripte ima prednost nad `-v` sa komandne linije.
- Vraća red sa stanjem Query Store-a (`READ_WRITE` ili `READ_ONLY`), brojem upita u Query Store-u i brojem planova ove baze u kešu (oba treba da budu 0).

### SqlCounters.sql

| Kolona | Značenje |
|---|---|
| `Vreme` | Trenutak očitavanja (`SYSDATETIME()`), za računanje razlika po sekundi. |
| `BatchRequests`, `SqlCompilations`, `SqlRecompilations` | Kumulativne vrednosti brojača `Batch Requests/sec`, `SQL Compilations/sec` i `SQL Re-Compilations/sec` iz `sys.dm_os_performance_counters`. Brojači su na nivou instance, pa tokom merenja instanca ne sme da radi ništa drugo. |
| `AdhocBroj`, `AdhocKB`, `PreparedBroj`, `PreparedKB`, `ProcBroj`, `ProcKB` | Broj i memorija planova iz `sys.dm_exec_cached_plans` za **celu instancu**, po `objtype`. |
| `SesijeUkupno` | Korisničke sesije čija je trenutna baza stres baza (uključuje konekcije koje ADO.NET drži u pool-u). Sesija same skripte se ne broji. |
| `SesijeAktivne` | Od toga sesije koje u tom trenutku izvršavaju zahtev. |

Brojevi planova su za celu instancu, bez filtera po bazi. Skripta se pokreće svakih 5 s tokom merenja, a filter po bazi traži poziv `sys.dm_exec_plan_attributes` za svaki plan u kešu. Pre parametrizacije (faza 6.1) u kešu ima na desetine hiljada ad hoc planova, a posle nje mnogo manje, pa bi taj poziv opterećivao server više pre nego posle optimizacije i iskrivio poređenje. Instanca `THINKVEKS\STRES` služi samo za stres bazu, pa su planovi drugih baza (`master`, `msdb` i upiti samih skripti) mali i stalni deo zbira. Filter po bazi zadržavaju skripte koje se pokreću jednom (`PrepareForMeasurement.sql`).

### QueryStoreExport.sql

- Upiti se grupišu po `query_hash`, odnosno po obrascu upita. Sistem do faze 6.1 šalje upite sa literalima, pa je svaka vrednost (`WHERE ka.idKarta = 17`, `= 18` …) poseban upit u Query Store-u sa jednim izvršavanjem. Bez grupisanja lista „po broju izvršavanja“ ne bi imala smisla. Posle parametrizacije svaki obrazac ima jednu varijantu, pa su rezultati pre i posle faze 6.1 uporedivi.
- Kolone: `Lista`, `Rang`, `QueryHash`, `Tekst` (prvih 300 znakova najčešće izvršavane varijante, prelomi redova zamenjeni razmakom), `BrojIzvrsavanja`, `BrojPrekinutih` (izvršavanja prekinuta greškom ili od strane klijenta, npr. žrtve deadlock-a), `ProsecnoTrajanjeMs`, `UkupnoTrajanjeMs`, `ProsecanCpuMs`, `UkupanCpuMs`, `ProsecnaLogickaCitanja`, `UkupnaLogickaCitanja` (stranice od 8 KB), `BrojPlanova`, `BrojVarijanti` (broj različitih tekstova istog obrasca).
- Interni upiti Query Store-a su isključeni.

### IntegrityCheck.sql

Invarijante su izvedene iz `Validate()` i `ExecuteConcreteOperation()` za `KreirajListingSO`, `PromeniListingSO`, `KreirajKartaSO`, `PromeniKartaSO`, iz `PravilaListing.Proveri` i `PravilaKarta.Proveri` i iz specifikacije (2.5, 3.3, 3.4):

| # | Provera | Izvor |
|---|---|---|
| 1 | Slobodna karta (`idListing IS NULL`) ima status `u_inventaru`. | `KreirajKartaSO`, oslobađanje karata u `PromeniListingSO` |
| 2 | Status karte na listingu odgovara statusu listinga: `nacrt`/`objavljen` → `plasirana`, `povucen` → `povucena`, `realizovan` → `prodata`. | `StatusKarteZa` u `KreirajListingSO` i `PromeniListingSO` |
| 3 | Listing ima bar jednu kartu. | „Listing mora imati bar jednu kartu.“ |
| 4 | `minKolicina` je u [1, broj karata] i odgovara načinu prodaje (`split`) i broju karata. | `PravilaListing.ProveriMinKolicinu` |
| 5 | Sve karte listinga pripadaju konsignatoru listinga. | „Sve karte listinga moraju pripadati istom konsignatoru.“ |
| 6 | Sve karte listinga su za isti događaj. | „Sve karte listinga moraju biti za isti događaj.“ |
| 7 | Dan isteka listinga nije posle dana događaja. | „Datum isteka listinga ne može biti posle datuma održavanja događaja.“ |
| 8 | Dan isteka listinga je posle dana objave. | „Datum isteka listinga mora biti posle datuma objave.“ |
| 9 | Sedište (sektor, red, sedište) je jedinstveno na događaju, osim kad je neko polje `-`. | „Karta za to sedište na izabranom događaju već postoji.“ |
| 10 | `cenaPoKarti` listinga je u [1,00, 99.999.999,99]. | `ProveraPolja.Iznos` i pravilo za novu cenu (specifikacija 2.5, 3.4) |
| 11 | `nominalnaCena` karte je u [1,00, 99.999.999,99]. | isto |

- Donja granica 1,00 u proverama 10 i 11 je pravilo stres podataka (specifikacija 2.5 i 3.4), a ne pravilo validacije: `Validate()` dozvoljava nominalnu cenu 0, a cenu listinga veću od 0.
- „Karta ne pripada istovremeno dvama aktivnim listinzima“ je u šemi obezbeđeno strukturom: karta ima samo jednu kolonu `idListing`. Konkurentne izmene zato ne ostavljaju kartu na dva listinga, nego „ukradu“ kartu jednom listingu: dva `KreirajListing` ili `PromeniListing` sa istom kartom oba prođu validaciju (čitanje unutar transakcije ne drži deljeno zaključavanje do kraja), pa kartu zadrži poslednji koji upiše. Posledice se vide kroz provere 3 (listing ostao bez karata) i 4 (`minKolicina` više ne odgovara broju karata), a `PromeniKarta` koja upiše učitani status posle promene listinga kroz proveru 2. Kad listing posle „krađe“ i dalje ima ispravan broj karata za svoj `split` (npr. `bilo_koja_kolicina`), stanje baze je ispravno i bez traga. Potpuna provera zahteva poređenje sa dnevnikom LoadTester-a: za svaku kartu poslednji uspešan odgovor koji ju je stavio na listing mora odgovarati `idListing` u bazi.
- Provere su proverene nad praznom bazom (sve 0) i nad namerno pokvarenim podacima u transakciji sa `ROLLBACK` (svaka provera našla tačno svoj prekršaj).
- Na kraju se ispisuje „Sve provere ispravnosti su prošle.“ ili ukupan broj prekršaja.

### CreateBackup.sql i RestoreBackup.sql

- Parametar `Velicina` je `1k`, `10k`, `50k` ili `200k`; druga vrednost je greška. Fajl je `Stres_<velicina>.bak` u `SERVERPROPERTY('InstanceDefaultBackupPath')` (na računaru A `C:\Program Files\Microsoft SQL Server\MSSQL17.STRES\MSSQL\Backup`).
- Pre backup-a `CreateBackup.sql` u stres bazi pravi statistike za kolone tabela `dbo` koje ih nemaju i pokreće `UPDATE STATISTICS … WITH FULLSCAN` za sve tabele `dbo`, i ispisuje broj novih i ukupan broj statistika. Tako svako merenje posle `RestoreBackup.sql` počinje sa istim, potpunim statistikama, umesto da ih SQL Server automatski pravi i ažurira (sa uzorkom) tokom prvih sekundi testa. Tokom testa automatsko ažuriranje statistika ostaje uključeno (`AUTO_UPDATE_STATISTICS ON`, kao u razvojnoj bazi), pa se statistike i dalje ažuriraju kad se tabela dovoljno izmeni.
- Nove statistike prave se po pravilu `sp_createstats`: jednokolonska statistika `WITH FULLSCAN`, nazvana po koloni, za svaku kolonu koja nije prva kolona nijedne postojeće statistike (izostavljaju se izračunate kolone i tipovi bez statistika, npr. `xml`). Sam `sp_createstats` se ne koristi jer na SQL Server 2025 prolazi i kroz interne sistemske tabele baze (npr. `sys.syscommittab` i interne tabele Query Store-a `sys.plan_persist_*`) i na praznoj stres bazi pravi oko 470 statistika na njima.
- `CreateBackup.sql` prepisuje postojeći fajl (`INIT`, `FORMAT`), koristi `COMPRESSION` i `CHECKSUM` i posle backup-a radi `RESTORE VERIFYONLY`. Ispisuje broj karata u bazi i upozorenje ako se od veličine razlikuje za više od 10%.
- **Posle optimizacija sa novim indeksima u Fazi 6 svi backup-ovi (1k, 10k, 50k i 200k) moraju ponovo da se naprave**: vrati backup, dodaj indekse, pa pokreni `CreateBackup.sql` za istu veličinu. Stari backup nema nove indekse ni njihove statistike, pa bi merenje posle optimizacije radilo nad starom šemom.
- `RestoreBackup.sql` proverava da fajl postoji pre nego što prekine konekcije, zatim `SINGLE_USER WITH ROLLBACK IMMEDIATE`, `RESTORE … WITH REPLACE` (fajlovi u podrazumevane foldere instance) i `MULTI_USER`. Ako vraćanje ne uspe, baza se vraća u `MULTI_USER` i greška se prosleđuje. Na kraju vraća red sa pristupom, stanjem, brojem redova u glavnim tabelama i stanjem Query Store-a.
- Vraćena baza nosi i Query Store iz trenutka backup-a, zato posle vraćanja ide `PrepareForMeasurement.sql`.
- Između `SINGLE_USER` i `RESTORE` druga konekcija može da zauzme jedino mesto u bazi; zato se Server zaustavlja pre vraćanja.
