# E2 — mapa, kamera i wskazywanie

Otwórz `Assets/TrafficSim/Scenes/RoadEditor.unity`, uruchom Play Mode i kliknij wolny obszar zakładki Game. W małym oknie rozwinięty panel jest przewijany kółkiem. Ten dokument opisuje nawigację E2. Od E3 podstawowe budowanie dróg i aktualny panel opisano w [ROAD_GEOMETRY.md](ROAD_GEOMETRY.md).

Panel E2 to wstępny interfejs funkcji produktu, nie docelowy projekt UI. Użytkownik zaakceptował działanie, ale wymaga w E12 uproszczenia: ikony, zakładki, kontekstowe właściwości i opisy po najechaniu zamiast stałej ściany tekstu. Kolejne etapy nie powinny dokładać kolejnych długich instrukcji do tego panelu.

## Sterowanie

| Wejście | Działanie |
|---|---|
| WASD / strzałki | Przesuwanie względem widoku |
| Shift | Czterokrotnie szybsze przesuwanie |
| Shift+klik / Shift+obrys | Dodanie dróg do zaznaczenia; bez Shift zastąpienie wyboru |
| Środkowy przycisk myszy | Przeciąganie mapy |
| Kółko nad mapą | Zoom utrzymujący punkt pod kursorem |
| Q / E | Obrót w poziomie |
| V | Przełączenie widoku skośnego i z góry |
| T | Widok z góry |
| R | Domyślna skala i orientacja, wysokość 0, środek mapy |
| Home | Środek mapy bez zmiany skali i orientacji |
| LPM | Zaznaczenie punktu |
| F | Wycentrowanie zaznaczenia |
| Escape | Odznaczenie |
| G | Widoczność siatki |
| H | Przyciąganie wskazywanego punktu do siatki 5 m; domyślnie włączone |

Wprowadzanie liczb w panelu blokuje skróty kamery; kliknięcie mapy zwalnia fokus pola. Najpierw sprawdzane jest UI, dopiero potem świat. Przeciąganie rozpoczęte na panelu nie przesuwa kamery. Po poprawkach E5 siatka widoku ma stały krok 5 m, taki sam jak przyciąganie; zoom nie zmienia tego kroku. Można przyciągać przy ukrytej siatce. Na granicy mapy punkt jest ograniczany do jej obszaru.

Pole „Nowe punkty Y” ustawia wysokość swobodnego początku nowej drogi. Podnoszenie i kontynuacja istniejącej drogi go nie zmieniają. Wybieranie, obrys i przeciąganie zaczepów działają na wszystkich wysokościach. Domyślnie wyłączony filtr budowania może ograniczyć wyłącznie cele przyciągania podczas budowania do ±1,5 m od ustawionego poziomu. Kolejne punkty krzywej są wskazywane na płaszczyźnie wysokości jej końca. Page Up/Down pozostają do narzędzia wysokości w E9.

Po poprawce wizualnej E4 poziom edycji nie przestawia kamery. Siatka odniesienia pozostaje na gruncie Y=0; podniesienie wybranej drogi nie unosi jej razem z siatką. Jawne F centruje widok na wysokości zaznaczonego obiektu, a Home/R na mapie. Widok V pokazuje poglądowe podpory i cienie oraz miarkę wysokości zaznaczenia. Szczegóły ograniczeń podpór: [ROAD_BUILDING.md](ROAD_BUILDING.md).

Rozmiar X/Z zmienia się przy zachowaniu środka obszaru. Operacja ma undo/redo przez przyciski „Cofnij” i „Ponów”. Zmniejszenie mapy nie usuwa zawartości dokumentu. Bieżący panel przyjmuje wymiary od 8 do 100 000 000 m — górny limit nie oznacza przetestowanej wydajności takich map. Sesja Play Mode jest tymczasowa; nie ma jeszcze interfejsu zapisu mapy na dysk.

## Implementacja i granice

