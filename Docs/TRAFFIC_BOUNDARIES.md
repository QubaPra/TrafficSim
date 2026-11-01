# E11 — końcowe punkty ruchu

Stan: zaimplementowano; 24/24 testy modułu, 468/468 pełnej regresji i kontrola Play Mode (pola, wybór końców, wagi, dostępność/ścieżka, historia, zapis/odczyt, wybór znacznika, usuwanie samego punktu, poziomy i floating origin). Etap zaakceptowany przez użytkownika. Sygnalizację E10.4 zaakceptowano i zapisano w `e21d5d5`. Kotwice pomiarów odłożono do symulacji zgodnie z decyzją użytkownika.

## Obsługa

W nowym UI wybierz **Elementy → Punkty ruchu** i wskaż koniec odcinka. Kierunki czynnych wolnych pasów automatycznie ustalają rolę startu/celu. Jedna wspólna **Waga start/end** dotyczy całego punktu. Na jednokierunkowej drodze UI nadaje wagę tylko istniejącej roli, a drugiej zapisuje 0; na dwukierunkowej oba kierunki korzystają z podanej wartości. Edycja zachowuje ID i nazwę punktu. Starszy panel nadal pozwala odczytywać/edytować niezależne wagi istniejących danych.

Na końcu każdego obsługiwanego pasa leży kółko: zielony **+** oznacza źródło, niebieski **−** cel. Waga 0 przyciemnia symbol; nieprawidłowy punkt jest czerwony. Kółka są jedynie częściami jednego widoku i wskazują jeden `TrafficBoundary`, ze wspólną edycją, usuwaniem i historią. Nie tworzą osobnych encji ani dodatkowych wag. Nie mają minimalnego rozmiaru ekranowego; ich rozmiar dopasowuje się do szerokości pasa. Zaznaczenie obejmuje wszystkie kółka punktu.

Punkt może leżeć na wolnym końcu zwykłej drogi albo zewnętrznym końcu wlotu skrzyżowania/ronda. Wewnętrzne końce wlotów i obwiednia ronda są wykluczone. Przy częściowym podłączeniu obejmuje tylko wolne czynne pasy; pas z kontynuacją nie staje się spawnem/ujściem. Kliknięcie dowolnego kółka otwiera wspólne właściwości, a Delete usuwa cały punkt bez usuwania drogi.

Pola **Nazwa**, **Waga źródła** i **Waga celu** zatwierdzają się po Enter lub opuszczeniu pola, bez przycisku zastosowania. Waga jest względna, 0–1 000 000: źródło 10 wobec źródła 1 oznacza dziesięciokrotnie większy udział w przyszłym generowaniu. Waga dotyczy całego punktu i nie mnoży się przez liczbę pasów. Waga celu określa atrakcyjność miejsca docelowego; normalizacja pomija nieosiągalne cele i cele z wagą 0. Punkt z obiema wagami 0 pozostaje deklarowanym końcem sieci, ale nie bierze udziału w wyborze podróży. Nie są to pojazdy na godzinę. Łączny popyt i jego zmienność w czasie będą własnością przyszłego scenariusza.

**Sprawdź dostępność** kompiluje sieć i pokazuje osiągalne cele oraz ich względne udziały dla samochodów. Pełna diagnostyka jest w panelu sieci. Nie uruchamia to aut. Brak źródeł, brak celów, nieosiągalne ujście oraz nieprawidłowy punkt są ostrzeżeniami szkicu i błędami gotowości. Nieprawidłowy szkic nadal można zapisać i otworzyć. Ręczna sygnalizacja nadal osobno zgłasza brak automatycznego programu przed symulacją.

## Trwałe dane i topologia

`TrafficBoundary` przechowuje stabilne ID, drogę, koniec osi, nazwę i dwie wagi. Wolne czynne pasy i ich role są wyprowadzane z kierunków oraz zapisanych połączeń, bez GameObjectów. Punkt na częściowo podłączonym końcu korzysta tylko z pozostałych wolnych pasów. Nie przejmuje ruchu pasa mającego kontynuację. Uprawnienia klas pojazdów nadal obowiązują, w tym na wydzielonych pasach.

Podział i automatyczne przecięcie zachowują punkty na zewnętrznych końcach, remapując drogę oraz koniec. Scalanie z odwróceniem osi zachowuje fizyczne położenie, ID i wagi. Operacja, która umieściłaby punkt wewnątrz scalonego odcinka lub usunęła jego koniec, jest odrzucana atomowo. Usuń/przenieś taki punkt przed scalaniem. Przebudowa dojazdu przesuwa jego znacznik wraz z rzeczywistym końcem; usunięcie drogi usuwa jej punkty w tej samej transakcji.

Podłączenie dalszej drogi nie kasuje punktu ani wag. Jeśli nie zostaną żadne wolne pasy, punkt staje się nieprawidłowy i wymaga usunięcia lub odtworzenia na nowym końcu. Nie przenosimy go automatycznie przez rozgałęzienia, bo nie wiadomo, który nowy koniec użytkownik zamierzał wybrać.

