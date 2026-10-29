# E1 — rdzeń dokumentu i edycji

Aktualizacja E9.2: format **v13** dodaje interpolację Smooth i opcjonalne jednostronne styczne profilu pionowego. Migracja v12 ustawia Linear bez regeneracji osi lub kluczy. Krzywe i ich spadki są zachowywane przez retiming/podział/scalanie; reguły pozostają w atomowym planie. [Edytor profilu](ROAD_ELEVATION_PROFILES.md).

Aktualizacja E9.1: format **v12** dodaje `Road.Physical` z pionową grubością pomostu i wymaganą wolną wysokością. Migracja v11 zachowuje geometrię/ID i dodaje jawne wartości modelowe. Profil jest zachowywany przy przebudowie, cięciu i zmianie kierunku; scalanie wymaga zgodności. [Kontrola prześwitów](ROAD_CLEARANCE.md).

Aktualizacja E8.3b: format **v11** dodaje niezmienny kształt obwiedni ronda: skale osi, lokalny obrót i osiem wag okresowego spline. Migracja v10 ustawia koło bez przebudowy zapisanych dróg i ID. Szczegóły: [ROUNDABOUT_SHAPES.md](ROUNDABOUT_SHAPES.md).

Aktualizacja E8.2: aktualny format **v10** dodaje liczbę pasów obwiedni, jawne relacje zmian pasów i wydzielone pasy omijające. Migracja v9 zachowuje wcześniejsze ronda jako jednopasmowe bez regeneracji geometrii i ID. Szczegóły: [MULTILANE_ROUNDABOUTS.md](MULTILANE_ROUNDABOUTS.md).

Aktualizacja E8.1: format v9 dodaje parametry i stabilny układ odcinków ronda; v8 migruje bez regeneracji. Rondo ma rzeczywiste drogi obwiedniowe i lokalne wjazdy/wyjazdy. Szczegóły: [ROUNDABOUTS.md](ROUNDABOUTS.md).

Aktualizacja E7.5: format v8 dodaje kontury, rodzaje, wysokości i dostęp wysp; migracja v7 dopisuje pustą listę bez zmiany wcześniejszych dróg, ID i krzywych. Nowe wloty są krótkimi przekrojami zaczepów 0,25 m; stare długości pozostają zachowane. Szczegóły: [JUNCTION_ISLANDS.md](JUNCTION_ISLANDS.md). `JunctionEditPlan` nadal publikuje zmianę węzła i podłączonych dróg jako jedną transakcję. Ręczne narożniki i tory opisano w [JUNCTION_EDITING.md](JUNCTION_EDITING.md), a fundament wlotów i powierzchni w [JUNCTION_GEOMETRY.md](JUNCTION_GEOMETRY.md).

Aktualizacja E6: [NETWORK_TOPOLOGY.md](NETWORK_TOPOLOGY.md) opisuje niezmienny snapshot sieci, remapping stacji/pasów przy podziale i scalaniu oraz rozdzielenie zapisu szkicu od kontroli gotowości. Opis poniżej dokumentuje pierwotny kontrakt rdzenia; E6 korzysta z tych samych transakcji i formatu mapy v4.

Aktualizacja E7.1: format v5 dodaje skrzyżowania T, własność dróg wlotowych i jawne ruchy z krzywymi oraz stanem Enabled. Migracja v4→v5 zachowuje dane i dodaje pustą kolekcję skrzyżowań. `MapDocument` weryfikuje nowe referencje, globalną unikalność ID i wyłączną własność wlotów. Szczegóły: [T_JUNCTIONS.md](T_JUNCTIONS.md).

Zatwierdzona dalsza architektura: [JUNCTION_DESIGN.md](JUNCTION_DESIGN.md). Trzy stałe wloty prototypu v5 zostaną uogólnione; migracja musi zachować istniejące ID, przejazdy, Enabled i reguły. Powierzchnie z otworami, indywidualne przekroje i ręczne nadpisania są danymi autora, a T/X są szablonami inicjalizacji.

E1 dostarcza model i usługi używane przez następne etapy. Scena `RoadEditor` ma jeden komponent `RoadEditorApplication`, który w `Awake` tworzy pustą sesję. Nie ładuje automatycznie mapy testowej. E2 — kamera, współrzędne i granice — opisano w [WORLD_VIEW.md](WORLD_VIEW.md); E3 — widoczne drogi i edycja osi — w [ROAD_GEOMETRY.md](ROAD_GEOMETRY.md). Nie ma jeszcze panelu zapisu.

