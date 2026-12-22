# Infrastruktura stres testa (Faza 4)

Izvor istine za Fazu 4 je `SPECIFIKACIJA-STRES-TESTA.md`. Ovaj fajl opisuje kako je infrastruktura napravljena i kako se meri. Služi i kao materijal za poglavlje o metodologiji u diplomskom radu.

Detalji koji već postoje u README fajlovima ovde se ne ponavljaju:

- `../GeneratorPodataka/README.md`: test podaci i manifest;
- `../LoadTester/README.md`: scenariji, akcije i rezultati sa računara B;
- `../stres/README.md`: skripte, tok merenja i rezultati sa računara A;
- `../../db/stres/README.md`: SQL skripte i provere ispravnosti.

## 1. Okruženje

Server i baza rade na računaru A, a LoadTester na računaru B. Tako generisanje opterećenja ne troši procesor servera.

| | Računar A (server i baza) | Računar B (LoadTester) |
|---|---|---|
| Model | Lenovo ThinkPad T14s Gen 1 | Lenovo ThinkPad T14 Gen 2i |
| Procesor | AMD Ryzen 7 PRO 4750U (8 jezgara, 16 niti) | Intel Core i5-1135G7 (4 jezgra, 8 niti) |
| RAM | 31,2 GB | 39,7 GB |
| SSD | Samsung MZVLB512HBJQ-000L7 (NVMe, 477 GB) | SK hynix HFS256GDE9X081N (238 GB) |
| Operativni sistem | Windows 11 Pro 10.0.26300 | Windows 10.0.26300 |

| Softver | Verzija i podešavanja |
|---|---|
| SQL Server (A) | SQL Server 2025 Standard Developer 17.0.1165.4; max server memory 27648 MB, MAXDOP 8, cost threshold for parallelism 5 |
| Baza (A) | `Seminarski-Softveri_Stres` na instanci `THINKVEKS\STRES`; instanca služi samo za stres bazu |
| LoadTester (B) | .NET 8.0.33, NBomber 6.7.1 |

Mreža:

- Računari su povezani direktno, mrežnim kablom, bez rutera. Brzina veze je 1 Gbit/s.
- Adrese su statičke: 10.0.0.1 (A) i 10.0.0.2 (B).
- Na A je USB 3.0 gigabitni adapter (Realtek USB GbE Family Controller).
- Kategorija kabla nije poznata.
- Energy Efficient Ethernet je isključen, a plan napajanja je High performance.

## 2. Arhitektura infrastrukture

| Deo | Računar | Uloga |
|---|---|---|
| `GeneratorPodataka` | A | Puni stres bazu podacima (1k, 10k, 50k i 200k karata) sa fiksnim seed-om. Za svaku veličinu piše manifest: spisak id-eva i vrednosti koje postoje u bazi. |
| SQL skripte (`db/stres/`) | A | Prave bazu i backup, vraćaju bazu pre merenja, čitaju brojače, izvoze Query Store i proveravaju ispravnost podataka. |
| PowerShell skripte (`stres/`) | A, B | Povezuju korake: priprema baza, objava LoadTester-a, jedno merenje, provera mreže. |
| Instrumentacija servera | A | Meri delove obrade svakog zahteva i stanje procesa (odeljak „Instrumentacija servera“). |
| `LoadTester` | B | Simulira brokere preko postojećeg TCP/JSON protokola i beleži vreme svakog zahteva. |

Tok podataka:

```text
PRIPREMA (računar A)
  GeneratorPodataka ──► stres baza ──► CreateBackup.sql ──► Stres_<veličina>.bak
         └──► manifest-<veličina>.json ──► Publish-LoadTester.ps1 ──► zip ──► računar B

MERENJE
  računar B                                računar A
  LoadTester ◄──── TCP/JSON, 9999 ────►    Server ◄────► SQL Server
      │                                      │               │
      │                              instrumentacija,   SQL brojači,
      │                              dotnet-counters    Query Store
      ▼                                      ▼               ▼
  stres/results/<naziv>/                  results/A/<naziv>/
      └──────── ručno kopiranje ────────► results/B/<naziv>/
```

