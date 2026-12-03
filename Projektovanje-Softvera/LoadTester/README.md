# LoadTester

Konzolni alat koji simulira brokere preko postojećeg TCP/JSON protokola (NBomber 6.7.1, zatvoren model). Pokreće se na računaru B. Izvor istine je `docs/SPECIFIKACIJA-STRES-TESTA.md`; format manifesta je u `GeneratorPodataka/README.md`. Referencira samo Common.

Urađeni su probni scenario `provera` i svih 7 scenarija merenja (2.3): `osnovno`, `postepeno`, `talas`, `prijave`, `skaliranje`, `konkurentno` i `dugotrajno`.

## Pokretanje

Server radi sa `--stres --start`, a baza je upravo vraćena ili generisana za veličinu iz manifesta. Iz foldera `Projektovanje-Softvera`:

```powershell
dotnet run -c Release --project LoadTester -- --scenario provera --manifest stres/manifest/manifest-1k.json
```

| Argument | Obavezan | Značenje |
|---|---|---|
| `--scenario` | da | `provera`, `osnovno`, `postepeno`, `talas`, `prijave`, `skaliranje`, `konkurentno` ili `dugotrajno` |
| `--repetition` | ne | redni broj ponavljanja, podrazumevano `1` |
| `--label` | ne | oznaka merenja (npr. `polazno`, `6.1-parametrizacija`), podrazumevano `unlabeled`; slova engleske abecede, cifre, `.`, `-`, `_` |
| `--address` | ne | adresa servera, pregazi `ServerAddress` |
| `--manifest` | ne | putanja manifesta (u odnosu na tekući folder), pregazi `ManifestPath` |
| `--quick` | ne | sva trajanja podeljena sa 10, uključujući zagrevanje; `provera` ga ignoriše (odeljak „Akcije i podaci“) |
| `--duration-min` | ne | samo za `dugotrajno`: trajanje u minutima bez zagrevanja, podrazumevano `120`; uz `--quick` se i ono deli sa 10 |
| `--wf-label` | za `prijave` | work factor podešen na serveru (4–31); LoadTester ga ne zna, samo ga upisuje u metapodatke (`arguments.wfLabel`) i u naziv foldera. Za ostale scenarije je greška. |
| `--size` | za `skaliranje` | `1k`, `10k`, `50k` ili `200k`; bira `manifest-<size>.json` u folderu iz `ManifestPath`. Ako se `size` iz manifesta (i uz `--manifest`) ne poklapa sa argumentom, test se ne pokreće. Za ostale scenarije je greška. |

Izlazni kôd: `0` u redu; `1` pogrešan argument, konfiguracija ili manifest (uključujući manifest druge veličine od `--size`), ili greška pokretanja; `2` samo za `provera`: bilo je neuspeha ili neka akcija nije izvršena. U ostalim scenarijima neuspesi su rezultat merenja i ne menjaju izlazni kôd.

**Manifest i baza moraju da odgovaraju jedno drugom.** Manifest opisuje stanje odmah posle generisanja, a isti seed daje isti redosled akcija. Ponovljeno pokretanje bez vraćanja baze zato bira iste karte i dobija `business_error` („Karta se već nalazi na drugom listingu.“). Pre svakog pokretanja ide `RestoreBackup.sql` (`../db/stres/README.md`).

## Konfiguracija: `loadtester.json`

| Ključ | Vrednost | Značenje |
|---|---|---|
| `ServerAddress`, `Port` | `127.0.0.1`, `9999` | adresa servera (IPv4) |
| `ManifestPath` | `stres/manifest/manifest-50k.json` | manifest |
| `ResultsFolder` | `stres/results` | gde se prave folderi rezultata (nije u git-u) |
| `PauseMinMs`, `PauseMaxMs` | `1000`, `3000` | pauza između akcija; scenario može da je pregazi |
| `Seed` | `2026` | seed izbora akcija, podataka i pauza |
| `ConnectTimeoutMs` | `5000` | timeout jednog pokušaja povezivanja |
| `RequestTimeoutMs` | `30000` | timeout zahteva |

Relativne putanje su u odnosu na folder solution-a, a ako ga nema (samo kopiran exe), u odnosu na folder exe-a. Nepoznat ili izostavljen ključ je greška.

