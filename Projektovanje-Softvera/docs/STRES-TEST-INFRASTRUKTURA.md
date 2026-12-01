# Infrastruktura stres testa (Faza 4)

Izvor istine za Fazu 4 je `SPECIFIKACIJA-STRES-TESTA.md`. Ovaj fajl opisuje kako je infrastruktura napravljena.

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
