# GeneratorPodataka

Konzolni alat koji puni stres bazu `Seminarski-Softveri_Stres` (instanca `THINKVEKS\STRES`) test podacima za Fazu 4 i piše manifest koji LoadTester čita umesto da podatke učitava preko servera. Izvor istine je `docs/SPECIFIKACIJA-STRES-TESTA.md` (odeljci 1, 2.2, 2.5 i 3.4).

Alat nije deo sistema koji se meri, pa upisuje preko `SqlBulkCopy` i `SqlParameter`, a ne preko sistemskih operacija. Zato koristi engleske nazive klasa i metoda (CLAUDE.md); poruke su na srpskom.

## Preduslov

Baza i šema postoje: `../db/stres/CreateStressDatabase.sql` (`../db/stres/README.md`). Alat proverava da postoje sve tabele i odbija rad nad bilo kojom drugom bazom osim `Seminarski-Softveri_Stres`, jer pre punjenja briše sve podatke.

Konekcioni string (`ConnectionStrings:SeminarskiSoftveri`) i work factor (`PasswordHashing:WorkFactor` = 11, kao na serveru) su u `appsettings.json` ovog projekta i čitaju se preko `DBConfig` i `PasswordHashingConfig`.

## Pokretanje

Iz foldera `Projektovanje-Softvera`:

```powershell
dotnet run -c Release --project GeneratorPodataka -- --karata 50000
```

| Argument | Obavezan | Značenje |
|---|---|---|
| `--karata` | da | `1000`, `10000`, `50000` ili `200000` (veličine 1k, 10k, 50k, 200k) |
| `--seed` | ne | seed generatora slučajnih brojeva, podrazumevano `2026` |
| `--manifest` | ne | putanja manifesta; podrazumevano `stres/manifest/manifest-<velicina>.json` u folderu solution-a (ne zavisi od tekućeg foldera) |

Redosled za pravljenje backup-ova je u `../db/stres/README.md`: za svaku veličinu generator, pa `CreateBackup.sql` sa istom veličinom. Manifest i backup iste veličine idu zajedno; manifesti se čuvaju u git-u (`stres/manifest/`), da računar B ne bi zavisio od ponovnog generisanja.

Ispis: server i baza, vreme generisanja i provere, vreme upisa, broj redova po tabeli (iz baze, posle commit-a), udeo karata na listinzima i slobodnih karata budućih događaja, udeo prezimena sa apostrofom, listinzi po statusu, sporna grupa, broj odbačenih redova po razlogu, putanja i veličina manifesta i ukupno vreme. Heš šifre se nigde ne ispisuje. Izlazni kôd je 0 kad je sve upisano, a 1 kod greške; tada baza ostaje kakva je bila (sve je u jednoj transakciji).

## Ponovno heširanje šifre stres brokera (scenario `prijave`)

```powershell
dotnet run -c Release --project GeneratorPodataka -- --rehash-stress --work-factor 12
```

| Argument | Obavezan | Značenje |
|---|---|---|
| `--rehash-stress` | da | ne generiše podatke, samo menja heš šifre stres brokera u stres bazi |
| `--work-factor` | da | work factor novog heša, 4–31 |

Uz `--rehash-stress` drugi argumenti (`--karata`, `--seed`, `--manifest`) su greška.

`BCrypt.Verify` radi sa work factor-om zapisanim u hešu, pa promena `PasswordHashing:WorkFactor` na serveru ne menja cenu prijave postojećih stres brokera. Komanda se zato pokreće posle vraćanja backup-a, pre pokretanja servera (redosled: `LoadTester/README.md`, „Talas prijava i work factor“):