## Rezultati

Folder `<yyyyMMdd-HHmmss>_<scenario>_<label>_r<repetition>`; za `skaliranje` posle naziva scenarija ide i veličina (`..._skaliranje_10k_<label>_r1`), a za `prijave` oznaka work factor-a (`..._prijave_wf12_<label>_r1`):

| Fajl | Sadržaj |
|---|---|
| `nbomber.html`, `nbomber.csv`, `nbomber.md` | NBomber izveštaji, statistika po operaciji |
| `nbomber-log-*.txt` | dnevnik NBomber-a |
| `requests.csv` | jedan red po zahtevu i po pokušaju povezivanja |
| `cpu-b.csv` | jednom u sekundi: `timestampUtc`, `totalCpuPercent`, `processCpuPercent`, `threadCount` |
| `contested-summary.csv` | samo `konkurentno`: `operation`, `statusCode`, `errorMessage` (ceo tekst), `count` za `KreirajListing` i `PromeniListing`, i red `PromeniListing,lost_update` sa brojem izgubljenih izmena (odeljak „Konkurentne izmene“) |
| `integrity-check.txt` | samo `konkurentno`, dodaje se ručno na računaru A (odeljak „Konkurentne izmene“) |
| `metadata.json` | verzija i git hash (ugrađen pri build-u, sa `-dirty` ako je bilo izmena), konfiguracija, argumenti, manifest, scenario sa fazama, računar, broj jezgara, početak i kraj, broj zahteva po operaciji i ishodu, upozorenja |

CSV fajlovi su UTF-8 bez BOM-a, sa zarezom, decimalnom tačkom i UTC vremenom, kao instrumentacija servera. Oba procenta u `cpu-b.csv` su u odnosu na sva jezgra.

`requests.csv`:

| Kolona | Značenje |
|---|---|
| `timestampUtc` | početak slanja zahteva ili pokušaja povezivanja |
| `scenario`, `phase` | naziv scenarija i faze (odeljak „Scenariji“); faza je ona u kojoj je iteracija počela |
| `instance` | `InstanceNumber` virtuelnog brokera |
| `operation` | član enuma `Operacija` ili `Connect`; u `skaliranje` dve varijante `VratiListuKarta` su `VratiListuKarta-event` i `VratiListuKarta-sector` (isti nazivi su i NBomber koraci) |
| `durationMs` | trajanje; za `Connect` trajanje jednog pokušaja |
| `success`, `statusCode` | 1 ako je `statusCode` `ok`, inače 0 |
| `errorMessage` | poruka, najviše 200 znakova; mrežne poruke su na jeziku operativnog sistema |
| `responseSizeB` | UTF-8 bajtovi odgovora bez oznake kraja reda, kao `responseSizeB` servera |
| `connectionAttempt` | 1–3 za `Connect`, inače prazno |
| `replacedAction` | izmena umesto koje je izvršena pretraga, inače prazno |

| `statusCode` | Značenje |
|---|---|
| `ok` | uspeh |
| `business_error` | `Odgovor.Uspesno == false` |
| `network_error` | prekid veze, timeout ili nečitljiv odgovor; za `Connect` neuspeo prvi ili drugi pokušaj |
| `connection_refused` | neuspeo i treći pokušaj povezivanja (odbijen ili istekao timeout) |

## Izbor naziva

Nazivi iz zahteva su prevedeni na engleski po pravilu iz CLAUDE.md:

| Zahtev | Naziv |
|---|---|
| StresKlijent, virtuelni broker, katalog akcija, podaci instance | `StressClient`, `VirtualBroker`, `ActionCatalog`, `InstanceData` |
| `--ponavljanje`, `--oznaka`, `--adresa`, `--brzo` | `--repetition`, `--label`, `--address`, `--quick` |
| AdresaServera, Port, PutanjaManifesta, FolderRezultata | `ServerAddress`, `Port`, `ManifestPath`, `ResultsFolder` |
| PauzaMinMs, PauzaMaxMs, Seme, TimeoutPovezivanjaMs, TimeoutZahtevaMs | `PauseMinMs`, `PauseMaxMs`, `Seed`, `ConnectTimeoutMs`, `RequestTimeoutMs` |
| `zahtevi.csv`, `cpu-b.csv`, `metapodaci.json` | `requests.csv`, `cpu-b.csv`, `metadata.json` |
| vremeUtc, faza, instanca, operacija, trajanjeMs, uspeh | `timestampUtc`, `phase`, `instance`, `operation`, `durationMs`, `success` |
| poruka greške, velicinaOdgovoraB, pokusajPovezivanja | `errorMessage`, `responseSizeB`, `connectionAttempt` |
| poslovna_greska, mrezna_greska, odbijena_konekcija | `business_error`, `network_error`, `connection_refused` |
| korak povezivanja | `Connect` |
| `--trajanje-min` | `--duration-min` |
| `--oznaka-wf`, `--velicina` | `--wf-label`, `--size` |
| klase scenarija (prijave, skaliranje, konkurentno) | `LoginWaveScenario`, `DataScalingScenario`, `ConcurrentChangesScenario` |
| opterećenje scenarija (katalog, prijave, skaliranje, sporna grupa) | `CatalogWorkload`, `LoginWorkload`, `ScalingWorkload`, `ContestedWorkload` |
| sažetak konkurentnih izmena, provera ispravnosti | `contested-summary.csv`, `integrity-check.txt` |
| pretraga karata po događaju i po sektoru | `VratiListuKarta-event`, `VratiListuKarta-sector` |
| faze: zagrevanje, ustaljen rad, rampa N, nivo N | `warmup`, `steady`, `ramp-N`, `level-N` |
| faze talasa: pre talasa, skok, talas, oporavak | `baseline`, `spike`, `wave`, `recovery` |
| klase scenarija (osnovno, postepeno, talas, dugotrajno, provera) | `BaselineScenario`, `RampUpScenario`, `SpikeScenario`, `SoakScenario`, `CheckScenario` |

Na srpskom ostaju samo postojeći nazivi: operacije (enum `Operacija`, pa je korak prijave `PrijaviBroker`) i scenariji iz specifikacije.

## Kako radi

- **Klijent** (`Protocol/StressClient`) je asinhron i koristi `JsonNetworkSerializer.Options`. `StreamWriter` ima iste postavke kao `JsonNetworkSerializer` (AutoFlush, podrazumevani bafer, bez `NoDelay`), da paketi na mreži budu kao iz Klijenta. Posle mrežne greške veza se zatvara, jer bi zakasneli odgovor poremetio redosled.
- **Trajanje** je od slanja spremnog JSON-a do primljene cele linije odgovora. Serijalizacija i deserijalizacija na B se ne računaju. Ista vrednost ide u NBomber (`customLatencyMs`) i u `requests.csv`.
- **Povezivanje** je u NBomber-u jedan korak, sa najviše 3 pokušaja i pauzama od 1 s u trajanju, a u `requests.csv` jedan red po pokušaju. Na Windows-u odbijen pokušaj sam traje oko 2 s, jer sistem ponavlja SYN.
- **Virtuelni broker** pravi se pri prvom izvršavanju instance, sa nalogom `usernames[InstanceNumber]`. Zahtev u toku se nikad ne prekida: zatvaranje neaktivne veze (10 s, provera svake sekunde) i završno zatvaranje čekaju da broker završi akciju. Kad se instanca ponovo aktivira, povezuje se i prijavljuje ispočetka.
- **NBomber**: zagrevanje (`WithWarmUpDuration`) samo za `osnovno` i `dugotrajno`, ostali scenariji su bez njega; `WithRestartIterationOnFail(false)`, jer bi inače neuspeh preskočio pauzu; `WithMaxFailCount(int.MaxValue)`, jer bi inače 5000 neuspeha prekinulo test. „global information“ u izveštaju je zbir koraka, uključujući `Connect` i `PrijaviBroker`, pa se za rezultate koriste redovi po operaciji. Kraj scenarija prekida samo pauzu.
- NBomber broji instance od 0. Pri smanjenju broja klijenata gasi one sa najmanjim brojem (od 20 na 3 ostaju 17, 18 i 19), pa broj instance nikad ne prelazi najveći broj klijenata. Ako bi prešao, to je upozorenje u metapodacima.
- **Procesor**: ukupno opterećenje preko `GetSystemTimes`. Preko 75% duže od 10 s daje upozorenje na konzoli i u metapodacima, sa početkom, trajanjem i maksimumom.

