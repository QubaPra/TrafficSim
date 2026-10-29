# E11 — końcowe punkty ruchu

Stan: zaimplementowano; 24/24 testy modułu, 468/468 pełnej regresji i kontrola Play Mode (pola, wybór końców, wagi, dostępność/ścieżka, historia, zapis/odczyt, wybór znacznika, usuwanie samego punktu, poziomy i floating origin). Etap zaakceptowany przez użytkownika. Sygnalizację E10.4 zaakceptowano i zapisano w `e21d5d5`. Kotwice pomiarów odłożono do symulacji zgodnie z decyzją użytkownika.

## Obsługa

W trybie Wybierz zaznacz zwykłą drogę, rozwiń **Punkty ruchu**, wybierz **Początek/Koniec** i użyj **+ Punkt ruchu**. Początek i koniec oznaczają końce zapisanej osi, nie kierunek jazdy. Kierunki pasów decydują, gdzie auto może pojawić się i wjechać do sieci, a gdzie dojechać i zniknąć. Na drodze dwukierunkowej jeden punkt może pełnić obie role; na jednokierunkowej zwykle jeden koniec jest źródłem, drugi celem. Punkt wymaga zwykłego dojazdu, nie wewnętrznego odcinka skrzyżowania/ronda.

Zielony **+** oznacza aktywne źródło, niebieski **−** aktywny cel; szare symbole oznaczają wagę 0. Czerwona ramka oznacza nieprawidłowy punkt, np. koniec bez wolnych pasów po podłączeniu następnej drogi. Znacznik i jego łącznik są jedynie grafiką poza końcem drogi; faktyczne kotwice pojawienia/zniknięcia pozostają na końcach pasów. Kliknięcie znacznika otwiera jego właściwości. **Usuń punkt** lub Delete usuwa sam punkt, nigdy drogę. Operacje mają historię Ctrl+Z/Y i zapisują się w mapie.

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
