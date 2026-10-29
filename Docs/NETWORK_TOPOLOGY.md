# E6 — topologia, podział/scalanie i kompilacja sieci

Aktualizacja E9.2: kompilator **10**, format mapy **v13**. Pozioma stacja jest niezależna od dogęszczenia pionowego, a geometria pasów i prześwity korzystają z dodatkowych próbek ekstremów/krzywizny profilu. Fingerprint zawiera także tryb i surowe styczne. [ROAD_ELEVATION_PROFILES.md](ROAD_ELEVATION_PROFILES.md).

Aktualizacja E9.1: kompilator **9**, format **v12**. `CompiledLane.Physical` eksportuje parametry, a fingerprint uwzględnia profile wszystkich dróg, także niedrogowych powierzchni będących przeszkodą. Kolizje przestrzeni dróg są ostrzeżeniem szkicu i błędem kontroli gotowości. [ROAD_CLEARANCE.md](ROAD_CLEARANCE.md).

Aktualizacja E8.3b: kompilator **8**, format mapy **v11**. Niekołowa obwiednia zachowuje te same ID odcinków/pasów i dokładnie kolejne kontynuacje. Szerokości wynikają z odsunięć po normalnej, a długości z rzeczywistych krzywych. [Kształt obwiedni](ROUNDABOUT_SHAPES.md).

Aktualizacja E8.2: kompilator **7**, format mapy **v10**. Każdy pas obwiedni ma własną geometrię i ciągłość; jawne relacje zmian pasów respektują blokady i długość okna. Snapshot eksportuje także wydzielone pasy omijające oraz pasy obwiedni przecinane przez lokalne wjazdy/wyjazdy. Nie rozstrzyga to jeszcze pierwszeństwa w przyszłej symulacji. [Ronda wielopasmowe](MULTILANE_ROUNDABOUTS.md).

Aktualizacja E8.1: kompilator 6 dodał zamkniętą obwiednię ronda, role lokalnych ruchów oraz wielokonturowe wyspy/pierścienie. Trasa korzysta z rzeczywistych pasów obwiedni. [Rondo jednopasmowe](ROUNDABOUTS.md).

Aktualizacja E7.5: wersja kompilatora **5** dodaje `CompiledJunctionIsland` oraz ograniczenie dostępu krawędzi przejazdu przez wyspę przejezdną. Tory zablokowane wyspą nie tworzą krawędzi; ID i autorskie krzywe pozostają w dokumencie. Snapshot zawiera światowe kontury wysp i uwzględnia je w fingerprintcie, bez bibliotek wielokątów i renderingu. Format zapisu to **v8**. [Wyspy i kompaktowe przekroje zaczepów](JUNCTION_ISLANDS.md); [ręczne przejazdy i transakcje](JUNCTION_EDITING.md).

E7.4 dodał [automatyczne cięcia i skrzyżowania](AUTOMATIC_JUNCTIONS.md) podczas budowania. `JunctionEditPlan.Remapping` udostępnia mapowanie zachowanych odcinków, pasów i stacji, a wszystkie przecięcia operacji są publikowane jedną komendą historii. E7.5 zachowuje ten mechanizm.

E5 zaakceptowano i zapisano w commicie `0b4c0a5d`, a E6 w `eb00fe8`. E6 wykorzystuje zaczepy pasów, zapisane `LaneConnection`, relacje Merge/Split/LaneChange oraz wspólne ramy końców dróg. Nie tworzy drugiego sposobu łączenia. Aktualizacja E7.1: [T_JUNCTIONS.md](T_JUNCTIONS.md) opisuje ruchy skrzyżowania w snapshotcie, wersję kompilatora 2 i mapy v5. Poniższy opis pozostaje kontraktem bazowym E6.

Kierunek dalszego E7: [JUNCTION_DESIGN.md](JUNCTION_DESIGN.md). Wspólny edytowalny model nieregularnych wlotów, regionów i wysp zachowa tę samą granicę kompilacji. Gotowe T/X i ronda mają korzystać z tych samych pasów i przejazdów; nie tworzą osobnej logiki ruchu.

## Obsługa i ręczny odbiór