## Akcije i podaci

Katalog i težine su u `Actions/ActionCatalog`. „Događaji i konsignatori“ i „otvaranje detalja“ šalju po jedan zahtev; operacija unutar akcije bira se ravnomerno. Pretrage i detalji idu nad svim podacima, uključujući sporni događaj.

| Operacija | Kriterijum |
|---|---|
| `VratiListuKarta` | bilo koji događaj, samo slobodne, sektor iz `samples` |
| `VratiListuListing` | bilo koji status i događaj |
| `VratiListuDogadjaj` | naziv ili mesto iz `samples` |
| `VratiListuKonsignator` | prezime ili firma iz `samples` |

Izmene (2.5) rade samo nad događajima iz `futureEvents` za koje je `idDogadjaj % N == InstanceNumber`, gde je N `MaxClients` scenarija. Manifest u `futureEvents` nema sporni događaj; LoadTester to proverava pri učitavanju.

- `KreirajListing`: cena 1.000–10.000, provizija 5–20%. Izabrane karte trajno izlaze iz zalihe instance, i kad zahtev ne uspe, jer posle mrežne greške ishod nije poznat. Novi listing ulazi u listinge koje instanca sme da menja.
- `PromeniListing` i `PromeniKarta` šalju učitani objekat sa promenjenom samo cenom (`Actions/PriceRule`). `PromeniKarta` bira među slobodnim kartama instance.
- `KreirajListing` i `PromeniKarta` traže svoj događaj sa slobodnim kartama, a `PromeniListing` samo svoj listing, jer izmena listinga ne troši slobodne karte. Kad uslov nije ispunjen, izvršava se pretraga po težinama 35/15/10, a `replacedAction` sadrži naziv izmene.

`provera`: svaka instanca prvo prođe svih 11 operacija kataloga, svaka od drugog mesta, pa dalje bira po težinama. Baza 1k ima 16 budućih događaja (15 bez spornog), pa je za nju dovoljno 2 klijenta; sa više klijenata neke instance nemaju svoj događaj.

`provera` ignoriše `--quick` i uvek traje 1 min sa 2 klijenta. Skraćena na 6 s ne može da prođe svih 11 operacija: posle svake akcije ide pauza 1–3 s, pa instanca za 6 s stigne do samo nekoliko akcija. Neizvršene obavezne akcije bi tada bile pravilo, a ne znak greške, pa provera ne bi ništa dokazala. Uz `--quick` LoadTester ispisuje upozorenje, koje ide i u metapodatke, a `scenario.quick` u `metadata.json` je `false`.

## Scenariji

Scenariji `osnovno`, `postepeno`, `talas` i `dugotrajno` koriste katalog akcija i pauzu iz `loadtester.json` (1–3 s); `prijave`, `skaliranje` i `konkurentno` imaju svoje opterećenje i pauzu (odeljci ispod). Opterećenje je zatvoren model: faza sa rampom je `RampingConstant` (linearno od prethodnog broja klijenata do zadatog), ostale su `KeepConstant`. Trajanja su puna; `--quick` ih deli sa 10, osim za `provera`.

| Scenario | N | Zagrevanje | Faze (`phase`: klijenti, trajanje) | Ukupno |
|---|---|---|---|---|
| `provera` | 2 | – | `steady`: 2, 1 min | 1 min |
| `osnovno` | 20 | 30 s, 20 klijenata | `steady`: 20, 10 min | 10 min 30 s |
| `postepeno` | 200 | – | za N = 10, 25, 50, 100, 200: `ramp-N` rampa do N, 30 s, pa `level-N`: N, 3 min | 17 min 30 s |
| `talas` | 100 | – | `baseline`: 10, 2 min; `spike` rampa do 100, 5 s; `wave`: 100, 2 min; `recovery`: 10, 3 min | 7 min 5 s |
| `prijave` | 50 | – | `steady`: 50, 3 min, bez pauze | 3 min |
| `skaliranje` | 5 | – | `steady`: 5, 2 min, bez pauze | 2 min |
| `konkurentno` | 20 | – | `steady`: 20, 2 min, pauza 0–200 ms | 2 min |
| `dugotrajno` | 25 | 30 s, 25 klijenata | `steady`: 25, `--duration-min` (120 min) | 2 h 30 s |