1. Proverava bazu (samo `Seminarski-Softveri_Stres`) i šemu, kao generisanje, i ispisuje work factor stres brokera pre izmene.
2. Šifru `Stres2026!` hešira **jednom** preko `PasswordHasher.Hash`. Work factor se zadaje kroz privremeni fajl podešavanja u `%TEMP%` (`PasswordHashingConfig.FileName`), koji se odmah briše; tako šifra ide samo kroz `PasswordHasher`, a SistemskeOperacije se ne menjaju. Novi heš se proverava (`PasswordHasher.Verify` i work factor iz prefiksa `$2a$NN$`).
3. U jednoj transakciji upisuje taj heš svim stres brokerima (`korisnickoIme LIKE 'stres[0-9][0-9][0-9]'`, `SqlParameter`). Ako izmenjenih redova nije tačno 250, transakcija se poništava i baza ostaje nepromenjena.
4. Ispisuje novi work factor, vreme jednog heširanja (približno cena jedne prijave na računaru A), broj izmenjenih brokera i work factor posle izmene, čitan iz baze. Heš se ne ispisuje; iz baze se čita samo broj iz prefiksa heša.

Obični brokeri se ne menjaju. Komanda ne menja ni manifest: šifra ostaje ista, menja se samo cena njene provere.

Izmereno na računaru A: heširanje sa work factor-om 10 traje oko 160 ms, a sa 12 oko 380 ms (zajedno sa prvim učitavanjem BCrypt-a).

## Izmerena vremena (računar A, seed 2026)

| Veličina | Generisanje i provera | Upis | Ukupno | Manifest |
|---|---|---|---|---|
| 1k | 0,5 s | 0,4 s | 0,9 s | 12 KB |
| 10k | 0,5 s | 0,5 s | 1,1 s | 90 KB |
| 50k | 0,9 s | 1,2 s | 2,3 s | 439 KB |
| 200k | 2,0 s | 3,1 s | 5,7 s | 1,8 MB |

Generisanje uključuje dva BCrypt heširanja (work factor 11). Prvo pokretanje posle starta instance može da traje duže (zabeleženo do 14 s za 1k), dok se baza ne „zagreje“.

## Odnosi

| Tabela | Pravilo | 1k | 10k | 50k | 200k |
|---|---|---|---|---|---|
| KategorijaDogadjaja | 15 | 15 | 15 | 15 | 15 |
| Broker | 30 običnih + 250 stres | 280 | 280 | 280 | 280 |
| BrKd | 1–3 kategorije po brokeru | 544 | 544 | 544 | 544 |
| Dogadjaj | karata / 100, najmanje 20; 80% budućih | 20 (16 + 4) | 100 (80 + 20) | 500 (400 + 100) | 2 000 (1 600 + 400) |
| Konsignator | karata / 20; 70% FL, 30% PL | 50 (35 + 15) | 500 (350 + 150) | 2 500 (1 750 + 750) | 10 000 (7 000 + 3 000) |
| Karta | zadati broj | 1 000 | 10 000 | 50 000 | 200 000 |
| Listing | oko četvrtine karata, 1–8 karata po listingu | 107 | 995 | 5 166 | 20 383 |

Kod svih veličina oko 25% karata je na listinzima, a 80% karata budućih događaja je slobodno (zahtev je bar 70%; generator prekida rad ako je manje).

### Kategorije i brokeri

- Kategorije su 15 različitih muzičkih žanrova iz Bogus-a (`Music.Genre`), sa opisom iz `Lorem.Sentence`. Jedinstvenost naziva (CI, kao `UQ_KategorijaDogadjaja`) generator proverava sam; duplikati se odbacuju i generišu ponovo (15 odbačenih redova u ispisu su upravo to).
- Šema nema vezu događaj–kategorija: kategorija se koristi samo kao deo naziva događaja i za specijalizacije brokera.
- Obični brokeri imaju korisničko ime iz `Internet.UserName` (jedinstveno) i zajedničku šifru `Broker2026!`. Ona nije u manifestu; služi za ručnu prijavu kroz Klijent.
- Stres brokeri su `stres001` … `stres250` (id-evi 31–280), svi sa šifrom `Stres2026!`. Obe šifre prolaze pravilo za šifru (`Provera.JeIspravnaSifra`: 8–64 znaka, slovo, cifra), što generator proverava pri pokretanju. Svaka je heširana **jednom** preko `PasswordHasher.Hash`, pa svi stres brokeri dele isti heš.
- BrKd: svaki broker ima 1–3 različite postojeće kategorije; `datumSpecijalizacije` je datum (bez vremena) od 1. 1. 2024. do 31. 10. 2026, kao što bi `KreirajBrokerSO` upisala `DateTime.Today` u trenutku unosa.