- LoadTester ne pristupa bazi. Postojeće id-eve i vrednosti uzima iz manifesta, pa priprema podataka ne opterećuje server.
- Manifest i backup iste veličine idu zajedno. Isti seed daje iste podatke i isti manifest.
- `Start-Measurement.ps1` vodi jedno merenje na A: vraća bazu, pokreće server i prikupljanje, ispisuje komandu za B i na kraju skuplja fajlove u jedan folder.
- Folderi na A i B imaju isti oblik naziva: `<vreme>_<scenario>_<oznaka>_r<ponavljanje>`. Po njemu se spajaju. Folderi rezultata nisu u git-u.
- Oba `metadata.json` čuvaju git hash, pa se za svaki rezultat zna kojom je verzijom koda dobijen.

## 3. Model opterećenja

### Zatvoren model

Broj klijenata je zadat. Svaki klijent šalje zahtev, čeka odgovor, pravi pauzu i tek onda šalje sledeći. Takav je i stvarni sistem: broker radi u jednom prozoru i čeka rezultat.

Posledica je da broj zahteva u sekundi nije zadat, nego je rezultat merenja. Kad server uspori, klijenti šalju ređe. Zato se propusnost uvek čita zajedno sa brojem klijenata i vremenom odziva.

### Virtuelni broker

Virtuelni broker ima svoju TCP vezu, svoj nalog (`stres001` … `stres250`) i svoj generator slučajnih brojeva sa fiksnim seed-om. Radi ovim redom:

1. povezuje se;
2. prijavljuje se;
3. ponavlja: izabere akciju po težinama, izvrši je i napravi pauzu.

U scenarijima sa katalogom akcija odnos je 60% pretraga, 25% otvaranja detalja i 15% izmena. Izmene idu nad događajima koji pripadaju samo toj instanci, pa se ne sudaraju. Sudari se namerno izazivaju samo u scenariju `konkurentno`. Scenariji `prijave`, `skaliranje` i `konkurentno` imaju svoje opterećenje. Katalog i parametri svih scenarija su u specifikaciji (2.2, 2.3), a faze u `../LoadTester/README.md` („Scenariji“).

### Pauza između akcija

| Scenariji | Pauza | Razlog |
|---|---|---|
| `provera`, `osnovno`, `postepeno`, `talas`, `dugotrajno` | 1–3 s | simulira se stvaran rad |
| `prijave`, `skaliranje` | bez pauze | meri se čisto trajanje operacije |
| `konkurentno` | 0–200 ms | izmene treba da se sudaraju |

Pauza postoji jer broker posle pretrage gleda rezultate pre sledećeg klika. Bez nje bi „20 klijenata“ značilo 20 programa koji šalju zahteve bez prestanka, što je mnogo više od 20 stvarnih korisnika. Pauza ne ulazi u vreme odziva.

### Povezivanje i ponovni pokušaji

- Povezivanje je zaseban korak (`Connect`), sa svojim vremenom i ishodom.
- Klijent pokušava najviše 3 puta, sa pauzom od 1 s, kao korisnik koji ponovo klikne na prijavu. Jedan pokušaj traje najviše 5 s.
- Ako nijedan pokušaj ne uspe, broker pravi pauzu predviđenu scenarijom i u sledećoj iteraciji počinje ispočetka.
- Zahtev čeka odgovor najviše 30 s. Posle mrežne greške veza se zatvara, pa se broker ponovo povezuje i prijavljuje. Sam zahtev se ne ponavlja.
- Veza koja se ne koristi 10 s zatvara se. Tako i server vidi smanjenje broja klijenata.

### Odbijene konekcije

Odbijena konekcija je rezultat merenja, a ne kvar testa. Važi sledeće:

- Svaki pokušaj ima svoj red u `requests.csv`. Neuspeo prvi ili drugi pokušaj ima `network_error`, a neuspeo treći `connection_refused`.
- Vreme povezivanja se ne meša sa vremenom odziva operacija. Vreme odziva se računa samo za klijente koji su se povezali.
- Uz svaku tabelu se navodi procenat uspešnih povezivanja.
- Windows odbijen pokušaj sam ponavlja. Zato se pun red čekanja može videti i kao duže povezivanje, a ne samo kao greška.
- Red čekanja servera (backlog) ostaje 5 do eventualne optimizacije u Fazi 6.

## 4. Metrike

Vreme zahteva se meri na dva mesta:

- **na klijentu** (`durationMs` u `requests.csv`): od slanja spremnog JSON-a do primljenog celog odgovora. To je vreme koje vidi korisnik, bez serijalizacije i deserijalizacije na B;
- **na serveru** (`totalMs` u `measurements`): od pročitanog zahteva do kraja slanja odgovora.

Razlika je vreme mreže i TCP sloja. Uvek se prikazuju oba vremena (odeljak 7). Red na klijentu i red na serveru nemaju zajednički id, pa se porede raspodele vremena, a ne pojedinačni zahtevi.

### Fajlovi sa računara A

| Fajl | Šta beleži | Opis kolona |
|---|---|---|
| `measurements-*.csv` | jedan red po zahtevu: vreme po delovima obrade | odeljak „Instrumentacija servera“ |
| `server-state-*.csv` | jednom u sekundi: klijenti, niti, memorija, GC | odeljak „Instrumentacija servera“ |
| `dotnet-counters.csv` | jednom u sekundi: .NET brojači procesa servera | ispod |
| `sql-counters.csv` | svakih 5 s: SQL brojači, planovi u kešu, procesor, memorija | `../stres/README.md`, „Rezultati na računaru A“ |
| `query-store.csv` | najskuplji i najčešći obrasci upita | `../../db/stres/README.md`, „QueryStoreExport.sql“ |
| `integrity-check.txt` | samo `konkurentno`: broj prekršaja po proveri | `../../db/stres/README.md`, „IntegrityCheck.sql“ |
| `metadata.json` | parametri, verzije, podešavanja i upozorenja | `../stres/README.md`, „Rezultati na računaru A“ |
| `console-log.txt` | ceo ispis skripte | – |

### Fajlovi sa računara B

| Fajl | Šta beleži | Opis kolona |
|---|---|---|
| `requests.csv` | jedan red po zahtevu i po pokušaju povezivanja | `../LoadTester/README.md`, „Rezultati“ |
| `nbomber.csv`, `.html`, `.md` | zbirna statistika po operaciji, bez zagrevanja | ispod |
| `cpu-b.csv` | jednom u sekundi: opterećenje računara B | ispod |
| `contested-summary.csv` | samo `konkurentno`: ishodi izmena | ispod |
| `metadata.json` | parametri, verzije, broj zahteva po ishodu i upozorenja | `../LoadTester/README.md`, „Rezultati“ |
| `network-check-*.txt` | ping i probna TCP konekcija (`Test-Network.ps1`) | `../stres/README.md`, „Računar B, pre dana merenja“ |

### Kolone koje nisu opisane u README fajlovima

`dotnet-counters.csv`:

| Kolona | Značenje |
|---|---|
| `Timestamp` | lokalno vreme računara A |
| `Provider` | uvek `System.Runtime` |
| `Counter Name` | naziv brojača sa jedinicom, npr. `CPU Usage (%)`, `GC Heap Size (MB)`, `ThreadPool Thread Count` |
| `Counter Type` | `Metric` (trenutna vrednost) ili `Rate` (promena u intervalu od 1 s) |
| `Mean/Increment` | vrednost brojača |

`cpu-b.csv`:

| Kolona | Značenje |
|---|---|
| `timestampUtc` | kraj intervala merenja |
| `totalCpuPercent` | opterećenje procesora celog računara B, u procentima svih jezgara |
| `processCpuPercent` | deo koji troši LoadTester, u procentima svih jezgara |
| `threadCount` | broj niti LoadTester-a |

`contested-summary.csv`:

| Kolona | Značenje |
|---|---|
| `operation` | `KreirajListing` ili `PromeniListing` |
| `statusCode` | ishod kao u `requests.csv`, ili `lost_update` za procenjen broj izgubljenih izmena |
| `errorMessage` | ceo tekst greške; prazno ako je nema |
| `count` | broj pojavljivanja |

`nbomber.csv` ima jedan red po koraku. Kolone sa prefiksom `ok_` važe za uspešne zahteve, a sa `fail_` za neuspešne:

| Kolona | Značenje |
|---|---|
| `test_suite`, `test_name`, `scenario`, `duration` | naziv testa i trajanje bez zagrevanja |
| `simulation_name`, `simulation_value` | vrsta opterećenja i broj klijenata u poslednjoj fazi; statistika važi za ceo test, pa se rezultati po fazama računaju iz `requests.csv` |
| `step_name` | operacija, `Connect` ili `global information` (zbir svih koraka) |
| `*_request_count`, `*_request_rps` | broj zahteva i zahtevi u sekundi |
| `*_latency_min`, `_mean`, `_max`, `_std_dev` | najmanje, prosečno i najveće vreme i standardna devijacija, u ms |
| `*_latency_50`, `_75`, `_95`, `_99` | percentili vremena, u ms |
| `*_data_min_kb`, `_mean_kb`, `_max_kb`, `_all_mb`, `*_data_bytes_per_sec` | veličina odgovora, ukupna količina i protok |

Percentil p95 je vreme od kog je 95% zahteva brže ili jednako. Za rezultate se koriste redovi po operaciji, jer `global information` sadrži i povezivanje i prijavu.

## 5. Protokol merenja

Tačne komande su u `../stres/README.md` („Kratak redosled“, „Merenje“). Jedan dan merenja ide ovako:

1. **Provera mreže** (`Test-Network.ps1` na B): 100 pingova i probna TCP konekcija. Radi se dok server na A već radi za probni scenario.
2. **Probni scenario** `provera`: 2 klijenta, 1 min, svaka akcija bar jednom. Izlazni kôd 2 znači da je bilo neuspeha ili da neka akcija nije izvršena.
3. **Merenja po scenarijima.** Za svako ponavljanje:
   1. Na A skripta vraća bazu iz backup-a, briše keš planova i prazni Query Store. Za `prijave` pre toga menja i heš šifre stres brokera na zadati work factor.
   2. Skripta proverava slobodnu memoriju, pokreće server i prikupljanje i ispisuje komandu za B.
   3. Na B se pokreće LoadTester sa tom komandom.
   4. Kad se LoadTester završi, skripta na A zatvara server, izvozi podatke i pravi folder rezultata. Za `konkurentno` pokreće i `IntegrityCheck.sql`.
4. **Pregled.** Čitaju se upozorenja u oba `metadata.json`, a folder sa B se kopira na A.

Veza je direktna, bez gateway-a. Zato se skripti na A zadaje `-ServerAddress 10.0.0.1`.

### Ponavljanja

- Svaki test se izvodi tri puta. Za svaki pokazatelj se prijavljuje medijana tri vrednosti.
- Medijana se koristi jer jedno neobično merenje ne menja rezultat, za razliku od proseka.
- Izuzetak je dugotrajan rad (`dugotrajno`). On traje 2 h i izvodi se jednom.
- Svako ponavljanje počinje od iste baze i istog seed-a LoadTester-a.

### Uslovi za ispravno merenje

| Uslov | Kako se proverava |
|---|---|
| Na A ima slobodne memorije | Upozorenje ispod 8192 MB pre pokretanja servera i ispod 2048 MB tokom merenja. Tada se merenje ponavlja. |
| SQL Server ne briše keš planova | Upozorenje kad broj planova između dva očitavanja padne za više od 20%. |
| Na A ne rade razvojni alati | Upozorenje ako je otvoren Visual Studio ili radi build. |
| Plan napajanja je High performance | Upozorenje ako nije. |
| Računar B nije preopterećen | Upozorenje ako je procesor preko 75% duže od 10 s. |

Upozorenja ne prekidaju merenje. Upisuju se u `metadata.json`.

## 6. Rezultati probe

Proba je pokazala da infrastruktura radi na dva računara i koliko košta instrumentacija. Ovo nisu polazna merenja; ona počinju u Fazi 5.

| Provera | Rezultat |
|---|---|
| Mreža | 100 pingova, 0% gubitaka, prosek 0,4 ms, najviše 13 ms |
| `provera` | svih 72 zahteva uspešno |
| `talas` | 8.448 zahteva, svi uspešni; procesor na B najviše oko 10%; server slao najviše 0,82 MB/s |
| Zamenjene akcije | 0 na 865 izvršenih izmena |

