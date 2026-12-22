# Specifikacija stres testa (Faza 4)

Ovaj fajl je izvor istine za sve korake Faze 4. Pravila rada su u CLAUDE.md (odeljak „Stres testiranje“).

## 1. Cilj i odluke

Faza 4 isporučuje sve što je potrebno da se svih 7 scenarija ponovljivo pokrene na dva računara, a rezultati jednog merenja skupe u jedan folder. Sama merenja počinju u Fazi 5.

| Tema | Odluka |
|---|---|
| Baza za merenje | SQL Server 2025 Standard Developer na računaru A, instanca `THINKVEKS\STRES`, baza `Seminarski-Softveri_Stres`. Razvojna i test baza ostaju na LocalDB. |
| Alat za opterećenje | NBomber 6.x, fiksirana verzija. Besplatan je za studentske radove, uključujući diplomske. |
| Model opterećenja | Zatvoren model: svaki virtuelni broker ima svoju TCP vezu, šalje zahtev i čeka odgovor. |
| Pauza između akcija | 1–3 s gde se simulira stvaran rad (scenariji 1, 2, 3, 7); bez pauze gde se meri čisto trajanje operacije (4, 5); 0–200 ms za konkurentne izmene (6). |
| Scenariji | Svih 7 se implementira u Fazi 4, a Faza 5 ih samo pokreće. |
| Backlog servera | Postaje podesiv, a vrednost ostaje 5 do eventualne optimizacije u Fazi 6. |
| Test podaci | `GeneratorPodataka` sa Bogus-om, fiksni seed, baze od 1k, 10k, 50k i 200k karata. |
| Podrazumevana veličina | 50k karata za sve scenarije osim skaliranja podataka. |
| Rezultati | Na B: NBomber izveštaji, CSV po zahtevu, opterećenje procesora. Na A: instrumentacija servera, `dotnet-counters`, SQL brojači, Query Store. |
| Ponavljanja | Svaki test 3 puta, prijavljuje se medijana; dugotrajan rad jednom. |
| Git | Grana `stress-testing` iz master-a, tag `phase-4` na kraju. |

Pravilo za celu fazu: sistem koji se meri (Server, SistemskeOperacije, DBBroker, Common) menja se samo koliko je neophodno za konfiguraciju, pokretanje i instrumentaciju. Format poruka i ponašanje sistemskih operacija ostaju isti.

Faza isporučuje:

- projekte `GeneratorPodataka` i `LoadTester`;
- konfiguraciju servera po profilu, pokretanje sa `--start` i instrumentaciju;
- SQL skripte u folderu `../db/stres/` (opis i redosled u `../db/stres/README.md`) i PowerShell skripte u folderu `stres/`;
- `docs/SPECIFIKACIJA-STRES-TESTA.md` i `docs/STRES-TEST-INFRASTRUKTURA.md`.

## 2. Scenariji

Svih 7 scenarija koristi istog virtuelnog brokera i isti katalog akcija. Razlikuju se po broju klijenata, trajanju, pauzi i veličini baze.

### 2.1 Virtuelni broker

1. **Povezivanje** je zaseban mereni korak: najviše 3 pokušaja sa pauzom od 1 s, svaki pokušaj se beleži.
2. **Prijava** sa sopstvenim nalogom (`stres001` … `stres250`), takođe zaseban korak.
3. **Petlja akcija:** akcija se bira po težinama iz kataloga, a pauza između akcija se ne meri.
4. **Zatvaranje:** veza koja 10 s nije korišćena zatvara se u pozadini. Tako smanjenje broja klijenata u NBomber-u stvarno zatvara konekcije na serveru.

Pauza od 1–3 s približava ponašanje stvarnom radu: broker posle pretrage gleda rezultate pre sledećeg klika. Bez pauze bi „20 klijenata“ značilo 20 programa koji šalju zahteve bez prestanka, što je mnogo više od 20 stvarnih korisnika.

### 2.2 Katalog akcija

