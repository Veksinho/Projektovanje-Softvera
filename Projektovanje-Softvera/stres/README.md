# Protokol merenja (Faza 4)

PowerShell skripte za pripremu baza, merenje na računaru A, objavu LoadTester-a i proveru mreže na računaru B. Izvor istine je `docs/SPECIFIKACIJA-STRES-TESTA.md`; SQL skripte su opisane u `../db/stres/README.md`, generator u `GeneratorPodataka/README.md`, a LoadTester u `LoadTester/README.md`.

Skripte rade u Windows PowerShell 5.1, bez dodatnih modula. SQL ide preko `System.Data.SqlClient` iz .NET Framework-a (bez `sqlcmd` i `Invoke-Sqlcmd`). Jedini dodatni alat je `dotnet-counters` (global tool) na računaru A. Sačuvane su kao UTF-8 sa BOM-om, da PowerShell 5.1 ispravno čita č, ć, ž, š, đ.

## Kratak redosled

Jedan dan merenja; komande na A se pokreću iz foldera `Projektovanje-Softvera`, a na B iz foldera LoadTester-a.

1. **A: servis SQL Servera.** Skripte same pokušavaju da ga pokrenu; bez administratorskih prava pokreni ga ručno (PowerShell kao administrator):

   ```powershell
   Start-Service 'MSSQL$STRES'
   ```

2. **A: objava LoadTester-a**, samo ako su se LoadTester ili manifesti menjali od poslednje objave (iz čistog commit-a), pa prenesi zip na B:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\stres\Publish-LoadTester.ps1
   ```

3. **A: probni scenario.** Skripta pokrene server i čeka Enter:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\stres\Start-Measurement.ps1 -Scenario provera -Repetition 1 -Label provera
   ```

4. **B: provera mreže**, dok A čeka Enter (server tada radi, pa prolazi i TCP provera):

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\stres\Test-Network.ps1 -ServerAddress <adresa racunara A>
   ```

5. **B: probni scenario.** Pokreni komandu koju je ispisala skripta na A, a kad se LoadTester završi, na A pritisni Enter i pregledaj upozorenja:

   ```powershell
   .\LoadTester.exe --scenario provera --repetition 1 --label provera --address <adresa racunara A>
   ```

6. **A i B: merenja po scenarijima**, svako sa tri ponavljanja (`-Repetition 1`, `2`, `3`; dugotrajan rad jednom). Za svako ponavljanje: skripta na A, ispisana komanda na B, pa Enter na A:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\stres\Start-Measurement.ps1 -Scenario osnovno -Repetition 1 -Label polazno
   ```

7. **Rezultati sa B.** Foldere iz `stres\results` u folderu LoadTester-a na B prenesi na A u `results\B`:

   ```powershell
   Copy-Item -Recurse <folder LoadTester-a sa B>\stres\results\* .\results\B\
   ```

## Skripte

| Skripta | Računar | Čemu služi |
|---|---|---|
| `New-StressDatabases.ps1` | A | Za svaku veličinu (1k, 10k, 50k, 200k): `CreateStressDatabase.sql`, `GeneratorPodataka`, `IntegrityCheck.sql` (mora biti 0 prekršaja), `CreateBackup.sql`. |
| `Start-Measurement.ps1` | A | Jedno merenje: provere, vraćanje backup-a, Server, prikupljanje, komanda za B, zaustavljanje i folder rezultata. |
| `Publish-LoadTester.ps1` | A | Objava LoadTester-a (self-contained, win-x64) sa konfiguracijom i manifestima, i zip za prenos na B. |
| `Test-Network.ps1` | B | Ping do A (100 puta) i probna TCP konekcija na port servera. |
| `StressTools.ps1` | – | Zajedničke funkcije (SQL, git, build); ne pokreće se samostalno. |

### Izbor naziva

Novi kod Faze 4 ima engleska imena, uključujući fajlove, parametre i izlazne fajlove (CLAUDE.md), kao i LoadTester. Nazivi iz zahteva su prevedeni ovako:

| Zahtev | Naziv |
|---|---|
| `Napravi-Baze.ps1`, `Pokreni-Merenje.ps1`, `Objavi-LoadTester.ps1`, `Proveri-Mrezu.ps1` | `New-StressDatabases.ps1`, `Start-Measurement.ps1`, `Publish-LoadTester.ps1`, `Test-Network.ps1` |
| `-Scenario`, `-Ponavljanje`, `-Oznaka`, `-Velicina` | `-Scenario`, `-Repetition`, `-Label`, `-Size` (isto kao `--scenario`, `--repetition`, `--label`, `--size` LoadTester-a) |
| `rezultati/A/`, `publish/` | `results/A/`, `publish/` |
| `sql-brojaci.csv`, `metapodaci.json` | `sql-counters.csv`, `metadata.json` |

Nazivi scenarija ostaju kao u specifikaciji (`provera`, `osnovno`, …), a kolone koje vraćaju postojeće SQL skripte (npr. `query-store.csv`) ostaju kakve jesu.

## Pokretanje skripti

Skripte nisu potpisane, pa se pokreću sa `-ExecutionPolicy Bypass`, iz bilo kog foldera:

```powershell
powershell -ExecutionPolicy Bypass -File .\stres\Start-Measurement.ps1 -Scenario provera -Repetition 1 -Label polazno
```

Na računaru B zip stiže sa drugog računara, pa ga pre raspakivanja treba odblokirati (`Unblock-File`), inače Windows označi sve raspakovane fajlove kao preuzete.

## Priprema

### Računar A, jednom

1. SQL Server instanca `THINKVEKS\STRES` i baza po `../db/stres/README.md` (instanca služi samo za stres bazu, jer su SQL brojači na nivou instance).
2. .NET 8 SDK, git i `dotnet-counters`:

   ```powershell
   dotnet tool install --global dotnet-counters
   ```

   Posle instalacije otvori novi prozor PowerShell-a, da `PATH` sadrži `%USERPROFILE%\.dotnet\tools`. `Start-Measurement.ps1` ga traži i u tom folderu, a ako ga nema, prekida rad sa porukom kako da se instalira.
3. Ulazno pravilo zaštitnog zida za TCP port servera (9999, `Server:Port` u `Server/appsettings.Stres.json`) za privatnu mrežu. Pravilo pravi korisnik, kao administrator; skripte ne menjaju podešavanja sistema.
4. Baze i backup-ovi za sve veličine:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\stres\New-StressDatabases.ps1
   ```

   `-Sizes 1k,50k` pravi samo zadate veličine, a `-SqlInstance` mora da odgovara instanci iz `GeneratorPodataka/appsettings.json`. Generator sam piše manifeste u `stres/manifest/`, koji je u git-u. Isti seed daje iste manifeste, pa skripta na kraju javlja ako se manifest razlikuje od onog u git-u. Ako provera ispravnosti nađe prekršaj, backup te veličine se ne pravi i skripta prekida rad.

### Objava LoadTester-a (računar A)

Radi se iz čistog commit-a, posle svake izmene LoadTester-a ili manifesta:

```powershell
powershell -ExecutionPolicy Bypass -File .\stres\Publish-LoadTester.ps1
```

- Ako `git describe --dirty` daje sufiks `-dirty` (izmenjen fajl koji je u git-u), skripta prekida rad. Tako hash ugrađen u LoadTester (`metadata.json` na B) tačno odgovara commit-u.
- Rezultat je `publish/LoadTester-<kratki hash>/` i `publish/LoadTester-<kratki hash>.zip`. Prethodna objava istog commit-a se briše i pravi ponovo.
- Sadržaj: `LoadTester.exe` sa runtime-om (`dotnet publish -c Release -r win-x64 --self-contained`), `loadtester.json`, `stres/manifest/manifest-*.json`, `stres/Test-Network.ps1` i ovaj README.
- Na B nema solution-a, pa LoadTester relativne putanje iz `loadtester.json` (`ManifestPath`, `ResultsFolder`) tumači u odnosu na folder exe-a: manifesti su u `stres/manifest/`, a rezultati idu u `stres/results/` objavljenog foldera. Kad se objavljeni exe pokrene na A (unutar solution-a), putanje se tumače u odnosu na folder solution-a.

### Računar B, pre dana merenja

1. Prenesi zip, odblokiraj ga i raspakuj:

   ```powershell
   Unblock-File .\LoadTester-<hash>.zip
   ```

   ```powershell
   Expand-Archive .\LoadTester-<hash>.zip -DestinationPath C:\Stres
   ```

2. Iz foldera LoadTester-a proveri mrežu (pokreće se na B):

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\stres\Test-Network.ps1 -ServerAddress <adresa racunara A>
   ```

   - 100 pingova (pauza 200 ms, `-Count`, `-IntervalMs`), pa prosečna, najveća i najmanja latencija i gubitak u `stres/results/network-check-<yyyyMMdd-HHmmss>.txt` (`-OutputFile`).
   - Probna TCP konekcija na port iz `loadtester.json` pored exe-a (`-Port` ga pregazi). Server na A mora da radi; za to je najlakše pokrenuti `Start-Measurement.ps1 -Scenario provera` i proveru mreže uraditi dok skripta čeka Enter.
   - Izlazni kôd je 1 ako je izgubljen bar jedan ping ili TCP konekcija nije uspela.
   - Ping na Windows-u meri u celim milisekundama; na lokalnoj mreži je 0–1 ms.