- U broj zahteva ulaze i povezivanja: 2 u `provera` i 100 u `talas`.
- `talas` je izmeren pre prelaska na gigabitni adapter, na vezi od 100 Mbit/s. Najveći protok od 0,82 MB/s je oko 6,6 Mbit/s, pa ni ta veza nije bila ograničenje.
- Zamenjena akcija je izmena umesto koje je izvršena pretraga, jer instanca nije imala svoje podatke. Nula znači da baza od 50k ima dovoljno podataka i da je odnos akcija ostao kakav je zadat.

### Trošak instrumentacije

Scenario `osnovno` nad bazom 50k izmeren je u tri para, sa instrumentacijom i bez nje. Poređena su vremena na klijentu. Pozitivna razlika znači da je merenje sa instrumentacijom sporije.

| Par | Razlika p50 | Razlika p95 |
|---|---|---|
| 1 | −0,9% | +1,1% |
| 2 | −1,3% | −0,2% |
| 3 | +1,0% | +0,1% |

Razlike su male i nemaju isti znak. U ovoj probi trošak instrumentacije zato ne može da se razlikuje od slučajnog odstupanja između merenja.

### Uticaj slobodne memorije

- U prvom paru p95 je bio oko 143 ms, a u ostalim oko 82 ms. To važi i sa instrumentacijom i bez nje.
- SQL Server je u prvom paru zauzimao samo 400–500 MB i stalno je brisao keš planova. Zahtevi su oko jednom u minutu čekali 2–4 s.
- To ukazuje na nedostatak slobodne memorije na A. Slobodna memorija tada nije beležena, pa je ovo zaključak iz posrednih podataka, a ne izmeren uzrok.
- Zato se slobodna memorija sada kontroliše pre i tokom merenja (odeljak 5).

## 7. Ograničenja

### Okruženje

- **Mreža.** Veza je lokalna i direktna. Rezultati ne važe za udaljene klijente, kod kojih su kašnjenje i gubici veći.
- **Kapacitet računara B.** Svi virtuelni brokeri rade na jednom računaru. Ako bi B bio preopterećen, izmerena vremena bi bila duža od stvarnih. Zato se njegov procesor prati u svakom merenju.
- **Čitljiva šifra.** Šifra ide kroz TCP u čitljivom obliku. Rezultati zato ne sadrže trošak šifrovanja veze.
- **Trošak merenja.** Instrumentacija i Query Store su uključeni u svim merenjima, osim u onima koja mere njihov trošak. Trošak instrumentacije je izmeren (odeljak 6), a trošak Query Store-a se meri u Fazi 5.

### Kašnjenje malih odgovora

Odgovori od oko 1–2 KB kasne oko 50 ms na klijentu. To se ne vidi u vremenima servera. Na primer, u drugom paru probe odgovori od 1.000 do 1.999 bajtova imaju medijanu oko 65 ms na klijentu, a oko 13 ms na serveru.

Verovatan uzrok je Nagle-ov algoritam zajedno sa odloženom TCP potvrdom. `StreamWriter` šalje poruku u delovima, pa sledeći deo čeka potvrdu prethodnog. Uzrok nije potvrđen snimanjem mrežnog saobraćaja.

Ovo ponašanje je deo sistema koji se meri i ne ispravlja se pre polaznog merenja. Zato se uvek prikazuju i vremena servera i vremena klijenta.

### Provera ispravnosti podataka

`IntegrityCheck.sql` ne vidi svaki sukob. Kad dva brokera uzmu istu kartu, zadržava je poslednji upis, a stanje baze može da ostane ispravno. Zato rezultat bez prekršaja ne dokazuje da sukoba nije bilo. Broj izgubljenih izmena listinga LoadTester procenjuje posebno (`../LoadTester/README.md`, „Izgubljene izmene“).

### Izmena tuđih listinga

Po poslovnom pravilu broker sme da menja samo svoje listinge. Server to ne proverava, jer ne vezuje konekciju za prijavljenog brokera (`POZNATE-GRESKE.md`). Virtuelni brokeri zato menjaju i tuđe listinge, u svim scenarijima sa izmenama.

To je poznat nedostatak. Ne ispravlja se pre merenja, da bi merenja pre i posle optimizacije bila uporediva.

## 8. Izmene sistema koji se meri

Sistem koji se meri su `Server`, `SistemskeOperacije`, `DBBroker` i `Common`. U Fazi 4 su menjani samo zbog konfiguracije, pokretanja i instrumentacije. Klijent nije menjan.