Virtuelni broker menja samo „svoje“ podatke. Podaci instance su budući događaji za koje je `idDogadjaj % N == InstanceNumber`, gde je N najveći broj klijenata u scenariju: 20 za osnovno opterećenje, 200 za postepeno povećanje, 100 za nagli talas, 25 za dugotrajan rad i 2 za probni scenario `provera`. N nije trenutni broj aktivnih instanci, jer se on menja tokom testa, pa bi se sa njim menjali i „svoji“ podaci instance. Tako se izmene u običnim scenarijima ne sudaraju, a sudari se namerno izazivaju samo u scenariju 6.

Ograničenje važi samo za akcije sa izmenama (2.5). Pretrage i otvaranje detalja idu nad svim podacima. Ako instanca nema svoj budući događaj sa slobodnim kartama, umesto izmene radi pretragu i to beleži.

| Akcija | Operacije | Udeo |
|---|---|---|
| Pretraga karata | `VratiListuKarta` (događaj, slobodne karte, sektor) | 35% |
| Pretraga listinga | `VratiListuListing` (status, događaj) | 15% |
| Pretraga događaja i konsignatora | `VratiListuDogadjaj`, `VratiListuKonsignator` | 10% |
| Otvaranje detalja | `PretraziKarta`, `PretraziListing`, `PretraziDogadjaj`, `PretraziKonsignator` | 25% |
| Kreiranje listinga | `KreirajListing` | 5% |
| Izmena listinga | `PretraziListing` pa `PromeniListing` | 5% |
| Izmena karte | `PretraziKarta` pa `PromeniKarta` | 5% |

Odnos ostaje kao u prvobitnom planu: 60% pretraga, 25% detalja, 15% izmena. Udeli su udeli akcija, a ne zahteva (2.5).

### 2.3 Parametri scenarija

| # | Scenario (`--scenario`) | Klijenti i trajanje | Pauza | Baza | Šta se meri | Kada se pokreće |
|---|---|---|---|---|---|---|
| 1 | Osnovno opterećenje (`osnovno`) | 20 klijenata, 10 min, plus 30 s zagrevanja | 1–3 s | 50k | p50, p95, p99 po operaciji, zahtevi/s, greške | svako merenje |
| 2 | Postepeno povećanje (`postepeno`) | 10 → 25 → 50 → 100 → 200; svaki nivo 30 s rampe i 3 min zadržavanja | 1–3 s | 50k | p95 i propusnost po nivou, tačka loma | svako merenje |
| 3 | Nagli talas (`talas`) | 10 klijenata 2 min, skok na 100 za 5 s, 100 klijenata 2 min, povratak na 10 za 3 min | 1–3 s | 50k | odbijene konekcije, vreme povezivanja, p95 u talasu, vreme oporavka | svako merenje |
| 4 | Talas prijava (`prijave`) | 50 klijenata, 3 min, samo prijava | bez | 50k | prijave/s, p95 prijave, procesor servera | posebno za work factor 10, 11 i 12 |
| 5 | Skaliranje podataka (`skaliranje`) | 5 klijenata, 2 min po veličini baze, 6 operacija čitanja ukrug | bez | 1k, 10k, 50k, 200k | p95 svake operacije u odnosu na veličinu baze | svako merenje |
| 6 | Konkurentne izmene (`konkurentno`) | 20 klijenata, 2 min, samo nad spornom grupom (u bazi 50k: 5 listinga i 55 karata, od toga 40 slobodnih i 15 na listinzima) | 0–200 ms | 50k | ispravnost podataka, uspešne i odbijene izmene | polazno i završno merenje |
| 7 | Dugotrajan rad (`dugotrajno`) | 25 klijenata, 2 h (podešivo), plus 30 s zagrevanja | 1–3 s | 50k | memorija, niti, konekcije, trend p95 | polazno i završno merenje |

Svaki scenario ima i skraćenu verziju (`--quick`, sva trajanja podeljena sa 10) za proveru na jednom računaru. Uz njih postoji probni scenario `provera` (2 klijenta, 1 min, svaka akcija bar jednom), koji se pokreće pre svakog dana merenja.