## Granice i dane

`Core`, `Geometry`, `Network`, `Commands` i `Persistence` mają osobne asmdef z `noEngineReferences`. Nie korzystają z UnityEngine ani UnityEditor. `App` łączy dokument z cyklem życia sceny. Referencje do GameObjectów nie są zapisywane.

- `EntityId`: niepusty GUID, wspólna przestrzeń unikalności dokumentu, obiektów i pasów. ID nie zależy od kolejności pasów.
- `WorldPoint`: `double`, metry, X/Z poziomo, Y w górę. Konwersje prędkości między km/h i m/s są jawne.
- `MeasuredValue`: wartość i jej status (`Manual`, `Imported`, `Inferred`, `Default`, `Unknown`) oraz opcjonalne źródło. Nieznana wartość ma `null`, nigdy zastępcze zero.
- `MapCoordinates`: lokalny układ metryczny bez fikcyjnej geolokalizacji; opcjonalny identyfikator projekcji, początek w jej współrzędnych metrycznych i pionowy układ odniesienia. Sam wpis CRS nie wykonuje transformacji.
- `ReferenceAlignment`: dane łańcucha prostych i sześciennych Bézierów. Wspólne końce segmentów są identyczne; tolerancja przyciągania UI będzie osobnym mechanizmem. Obliczenia krzywych i rozdzielony profil wysokości powstaną w E3.
- `Road`: oś i stały przekrój z uporządkowaną listą pasów o własnych ID, kierunkach i szerokościach. Sekcje i przejścia przekroju powstaną w E5.
- `LaneConnection`: jawne referencje wyjścia jednego pasa i wejścia drugiego. To nie jest jeszcze skompilowany graf ruchu ani generator skrzyżowań.
- `SpeedLimit`: pierwsza reguła, zakotwiczona w drodze, opcjonalnym pasie i odległości poziomej `s` w metrach. Model graficznego znaku zostanie dodany osobno w E10.

Dokument i wszystkie należące do niego dane są niezmienne. Kolekcje są kopiowane na wejściu i udostępniane do odczytu. Walidacja strukturalna odrzuca duplikaty ID, brakujące lub błędnego typu referencje, niewłaściwy kierunek połączenia, niefinitywne liczby i niepoprawne wartości wymiarów. Nie sprawdza jeszcze długości `s`, przecięć, zgodności przestrzennej połączeń ani fizycznej wykonalności drogi — wymaga to E3/E6.

## Transakcje i historia

`EditHistory.Execute(opis, operacje, expectedRevision)` przyjmuje listę `EntityEdit.Create/Update/Delete`. Najpierw wykonuje ją na kandydacie, następnie waliduje wynik i dopiero publikuje nowy dokument. Można w jednej grupie tworzyć wzajemnie zależne obiekty albo usunąć drogę wraz z jej zależnościami, niezależnie od kolejności referencji w grupie. Usunięcie samej używanej drogi lub pasa jest odrzucane.

Błąd operacji, enumeracji, referencji lub przepełnienie rewizji pozostawia aktywny dokument i historię bez zmian. Aktualizacja zachowuje ID i typ obiektu. Wersja E1 nie wykonuje automatycznego kaskadowego usuwania: narzędzie musi jawnie zaproponować pełny zakres operacji.

Undo/redo odtwarza całą grupę. Rewizja rośnie również przy cofaniu i ponawianiu; nie jest numerem pozycji na stosie. Wynik pracy na starej rewizji jest odrzucany. Nowa udana edycja po undo usuwa gałąź redo. Historia domyślnie obejmuje ostatnie 128 grup. `ChangeSet` podaje opis, nową rewizję i ID utworzonych, zmienionych i usuniętych obiektów. Zależności przestrzenne i mapy przekształceń dojdą wraz z operacjami geometrii i topologii.

E1 kopiuje katalog obiektów i waliduje cały dokument przy transakcji. Niezmienne obiekty są współdzielone między migawkami. To poprawnościowa implementacja startowa, nie deklaracja wydajności dużych map. E14 obejmuje pomiary, lokalną walidację i ograniczenie kosztu historii; przyszła symulacja korzysta z osobnej zwartej reprezentacji, nie z tego katalogu ani GameObjectów.