### Konfiguracija

| Izmena | Zašto ne menja ponašanje |
|---|---|
| Adresa, port i backlog se čitaju iz podešavanja (`Server/Server.cs`), a ranije su bili konstante. | U `appsettings.json` su iste vrednosti kao ranije: 127.0.0.1, 9999 i 5. |
| Dodat je `appsettings.Stres.json`. | Menja bazu i adresu na kojoj server sluša (0.0.0.0, da bi B mogao da se poveže). Backlog 5 i work factor 11 su isti. |
| `DBConfig` i `PasswordHashingConfig` imaju svojstvo `FileName`. | Podrazumevana vrednost je i dalje `appsettings.json`. Fajl se bira jednom, pre prvog čitanja. |

### Pokretanje

| Izmena | Zašto ne menja ponašanje |
|---|---|
| `--stres` bira `appsettings.Stres.json`. | Bez argumenta server radi sa razvojnim podešavanjima, kao ranije. |
| `--start` pokreće server čim se forma prikaže. | Poziva isti kod kao dugme za pokretanje. |
| Nepoznat argument prekida pokretanje sa porukom. | Server ranije nije imao argumente. |
| Forma prikazuje profil, adresu i backlog, a u poruci o neuspelom pokretanju ispravljen je zapis slova „š“. | Menja se samo prikaz. |

### Instrumentacija

| Izmena | Zašto ne menja ponašanje |
|---|---|
| Merna mesta u `DBBroker` i `SOBase.ExecuteTemplate`. | Samo mere vreme oko postojećih poziva. Upiti, redosled koraka i transakcije su isti. Izuzetak prolazi dalje nepromenjen. |
| `ClientHandler` obradu zahteva deli na čitanje, obradu, serijalizaciju i slanje. | Koraci su isti i idu istim redom. Podela postoji da bi svaki mogao da se izmeri. |
| `JsonNetworkSerializer` ima odvojene metode za JSON i za mrežu (`Serialize`, `SendLine`, `ReceiveLine`, `Deserialize`). | `Send` i `Receive` i dalje postoje i pozivaju iste korake. `Options` i format poruka nisu menjani. |
| Pozadinska nit upisuje CSV fajlove (`Server/Instrumentation`). | Nit zahteva samo preda podatke i ne čeka disk. Greška pri upisu ne utiče na zahteve. |

Instrumentacija je u razvojnim podešavanjima isključena. Kad je uključena, dodaje mali posao svakom zahtevu. U tri para probe razlika p95 je bila najviše 1,1% (odeljak 6).

Validacija, poslovna pravila, SQL upiti i poruke sistemskih operacija nisu menjani. Postojeći testovi nisu menjani i svi prolaze (22. 12. 2026: 708 uspešnih; jedan je preskočen, jer je njegovo ograničenje navedeno u `POZNATE-GRESKE.md`). Testovi pokrivaju `Common` i sistemske operacije, a ne `ClientHandler` i pokretanje servera.

## Instrumentacija servera

Za svaki zahtev meri gde je na serveru potrošeno vreme i jednom u sekundi beleži stanje procesa.

### Podešavanja

| Ključ | `appsettings.json` | `appsettings.Stres.json` | Značenje |
|---|---|---|---|
| `Instrumentation:Enabled` | `false` | `true` | Bez ovog ključa je isključena. Vrednost koja nije `true` ili `false` je greška pri pokretanju servera. |
| `Instrumentation:Folder` | `measurements` | `measurements` | Obavezan kad je uključena. Relativna putanja je u odnosu na folder u kome je `Server.exe`. |

Pri svakom pokretanju servera nastaju dva fajla sa istim lokalnim vremenom pokretanja u imenu: `measurements-yyyyMMdd-HHmmss.csv` i `server-state-yyyyMMdd-HHmmss.csv`. Postojeći fajl se nikad ne prepisuje.

Oba su UTF-8 bez BOM, sa zarezom kao separatorom, decimalnom tačkom i UTC vremenom u obliku `yyyy-MM-ddTHH:mm:ss.fffZ`. Mogu se čitati i dok server radi.

### `measurements`: jedan red po zahtevu

Vremena su u milisekundama sa tri decimale (`Stopwatch.GetTimestamp`). Redovi su po redosledu završetka zahteva.