- **Zagrevanje** je NBomber-ovo, sa istim brojem klijenata. Statistika tog perioda ne ulazi u NBomber izveštaje, a u `requests.csv` ti redovi imaju fazu `warmup`. Između zagrevanja i merenja NBomber napravi pauzu od oko 1 s. Instance zadržavaju brojeve, pa brokeri ostaju povezani i prijavljeni i u merenju nema novih `Connect` redova. Postepeno povećanje i talas nemaju posebno zagrevanje, jer im je prva faza niska.
- **Tajmer scenarija** posle zagrevanja kreće od nule. Faza u `requests.csv` računa se od njega i poklapa se sa granicama NBomber simulacija na sekundu.
- **Rampa**: NBomber menja broj kopija jednom u sekundi. Rampa od A do B u trajanju d dodaje kopije u sekundama 1, 2, …, d, a poslednji korak pada tačno na početak sledeće faze. Na primer, server u postepenom povećanju vidi 50 → 67 → 84 → 100. Poslednja trećina (u talasu poslednja petina) novih klijenata zato ima prve redove u sledećoj fazi (`level-N`, odnosno `wave`).
- **Talas**: u `spike` 90 novih brokera ulazi za 5 s. Novi broker se povezuje, prijavljuje i izvršava prvu akciju odmah na prvoj iteraciji, a pauza ide tek posle akcije. U punoj verziji nad bazom 1k svih 90 se povezalo u roku od 4,6 s. Server je imao 28, 46, 64, 82, pa 100 klijenata, a prvi `Connect` redovi su 72 u `spike` i 18 na samom početku `wave`. Za vreme povezivanja u talasu zato se uzima prvi `Connect` instanci 10–99, bez obzira na fazu.
- **Oporavak**: posle `wave` talas odmah pada na 10 klijenata i tako ostaje 3 min (`recovery`). NBomber gasi kopije 0–89, a ostaju 90–99. Ugašene kopije završe tekuću pauzu, a njihove veze zatvara provera neaktivnih veza (10 s od poslednje akcije). Broj klijenata na serveru (`clientCount` u `server-state`) zato padne na 10 za 8–11 s.
- **Brzi režim**: NBomber ne prihvata simulaciju kraću od 1 s, pa je u brzoj verziji najkraće trajanje 1 s. To menja samo `spike` u talasu: 1 s umesto 0,5 s (ukupno 43 s). U brzom talasu svih 90 novih klijenata ulazi na početku `wave`.

## Talas prijava i work factor

`prijave`: 50 klijenata, svaki povezan sa svojim nalogom (`stres001` … `stres050`), ponavlja samo `PrijaviBroker`, bez pauze. Veza se otvara jednom (posle mrežne greške ponovo), a prijava se šalje u svakoj iteraciji, i kad je broker već prijavljen; server ne vezuje prijavu za konekciju. Ako nijedna prijava ne uspe, to je upozorenje u metapodacima (baza ne odgovara manifestu ili work factor-u). Iz rezultata se čitaju prijave/s i p95 `PrijaviBroker`; procesor servera daje instrumentacija na računaru A.

`BCrypt.Verify` radi sa work factor-om zapisanim u sačuvanom hešu, a ne sa onim iz konfiguracije servera. Backup-ovi imaju heš sa work factor-om 11, pa sama promena `PasswordHashing:WorkFactor` na serveru ne menja cenu prijave postojećih stres brokera. Merenje za work factor N (10, 11, 12) ide ovim redom, na računaru A:

1. Zaustavi Server.
2. `RestoreBackup.sql` sa `Velicina=50k` (`../db/stres/README.md`).
3. Iz foldera `Projektovanje-Softvera`: `dotnet run -c Release --project GeneratorPodataka -- --rehash-stress --work-factor N`. Šifra stres brokera se hešira jednom sa N i taj heš se upisuje svim stres brokerima (`GeneratorPodataka/README.md`).
4. U `Server/appsettings.Stres.json` postavi `PasswordHashing:WorkFactor` na isto N. To utiče samo na lažni heš za nepostojeće korisnike, ali server tako radi kao da je ceo sistem podešen na N. Fajl se u bin kopira pri build-u (`dotnet run` i `dotnet build`); ako se pokreće već izgrađen `Server.exe`, izmeni kopiju u bin folderu ili ponovo izgradi Server.
5. Pokreni Server (`--stres --start`), pa `PrepareForMeasurement.sql` i ostale korake merenja.
6. Na računaru B: `--scenario prijave --wf-label N`.

Posle serije vrati `PasswordHashing:WorkFactor` na 11. Bez koraka 3 sva merenja mere work factor 11, bez obzira na N u podešavanju i na `--wf-label`.

Provera (`--quick`, 18 s, 50k, lokalni server, računar A): WF 10 – 2 081 prijava (116/s), p95 863 ms; WF 12 – 516 prijava (29/s), p95 4 245 ms. Odnos je oko 4, kao što i treba za razliku od dva u work factor-u.

## Skaliranje podataka

`skaliranje`: 5 klijenata, bez pauze. Svaki klijent se prijavi jednom, pa ukrug šalje 6 operacija čitanja; instanca i počinje od operacije i mod 6, pa su sve operacije podjednako zastupljene od prve sekunde. Kriterijumi su iz manifesta veličine `--size`:

| Korak (`operation`) | Kriterijum |
|---|---|
| `VratiListuKarta-event` | samo događaj (`ids.events`) |
| `VratiListuKarta-sector` | sektor iz `samples.sectors` i događaj (`ids.events`) |
| `VratiListuListing` | samo `Status = objavljen` |
| `VratiListuDogadjaj` | `Mesto` iz `samples.venues` |
| `VratiListuKonsignator` | `NazivKriterijum` = prezime iz `samples.lastNames` (kao katalog) |
| `PretraziKarta` | id iz `ids.tickets` |

- `VratiListuKarta-sector` šalje i događaj, da odgovor ostane ograničen; upit i dalje skenira celu tabelu `Karta` (nema indeksa), pa se rast cene vidi.
- `VratiListuListing` namerno šalje samo status, pa odgovor raste sa veličinom baze: pri 200k je to oko 11 000 objavljenih listinga sa kartama. To je očekivani nalaz za paginaciju u Fazi 6, a ne greška testa. Uvek se šalje `objavljen`, najčešći status, da p95 po veličini baze bude uporediv.
- Veličina odgovora je u `responseSizeB` (`requests.csv`) i u NBomber izveštaju (bajtovi po koraku). Zahtev duži od polovine `RequestTimeoutMs` daje upozorenje u metapodacima.
- Pre svakog pokretanja ide `RestoreBackup.sql` sa istom veličinom.

Provera (`--quick`, 12 s, lokalni server, računar A, najveći odgovor i trajanje `VratiListuListing`): 1k – 107 KB, p95 17 ms; 10k – 1,0 MB, p95 147 ms; 200k – 21,6 MB, p95 2 391 ms, najviše 2 457 ms. `RequestTimeoutMs` (30 000) to podnosi uz veliku rezervu. Ostale operacije pri 200k imaju p95 ispod 80 ms i odgovore do 305 KB.

## Konkurentne izmene

`konkurentno`: 20 klijenata, pauza 0–200 ms, isključivo nad spornom grupom iz manifesta (`contestedGroup`: 5 listinga, 5 konsignatora, 40 slobodnih karata). Svaki klijent se prijavi, jednom učita sporni događaj (`PretraziDogadjaj`, za datum isteka; prvi uspešan odgovor dele sve instance), pa sa jednakom verovatnoćom:

- **menja listing**: nasumičan listing iz skupa (5 iz manifesta i listinzi koje je scenario uspešno napravio) → `PretraziListing` → nova `CenaPoKarti` po pravilu za novu cenu → `PromeniListing` sa učitanim objektom, kao u katalogu;
- **pravi nov listing od istih karata**: nasumičan konsignator grupe, 1–4 različite karte iz svih njegovih karata u grupi (i onih na listingu i slobodnih) → `KreirajListing` (`objavljen`, `bilo_koja_kolicina`, `MinKolicina` 1, istek dan pre događaja, cena i provizija kao u katalogu). Tako sudari traju ceo test, a ne samo dok se slobodne karte ne potroše.