1. **Shift+klik** dodaje drogę do zaznaczenia. **Shift+obrys** zachowuje poprzedni wybór i dodaje drogi przecinające nowy obszar. Bez Shift wybór jest zastępowany. Każda operacja wyboru ma własne undo/redo. Shift+przeciągnięcie kotwicy nadal przesuwa wspólne połączenie; sam klik z Shift niczego nie przestawia.
2. Zaznacz pochyloną drogę. Pole poziomu Y pokazuje **—**, a tooltip podaje zakres wysokości. To prawidłowe dane o zmiennej wysokości, a nie NaN w mapie. Wpisanie liczby poziomuje zaznaczone drogi według dotychczasowej zasady. Opuszczenie pustego/mieszanego pola nie wpisuje zera.
3. W **Parametrach drogi** kliknij **Podziel tutaj** po zaznaczeniu jednego odcinka kliknięciem w jego wnętrzu. Powstają dwa odcinki i połączenia aktywnych pasów; krzywa, profile oraz reguły zachowują położenie. Minimum to 1 m po obu stronach. Podział samego czubka pasa o szerokości poniżej 0,1 m jest blokowany.
4. Zaznacz te dwa odcinki z Shift i wybierz **Scal dwa**. Aktywny odcinek zachowuje ID. Wspólny koniec znika, a reguły i połączenia zewnętrzne pozostają. Sprawdź też Ctrl+Z/Y dla obu operacji. Różne liczby/typy pasów lub odgałęzienie we wspólnym końcu wymagają innych narzędzi, więc nie są scalane.
5. Rozwiń **Sieć i diagnostyka**. **Sprawdź szkic** kompiluje sieć i raportuje otwarte końce jako ostrzeżenia. **Gotowość sieci** traktuje je jako błędy. **Szczegóły** rozwijają pierwsze 30 komunikatów. Po zmianie mapy raport jest oznaczony jako nieaktualny; nie przelicza się w każdej klatce.
6. Dwie zgodne, połączone drogi powinny dawać osiągalność pasów w dozwolonych kierunkach. Otwarte końce szkicu są normalne. Zamknięta pętla może przejść kontrolę gotowości. Źródła i ujścia, które zalegalizują wybrane otwarte granice, są zakresem E11.

## Uzgodnienie planu z aktualnym edytorem

- Zaczep pasa jest jedynym domyślnym celem dołączania do istniejącej drogi. Stare cele „koniec/węzeł osi” i „oś drogi” nie konkurują już z nim i nie omijają kontroli kierunków. Swobodne punkty, siatka i punkty bieżącego ciągu pozostają dostępne. Jawna kontynuacja C nadal kopiuje przekrój końca.
- Węzeł osi I i podział drogi to różne operacje. I dodaje uchwyt do tej samej osi; **Podziel tutaj** tworzy dwa obiekty dróg z jawnym połączeniem pasów.
- Kończenie drogi w środku innej drogi wymaga podziału oraz geometrii skrzyżowania. Automatyka tego przypadku pozostaje w E7. Nie przywracamy wcześniejszego snapu do osi jako pozornego połączenia ruchu.
- Istniejące przeciąganie zaczepów zostanie w E7 rozszerzone o ruchy wewnątrz skrzyżowania, zamiast implementowane od nowa.
- Kontrola gotowości E6 dotyczy topologii i danych geometrycznych. Nie zastępuje przyszłych zasad skrzyżowań, prześwitów, maksymalnych nachyleń, sterowania ruchem ani scenariusza symulacji.

## Niezależny model odczytu

`NetworkCompiler` i `NetworkSnapshot` należą do `TrafficSim.Network` z `noEngineReferences`. Wynik nie zawiera GameObjectów, komponentów, scen ani edytowalnych kolekcji dokumentu. Zachowuje lokalne metryczne double oraz `MapCoordinates`, aby przyszły import i pomiary miały ten sam układ odniesienia.