### Događaji

- Budući: od 1. 6. 2027. do 31. 5. 2028; prošli: od 1. 1. 2025. do 31. 10. 2026. Datumi su apsolutni, ne relativni u odnosu na dan generisanja, pa budući događaji ostaju budući kroz faze 5–7. Vreme početka je 17:00–21:30.
- Id-evi su dodeljeni po datumu (prošli imaju manje id-eve).
- Naziv: „`<žanr>` Night: `<ime>` `<godina>`“, „`<grad>` `<žanr>` Festival `<godina>`“ ili „`<slogan>` `<godina>`“. Mesto je jedna od 40 dvorana („`<prezime>` Arena, `<grad>`“), pa se mesta ponavljaju.
- Budući događaji se proveravaju sa `PravilaDogadjaj.Proveri(novi: true)`, a prošli sa `novi: false`, jer pravilo za nov događaj odbija datum u prošlosti (prošli događaj je unet dok je još bio budući).

### Konsignatori

- Fizička i pravna lica su izmešana po id-evima (tačno 70% / 30%).
- E-mail je `<korisničko ime><id>@<domen>` (FL) ili `office|info|sales|tickets.<id>@<domen>` (PL), pa je jedinstven po konstrukciji. JMBG je oblika DDMMGGG + region (70–89) + broj + cifra, jedinstven; PIB (9 cifara) jedinstven; matični broj 8 cifara; broj lične karte 9 cifara. Kontrolne cifre se ne računaju, kao ni u pravilima (`PRAVILA-VALIDACIJE.md`, O4, O5, O9).
- Telefon `+3816…` ili `06…`, samo cifre (podrazumevani Bogus formati imaju crtice i zagrade, koje pravilo odbija).
- `datumRegistracije` je datum bez vremena od 1. 1. 2022. do 31. 10. 2026, kao `DateTime.Today` u `KreirajKonsignatorSO`.

### Karte

- Broj karata po događaju prati Zipf-ovu raspodelu (težina 1 / rang^0,8, rangovi izmešani među događajima), uz najmanje 10 karata po događaju. Za 50k najpopularniji događaj ima 3 472 karte, najmanji 34, a medijana je 52.
- Raspored dvorane: sektori `A`, `B`, … (30 redova × 25 sedišta, broj sektora po veličini događaja), `VIP` (5 × 20), `Sky Box` (4 × 12, samo za događaje sa bar 500 karata) i `Floor` za stajanje, gde su red i sedište `-` (dozvoljeno pravilom, ne učestvuje u proveri jedinstvenosti sedišta).
- Karte nastaju u **lotovima**: 1–12 susednih sedišta istog konsignatora u istom redu, ista cena i format. Između lotova ponekad ostanu 1–3 prazna sedišta. Id-evi karata jednog lota su uzastopni.
- Tip: `sedeca` u sektorima, `vip`, `sky_box`, `stajaca` na `Floor`. Format: mobilna 40%, PDF 35%, papirna 15%, RFID 10%.
- `NominalnaCena`: osnovna cena događaja 800–5 000, puta faktor sektora (0,8–1,6; VIP × 3, Sky Box × 6, Floor × 0,7), zaokruženo na 50, u opsegu [500, 30 000]. Tako je uvek u [1,00, 99.999.999,99], što traži pravilo za novu cenu (specifikacija 2.5, 3.4).

### Listinzi