- `MapArea` przechowuje granice w dokumencie. Format v2 zapisuje je jawnie. Odczyt v1 migruje obszar do domyślnego kwadratu 2048 × 2048 m; ID, rewizja, geometria i referencje pozostają zachowane. Brak granic w v2 jest błędem. Fixture v1 pozostaje regresją.
- `EditHistory.ResizeMap` jest transakcją zmiany obszaru. Cofanie i ponawianie zachowuje granice także w innych transakcjach. `ChangeSet.AreaChanged` pozwala odróżnić tę zmianę od zmian obiektów.
- `WorldFrame` przelicza metryczne `double` dokumentu na lokalne `float` widoku. Po przekroczeniu 4096 m względem początku przesuwa go w krokach 512 m i emituje `OriginChanged`. Kamera, podłoże i siatka przeliczają lokalne pozycje. Przyszłe widoki muszą korzystać z tego samego adaptera; samodzielne przypisanie dalekiego `Transform.position` nie zapewnia precyzji.
- `IHeightField` / `FlatHeightField` stanowi punkt odpytywania podłoża. Obecne podłoże ma wszędzie wysokość 0. Wskazywanie aktywnego poziomu jest przecięciem promienia z płaszczyzną; trafianie w przyszły nierówny teren wymaga adaptera powierzchni.
- `SpatialIndex<TKey>` jest rzadkim indeksem komórek X/Z, z dokładnym filtrem obwiedni 3D. Wstawienie i usunięcie aktualizuje tylko komórki danego obiektu. Bardzo długie obiekty i duże zapytania mają ścieżkę bez tworzenia milionów komórek.
- `RoadSpatialIndex` synchronizuje obwiednie danych osi i szerokości pasów po zmianie migawki dokumentu. Aktualizuje zmienione drogi i usuwa stare wpisy. To konserwatywna faza wyszukiwania kandydatów, nie dokładna geometria nawierzchni. Przegląd katalogu przy zmianie dokumentu pozostaje kosztem startowej implementacji; optymalizacja dużych map jest w E14.
- `WorldPicker` daje widokom rejestrację obwiedni i dokładnego testu promienia, z referencją właściciela, opcjonalnego pasa oraz rodzajem celu. Najpierw ogranicza wybór do najbliższej warstwy (0,5 m różnicy wysokości wzdłuż promienia), aby niższe ukryte uchwyty nie przejmowały kliknięć przez wiadukt. W obrębie warstwy priorytet to uchwyt → pas → droga → pozostały obiekt; w ramach rodzaju najbliższe trafienie, następnie ID. Sama obwiednia nie staje się trafieniem. Na pustej mapie wybierany jest punkt, nie niewidoczna droga z dokumentu.
- `MapGridView` generuje jeden przycięty do mapy czworokąt i materiał siatki z antyaliasingiem. Faza linii liczona jest względem początku dokumentu, więc przesunięcie początku świata nie przesuwa siatki. Obiekty Mesh i Material istnieją tylko podczas pracy aplikacji i są zwalniane po jej zakończeniu.
- Akcje kamery znajdują się w mapie `Editor` istniejącego `InputSystem_Actions.inputactions`; zachowano mapę `UI` i GUID assetu. Usunięto nieużywaną szablonową mapę `Player`. Aplikacja korzysta z własnej instancji akcji, którą wyłącza wraz z komponentem. Przyjęto domyślny, znormalizowany scroll Input System 6.7.

Nie dodano pakietów, edytorowych narzędzi diagnostycznych ani scen demonstracyjnych. Kod roboczy i raporty są w `.agent-work/`. `Core`, `Geometry`, `Network`, `Commands` i `Persistence` pozostają niezależne od Unity; jedynie adaptery i aplikacja odwołują się do silnika.

## Weryfikacja wykonana

- Testy E1: 28 przypadków, zaliczone po zmianie formatu. `WorldSpaceTests`: 6 przypadków dotyczących migracji, granic i historii, precyzji początku, indeksu, aktualizacji obwiedni i priorytetów wskazań; zaliczone. Nie uruchamiano ponownie testów vendorów.
- Play Mode: inicjalizacja sceny, działająca siatka i UI, blokowanie mapy pod panelem i dostępność wolnego obszaru, zoom w obu widokach oraz przeniesienie początku przy współrzędnych ±10 000 000 m bez zmiany dokumentu.
- Zmierzony błąd utrzymania kotwicy zoomu: 0 m w widoku z góry i około 0,00037 m w widoku skośnym. Błąd wskazania środka po przejściu do odległego punktu: około 0,00174 m. To kontrola konkretnego przypadku, nie dowód precyzji wszystkich przyszłych map i geometrii.
- Panel sprawdzony w małym oknie Game; pełna ocena wygody pozostaje do użytkownika. Nie tworzono dróg ani złożonych węzłów w ramach testów E2. Build Windows pozostaje zaplanowany w E3.

## Ręczny odbiór użytkownika

1. Sprawdź WASD, Shift, przeciąganie ŚPM i zoom pod kursorem. Oceń szybkość i kierunki sterowania.
2. Obróć Q/E, przełącz V/T, zaznacz punkt LPM i użyj F. R powinno odtworzyć widok domyślny.
3. Przyciąganie H startuje włączone, z krokiem 5 m. Wyłącz siatkę G i obserwuj współrzędne przy przesuwaniu myszy — powinny nadal zmieniać się co 5 m. G pokazuje siatkę o tym samym kroku, niezależnie od zoomu.
4. Przewiń panel, zmień wymiary np. na 400 × 300 m i zastosuj. Sprawdź granicę mapy oraz „Cofnij”/„Ponów”.
5. Wpisz liczbę w polu i sprawdź, że klawisze nie przesuwają kamery podczas edycji. Kółko nad panelem powinno przewijać panel, a nie przybliżać mapę.
6. Jeśli coś jest niewygodne lub nie działa, podaj skrót i widok oraz ewentualny komunikat konsoli. Klikanie rzeczywistych dróg/pasów i zachowanie na mostach będzie sprawdzane po dodaniu tych obiektów.

Aktualizacja E9.3: opcjonalny widok poziomu ma własne Y, ukrywa wyższe powierzchnie/cienie i filtruje kliknięcie oraz obrys w paśmie ±1,5 m. Nie zmienia wysokości budowania, kamery ani siatki. Podpory są rozmieszczane poza drogami, a profil pokazuje przecinane powierzchnie i wymaganą przestrzeń. [Obsługa i ograniczenia](BRIDGE_STRUCTURES.md).