## Format mapy

`MapJson.Serialize/Deserialize` obsługuje UTF-8 JSON z nagłówkiem `format: TrafficSim.Map`. E1 wprowadził schemat v1; aktualny zapis E5 ma `schemaVersion: 4` z profilami i metadanymi pasów, odniesieniem przekroju oraz relacjami wewnętrznymi. Szczegóły: [LANES_AND_PROFILES.md](LANES_AND_PROFILES.md). Zalecane rozszerzenie: `.trafficsim.json`. DTO są jawne, niezależne od klas domeny i Unity. Encje są sortowane po ID, a kolejność segmentów i pasów zachowana.

Serializator pochodzi z biblioteki standardowej .NET: [DataContractJsonSerializer](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.serialization.json.datacontractjsonserializer). Nie dodano zależności pakietowej. Konstrukcja domeny po odczycie ponownie weryfikuje wszystkie dane i referencje.

`MapSchema.Upgrade` stanowi jawny punkt migracji. E2 migruje v1 do v2 przez dodanie domyślnego obszaru 2048 × 2048 m, a E3 migruje v2 do v3 przez dodanie zerowego profilu wysokości z zachowaniem XYZ osi. Aktualny format wymaga obu pól. Nieobsługiwane wersje są odrzucane zamiast pozornego wczytania z utratą danych. Fixture v1 pozostaje regresją. Nie istnieje historyczny format v0, więc nie dodano fikcyjnej migracji.

E5 migruje v3 do v4 przez jawne domyślne ustawienia pasów i przekroju, bez zmiany ich ID. Fixture v3 sprawdza zachowanie istniejących połączeń. Edycja geometrii i wysokości zachowuje nowe profile oraz relacje; dopiero świadoma edycja przekroju może usuwać odwołania, z raportem i wspólnym undo.

`MapJson.Save` zapisuje plik tymczasowy obok docelowego, opróżnia bufor i zastępuje docelowy plik przez `File.Replace` (lub `File.Move` przy pierwszym zapisie). Nie obcina poprzedniej mapy przed ukończeniem serializacji. Błąd otwarcia mapy w `RoadEditorApplication.OpenMap` zachowuje dotychczasową sesję i historię. Zapis nie zapisuje stosów undo/redo. Autosave, kopie odzyskiwania, raporty błędów UI, limity wejścia oraz polityka nieznanych pól należą do E13. Build Windows jest sprawdzany w E3; IL2CPP i stripping wymagają odrębnej weryfikacji przy wyborze backendu wydania.

## Weryfikacja

`TrafficSim.Tests.DocumentTests` obejmuje 28 przypadków EditMode: fixture pierwszego schematu, zapis i odczyt, precyzję `double`, źródła i statusy danych, referencje, kolejność pasów, transakcje, historię, stare rewizje, limity historii, przepełnienie i błędne pliki. Fixture `Assets/TrafficSim/Tests/Fixtures/map-v1.json` zawiera dwie drogi, cztery pasy, dwa połączenia i regułę 50 km/h. To stała regresja produktu, nie mapa startowa gracza.

Raporty i pliki tymczasowe trafiają do `.agent-work/`. Testy nie uruchamiają się przez Git hooks. Do ponownego sprawdzenia po zmianach tego rdzenia można użyć Unity Test Runner → EditMode → `TrafficSim.Tests.DocumentTests`.

Sesję sprawdzono również w Play Mode: start pustej mapy, otwarcie fixture, transakcja i undo/redo, zapis, ponowne otwarcie oraz zachowanie sesji przy błędzie odczytu. Weryfikacja nie wymaga dodatkowego komponentu diagnostycznego w scenie.

Aktualizacja E10.1: format v14 dodaje rodzaj Limit/End, opcjonalny kierunek i osobne przesunięcia grafiki istniejącego SpeedLimit. Migracja v13 zachowuje dawne oba kierunki bez przebudowy mapy. [Kontrakt reguł i obsługa](SPEED_SIGNS.md).

Aktualizacja E10.2: format v15 zapisuje Junction.Controls z ID wlotu/pasa, pierwszeństwem i pozycją linii zatrzymania. Migracja v14 dodaje puste reguły bez zmiany geometrii. [Pierwszeństwo i zatrzymanie](JUNCTION_TRAFFIC_CONTROLS.md).