- Listing se pravi od prvih k karata jednog lota (k ∈ 1–8, najčešće 2 i 4), pa su karte istog konsignatora i događaja, a preostale karte lota ostaju uzastopni slobodni opseg.
- Ciljni udeo karata na listinzima je 20% za buduće i 45% za prošle događaje.
- Split se bira posle broja karata, tako da odgovara `PravilaListing.ProveriMinKolicinu`: `bez_splita` (min = broj karata), `bilo_koja_kolicina` (1), `parne_kolicine` (paran broj karata i parni min), `min_kolicina` (min ∈ [2, broj karata]), `izbegni_usamljenu` (bar 2 karte, min = 1).
- Status: budući događaji – `objavljen` 75%, `nacrt` 15%, `povucen` 7%, `realizovan` 3%; prošli – `realizovan` 60%, `povucen` 25%, `objavljen` 15%. Status karata prati listing kao u `KreirajListingSO`/`PromeniListingSO`: `nacrt`/`objavljen` → `plasirana`, `povucen` → `povucena`, `realizovan` → `prodata`; slobodne karte su `u_inventaru`.
- Datumi: za budući događaj objava je od 1. 9. do 20. 11. 2026, a istek 0–14 dana pre dana događaja; za prošli objava je 2–90 dana pre događaja, a istek između dana posle objave i dana događaja.
- Cena po karti je nominalna cena × [0,8, 2,5], sa dve decimale, u [1,00, 99.999.999,99]; provizija 5–20% sa dve decimale; napomena (`Lorem.Sentence`) u oko 30% listinga; broker je bilo koji od 280.

## Provera pravila

Svaki red prolazi ista pravila kao unos kroz aplikaciju:

- `Common/Validacija`: `PravilaKategorijaDogadjaja`, `PravilaBroker` (sa šifrom pre heširanja), `PravilaDogadjaj`, `PravilaKonsignator`, `PravilaKarta` (`novi: false`, sa statusom), `PravilaListing` (`novi: false` za sve, i `novi: true` za `nacrt`/`objavljen` budućih događaja, kao `KreirajListing`).
- Provere iz `Validate()` koje nisu u Common: jedinstven naziv kategorije, korisničko ime, e-mail, JMBG i PIB; jedinstveno sedište po događaju; karte listinga istog konsignatora i događaja; istek listinga najkasnije na dan događaja; karta na najviše jednom listingu; za nov listing događaj posle današnjeg dana.
- Pravila stres podataka: obe cene najmanje 1,00 i status karte usklađen sa listingom (kao `IntegrityCheck.sql`, provere 1–11).

Neispravan red se odbacuje i generiše ponovo, najviše 20 puta; posle toga generator prekida rad pre upisa. Na kraju se ceo skup još jednom proverava (`DataValidator.ValidateAll`), takođe pre upisa.

## Upis

Sve ide kroz jednu konekciju i jednu transakciju:

1. `DELETE` redom Karta, Listing, BrKd, FizickoLice, PravnoLice, Konsignator, Broker, Dogadjaj, KategorijaDogadjaja (poštuje strane ključeve).
2. `DBCC CHECKIDENT … RESEED`: 0 za tabelu koja je već imala redove, a 1 za tabelu čiji IDENTITY nikad nije korišćen (`sys.identity_columns.last_value IS NULL`), jer bi u novoj tabeli `RESEED 0` dao prvi id 0 i pao na `CHECK (id > 0)`.
3. `SqlBulkCopy` redom KategorijaDogadjaja, Broker, BrKd, Dogadjaj, Konsignator, FizickoLice, PravnoLice, Listing, Karta, sa opcijama `KeepIdentity` (id-eve dodeljuje generator, pa su poznati pre upisa i ulaze u manifest), `CheckConstraints` i `TableLock`.
4. `DBCC CHECKIDENT … RESEED` bez vrednosti, da sledeći id koji upiše aplikacija bude najveći + 1. Zatim commit.

`CheckConstraints` je bitan: bez njega SQL Server posle bulk upisa označi FK i CHECK ograničenja kao nepouzdana (`is_not_trusted = 1`), pa bi optimizator nad stres bazom radio drugačije nego nad razvojnom. Posle generisanja jedino `CK_Konsignator_email` ima `is_not_trusted = 1`, namerno, kao u razvojnoj bazi (`../db/stres/README.md`).

## Sporna grupa (scenario 6)

Jedan budući događaj srednje popularnosti (medijana broja karata među budućim događajima; ako ima manje od 80 karata, dopuni se iz najvećeg događaja). U njemu 5 konsignatora ima po:

- jedan listing `objavljen`, `bilo_koja_kolicina`, `MinKolicina` 1, sa 2–4 karte;
- 8 slobodnih karata u istom redu.