- Stabilne ID dróg/pasów są mapowane na zwarte indeksy. Drogi są porządkowane po ID, pasy według rzeczywistego przekroju, a krawędzie według węzła źródłowego, docelowego, rodzaju i ID źródła.
- `CompiledLane` zawiera geometrię środka pasa, stacje odniesienia, kierunek, dostęp i długość przestrzenną czynnej części. Próbki dla ruchu przeciw osi są odwrócone, ale stacje nadal odnoszą się do osi dokumentu.
- Węzły grafu są pozycjami na pasach, a nie całymi pasami. Powstają przy granicach profili, zakresach relacji i podziale o kroku domyślnie maksymalnie 25 m. To pozwala rozróżnić manewr przed i po danej stacji.
- CSR przechowuje `Nodes`, `Edges` i `Offsets`. Ruch wzdłuż pasa ma rodzaj `Traverse`; jawne przejście przez koniec dróg — `Continuation`; pozostałe rodzaje to `LaneChange`, `Merge` i `Split`. Manewry są dostępne wyłącznie w zapisanych zakresach i prowadzą naprzód zgodnie z kierunkiem jazdy. Geometryczny Merge/Split opisany względem rosnącego s zmienia rolę dla ruchu przeciw osi.
- Zmiana pasa przez cały pas nie daje możliwości cofnięcia się wzdłuż drogi. Dłuższe zakresy LaneChange są podzielone, więc można wykonać kolejne zmiany pasów w kolejnych fragmentach.
- Koszty i `PointOnEdge` uwzględniają przebieg krzywej i interpolację między środkami pasów. `FindPath` jest prostym konsumentem BFS do sprawdzania osiągalności; nie obiecuje najkrótszej ani najszybszej trasy pojazdu. Klasa pojazdu pozostaje taka sama na całej ścieżce.
- Reguły prędkości mają indeks pasa i stację oraz oryginalny `MeasuredValue`; nieznane dane nie stają się zerem. Reguła drogowa jest odwzorowana na pasy, których dotyczy.
- Fingerprint SHA-256 obejmuje wersję kompilatora, krok grafu, układ współrzędnych i wszystkie dane wynikowe w ustalonej kolejności. Nie obejmuje numeru rewizji, aby undo/redo tych samych danych nie zmieniało tożsamości sieci. `SourceRevision` jest dostępne osobno. Zapis/odczyt mapy i zmiana kolejności katalogu encji nie zmieniają fingerprintu ani osiągalności.

Kompilator używa dokładnie zapisanych `LaneConnection`. Sama bliskość geometrii nie tworzy nowego przejazdu. `RoadPorts` pomaga raportować styki bez zapisanego połączenia, ale nie naprawia dokumentu podczas kompilacji.

## Diagnostyka i zapis

Raport ma stabilne kody, poziomy Info/Warning/Error i odniesienia do encji/pasa. Sprawdza geometrię, granice mapy, pozycję i styczną połączeń, zajęte zaczepy, różnice szerokości, brakujące połączenia, otwarte końce, odłączone słabe składowe grafu oraz reguły poza drogą lub na nieczynnych pasach. Kilka składowych może być zamierzone; ich liczba sama nie blokuje gotowości.

Błędna geometria lub odwołania nie dają używalnego snapshotu. Otwarte granice mogą mieć snapshot szkicu, ale `ReadyForSimulation=false`. Zwykły `RoadEditorApplication.SaveMap(path)` zapisuje szkic. Opcja `requireSimulationReady=true` sprawdza gotowość przed zapisem i nie narusza istniejącego pliku przy odrzuceniu. Osobny interfejs plików, autosave i odzyskiwanie pozostają w E13.

Snapshot i raport są buforowane tylko dla bieżącej niezmiennej instancji dokumentu. Każda edycja, podział/scalenie, undo/redo i otwarcie nowej mapy unieważniają wynik. Kompilacja niczego nie zapisuje do sceny ani do mapy.

## Podział i scalanie bez utraty odniesień

`RoadTopologyChange` jest kompletną propozycją transakcji z upsertami, usunięciami, wyborem po operacji oraz `RoadStationRemap`. Jest przypięta do źródłowej migawki i nie może zostać zastosowana do zmienionego dokumentu. Publikacja przechodzi przez zwykłe `EditHistory`, z jedną operacją undo/redo.

Podział używa dokładnego de Casteljau, bez aproksymowania osi prostymi. Lewa część zachowuje ID drogi i pasów; prawa otrzymuje nowe ID. Połączenia na pierwotnym początku/końcu są przenoszone, a w nowym styku powstają pary kierunkowe czynnych pasów. Klucze szerokości i wysokości są ograniczane do części i przeliczane na lokalne stacje. Relacja Merge przechodzi do części zawierającej jej zakończenie, a Split do części zawierającej jej początek; LaneChange może zostać rozdzielona. Fragment całkowicie nieczynnego pasa zachowuje ID w danych przekroju i profil zerowy, lecz nie dostaje portów ani pasów w snapshotcie.