### 2.4 Backlog i odbijene konekcije

Odbijene konekcije ne čine test neverodostojnim, pod uslovom da se mere odvojeno. Nagli talas postoji upravo da pokaže kako se sistem ponaša kad ga zatekne više klijenata nego što je spreman da primi. Rezultat „30% klijenata nije uspelo da se poveže“ je nalaz, a ne kvar testa. Test bi bio neverodostojan samo kad bi se neuspela povezivanja tiho pomešala sa vremenom odziva operacija.

Zato važi sledeće:

- Povezivanje ima svoje vreme i ishod. Vreme odziva operacija računa se samo za klijente koji su se povezali, a uz svaku tabelu se navodi procenat uspešnih povezivanja.
- Klijent pokušava najviše 3 puta sa pauzom od 1 s, kao korisnik koji ponovo klikne na prijavu.
- Samo nagli talas povezuje mnogo klijenata u istom trenutku. Ostali scenariji dodaju klijente postepeno, pa backlog na njih ne utiče.

Nije ni sigurno da će se odbijanja pojaviti, jer petlja koja prihvata konekcije samo pokreće novu nit i brzo prazni red. Na Windows-u se odbijeni pokušaj povezivanja obično i sam ponovi, pa se problem može videti kao skok vremena povezivanja od sekunde ili dve, a ne kao greška. Oba ishoda su upotrebljiva. Ako se odbijanja ili kašnjenja pojave, povećanje backlog-a ide u Fazu 6 kao merena optimizacija. Ako se ne pojave, u radu se navodi da backlog nije usko grlo.

### 2.5 Akcije sa izmenama

Izmene rade kao Klijent: učitaj objekat, promeni jedno polje, sačuvaj. Sve izmene važe samo nad „svojim“ podacima instance (2.2).

**Kreiranje listinga (`KreirajListing`)**

- Broker je prijavljeni stres broker instance.
- Karte: 1–4 slobodne karte istog konsignatora sa svog budućeg događaja.
- `Split` = `bilo_koja_kolicina`, `MinKolicina` = 1, `Status` = `objavljen`.
- `DatumIsteka` je dan pre događaja.
- `CenaPoKarti` i `ProcenatProvizije` su u dozvoljenim granicama (`PravilaListing.Proveri`: cena veća od nule, provizija u [0, 100], najviše dve decimale).

**Izmena listinga (`PretraziListing`, pa `PromeniListing`)**

- Biraju se samo listinzi svojih događaja u statusu `nacrt` ili `objavljen`.
- `PromeniListing` šalje učitani objekat: broker, konsignator i kompletna lista karata ostaju kakvi su učitani.
- Menja se samo `CenaPoKarti`, po pravilu za novu cenu (ispod). Status se ne menja.

**Izmena karte (`PretraziKarta`, pa `PromeniKarta`)**

- `PromeniKarta` šalje učitani objekat.
- Menja se samo `NominalnaCena`, po pravilu za novu cenu (ispod). Status, sedište, konsignator i događaj ostaju kakvi su učitani.

**Nova cena (`CenaPoKarti` listinga i `NominalnaCena` karte)**

- Nova cena je stara cena pomnožena slučajnim faktorom f iz [0,9, 1,1], zaokružena na dve decimale.
- Dozvoljeni opseg nove cene je [1,00, 99.999.999,99]. Gornja granica je `Ogranicenja.MaxIznos = 99_999_999.99m` (`Common/Validacija/Ogranicenja.cs`), koju za obe cene proverava `ProveraPolja.Iznos` (poruke „… može biti najviše 99.999.999,99.“). Ista je i najveća vrednost kolona `Karta.nominalnaCena` i `Listing.cenaPoKarti`, tipa decimal(10,2) (`docs/PRAVILA-VALIDACIJE.md`).
- Ako bi rezultat bio manji od 1,00 ili veći od 99.999.999,99, cena se menja u suprotnom smeru za isti procenat: koristi se faktor 2 − f umesto f (na primer 1,07 postaje 0,93).
- Pravilo pretpostavlja da je stara cena u istom opsegu; to obezbeđuje generator (3.4), a pravilo samo zadržava cenu u opsegu.

