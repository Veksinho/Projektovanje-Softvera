# PreprodajaKarata – pravila za rad
- .NET 8, WinForms klijent, TCP/JSON server, SQL Server LocalDB.
- Imena klasa, metoda i poruka su na srpskom (latinica sa č, ć, ž, š, đ). Izuzetak: omotači spoljnih biblioteka (npr. PasswordHasher) imaju engleske nazive, kao SOBase i DBBroker; poruke ostaju na srpskom (docs/HESIRANJE-SIFARA.md, H10). Commit poruke i tagovi su na engleskom.
- Radi se na grani stress-testing. Ne commit-uj i ne pravi tagove bez izričitog zahteva.
- Testovi: dotnet test u ovom folderu. Integracioni testovi rade samo nad bazom Seminarski-Softveri_Test. Razvojnu bazu Seminarski-Softveri ne menjaj bez pitanja.
- Ne menjaj tekst postojećih poruka izuzetaka: testovi ih porede doslovno.
- Tekstualni literal u SQL-u uvek ide kao N'{Sql.Tekst(x)}'. Parametrizacija dolazi tek u fazi 6.1 – ne uvodi je ranije. Izuzetak je alat MigracijaSifara: nije deo sistema koji se meri, pa koristi SqlParameter; nikad ne ispisuje šifre ni heševe iz baze.
- Šifra se hešira i proverava samo preko SistemskeOperacije.Bezbednost.PasswordHasher. Heš (Broker.SifraHash) nikad ne ide klijentu, ne loguje se i ne prikazuje. Klijent i Common ne referenciraju BCrypt. Work factor je u appsettings.json (PasswordHashing:WorkFactor).
- U kodu nema komentara (ni //, ni /* */, ni ///). Ne dodaj ih; objašnjenja idu u docs/ ili u ovaj fajl. Izuzetak su komentari koje generiše dizajner u *.Designer.cs.
- Ne menjaj *.Designer.cs osim kad je to cilj zadatka; MaxLength i događaje polja podešavaj u konstruktoru user control-e.
- Reference: docs/PRAVILA-VALIDACIJE.md (pravila validacije, Faza 2), docs/POZNATE-GRESKE.md, docs/INVENTAR-SQL-LITERALA.md, docs/SPECIFIKACIJA-TESTOVA.md.

## Stres testiranje
- Sistem koji se meri su Server, SistemskeOperacije, DBBroker i Common. U Fazi 4 menjaju se samo koliko je neophodno (konfiguracija, pokretanje, instrumentacija), bez izmene ponašanja sistemskih operacija i bez izmene formata poruka (Zahtev, Odgovor, JsonNetworkSerializer.Options).
- Parametrizacija upita i dalje dolazi tek u fazi 6.1. Izuzetak su alati koji nisu deo sistema koji se meri (GeneratorPodataka, SQL skripte u ../db/stres/, PowerShell skripte u stres/): oni smeju da koriste SqlParameter i SqlBulkCopy.
- GeneratorPodataka nije deo sistema koji se meri i koristi engleske nazive klasa, metoda i svojstava (izuzetak od pravila o srpskim imenima); poruke na konzoli i README ostaju na srpskom. Domenske klase i Pravila* iz Common koristi pod njihovim imenima. Tekstualni podaci su iz Bogus-a (lokal en), bez srpskih rečnika. Radi samo nad bazom Seminarski-Softveri_Stres. Opis i odluke: GeneratorPodataka/README.md.
- Novi kod Faze 4 ima engleska imena (fajlovi, klase, metode, promenljive, testovi), uključujući podešavanja u appsettings, nazive izlaznih fajlova i CSV kolone; poruke i dokumentacija ostaju na srpskom. Postojeći kod se ne preimenuje.
- Instrumentacija servera: docs/STRES-TEST-INFRASTRUKTURA.md. Akumulator je u DBBroker/Instrumentation, a Common od njega ne zavisi.
- LoadTester referencira samo Common.
- Backlog servera ostaje 5 dok se izričito ne promeni u Fazi 6.
- Stres baza je Seminarski-Softveri_Stres na instanci THINKVEKS\STRES (SQL Server Developer). Integracioni testovi i dalje rade samo nad Seminarski-Softveri_Test na LocalDB.
- Pravilo bez komentara u kodu važi i za nove projekte.
- Izvor istine za stres testiranje: docs/SPECIFIKACIJA-STRES-TESTA.md.