Scalanie obsługuje wszystkie cztery kombinacje początku/końca przez odwrócenie osi, kolejności i kierunków pasów, granic, kluczy i relacji. Nie wymusza zgodności różnych przekrojów. Wymaga pełnych połączeń czynnych par oraz braku dodatkowego odgałęzienia w usuwanym styku. Pozostawia segmenty krzywej, zamiast zastępować je jedną nową krzywą. Parametry o znaczeniu dla ruchu i oznakowania muszą się zgadzać. Szerokości nominalne muszą być równe; jeśli różnią się wyłącznie statusem/źródłem, wynik jest `Inferred` i zachowuje oba pochodzenia w `Source` z prefiksem `merged-width-v1|` i długościami tekstów (−1 oznacza null). Nie wybiera jednego źródła po cichu.

Istniejący zakotwiczony obiekt to obecnie `SpeedLimit`. Zachowuje ID, wartość, status i źródło, a zmianie podlegają droga, pas i stacja. Dodatkowy klucz wysokości przy zakotwiczonej regule chroni jej położenie 3D przed błędem ponownego próbkowania długości krzywej. Remapping jest publicznym punktem przenoszenia przyszłych znaków, detektorów i innych kotwic; nie dodano pustych typów tych obiektów. Cała mapa zachowuje współrzędne, obszar i format v4 — nie wprowadzono nowego kształtu DTO.

## Weryfikacja i granice

Zaliczono 162 przypadki testowe. Testy obejmują CSR i osiągalność bez sceny, kierunki i zakresy manewrów, pętlę gotową topologicznie, brak automatycznego łączenia bliskich dróg, klasy pojazdów, deterministyczność i zapis/odczyt, długości krzywych, niepoprawne połączenia, reguły i pochodzenie szerokości. Podział/scalanie sprawdzono z taperami, całkowicie nieczynnymi częściami, krzywą i regułą prędkości 3D, zewnętrznymi połączeniami, odwróconymi osiami oraz undo/redo i nieaktualną propozycją.

W Play Mode sprawdzono Shift+klik i Shift+obrys wraz z historią, „—” i brak zmiany mapy po opuszczeniu mieszanego pola, podział i scalenie przez kontroler, odrzucenie starego snapshotu oraz zapis szkicu i ochronę pliku przy odrzuconej gotowości. Uruchomiono rzeczywisty przycisk „Sprawdź szkic” i obejrzano panel w Game View. Tymczasowe mapy, skrypty i zrzuty nie trafiają do Assets ani do Git. Nie wykonywano buildu Windows ani rozbudowanych układów skrzyżowań.

Pierwsza implementacja kompiluje na żądanie, z limitami 200 tys. kroków na drogę, 2 mln węzłów i 4 mln krawędzi. Złożoność i czas dużych map wymagają pomiarów E14. Dopasowanie szerokości, kontrola geometrii i próbkowanie mają tolerancje numeryczne; nie są walidatorem polskiej organizacji ruchu. Następny E7 to skrzyżowania T/X i formalne dołączenie do wnętrza drogi.

Aktualizacja E10.1: kompilator v11 eksportuje kierunkowe kotwice Limit/End oraz wynikowe SpeedSections; zakresy przechodzą zwykłe kontynuacje, a zatrzymują się na węzłach. WithAnchor zachowuje rodzaj, kierunek i przesunięcia grafiki; scalenie z odwróceniem osi odwraca kierunek reguły. Dane wizualne nie zmieniają fingerprintu sieci. [Semantyka i ograniczenia](SPEED_SIGNS.md).

Aktualizacja E10.2: kompilator v12 eksportuje JunctionControls i JunctionPrecedence. Kontrola linii idzie po zapisanych połączeniach dojazdu, reguły pasów nadpisują cały wlot, a PriorityIsLane wskazuje rzeczywiste pasy obwiedni ronda. Reguły i blokady zachowują tożsamość przy przebudowie. [Kontrakt i granice](JUNCTION_TRAFFIC_CONTROLS.md).