**Merenje**

- Udeli u katalogu (2.2) su udeli akcija. Izmena listinga i izmena karte šalju po dva zahteva, a svaki se meri kao zaseban korak.
- Pretraga listinga šalje samo status i događaj; cena i datumi se ne šalju, jer server ne proverava taj deo kriterijuma (3.2).

### 2.6 Scenariji 4, 5 i 6

Ovi scenariji ne koriste katalog akcija (2.2). Detalji i izmerene provere su u `LoadTester/README.md`.

- **Talas prijava (4).** Svaki klijent ponavlja samo `PrijaviBroker` sa svojim nalogom. `BCrypt.Verify` radi sa work factor-om zapisanim u sačuvanom hešu, pa se za work factor N posle vraćanja backup-a pokreće `GeneratorPodataka -- --rehash-stress --work-factor N`, a isti N se postavlja u `Server/appsettings.Stres.json` (zbog lažnog heša za nepostojeće korisnike). LoadTester work factor ne zna; prima ga kao oznaku `--wf-label` i upisuje u metapodatke.
- **Skaliranje podataka (5).** Šest operacija čitanja ukrug: `VratiListuKarta` po događaju, `VratiListuKarta` po sektoru i događaju, `VratiListuListing` samo sa statusom `objavljen`, `VratiListuDogadjaj` po mestu, `VratiListuKonsignator` po prezimenu i `PretraziKarta` po id-u. Veličinu baze bira `--size`, a manifest mora biti iste veličine. `VratiListuListing` namerno vraća sve objavljene listinge, pa odgovor raste sa bazom (nalaz za paginaciju u Fazi 6).
- **Konkurentne izmene (6).** Polovina akcija menja cenu listinga sporne grupe (5 iz manifesta i listinzi koje je scenario napravio), a polovina pravi nov listing od 1–4 karte jednog konsignatora grupe, birane iz svih njegovih karata u grupi (i onih na listingu i slobodnih). Sažetak ishoda po operaciji i tekstu greške ide u `contested-summary.csv`. Računar B nema pristup bazi, pa se posle scenarija na računaru A pokreće `IntegrityCheck.sql` i rezultat čuva uz rezultate scenarija.

## 3. Mapa koda

Mapa je napravljena iz koda na grani stress-testing (commit 8cc77e6) i pokriva prijavu i operacije iz kataloga akcija (2.2).

### 3.1 Opšte

- Zahtev nosi `Operacija` i objekat koji `ClientHandler.ProcessRequest` čita sa `serializer.ReadType<T>(zahtev.Objekat)`. Odgovor je `Odgovor.Uspeh(rezultat)` ili, za svaki izuzetak, neuspeh sa porukom izuzetka.
- Svaka sistemska operacija ide kroz `SOBase.ExecuteTemplate`: nova `DBBroker` instanca, otvaranje konekcije, `BeginTransaction`, `Validate()`, `ExecuteConcreteOperation()`, `Commit` (ili `Rollback` pa ponovno bacanje izuzetka), zatvaranje konekcije. Validacija se izvršava **unutar transakcije**, pa i upiti iz `Validate()` drže zaključavanja do kraja transakcije.
- `ThrowIfInvalid` baca samo prvu grešku iz liste pravila (`greske[0].Poruka`).
- Server ne vezuje konekciju za prijavljenog brokera: posle `PrijaviBroker` svaka operacija veruje brokeru i konsignatoru iz poslatog objekta.
- Operacije „Pretraži…“ traže samo po id-u (`GetById`) i odbijaju id ≤ 0. Kriterijum pretrage (`SearchCondition`) koriste samo operacije „VratiListu…“, koje odbijaju prazan kriterijum porukom „Nije prosleđen kriterijum za pretragu.“
- Tekstualni kriterijumi su `LIKE N'%…%'` (pretraga po podnizu, bez upotrebe indeksa); id i enum kriterijumi su jednakosti. Svi uslovi se spajaju sa `AND`.
- `Konsignator` je polimorfan u JSON-u: diskriminator `"K"` (`Konsignator`), `"FL"` (`FizickoLice`), `"PL"` (`PravnoLice`).
- Enum vrednosti se šalju i upisuju po imenu člana: `StatusKarte` = `u_inventaru`, `plasirana`, `prodata`, `povucena`; `StatusListinga` = `nacrt`, `objavljen`, `povucen`, `realizovan`; `TipSplita` = `bez_splita`, `bilo_koja_kolicina`, `parne_kolicine`, `min_kolicina`, `izbegni_usamljenu`; `TipKarte` = `stajaca`, `sedeca`, `vip`, `sky_box`; `FormatKarte` = `papirna`, `pdf`, `mobilna`, `rfid`.