3. Na početku svakog dana merenja: scenario `provera` (odeljak „Merenje“).

## Merenje

Jedno merenje je jedan scenario i jedno ponavljanje. Svaki test se ponavlja 3 puta (prijavljuje se medijana), dugotrajan rad jednom.

### Računar A

```powershell
powershell -ExecutionPolicy Bypass -File .\stres\Start-Measurement.ps1 -Scenario osnovno -Repetition 1 -Label polazno
```

| Parametar | Obavezan | Značenje |
|---|---|---|
| `-Scenario` | da | `provera`, `osnovno`, `postepeno`, `talas`, `prijave`, `skaliranje`, `konkurentno`, `dugotrajno` |
| `-Repetition` | da | redni broj ponavljanja (1–1000) |
| `-Label` | da | oznaka merenja, kao `--label` LoadTester-a: slova engleske abecede, cifre, `.`, `-`, `_`, najviše 50 znakova |
| `-Size` | ne | veličina baze, podrazumevano `50k`; za `skaliranje` bira i `--size` LoadTester-a |
| `-QueryStore` | ne | `ON` (podrazumevano) ili `OFF`, za `PrepareForMeasurement.sql` (merenje troška Query Store-a u Fazi 5) |
| `-Quick` | ne | dodaje `--quick` u komandu za B (skraćena verzija za proveru na jednom računaru) |
| `-DurationMin` | ne | samo za `dugotrajno`: dodaje `--duration-min` u komandu za B |
| `-NoInstrumentation` | ne | server radi sa isključenom instrumentacijom; samo za merenje troška instrumentacije (odeljak „Merenje bez instrumentacije“) |
| `-ServerAddress` | ne | adresa A u komandi za B; podrazumevano IPv4 adresa mrežnog adaptera sa podrazumevanim gateway-om |
| `-SqlInstance` | ne | podrazumevano `THINKVEKS\STRES` |

Koraci skripte:

1. **Provere.** Prekida rad ako nema `dotnet-counters`, ako Server već radi (vraćanje backup-a traži bazu bez konekcija) ili je port servera zauzet. Upozorava, ali nastavlja, ako je otvoren Visual Studio ili radi build proces (`devenv`, `MSBuild`, `VBCSCompiler`, `dotnet build/test/publish/watch` i MSBuild čvorovi), ako aktivan plan napajanja nije High performance i ako je za scenario zadata veličina različita od 50k (osim `skaliranje`). Upozorenja idu i u `metadata.json`.
2. **Build.** `dotnet build -c Release` Servera (za `prijave` i GeneratorPodataka), sa `-nodeReuse:false` i bez deljenog kompajlera, da posle build-a ne ostanu MSBuild i VBCSCompiler procesi. Čita `appsettings.Stres.json` iz bin foldera: port, work factor i folder instrumentacije (mora biti uključena).
3. **Baza.** `RestoreBackup.sql` sa `-Size`, pa `PrepareForMeasurement.sql` sa `-QueryStore`. Za `prijave` između njih ide `GeneratorPodataka --rehash-stress --work-factor N`, gde je N `PasswordHashing:WorkFactor` iz `appsettings.Stres.json` servera (`LoadTester/README.md`, „Talas prijava i work factor“). Work factor se menja u `Server/appsettings.Stres.json`; build ga kopira u bin.
4. **Server.** Neposredno pre pokretanja ispisuje slobodnu fizičku memoriju i upozorava ako je manja od 8192 MB (odeljak „Memorija i keš planova“). Zatim pokreće `Server.exe --stres --start` iz `Server/bin/Release/net8.0-windows`, van debugger-a. Skripta čeka da server sluša na portu (najviše 30 s).
5. **Prikupljanje.**
   - `dotnet-counters collect` za proces servera: `System.Runtime`, CSV, interval 1 s, u skrivenom prozoru, u `dotnet-counters.csv`.
   - Petlja u pozadini (zaseban runspace, jedna konekcija prema `master`) svakih 5 s pokreće `SqlCounters.sql` i čita opterećenje procesa `sqlservr` (PID iz `SERVERPROPERTY('ProcessID')`) i servera i slobodnu fizičku memoriju, i upisuje red u `sql-counters.csv`. Prvi red je početno stanje, a poslednji se upisuje posle zatvaranja servera.
