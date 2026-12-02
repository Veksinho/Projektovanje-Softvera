# LoadTester

Konzolni alat koji simulira brokere preko postojećeg TCP/JSON protokola (NBomber 6.7.1, zatvoren model). Pokreće se na računaru B. Izvor istine je `docs/SPECIFIKACIJA-STRES-TESTA.md`; format manifesta je u `GeneratorPodataka/README.md`. Referencira samo Common.

Urađeni su probni scenario `provera` i scenariji merenja 1, 2, 3 i 7 (2.3): `osnovno`, `postepeno`, `talas` i `dugotrajno`. Scenariji 4, 5 i 6 dolaze u sledećim koracima.

## Pokretanje

Server radi sa `--stres --start`, a baza je upravo vraćena ili generisana za veličinu iz manifesta. Iz foldera `Projektovanje-Softvera`:

```powershell
dotnet run -c Release --project LoadTester -- --scenario provera --manifest stres/manifest/manifest-1k.json
```

| Argument | Obavezan | Značenje |
|---|---|---|
| `--scenario` | da | `provera`, `osnovno`, `postepeno`, `talas` ili `dugotrajno` |
| `--repetition` | ne | redni broj ponavljanja, podrazumevano `1` |
| `--label` | ne | oznaka merenja (npr. `polazno`, `6.1-parametrizacija`), podrazumevano `unlabeled`; slova engleske abecede, cifre, `.`, `-`, `_` |
| `--address` | ne | adresa servera, pregazi `ServerAddress` |
| `--manifest` | ne | putanja manifesta (u odnosu na tekući folder), pregazi `ManifestPath` |
| `--quick` | ne | sva trajanja podeljena sa 10, uključujući zagrevanje |
| `--duration-min` | ne | samo za `dugotrajno`: trajanje u minutima bez zagrevanja, podrazumevano `120`; uz `--quick` se i ono deli sa 10 |

Izlazni kôd: `0` u redu; `1` pogrešan argument, konfiguracija ili manifest, ili greška pokretanja; `2` samo za `provera`: bilo je neuspeha ili neka akcija nije izvršena. Uz `--quick` (6 s) nema vremena za sve akcije, pa su neizvršene samo upozorenje. U ostalim scenarijima neuspesi su rezultat merenja i ne menjaju izlazni kôd.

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

Folder `<yyyyMMdd-HHmmss>_<scenario>_<label>_r<repetition>`:

| Fajl | Sadržaj |
|---|---|
| `nbomber.html`, `nbomber.csv`, `nbomber.md` | NBomber izveštaji, statistika po operaciji |
| `nbomber-log-*.txt` | dnevnik NBomber-a |
| `requests.csv` | jedan red po zahtevu i po pokušaju povezivanja |
| `cpu-b.csv` | jednom u sekundi: `timestampUtc`, `totalCpuPercent`, `processCpuPercent`, `threadCount` |
| `metadata.json` | verzija i git hash (ugrađen pri build-u, sa `-dirty` ako je bilo izmena), konfiguracija, argumenti, manifest, scenario sa fazama, računar, broj jezgara, početak i kraj, broj zahteva po operaciji i ishodu, upozorenja |

CSV fajlovi su UTF-8 bez BOM-a, sa zarezom, decimalnom tačkom i UTC vremenom, kao instrumentacija servera. Oba procenta u `cpu-b.csv` su u odnosu na sva jezgra.

`requests.csv`:

| Kolona | Značenje |
|---|---|
| `timestampUtc` | početak slanja zahteva ili pokušaja povezivanja |
| `scenario`, `phase` | naziv scenarija i faze (odeljak „Scenariji“); faza je ona u kojoj je iteracija počela |
| `instance` | `InstanceNumber` virtuelnog brokera |
| `operation` | član enuma `Operacija` ili `Connect` |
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

## Scenariji