### 3.2 Operacije, klase i kriterijumi

| Akcija | Operacija | Šalje se | Rezultat | Šta određuje upit |
|---|---|---|---|---|
| Prijava | `PrijaviBroker` | `Broker` (`KorisnickoIme`, `Sifra`) | `Broker` | `b.korisnickoIme =` (jednakost); šifra se proverava preko `PasswordHasher.Verify` (BCrypt, `PasswordHashing:WorkFactor`) |
| Pretraga karata | `VratiListuKarta` | `Karta` | `List<Karta>` | Za akciju iz kataloga: `Dogadjaj.IdDogadjaj` (`ka.idDogadjaj =`), `SamoSlobodne` (`ka.idListing IS NULL`), `Sektor` (LIKE). Ostala polja: `IdKarta`; `Red`, `Sediste` (LIKE); `Tip`, `Format`, `Status`; `Listing.IdListing`; `Konsignator.IdKonsignator`; `Konsignator.NazivKriterijum` (LIKE nad `fl.ime`, `fl.prezime`, `pl.naziv`); `Dogadjaj.Mesto` (LIKE); `SamoBuduciDogadjaji` (`CAST(d.datumOdrzavanja AS DATE) > danas`) |
| Pretraga listinga | `VratiListuListing` | `Listing` | `List<Listing>` | Za akciju iz kataloga: `Status` (`l.status =`), `KriterijumDogadjaj.IdDogadjaj` (podupit `l.idListing IN (SELECT ka2.idListing … WHERE ka2.idDogadjaj = …)`). Ostala polja: `IdListing`; `Split`; `Broker.IdBroker`; `Konsignator.IdKonsignator`; `Konsignator.NazivKriterijum` (LIKE); `DatumObjaveOd`, `DatumObjaveDo` (opseg po danu); `CenaOd`, `CenaDo` (samo vrednosti > 0); `KriterijumKarta.Sektor` (LIKE), `KriterijumKarta.Tip`, `KriterijumDogadjaj.Mesto` (LIKE) u istom podupitu |
| Pretraga događaja i konsignatora | `VratiListuDogadjaj` | `Dogadjaj` | `List<Dogadjaj>` | `IdDogadjaj`; `Naziv`, `Mesto` (LIKE); `DatumOdrzavanja` (`CAST(d.datumOdrzavanja AS DATE) =` dan) |
| | `VratiListuKonsignator` | `Konsignator`, `FizickoLice` ili `PravnoLice` | `List<Konsignator>` | `IdKonsignator`; `Email`, `Telefon`, `Adresa` (LIKE); `TipKriterijum` (`fl`/`pl` postoji); `NazivKriterijum` (LIKE nad `fl.ime`, `fl.prezime`, `pl.naziv`); za `FizickoLice` još `Jmbg`, `Ime`, `Prezime`, `BrojLicneKarte` (LIKE); za `PravnoLice` još `Pib`, `MaticniBroj`, `NazivFirme` (LIKE) |
| Otvaranje detalja | `PretraziKarta` | `Karta` | `Karta` | `IdKarta` |
| | `PretraziListing` | `Listing` | `Listing` | `IdListing` |
| | `PretraziDogadjaj` | `Dogadjaj` | `Dogadjaj` | `IdDogadjaj` |
| | `PretraziKonsignator` | `Konsignator` (bilo koji diskriminator) | `Konsignator` | `IdKonsignator` |
| Kreiranje ili izmena listinga | `KreirajListing` | `Listing` sa `Karte` (dovoljan `IdKarta`) | `Listing` | karte po `ka.idKarta IN (…)` |
| | `PromeniListing` | `Listing` sa `IdListing` i `Karte` | `Listing` | `IdListing`; karte po `ka.idKarta IN (…)` i `ka.idListing =` |
| Izmena karte | `PromeniKarta` | `Karta` sa `IdKarta` | `Karta` | `IdKarta`; provera sedišta po događaju, sektoru, redu i sedištu |