| Kolona | Značenje |
|---|---|
| `timestampUtc` | Trenutak kad je linija zahteva pročitana |
| `clientId` | Redni broj konekcije od pokretanja servera |
| `operation` | Član enuma `Operacija` |
| `success` | 1 ako je `Odgovor.Uspesno` i odgovor je poslat; inače 0 |
| `totalMs` | Od pročitane linije zahteva do kraja slanja odgovora; čekanje na zahtev se ne računa |
| `deserializationMs` | Čitanje `Zahtev`-a i njegovog objekta (`ReadType<T>`) |
| `soMs` | Ceo `ExecuteTemplate`, sa bazom |
| `connectionOpenMs` | Otvaranje konekcije (deo `soMs`) |
| `databaseMs` | Sva izvršavanja `SqlCommand`-a i čitanje rezultata (deo `soMs`) |
| `queryCount` | Broj izvršavanja `SqlCommand`-a |
| `commitMs` | `Commit`; 0 ako ga nije bilo (deo `soMs`) |
| `serializationMs` | Pravljenje JSON-a odgovora |
| `sendingMs` | Upis JSON-a u mrežni tok (UTF-8 kodiranje i `Socket.Send`) |
| `requestSizeB`, `responseSizeB` | UTF-8 bajtovi JSON-a, bez oznake kraja reda |

Kako se čitaju vremena:

- `soMs − connectionOpenMs − databaseMs − commitMs` je ostatak sistemske operacije: validacija, BCrypt pri prijavi, `BeginTransaction`, `Rollback` i zatvaranje konekcije.
- `totalMs − deserializationMs − soMs − serializationMs − sendingMs` je ostatak obrade; trebalo bi da je blizu nule.
- `databaseMs` sadrži i pravljenje domenskih objekata u `GetReaderList`, jer se oni prave dok se rezultat čita.
- `sendingMs` je vreme dok operativni sistem ne preuzme podatke, a ne dok ih klijent ne primi.

### `server-state`: jedan red u sekundi

| Kolona | Značenje |
|---|---|
| `timestampUtc` | Trenutak merenja |
| `clientCount` | Broj povezanih klijenata |
| `threadCount` | Broj niti procesa |
| `workingSetB` | Radna memorija u bajtovima |
| `gc0`, `gc1`, `gc2` | Broj GC kolekcija od pokretanja procesa (kumulativno); .NET u `gc0` broji i kolekcije starijih generacija |
| `requestCount` | Broj zahteva završenih od prethodnog reda |

Poslednji red se upisuje pri zaustavljanju i pokriva nepunu sekundu, pa je zbir `requestCount` jednak broju redova u `measurements`.

### Kako radi

- `RequestTiming` (`DBBroker/Instrumentation`) je akumulator u `[ThreadStatic]` polju, jer server ima jednu nit po klijentu. Objekat se ponovo koristi, pa merenje po zahtevu ne alocira memoriju.
- Merno mesto je `using var timer = RequestTiming.Measure(...)`. Vreme se sabira i kad operacija baci izuzetak. Kad merenje nije počelo (instrumentacija isključena, testovi, alati), to je samo jedna provera na `null`, bez čitanja sata.
- `ServerInstrumentation` (`Server/Instrumentation`) prima redove kroz neograničen `Channel`. Nit zahteva samo upiše strukturu u kanal. Jedna pozadinska nit svake sekunde prazni kanal, formatira redove, uzima stanje servera i prazni oba bafera na disk.
- Sve se upiše pri `Server.Stop`, zatvaranju forme (`ProcessExit`) i padu zbog neobrađenog izuzetka (`UnhandledException`). Pri nasilnom gašenju procesa gubi se najviše poslednja sekunda.
- Greška pri upisu (na primer pun disk) ne utiče na zahteve: upis staje, a server posle zaustavljanja prikazuje upozorenje.

### Ograničenja

- Zahtev koji je u trenutku zaustavljanja servera još u obradi nema red.
- Red nema ni linija koja nije ispravan `Zahtev`, jer operacija tada nije poznata.
- Za zahtev čije slanje nije uspelo `responseSizeB` je veličina pripremljenog odgovora, a `success` je 0, iako je sistemska operacija možda izvršena.
