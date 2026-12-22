# Poznate greške

Spisak mesta gde se kod ponaša drugačije od specifikacije (`SPECIFIKACIJA-TESTOVA.md`). Testovi za ove slučajeve su napisani kako je specificirano i označeni sa `[Ignore("Poznata greška: …")]`.

## Provera listinga u brisanju konsignatora je nedostižna

- **SO / klasa:** ObrisiKonsignatorSO
- **Test:** bez testa (zapažanje)
- **Očekivano:** —
- **Stvarno:** provera "Konsignator ima kreirane listinge i ne može se obrisati." nikad ne može da okine. Listing mora imati bar jednu kartu istog konsignatora, a karta se ne može obrisati, pa uvek prvo okine provera "Konsignator ima unete karte i ne može se obrisati.".
- **Rešava se u:** nije planirano

## Džoker znaci u LIKE pretrazi nisu izbegnuti

- **SO / klasa:** sve `VratiListu…SO` koje pretražuju po tekstu (`SearchCondition` / `AdditionalSearchCondition` / `UslovNadKartama` svih domenskih klasa)
- **Test:** DogadjajPosebniZnaciTest.TestIzvrsiOperacijuPretragaDzokerZnak (`[Ignore("Ograničenje do faze 6.1: džoker znaci u LIKE")]`)
- **Očekivano:** pretraga događaja po nazivu `"%"` vraća samo događaje čiji naziv sadrži znak `%` ("Popust 100% rasprodato"), a ne i "Koncert bez popusta".
- **Stvarno:** `Sql.Tekst()` udvaja samo apostrof, pa kriterijum `%` postaje `LIKE '%%%'` i vraća sve događaje. Isto važi za `_` (bilo koji znak) i `[` (skup znakova). Ovo je ograničenje, ne greška u bezbednosti: korisnik ne može da izađe iz literala, ali ne može ni da traži doslovne znake `%`, `_` i `[`.
- **Rešava se u:** Faza 6.1 (izbegavanje džoker znakova u LIKE)

## Server ne vezuje konekciju za prijavljenog brokera

- **SO / klasa:** ClientHandler (`Server/ClientHandler.cs`, `ProcessRequest`, grana `Operacija.PrijaviBroker`); posledica se vidi u `PromeniListingSO.ProveriPoreklo` (`SistemskeOperacije/ListingSO/PromeniListingSO.cs`, provera „Broker listinga se ne može promeniti.“)
- **Test:** bez testa (zapažanje)
- **Očekivano:** broker sme da menja samo svoje listinge.
- **Stvarno:** rezultat `PrijaviBroker` se samo vraća klijentu; `ClientHandler` ga ne čuva i ne proverava da li je konekcija prijavljena. Svaka sledeća operacija veruje brokeru iz poslatog objekta: `KreirajListing` upisuje poslatog brokera, a `PromeniListing` poredi sačuvanog brokera sa poslatim, ne sa prijavljenim. Klijent koji pošalje tuđeg brokera može da kreira ili menja listinge u njegovo ime, a operacije rade i bez prijave.
- **Rešava se u:** nije planirano

## PromeniKarta upisuje status karte kakav je poslat

- **SO / klasa:** PromeniKartaSO (`SistemskeOperacije/KartaSO/PromeniKartaSO.cs`, `ExecuteConcreteOperation`)
- **Test:** bez testa (zapažanje)
- **Očekivano:** —
- **Stvarno:** listing karte se uzima iz baze (`ka.Listing = sacuvana.Listing`), ali se `Status` upisuje onakav kakav je poslat. Nema provere usklađenosti sa listingom: slobodna karta može dobiti status `plasirana` ili `prodata`, a karta na objavljenom listingu status `u_inventaru`. Usklađenost postoji samo dok je čuvaju `KreirajListingSO` i `PromeniListingSO`.
- **Rešava se u:** nije planirano

## Server ne proverava kriterijum pretrage listinga

- **SO / klasa:** VratiListuListingSO (`SistemskeOperacije/ListingSO/VratiListuListingSO.cs`, `Validate`); `PravilaListing.ProveriKriterijum` poziva samo `ListingGuiController` (`Klijent/GuiControllers/ListingGuiController.cs`, pretraga listinga)
- **Test:** bez testa (zapažanje)
- **Očekivano:** —
- **Stvarno:** `Validate()` odbija samo prazan kriterijum. Opsezi cene (negativna cena, više od dve decimale, cena od veća od cene do) i datuma objave (datum od posle datuma do) proveravaju se samo na klijentu. Server takav kriterijum prihvata bez greške: `Listing.SearchCondition` negativnu cenu prećutno izostavlja (uslov se dodaje samo za vrednost > 0), a obrnut opseg cene ili datuma daje praznu listu.
- **Rešava se u:** nije planirano

## Zaustavljanje servera usred zahteva ruši proces

- **SO / klasa:** ClientHandler (`Server/ClientHandler.cs`, `Handle`, `Stop`); poziva ga `Server.Stop`
- **Test:** bez testa (zapažanje; ponovljeno ručno: 4 klijenta bez pauze, pa dugme Zaustavi)
- **Očekivano:** —
- **Stvarno:** `Server.Stop` zatvara serializer svakog klijenta dok njegova nit možda još obrađuje zahtev. Kad ta nit zatim pošalje odgovor, `StreamWriter` baca `ObjectDisposedException`. `Handle` hvata samo `SocketException` i `IOException`, pa izuzetak ostaje neobrađen i proces pada. Sistemska operacija je tada možda već izvršena, a klijent ne dobija odgovor. Kad nijedan zahtev nije u obradi, zaustavljanje radi ispravno. Greška je postojala i pre instrumentacije; CSV fajlovi se i pri ovom padu upišu do kraja, osim zahteva koji su tada u obradi.
- **Rešava se u:** nije planirano