6. **Komanda za B.** Skripta ispisuje tačnu komandu za B (scenario, ponavljanje, oznaka, po potrebi `--size`, `--manifest`, `--wf-label`, `--quick`, `--duration-min` i `--address`) i komandu za probu na A, pa čeka Enter.
7. **Kraj.** Posle Enter-a:
   - Server se zatvara preko glavnog prozora (`CloseMainWindow`). Samo tako se izvrši `ProcessExit` i instrumentacija upiše poslednje redove. Ako se server ne zatvori za 30 s, zaustavlja se sa `Stop-Process`, uz upozorenje u metapodacima (`server.stopMethod`).
   - `dotnet-counters` se sam zatvara kad se proces servera završi; ako se ne zatvori za 15 s, zaustavlja se, uz upozorenje.
   - Petlja SQL brojača upisuje poslednji red i staje, pa skripta u `sql-counters.csv` proverava slobodnu memoriju i keš planova (odeljak „Memorija i keš planova“).
   - `QueryStoreExport.sql`, a za `konkurentno` i `IntegrityCheck.sql` (pre bilo kakvog vraćanja backup-a).
   - Novi fajlovi instrumentacije (`measurements-*.csv`, `server-state-*.csv` iz foldera `measurements` pored `Server.exe`) premeštaju se u folder rezultata, uz `metadata.json`.

Ako skripta stane zbog greške ili Ctrl+C, zatvara server i prikupljanje, a delimični fajlovi ostaju u `results/A/_in-progress_<vreme>_<scenario>_…`.

### Memorija i keš planova

Kad na računaru A ponestane slobodne memorije, SQL Server briše planove iz keša i ponovo ih kompajlira, pa merenje nije uporedivo sa ostalima. Zato skripta dodaje ova upozorenja (na kraju ispisa i u `warnings`); merenje se ni zbog jednog ne prekida:

| Kad | Uslov | Šta uraditi |
|---|---|---|
| pre pokretanja servera | slobodno manje od 8192 MB (`machine.freeMemoryAtStartMB`) | zatvoriti programe ili restartovati računar, pa pokrenuti merenje ponovo |
| posle merenja | najmanja vrednost kolone `freeMemoryMB` manja od 2048 MB (`machine.minFreeMemoryMB`) | ponoviti merenje |
| posle merenja | `adhocPlanCount` između dva uzastopna reda padne za više od 20% | „SQL Server je tokom merenja brisao keš planova; proveri slobodnu memoriju i ponovi merenje.“ |

Pad se računa u odnosu na prethodni red, bez obzira na broj planova. Zato i mali keš može da izazove upozorenje (npr. pad sa 4 na 1 plan u scenariju `provera`).

### Merenje bez instrumentacije

`-NoInstrumentation` služi samo za merenje troška instrumentacije: isti scenario se meri sa instrumentacijom i bez nje, pa se porede rezultati LoadTester-a sa B. Za ostala merenja se ne koristi, jer bez instrumentacije nema `measurements-*.csv` ni `server-state-*.csv`.