## Kontrakt przyszłej symulacji

Snapshot `TrafficBoundaries` udostępnia pozycję i rzeczywiste indeksy pasów wejściowych/wyjściowych. Zadeklarowane poprawne granice pokrywają otwarte porty tych pasów, więc nie są zgłaszane jako brak kontynuacji. Nie tworzą sztucznych krawędzi ani połączeń między odległymi punktami.

`TrafficSources(vehicle)` daje względne udziały źródeł dostępnych wybranej klasie. `ReachableTrafficDestinations(source, vehicle)` przechodzi rzeczywisty graf i normalizuje wagi tylko osiągalnych, innych celów. Klasa dostępu musi pozostać spójna przez całą trasę, również gdy sprawdzamy dostępność dowolnej klasy. `FindTrafficPath(source, destination, vehicle)` zwraca kontrolną ścieżkę grafu. To BFS do kontroli łączności, nie docelowy planer najkrótszego czasu przejazdu. Nie ma jeszcze losowania pojazdów, kolejek emisji, sprawdzania miejsca na fizyczny pojazd ani ruchu samochodów.

Format mapy **v18** migruje v17 do pustej listy punktów, zachowując całą starszą infrastrukturę. Kompilator **v15** eksportuje granice i uwzględnia ich ID, kotwice oraz wagi w fingerprintcie. Nazwa punktu i skala wizualnego znacznika nie zmieniają fingerprintu.

Detektory, liczniki przejazdów, prędkości, czasy podróży i kolejki pomiarowe są odłożone do etapu symulacji. Nie dodano dla nich encji, panelu ani pustego modułu. Strefy podróży i generatory w środku odcinka również pozostają rozszerzeniami. Następny etap po odbiorze E11: E12 — uporządkowanie interfejsu i wygody edycji.


## Korekta wspólnego punktu wielopasowego (E12)

`TrafficBoundaries.WithWeight` jest wspólną fabryką parametrów nowego UI: role wyprowadza przez `Describe`, a nie przez zgadywanie z liczby pasów. Naprawiono odrzucanie jednokierunkowych końców spowodowane dodatnimi wagami nieistniejących ról. Pozostawiono dotychczasowy format danych oraz diagnostykę nieprawidłowych wczytanych punktów.

W przyszłej symulacji losowanie dotyczy punktu, nie jego kółek/pasów: źródło ma jeden udział w popycie, cel jeden udział w wyborze podróży. Pas emisji należy dobierać spośród pasów dostępnych klasie pojazdu, osiągających wybrany cel i mających fizyczne miejsce na pojazd. Cel to zbiór dopuszczalnych pasów końcowych; plan trasy nie może z góry wymuszać jednego konkretnego pasa tego punktu. Nie należy mnożyć popytu ani atrakcyjności celu przez liczbę pasów. Niniejszy krok nie implementuje emisji ani symulacji pojazdów.

Weryfikacja korekty: 30 przypadków modułu, w tym wspólna waga obu końców dwupasowej drogi jednokierunkowej, dostępność celu wyłącznie drugim pasem dla samochodów, wspólny wybór obu kółek, zapis/odczyt oraz remap zewnętrznego punktu przy przebudowie wlotu. Bez odtwarzania scenariuszy interakcyjnych w Play Mode.


### Częściowe podłączenie końca dwukierunkowego

Podłączenie ostatniego wolnego pasa jednej roli nie unieważnia punktu, jeśli na tym samym końcu pozostały wolne pasy drugiej roli. Zapisane wagi i ID pozostają zachowane, natomiast snapshot eksportuje efektywną wagę 0 dla roli bez wolnych pasów. Dzięki temu cofnięcie/odłączenie przywraca dotychczasową wagę bez odtwarzania punktu, a wybór źródeł/celów nie uwzględnia podłączonych pasów. UI pokazuje wagę faktycznie dostępnej roli. Nie zmienia to diagnostyki całkowicie zajętego końca ani błędnej wagi roli, której kierunek w ogóle nie istnieje w przekroju. Kompilator v18 rozróżnia tę semantykę; format mapy pozostaje v20.


Korekta pełnego podłączenia: transakcja edycji usuwa wspólny punkt, gdy jego ostatni wolny pas otrzyma kontynuację. Częściowe podłączenie zachowuje punkt dla pozostałych wolnych pasów. Undo/redo obejmuje połączenia i usunięcie punktu razem. Wczytane nieprawidłowe szkice nie są automatycznie czyszczone. Ta zasada zastępuje wcześniejsze pozostawianie czerwonego punktu po pełnym przedłużeniu. Weryfikacja: 33 testy modułu, kompilacja i konsola wejścia/wyjścia z Play Mode bez błędów/ostrzeżeń.
