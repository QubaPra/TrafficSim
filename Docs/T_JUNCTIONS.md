# E7.1 — parametryczne skrzyżowanie T

E6 zaakceptowano i zapisano w commicie `eb00fe8`. Obecny T z E7.1 jest checkpointem prototypu, zachowanym wraz z zatwierdzoną zmianą kierunku projektu. Cały E7 pozostaje otwarty. **E7.2 jest już zaimplementowany, do odbioru:** [JUNCTION_GEOMETRY.md](JUNCTION_GEOMETRY.md) opisuje obecny wspólny model, niezależne wloty i powierzchnie poboczy. Następny po akceptacji jest E7.3. Decyzja: [JUNCTION_DESIGN.md](JUNCTION_DESIGN.md). Poniżej opisano obecne działanie, a nie docelowe ograniczenia edytora.

**Historyczny brak, naprawiony w E7.2:** pobocze istnieje na drogach wlotowych, lecz wewnętrzna powierzchnia T ma obecnie tylko biały obrys. Musi otrzymać osobny pas geometrii pobocza i poprawne połączenia w narożnikach. Stałe trzy kierunki, wspólny przekrój oraz blokada geometrii po podłączeniu dróg są również ograniczeniami prototypu do zastąpienia wspólnym edytorem.

## Obsługa i ręczny odbiór

1. W `RoadEditor` / Play Mode wybierz przycisk **T** obok narzędzi dróg. Rozwiń **Skrzyżowanie T**, ustaw przekrój 1+1 albo 2+2, szerokość pasa, promień, długość wlotów, obrót i wspólny poziom Y. Kliknij wolne miejsce. Zielony podgląd pozwala wstawić obiekt; czerwony wyjaśnia powód odrzucenia. Esc wraca do wyboru.
2. Kliknięcie nawierzchni lub któregoś wlotu wybiera całe T. Tory przejazdów są pokazywane tylko dla zaznaczonego skrzyżowania i można je ukryć. Ich strzałki wskazują kierunki ruchu. Zewnętrzne pierścienie są zaczepami do podłączania dróg; wewnętrzne końce są obsługiwane przez ruchy skrzyżowania i nie występują jako wolne cele.
3. Podłącz zwykłą drogę do zewnętrznego zaczepu albo wybierz wlot i użyj **C / Kontynuuj wlot skrzyżowania**. Kontynuacja wybiera wlot najbliższy ostatniemu kliknięciu i kopiuje przekrój, wysokość oraz kierunek jego końca. Parametry geometrii T są dostępne przed podłączeniem zewnętrznych dróg lub zakotwiczonych reguł; po podłączeniu pola są wyłączone. Zmiany pojedynczych wlotów przez panel zwykłej drogi są blokowane, aby nie odrywać ich od obrysu i przejazdów.
4. W **Dozwolonych przejazdach** odznacz ruch i sprawdź tory oraz kompilację sieci. Przełączniki pozostają dostępne także po podłączeniu dróg. Są to konkretne przejazdy między pasami; przy 2+2 inna dozwolona ścieżka i zmiana pasa mogą nadal zapewnić osiągalność celu. Wyłączenie ostatniego przejazdu z/do pasa może dać ostrzeżenie o brakującym ruchu.
5. Sprawdź Ctrl+Z/Y po wstawieniu, zmianie parametrów i zablokowaniu przejazdu. Delete usuwa całe zaznaczone T, jego trzy własne wloty i zależne połączenia/reguły. Drogi dobudowane na zewnątrz pozostają; undo odtwarza cały zestaw wraz ze stabilnymi ID.
6. Użyj **Sieć i diagnostyka → Sprawdź szkic**. Wstawione T ma otwarte zewnętrzne granice, co jest normalnym ostrzeżeniem szkicu. Wewnętrzne pasy powinny mieć przejazdy. Prawidłowe T podniesione do 8 m nie łączy się automatycznie z drogą pod nim na 0 m.

Limity pierwszego wariantu: 1 lub 2 pasy w każdym kierunku, pas 2–5 m, promień od `liczba pasów × szerokość + 7 m` do 100 m, wloty 20–200 m. Początkowe ustawienia: 1+1, 3,5 m, promień 18 m, wloty 30 m i Y=0. Przy 2+2 początkowy promień 18 m również jest dopuszczalny. W tym historycznym wariancie pobocza na wlotach miały po 0,75 m, a brak ich ciągłości wewnątrz węzła uzupełnia E7.2. Obecnie każdy wlot ma osobne ustawienia.

## Model i geometria

`TJunction` jest encją dokumentu. Przechowuje środek, ustawienia, ID trzech własnych dróg wlotowych i listę `JunctionMovement`. Wloty są zwykłymi `Road`, więc zachowują standardowe pasy, zewnętrzne porty, geometrię, oznakowanie oraz kompilację CSR. Ich wewnętrzne końce są chronione przez własność skrzyżowania.

Każdy ruch ma stabilne ID, pas wejściowy, pas wyjściowy, rodzaj Straight/Left/Right, jawną krzywą Béziera i flagę Enabled. Nie jest drogą zastępczą ani zerowej długości połączeniem udającym skręt. Tory zaczynają i kończą się na rzeczywistych środkach pasów oraz mają zgodne styczne. Wszystkie wloty i przejazdy są na tej samej płaskiej wysokości. Minimalny promień toru w tym wariancie wynosi 6 m.

Przy 1+1 powstaje sześć ruchów bez zawracania. Przy 2+2 powstaje osiem: ruchy proste parami odpowiednich pasów, skręty w lewo z pasa wewnętrznego i w prawo z zewnętrznego. Na wlocie dolnym oba pasy mają wyjazd — jeden lewy, drugi prawy. Strzałki wlotowe wynikają z aktualnie dozwolonych ruchów. Zwykłe zmiany pasów na wlotach pozostają odrębnymi relacjami E5/E6.