- Posle build-a skripta proveri da je instrumentacija uključena u `appsettings.Stres.json` u bin folderu servera, sačuva taj fajl i u njemu postavi `Instrumentation:Enabled` na `false`. Izvorni `Server/appsettings.Stres.json` se ne menja.
- Posle zatvaranja servera vraća sačuvani fajl, bajt po bajt i sa istim vremenom izmene. Isto radi i kad merenje stane zbog greške ili Ctrl+C.
- Ne upozorava što nema fajlova instrumentacije; upozorava ako ih server ipak napravi.
- `metadata.json` ima `instrumentation: false`, a naziv foldera na A se završava sa `_noinstr` (naziv foldera na B ostaje bez tog sufiksa).

Ako se prozor PowerShell-a zatvori usred merenja, fajl ostaje izmenjen, a sledeće merenje prekida rad porukom da instrumentacija nije uključena. Tada obriši `Server/bin/Release/net8.0-windows/appsettings.Stres.json` i pokreni skriptu ponovo (build ga kopira iz `Server/`).

### Računar B

Iz foldera LoadTester-a pokreni komandu koju je ispisala skripta na A, na primer:

```powershell
.\LoadTester.exe --scenario osnovno --repetition 1 --label polazno --address 192.168.1.10
```

Kad se LoadTester završi, na A pritisni Enter. Ako se pre Enter-a nalepi naziv foldera rezultata sa B (ili cela putanja), folder na A dobija isti naziv (odeljak „Nazivi foldera“).

Za probu na jednom računaru LoadTester se pokreće lokalno, iz foldera `Projektovanje-Softvera`, komandom koju skripta ispisuje kao „Proba na ovom računaru“:

```powershell
dotnet run -c Release --project LoadTester -- --scenario provera --repetition 1 --label proba
```

### Posle merenja

1. Folder rezultata sa B (`stres/results/<naziv>` u folderu LoadTester-a) kopiraj na A u `results/B/`.
2. Proveri upozorenja na kraju ispisa skripte na A i `warnings` u oba `metadata.json`.
3. Za `prijave`: posle serije vrati `PasswordHashing:WorkFactor` u `Server/appsettings.Stres.json` na 11.

## Rezultati na računaru A

`results/A/<yyyyMMdd-HHmmss>_<scenario>[_<veličina ili wfN>]_<oznaka>_r<n>[_noinstr]/` (folder `results/` nije u git-u):

| Fajl | Sadržaj |
|---|---|
| `measurements-*.csv`, `server-state-*.csv` | instrumentacija servera (`docs/STRES-TEST-INFRASTRUKTURA.md`) |
| `dotnet-counters.csv` | `System.Runtime` brojači procesa servera, jednom u sekundi (format `dotnet-counters`) |
| `sql-counters.csv` | SQL brojači i opterećenje procesa, svakih 5 s (tabela ispod) |
| `query-store.csv` | izlaz `QueryStoreExport.sql` (kolone kao u `../db/stres/README.md`; oba skupa redova, razlikuje ih kolona `Lista`) |
| `integrity-check.txt` | samo `konkurentno`: tabela provera (`|` između kolona) i završna poruka `IntegrityCheck.sql` |
| `console-log.txt` | ceo ispis skripte (`Start-Transcript`), uključujući rezultat vraćanja backup-a i `PrepareForMeasurement.sql` |
| `dotnet-counters-output.txt`, `dotnet-counters-error.txt` | ispis `dotnet-counters`, samo ako nije prazan |
| `metadata.json` | opis merenja (ispod) |

CSV fajlovi koje pravi skripta su UTF-8 bez BOM-a, sa zarezom i decimalnom tačkom, kao instrumentacija servera i LoadTester.

`sql-counters.csv`:

| Kolona | Značenje |
|---|---|
| `timestampUtc` | kolona `Vreme` iz `SqlCounters.sql` (sat SQL Servera, isti računar), u UTC |
| `batchRequests`, `sqlCompilations`, `sqlRecompilations` | kumulativne vrednosti brojača instance |
| `batchRequestsPerSec`, `sqlCompilationsPerSec`, `sqlRecompilationsPerSec` | razlika prema prethodnom redu podeljena razlikom kolone `Vreme`; prazno u prvom redu |
| `adhocPlanCount`, `adhocPlanKB`, `preparedPlanCount`, `preparedPlanKB`, `procPlanCount`, `procPlanKB` | planovi u kešu cele instance po vrsti |
| `sessionsTotal`, `sessionsActive` | sesije prema stres bazi (uključujući pool servera) |
| `sqlServerCpuPercent`, `serverCpuPercent` | opterećenje procesa `sqlservr` i servera od prethodnog reda, u procentima svih jezgara (kao `cpu-b.csv`); prazno u prvom redu i kad proces ne postoji |
| `sqlServerWorkingSetB`, `serverWorkingSetB` | radna memorija procesa u trenutku očitavanja |
| `freeMemoryMB` | slobodna fizička memorija računara A u trenutku očitavanja, u MB (`Win32_OperatingSystem.FreePhysicalMemory`); merenja pre uvođenja ove kolone je nemaju |