Napomene uz tabelu:

- Za `Karta` upit uvek spaja `Dogadjaj`, `Konsignator`, `FizickoLice` i `PravnoLice`. Za `Listing` upit spaja `Broker`, `Konsignator`, `FizickoLice`, `PravnoLice`, sve `Karta` listinga i njihov `Dogadjaj` (jedan red po karti, grupisanje u `GetReaderList`), pa cena upita raste sa brojem karata na listingu.
- `PravilaListing.ProveriKriterijum` (Cena od/do, Datum objave od/do) poziva samo klijent (`ListingGuiController`); server ga ne proverava, pa LoadTester mora sam da šalje ispravan kriterijum.

### 3.3 Pravila iz Validate() koja ograničavaju izmene

Poruke su navedene doslovno jer ih LoadTester može koristiti za razvrstavanje očekivanih neuspeha.

**`KreirajListing` (`KreirajListingSO`, `PravilaListing.Proveri(novi: true)`)**

- Status novog listinga može biti samo `nacrt` ili `objavljen` („Novi listing može biti samo nacrt ili objavljen.“).
- Obavezni su `Broker.IdBroker > 0`, `Konsignator.IdKonsignator > 0`, `Status`, `Split`, `CenaPoKarti > 0`, `ProcenatProvizije` u [0, 100] sa najviše 2 decimale, bar jedna karta.
- `DatumIsteka` mora biti posle danas („Datum isteka listinga mora biti posle datuma objave.“) i ne sme biti posle dana održavanja događaja („Datum isteka listinga ne može biti posle datuma održavanja događaja.“).
- `MinKolicina` mora biti > 0 i ≤ broju karata, i usklađena sa `Split`:
  - `bez_splita`: `MinKolicina` = broj karata;
  - `bilo_koja_kolicina`: `MinKolicina` = 1;
  - `parne_kolicine`: broj karata i `MinKolicina` parni;
  - `min_kolicina`: `MinKolicina` > 1;
  - `izbegni_usamljenu`: `MinKolicina` = 1 i bar dve karte.
- Sve karte moraju postojati, pripadati konsignatoru listinga i biti za isti događaj.
- **Događaj mora biti posle današnjeg dana** („Listing se može kreirati samo za događaj koji se održava posle današnjeg dana.“).
- Nijedna karta ne sme već biti na listingu („Karta se već nalazi na drugom listingu.“).
- Izvršenje: `DatumObjave` = sada, a svaka karta dobija `idListing` i status po statusu listinga (`nacrt`/`objavljen` → `plasirana`).

**`PromeniListing` (`PromeniListingSO`, `PravilaListing.Proveri(novi: false)`)**