`JunctionGeometry` wylicza obrys z zaokrąglonymi narożnikami, triangulację nawierzchni oraz białe granice bez linii zamykających otwarte wloty. `PlanarPolygons` pracuje na double w lokalnym układzie obiektu. Obrys i przejazdy są kontrolowane przed publikacją. Renderer odtwarza powierzchnię i tory; nie jest właścicielem danych mapy. Korzysta z istniejącego floating origin i materiałów, bez nowych pakietów.

Wstawianie nie przycina istniejącej drogi i nie udaje automatycznego skrzyżowania. Sprawdzanie miejsca używa indeksu przestrzennego i przecięć powierzchni, z interpolacją wysokości w obszarze przecięcia. Dotyk wlotów jest dozwolony, nakładanie na tej samej wysokości jest odrzucane, a rozdzielone poziomy pozostają niezależne. Przecinanie istniejących dróg oraz dołączanie do ich środka będzie realizowane przez kolejne kroki E7.

## Sieć i konflikty

Kompilator dodaje rodzaj krawędzi `Junction` oraz `CompiledJunctionMovement`. Koszt jest rzeczywistą długością próbkowanej krzywej, a `PointOnEdge` porusza się po jej długości przestrzennej. Nie interpoluje ruchu przez skrzyżowanie linią prostą. Wewnętrzne porty są zajęte przez jawne ruchy skrzyżowania, a nie przez automatyczne dopasowanie najbliższych punktów.

`JunctionConflicts` przecina przybliżone obwiednie ruchu prostokątnego auta 1,8 × 4,5 m na odcinkach próbkowanej krzywej. Wynik zawiera pary ruchów, obszary ograniczające przecięcia oraz zakresy zajętości na obu torach. Rozróżnia przecięcie, scalenie do tego samego pasa oraz wspólny wjazd. Równoległe przeciwne przejazdy proste nie dostają konfliktu tylko dlatego, że należą do tego samego skrzyżowania.

To dane geometryczne pierwszego wariantu, nie reguły pierwszeństwa ani gotowy model kolizji pojazdów. Pierwszeństwo nie jest wywodzone z kąta skrętu, nazwy wlotu ani rozmiaru drogi. Rzeczywiste gabaryty klas pojazdów, reguły przejazdu, oznakowanie i sterowanie zostaną rozwinięte w odpowiednich etapach. Snapshot udostępnia osobne tory i konflikty niezależnie od GameObjectów; dane te uczestniczą w deterministycznym fingerprintcie. Wersja kompilatora wynosi 2.

## Zapis, historia i ograniczenia edycji

Format mapy **v5** dodaje `junctions`, ustawienia T, własność wlotów, stabilne ID, stany przejazdów i ich krzywe. Migracja v4→v5 dodaje pustą kolekcję skrzyżowań, bez zmiany dróg, pasów, reguł ani połączeń. Fixture `map-v4.json` chroni ten kontrakt. Starsze migracje v1→v2→v3→v4 nadal działają. Sam widok, linie podglądu i obszary konfliktów nie są zapisywane w scenie; wynik kompilacji jest wyliczany z dokumentu.

Wstawienie tworzy T i trzy wloty w jednej transakcji. Regeneracja niepodłączonego T zachowuje ID obiektu i wlotów, dopasowuje ID zachowanych pasów i zachowuje stany przejazdów, których para pasów nie uległa zmianie. Po podłączeniu dróg geometria jest chroniona; przełączanie ruchów aktualizuje też oznakowanie wlotowe w tej samej transakcji. Snapshot unieważnia się tak samo jak przy pozostałych edycjach. Usunięcie nie zostawia obiektów osieroconych.

Podział/scalanie zwykłego odcinka pozostają dostępne na drogach dobudowanych do zewnętrznych portów. Nie usuwają własności wlotu ani nie wciągają go przypadkowo do innej drogi. Przesuwanie i dodawanie wlotów, regeneracja z podłączonymi drogami, skrzyżowania X i automatyczne przycinanie sieci są dalszymi zadaniami E7, nie ukończoną funkcją tego kroku.

## Weryfikacja

Zaliczono 183 przypadki testowe. Sprawdzono 1+1 i 2+2 przy różnych obrotach, Y=0/8 m, współrzędne odległe od początku, pola i orientację trójkątów, styczne portów, zakaz nakładania i rozdzielenie wysokości, tory i konflikty, blokowanie ruchu, stabilne ID, deterministyczny zapis/odczyt oraz migrację v4. Testy renderera sprawdzają wybieranie T, brak mutacji dokumentu i sprzątanie po usunięciu obiektów sceny.

W Play Mode przeprowadzono pojedynczy scenariusz: wstawienie myszą, undo/redo całego obiektu, obrót i poziom, zmianę przekroju na 2+2, przełącznik przejazdu, kontynuację jednego wlotu z połączeniem czterech pasów, ochronę parametrów po podłączeniu, Delete i undo, odrzucenie drugiego nakładającego się T oraz zapis/odczyt z niezmienionym fingerprintem. Obejrzano rzeczywisty panel i rendering w Game View. Pliki robocze i mapa tej kontroli są w `.agent-work/` i nie zmieniają pustej sceny startowej.

Nie wykonywano buildu Windows ani złożonych ręcznych układów skrzyżowań. Zmieniona kolejność: E7.2 — wspólny model i powierzchnie/pobocza; E7.3 — ręczne nieregularne wloty; E7.4 — automatyka istniejącej sieci; E7.5 — wyspy; E7.6 — szablony i stabilizacja. T/X będą szablonami wspólnego modelu. Ronda w E8 wykorzystają tę samą bazę.