Ishod svakog pokušaja i tekst poslovne greške su u `requests.csv`. Na kraju se u folder rezultata upisuje `contested-summary.csv` sa brojem uspešnih i odbijenih izmena po operaciji i po tekstu greške, a isti sažetak se ispisuje na konzoli.

### Izgubljene izmene

`PromeniListing` šalje ceo listing koji je klijent ranije učitao. Server ne proverava da li je listing u međuvremenu menjan, pa izmena koja stigne kasnije pregazi tuđu izmenu koju klijent nije video (lost update). Scenario procenjuje koliko se to puta dogodilo:

1. Za svaku izmenu LoadTester pamti trenutak početka učitavanja (pre slanja `PretraziListing`).
2. Za svaku uspešnu izmenu pamti i trenutak prijema odgovora na `PromeniListing`.
3. Na kraju se uspešne izmene istog listinga poređaju po trenutku prijema odgovora. Izmena je izgubljena ako je prethodna uspešna izmena istog listinga stigla posle početka njenog učitavanja: neko je sačuvao listing posle tog učitavanja, a ova izmena ga je pregazila.

Isti klijent ne može da pregazi sam sebe, jer njegove akcije idu jedna za drugom. U `contested-summary.csv` broj ide u red `PromeniListing,lost_update,,<broj>`, a ukupan broj uspešnih izmena je u redu `PromeniListing,ok`. Na konzoli se ispisuje „izgubljene izmene (procena): X od Y uspešnih“.

**Ograničenje.** Oba trenutka se mere na računaru B: početak učitavanja i prijem odgovora, a ne trenutak kad je server zaista pročitao ili upisao red. Između njih je vreme puta kroz mrežu i čekanja na serveru, pa izmena blizu granice može da bude pogrešno svrstana. Zato je broj procena koja može malo da odstupa od stvarnog. Postupak i opterećenje su isti pre i posle optimizacije, pa je poređenje validno. Kad server počne da odbija zastarele izmene (npr. proverom verzije reda), uspešnih izgubljenih izmena više ne bi trebalo da bude, a odbijanja se vide kao poslovna greška u istoj tabeli.

Računar B nema pristup bazi, pa scenario ne proverava ispravnost podataka. **Posle scenarija, na računaru A**, pre vraćanja backup-a, iz foldera `../db/stres`:

```powershell
sqlcmd -S "THINKVEKS\STRES" -E -b -W -s "|" -f o:65001 -i IntegrityCheck.sql -o <folder rezultata>\integrity-check.txt
```

Rezultat se čuva uz rezultate scenarija, kao `integrity-check.txt` u istom folderu (`-f o:65001` da č, ć, ž, š, đ ostanu ispravni). Prekršaji su mogući i ne popravljaju se: oni su nalaz za Fazu 5.

Provera (`--quick`, 12 s, 50k, lokalni server): `KreirajListing` 29 uspešnih i 766 odbijenih („Karta se već nalazi na drugom listingu.“), `PromeniListing` 854 uspešnih; `IntegrityCheck.sql` posle toga: „Sve provere ispravnosti su prošle.“

Izgubljene izmene (`--quick`, 12 s, 1k, lokalni server): `PromeniListing` 710 uspešnih, od toga 87 izgubljenih (procena); `KreirajListing` 30 uspešnih i 744 odbijenih.

## Dodavanje scenarija

Nova klasa u `Scenarios/` nasleđuje `LoadScenario`: naziv, `MaxClients` (N), faze (`ScenarioPhase`: naziv, broj klijenata, trajanje, `Ramp`) i po potrebi zagrevanje i pauza. Opterećenje bira `CreateWorkload` (`Workloads/`): podrazumevano je katalog akcija (`CatalogWorkload`), a `prijave`, `skaliranje` i `konkurentno` imaju svoje. `LoadScenario.Create` od toga pravi NBomber `ScenarioProps`, a iz faza nastaju i load simulacije i kolona `phase`. Scenario se registruje u `Scenarios/ScenarioCatalog`.