- `IdListing > 0` i listing mora postojati.
- Broker i konsignator listinga se ne mogu promeniti („Broker listinga se ne može promeniti.“, „Konsignator listinga se ne može promeniti.“).
- Status se pri izmeni može postaviti na bilo koju od četiri vrednosti; prelazi između statusa nisu ograničeni.
- Ako listing prelazi u `objavljen` iz drugog statusa, `DatumObjave` postaje sada i `DatumIsteka` mora biti posle danas; inače se zadržava sačuvani `DatumObjave` i `DatumIsteka` mora biti posle njega.
- Pravila za cenu, proviziju, napomenu, split i `MinKolicina` su ista kao pri kreiranju.
- Karte: iste provere vlasništva i događaja; karta ne sme biti na **drugom** listingu; `DatumIsteka` ne sme biti posle dana događaja.
- Izmena **ne proverava** da je događaj u budućnosti (to pravilo važi samo za kreiranje).
- Izvršenje: sve karte koje su bile na listingu se oslobađaju (`idListing = NULL`, status `u_inventaru`), pa se karte iz zahteva vezuju za listing sa statusom po statusu listinga: `realizovan` → `prodata`, `povucen` → `povucena`, ostalo → `plasirana`. Jedna izmena listinga sa N karata radi 1 + (stare karte) + N UPDATE naredbi nad `Karta` u jednoj transakciji.

**`PromeniKarta` (`PromeniKartaSO`, `PravilaKarta.Proveri(novi: false)`)**

- Obavezni su konsignator, događaj, `Sektor`, `Red`, `Sediste` (dužine po `Ogranicenja`), `NominalnaCena ≥ 0`, `Tip`, `Format` i `Status`.
- Sedište je jedinstveno po događaju (sektor + red + sedište), osim kad je bilo koje od tri polja `-` („Karta za to sedište na izabranom događaju već postoji.“).
- Konsignator i događaj karte se ne mogu promeniti („Konsignator karte se ne može promeniti.“, „Događaj karte se ne može promeniti.“).
- Listing karte se uzima iz baze, a `Status` se upisuje onakav kakav je poslat: nema provere prelaza niti usklađenosti sa statusom listinga.

### 3.4 Posledice za scenarije sa izmenama

- `PromeniListing` odbija izmenu ako poslati broker nije broker sačuvanog listinga. LoadTester zato šalje brokera učitanog listinga, kao Klijent u režimu izmene (`UCListing` postavlja i zaključava brokera iz učitanog listinga), pa generator ne mora da dodeljuje listinge nalozima po instancama.
- `KreirajListing` troši slobodne karte budućih događaja, a pravila podataka za generator su:
  - Događaji imaju apsolutne datume, ne relativne u odnosu na dan generisanja.
  - Budući događaji su od 1. 6. 2027. do 31. 5. 2028, a prošli od 1. 1. 2025. do 31. 10. 2026. Tako budući događaji ostaju budući kroz faze 5–7, pa polazno i završno merenje rade nad istim podacima.
  - Bar 70% karata budućih događaja ostaje slobodno, da kreiranje listinga ne potroši zalihu ni u dugotrajnom radu.
  - `NominalnaCena` svake karte i `CenaPoKarti` svakog listinga su u opsegu [1,00, 99.999.999,99]. Pravila dozvoljavaju nominalnu cenu 0, ali pravilo za novu cenu (2.5) radi samo za početnu cenu od najmanje 1,00: za cenu manju od 1,00 ni promena u suprotnom smeru ne vraća rezultat u opseg.
- `DatumIsteka` listinga mora biti posle danas i najkasnije na dan događaja; `MinKolicina` mora odgovarati `Split`-u i broju karata.
- `PromeniListing` mora da pošalje kompletnu listu karata listinga; prazna lista je greška validacije.
- `PromeniKarta` šalje učitani objekat: postojeći konsignator i događaj karte i **status koji odgovara listingu** (`u_inventaru` za slobodnu kartu). Server ne čuva tu usklađenost (`docs/POZNATE-GRESKE.md`), pa bi nasumičan status pokvario proveru ispravnosti podataka u scenariju 6.
- U scenariju 6 sudari nad istim listingom ili kartom (čitanje pa pisanje u istoj transakciji) su očekivani izvor čekanja na zaključavanja, deadlock-ova i odbijenih izmena („Karta se već nalazi na drugom listingu.“).