Svi scenariji merenja koriste katalog akcija i pauzu iz `loadtester.json` (1–3 s). Opterećenje je zatvoren model: faza sa rampom je `RampingConstant` (linearno od prethodnog broja klijenata do zadatog), ostale su `KeepConstant`. Trajanja su puna; `--quick` ih deli sa 10.

| Scenario | N | Zagrevanje | Faze (`phase`: klijenti, trajanje) | Ukupno |
|---|---|---|---|---|
| `provera` | 2 | – | `steady`: 2, 1 min | 1 min |
| `osnovno` | 20 | 30 s, 20 klijenata | `steady`: 20, 10 min | 10 min 30 s |
| `postepeno` | 200 | – | za N = 10, 25, 50, 100, 200: `ramp-N` rampa do N, 30 s, pa `level-N`: N, 3 min | 17 min 30 s |
| `talas` | 100 | – | `baseline`: 10, 2 min; `spike` rampa do 100, 5 s; `wave`: 100, 2 min; `recovery`: 10, 3 min | 7 min 5 s |
| `dugotrajno` | 25 | 30 s, 25 klijenata | `steady`: 25, `--duration-min` (120 min) | 2 h 30 s |

- **Zagrevanje** je NBomber-ovo, sa istim brojem klijenata. Statistika tog perioda ne ulazi u NBomber izveštaje, a u `requests.csv` ti redovi imaju fazu `warmup`. Između zagrevanja i merenja NBomber napravi pauzu od oko 1 s. Instance zadržavaju brojeve, pa brokeri ostaju povezani i prijavljeni i u merenju nema novih `Connect` redova. Postepeno povećanje i talas nemaju posebno zagrevanje, jer im je prva faza niska.
- **Tajmer scenarija** posle zagrevanja kreće od nule. Faza u `requests.csv` računa se od njega i poklapa se sa granicama NBomber simulacija na sekundu.
- **Rampa**: NBomber menja broj kopija jednom u sekundi. Rampa od A do B u trajanju d dodaje kopije u sekundama 1, 2, …, d, a poslednji korak pada tačno na početak sledeće faze. Na primer, server u postepenom povećanju vidi 50 → 67 → 84 → 100. Poslednja trećina (u talasu poslednja petina) novih klijenata zato ima prve redove u sledećoj fazi (`level-N`, odnosno `wave`).
- **Talas**: u `spike` 90 novih brokera ulazi za 5 s. Novi broker se povezuje, prijavljuje i izvršava prvu akciju odmah na prvoj iteraciji, a pauza ide tek posle akcije. U punoj verziji nad bazom 1k svih 90 se povezalo u roku od 4,6 s. Server je imao 28, 46, 64, 82, pa 100 klijenata, a prvi `Connect` redovi su 72 u `spike` i 18 na samom početku `wave`. Za vreme povezivanja u talasu zato se uzima prvi `Connect` instanci 10–99, bez obzira na fazu.
- **Oporavak**: posle `wave` talas odmah pada na 10 klijenata i tako ostaje 3 min (`recovery`). NBomber gasi kopije 0–89, a ostaju 90–99. Ugašene kopije završe tekuću pauzu, a njihove veze zatvara provera neaktivnih veza (10 s od poslednje akcije). Broj klijenata na serveru (`clientCount` u `server-state`) zato padne na 10 za 8–11 s.
- **Brzi režim**: NBomber ne prihvata simulaciju kraću od 1 s, pa je u brzoj verziji najkraće trajanje 1 s. To menja samo `spike` u talasu: 1 s umesto 0,5 s (ukupno 43 s). U brzom talasu svih 90 novih klijenata ulazi na početku `wave`.

## Dodavanje scenarija

Nova klasa u `Scenarios/` nasleđuje `LoadScenario`: naziv, `MaxClients` (N), faze (`ScenarioPhase`: naziv, broj klijenata, trajanje, `Ramp`) i po potrebi zagrevanje i pauza. `LoadScenario.Create` od toga pravi NBomber `ScenarioProps`, a iz faza nastaju i load simulacije i kolona `phase`. Scenario se registruje u `Scenarios/ScenarioCatalog`.