Opterećenje procesa se čita iz `Win32_PerfRawData_PerfProc_Process` (CIM), jer korisnik bez administratorskih prava ne može da čita `TotalProcessorTime` servisa SQL Servera.

`metadata.json`:

| Ključ | Sadržaj |
|---|---|
| `gitHash` | `git describe --always --dirty --abbrev=40` u trenutku merenja (Server se gradi iz radnog foldera, pa `-dirty` znači da merenje ne odgovara commit-u) |
| `folderName`, `folderNameSource` | naziv foldera i odakle je vreme u nazivu: `B` (nalepljen naziv), `local-LoadTester` ili `A` |
| `scenario`, `repetition`, `label`, `size`, `qualifier`, `wfLabel`, `quick`, `durationMin`, `queryStore`, `instrumentation` | parametri merenja (`instrumentation` je `false` uz `-NoInstrumentation`) |
| `loadTesterCommand` | ispisane komande za B i za probu na A |
| `timesUtc` | početak skripte, pokretanje servera, ispis komande, Enter, zatvaranje servera, kraj |
| `server` | putanja, PID, način zaustavljanja (`CloseMainWindow`, `Stop-Process` ili `exited-before-stop`), izlazni kôd, konfiguracija iz `appsettings.Stres.json` **bez konekcionog stringa**, fajlovi instrumentacije |
| `database` | instanca, baza, backup, rezultat `RestoreBackup.sql` i `PrepareForMeasurement.sql`, broj prekršaja (samo `konkurentno`) |
| `sqlServer` | `@@VERSION`, verzija i izdanje, PID, max server memory, MAXDOP, cost threshold for parallelism, broj procesora i memorija koje vidi SQL Server |
| `machine` | naziv, operativni sistem, procesor, broj logičkih i fizičkih jezgara, RAM, plan napajanja, slobodna fizička memorija neposredno pre pokretanja servera (`freeMemoryAtStartMB`) i najmanja tokom merenja, iz `sql-counters.csv` (`minFreeMemoryMB`), obe u MB |
| `dotnetCounters`, `sqlCounters` | verzija i argumenti `dotnet-counters`, broj redova i greške petlje SQL brojača |
| `files`, `warnings` | spisak fajlova i upozorenja |

## Nazivi foldera

Folder na A i folder na B imaju isti oblik naziva kao LoadTester: `<yyyyMMdd-HHmmss>_<scenario>[_<kvalifikator>]_<oznaka>_r<n>`, gde je kvalifikator veličina za `skaliranje` (`_skaliranje_10k_`) i work factor za `prijave` (`_prijave_wf12_`). Deo posle vremena je uvek isti. Vreme u nazivu bira se ovako:

1. Ako se pre Enter-a nalepi naziv ili putanja foldera sa B, a deo posle vremena odgovara merenju, folder na A dobija tačno taj naziv.
2. Inače, ako je LoadTester pokrenut na istom računaru i u `stres/results/` je napravio tačno jedan folder sa istim delom posle vremena između ispisa komande i Enter-a, preuzima se njegov naziv.
3. Inače se koristi vreme ispisa komande za B; folderi se tada spajaju po delu naziva posle vremena (vreme na B je nekoliko sekundi kasnije).

## Napomene

- Instanca SQL Servera tokom merenja ne sme da radi ništa drugo: brojači i planovi u kešu su na nivou instance.
- Petlja SQL brojača i `dotnet-counters` rade na računaru A, pa i sami troše malo procesora; to je isto u svim merenjima, pa poređenje ostaje validno.
- Pre svakog merenja ide vraćanje backup-a, pa isti seed LoadTester-a bira iste podatke (`LoadTester/README.md`).