Ukupno 5 listinga i 40 slobodnih karata. Taj događaj, njegovi listinzi i karte se ne pojavljuju ni u jednoj drugoj listi manifesta, pa ih ostali scenariji ne menjaju (pretrage nad svim podacima ih i dalje mogu naći).

## Manifest

JSON (UTF-8, bez BOM-a, bez uvlačenja), ključevi su camelCase. Opsezi id-eva su parovi `[od, do]` (uključivo).

| Ključ | Sadržaj |
|---|---|
| `version`, `size`, `ticketCount`, `seed` | verzija formata (1), oznaka veličine, broj karata, seed |
| `stressBrokers` | `password` (`Stres2026!`), `usernames` (250), `brokerIds` (`[31, 280]`) |
| `ids` | `[min, max]` id-eva kategorija, brokera, događaja, konsignatora, listinga i karata (za otvaranje detalja) |
| `consignors` | `naturalPersons` i `legalEntities` kao liste opsega |
| `futureEvents` | budući događaji bez spornog: `id`, `date`, `freeTickets` (po konsignatoru: `consignorId`, `tickets` kao opsezi) i `editableListings` (opsezi id-eva listinga u statusu `nacrt` ili `objavljen`) |
| `listingsByStatus` | `nacrt`, `objavljen`, `povucen`, `realizovan` kao opsezi, bez sporne grupe |
| `samples` | vrednosti koje stvarno postoje u bazi: `venues` (sva mesta), `eventNames` (do 200), `sectors` (svi), `lastNames` (do 200 prezimena fizičkih lica, uključujući sva sa apostrofom), `companyNames` (do 100) |
| `contestedGroup` | `eventId`, `listingIds` i po konsignatoru `consignorId`, `listingId`, `listedTicketIds`, `freeTicketIds` |

`freeTickets` je grupisan po konsignatoru, jer `KreirajListing` traži karte istog konsignatora. Vrednosti statusa su imena iz baze. Manifest za 200k ima oko 1,8 MB.

## Ponovljivost

Isti argumenti daju iste podatke i isti manifest, bajt za bajt (provereno za 1k i 50k poređenjem heša manifesta i kontrolnih suma tabela). Datumi ne zavise od dana generisanja, a manifest ne sadrži vreme generisanja. Jedina razlika između dva pokretanja je BCrypt heš (nova so pri svakom heširanju), što ne menja podatke ni prijavu.

Ponovljivost važi za fiksiranu verziju Bogus-a (35.6.5 u `GeneratorPodataka.csproj`); druga verzija može imati drugačije skupove imena, pa i drugačije podatke za isti seed.

## Odluke

| Odluka | Razlog |
|---|---|
| Tekstualni podaci su iz Bogus-ovog lokala `en`, a ne na srpskom | Odluka korisnika (izmena prvobitnog zahteva). Bogus nema srpsku latinicu, a sopstveni rečnici nisu potrebni za merenje. Posledica: u stres podacima nema č, ć, ž, š, đ, pa merenje ne prolazi kroz ne-ASCII tekst; to i dalje pokrivaju testovi `PosebniZnaci`. |
| Apostrof u prezimenima se ne nameće | Engleska lista prezimena već sadrži prezimena kao O'Conner, O'Hara, O'Keefe i O'Kon, pa se oko 1% dobija samo od sebe (1,2% za 50k); generator ispisuje stvarni udeo. |
| Prošli događaji se proveravaju sa `novi: false` | Pravilo za nov događaj odbija datum u prošlosti. |
| Kategorija nije vezana za događaj | Šema nema tu vezu. |
| Id-eve dodeljuje generator (`KeepIdentity`) | Manifest se pravi bez dodatnih upita, a isti argumenti daju iste id-eve. |
| Obični brokeri imaju zajedničku šifru `Broker2026!` | Ručna prijava kroz Klijent; šifra nije u manifestu, jer je LoadTester ne koristi. |
| Sporni događaj je izostavljen iz `futureEvents` u celini | Obični scenariji tako ne mogu da dirnu ni spornu grupu ni ostale karte tog događaja. |
