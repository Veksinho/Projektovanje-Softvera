# LoadTester

Konzolni alat koji simulira brokere preko postojećeg TCP/JSON protokola (NBomber 6.7.1, zatvoren model). Pokreće se na računaru B. Izvor istine je `docs/SPECIFIKACIJA-STRES-TESTA.md`; format manifesta je u `GeneratorPodataka/README.md`. Referencira samo Common.

Ovo je osnova sa probnim scenarijem `provera`. Sedam scenarija merenja (2.3) dolazi u sledećim koracima.

## Pokretanje

Server radi sa `--stres --start`, a baza je upravo vraćena ili generisana za veličinu iz manifesta. Iz foldera `Projektovanje-Softvera`:

```powershell
dotnet run -c Release --project LoadTester -- --scenario provera --manifest stres/manifest/manifest-1k.json
```

| Argument | Obavezan | Značenje |
|---|---|---|
| `--scenario` | da | naziv scenarija; za sada `provera` |
| `--repetition` | ne | redni broj ponavljanja, podrazumevano `1` |
| `--label` | ne | oznaka merenja (npr. `polazno`, `6.1-parametrizacija`), podrazumevano `unlabeled`; slova engleske abecede, cifre, `.`, `-`, `_` |
| `--address` | ne | adresa servera, pregazi `ServerAddress` |
| `--manifest` | ne | putanja manifesta (u odnosu na tekući folder), pregazi `ManifestPath` |
| `--quick` | ne | sva trajanja podeljena sa 10 |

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
| `scenario`, `phase` | naziv scenarija i faze (za `provera` jedina faza je `steady`); faza je ona u kojoj je iteracija počela |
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

Na srpskom ostaju samo postojeći nazivi: operacije (enum `Operacija`, pa je korak prijave `PrijaviBroker`) i scenariji iz specifikacije.

## Kako radi

- **Klijent** (`Protocol/StressClient`) je asinhron i koristi `JsonNetworkSerializer.Options`. `StreamWriter` ima iste postavke kao `JsonNetworkSerializer` (AutoFlush, podrazumevani bafer, bez `NoDelay`), da paketi na mreži budu kao iz Klijenta. Posle mrežne greške veza se zatvara, jer bi zakasneli odgovor poremetio redosled.
- **Trajanje** je od slanja spremnog JSON-a do primljene cele linije odgovora. Serijalizacija i deserijalizacija na B se ne računaju. Ista vrednost ide u NBomber (`customLatencyMs`) i u `requests.csv`.
- **Povezivanje** je u NBomber-u jedan korak, sa najviše 3 pokušaja i pauzama od 1 s u trajanju, a u `requests.csv` jedan red po pokušaju. Na Windows-u odbijen pokušaj sam traje oko 2 s, jer sistem ponavlja SYN.
- **Virtuelni broker** pravi se pri prvom izvršavanju instance, sa nalogom `usernames[InstanceNumber]`. Zahtev u toku se nikad ne prekida: zatvaranje neaktivne veze (10 s, provera svake sekunde) i završno zatvaranje čekaju da broker završi akciju. Kad se instanca ponovo aktivira, povezuje se i prijavljuje ispočetka.
- **NBomber**: bez zagrevanja; `WithRestartIterationOnFail(false)`, jer bi inače neuspeh preskočio pauzu; `WithMaxFailCount(int.MaxValue)`, jer bi inače 5000 neuspeha prekinulo test. „global information“ u izveštaju je zbir koraka, uključujući `Connect` i `PrijaviBroker`, pa se za rezultate koriste redovi po operaciji. Kraj scenarija prekida samo pauzu.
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
- Bez svog događaja sa slobodnim kartama (za `PromeniListing` i bez svog listinga) izvršava se pretraga po težinama 35/15/10, a `replacedAction` sadrži naziv izmene.

`provera`: svaka instanca prvo prođe svih 11 operacija kataloga, svaka od drugog mesta, pa dalje bira po težinama. Baza 1k ima 16 budućih događaja (15 bez spornog), pa je za nju dovoljno 2 klijenta; sa više klijenata neke instance nemaju svoj događaj.

## Dodavanje scenarija

`Scenarios/ScenarioCatalog`: naziv, `MaxClients` (N), faze (`ScenarioPhase`: naziv, broj klijenata, trajanje, `Ramp`) i po potrebi pauza. Iz faza nastaju i NBomber simulacija i kolona `phase`.
