# E7.3 — ręczna edycja skrzyżowań i podłączonych dróg

Stan: zaakceptowany po poprawkach wydajności i dodawania wlotów, commit `d646e3e`. E7.2 zapisano w `1976b28b`. Cały E7 pozostaje otwarty; automatyka E7.4 została opisana w [AUTOMATIC_JUNCTIONS.md](AUTOMATIC_JUNCTIONS.md). Fundament powierzchni opisano w [JUNCTION_GEOMETRY.md](JUNCTION_GEOMETRY.md), a docelowe podejście w [JUNCTION_DESIGN.md](JUNCTION_DESIGN.md).

## Obsługa i odbiór ręczny

1. Wstaw T, zaznacz je i otwórz panel skrzyżowania. W kategorii **Wloty** dodaj czwarty lub piąty wlot. Nowy kąt jest sugerowany w największej luce; można go zmienić przed dodaniem. **Dodaj wlot** zachowuje pozycje wcześniejszych wlotów. Jeśli zabraknie miejsca, użyj **Dodaj i rozsuń wloty**: ta jawna opcja zwiększa odległości wszystkich wlotów do wspólnego minimum, aż przejdzie pełna walidacja (maks. 200 m). Zachowuje kąty, długości i przesunięcia oraz dopasowuje podłączone drogi w tej samej transakcji. Samo zwiększenie odległości nowego wlotu nie zawsze wystarcza — sąsiednie zakręty nadal mogą być zbyt ciasne. Rozwinięcie wlotu udostępnia jego kąt, przesunięcie, długość, pasy, pobocza i usunięcie. Możliwy jest też przekrój jednokierunkowy: zero pasów w jednym kierunku.
2. Pomarańczowa para uchwytów zmienia pozycję wewnętrznego końca wlotu i jego kierunek. Zmiana kierunku zachowuje pozycję tego końca. Siatka H działa jak przy drogach; Alt pozwala chwilowo przesuwać swobodnie. Zewnętrzne zaczepy nadal służą do podłączenia lub kontynuacji drogi.
3. Podłącz zwykłą drogę do wlotu i zmień jego kąt, pozycję lub szerokość. Sąsiednia droga dopasowuje początek i styczną, zachowując odległy koniec. Zmiana szerokości tworzy przejście do jej wcześniejszego przekroju. Sprawdź także bezpośrednie połączenie dwóch skrzyżowań — dopasowuje się podłączony wlot sąsiada, a jego środek i pozostałe wloty pozostają na miejscu, jeśli ograniczenia dają się spełnić.
4. Wybierz **Narożniki i obrys**. Zielone uchwyty lub pola przesunięć zmieniają narożnik jezdni i odpowiadające mu pobocze. Przycisk przywraca automatyczny narożnik. Duże przesunięcie może być niemożliwe z powodu samoprzecięcia lub toru wychodzącego poza jezdnię.
5. Wybierz **Tor przejazdu**. Przeciągnij zielony wjazd na niebieski wyjazd innego wlotu, aby utworzyć lub ponownie włączyć konkretną parę pasów. Alternatywnie wybierz parę w panelu. Wybierz przejazd i zmień jego różowe uchwyty. **Dodaj punkt toru** dzieli najdłuższy segment, pozwalając zmienić przebieg wewnątrz węzła. **Przywróć automatyczny tor** usuwa nadpisanie kształtu. Przełączniki dozwolonych przejazdów pozostają dostępne.
6. Sprawdź Ctrl+Z/Y po zmianie wlotu z podłączoną drogą oraz po zmianie narożnika lub toru. Zapis i ponowne otwarcie mają zachować ręczne poprawki. Niepoprawna edycja pokazuje czerwony podgląd i powód; puszczenie myszy anuluje zmianę oraz usuwa podgląd.

Pola liczbowe zatwierdzają wartość po Enter/opuszczeniu pola, bez osobnego przycisku „Zastosuj”. Usunięcie wlotu usuwa jego własną drogę, przejazdy i zależne reguły/połączenia; podłączona droga zewnętrzna zostaje na mapie jako odłączona. Całość podlega historii.

## Transakcja i stabilność danych

`JunctionEditing` działa na niezmiennym `MapDocument`, bez Unity i GameObjects. Wynikiem jest `JunctionEditPlan`: dokument źródłowy, upserty, usunięcia i podsumowanie. Zastosowanie planu do innego dokumentu jest blokowane. Narzędzie publikuje cały plan jednym poleceniem historii, dopiero po walidacji.

Istniejące ID skrzyżowań, zachowanych wlotów, pasów i zgodnych połączeń pozostają stabilne. Kolejność ustawień wiąże się z ID ramion; dodanie/usunięcie nie przenumerowuje ich tożsamości. Przejścia szerokości zachowują przekrój na odległym końcu drogi. Kotwice ograniczeń prędkości są przeliczane przez parametr osi na nową stację, z zachowaniem ID oraz pochodzenia wartości.

Lokalna przebudowa przechodzi po istniejących połączeniach końców dróg. Dla zwykłego odcinka dopasowuje wskazany koniec, dla drugiego skrzyżowania — wskazany wlot. Wspólne końce sprawdzane są po przebudowie z tolerancją 1 mm i zgodnością stycznych. Sprzeczne wymagania, kolizja węzła, niepoprawna droga lub powierzchnia blokują całą operację. Cykliczny układ ograniczeń może zostać odrzucony; nie jest rozwiązywany przez samoczynne przesuwanie całego miasta.

`JunctionCorner` zapisuje przesunięcia obu uchwytów względem automatycznego narożnika w lokalnych osiach węzła. Te same przesunięcia dotyczą granic jezdni i pobocza. Nadpisanie zachowuje parę ID sąsiednich ramion; zmiana sąsiedztwa wymagająca utraty ręcznej poprawki jest odrzucana.

`JunctionMovement.ManualConnection` odróżnia dodatkową autorską parę pasów od automatycznego wyboru; `ManualPath` oznacza autorski przebieg. Regeneracja zachowuje takie pary, stan Enabled i wewnętrzne punkty ręcznych krzywych. Przy zmianie globalnej pozycji/obrotu przenosi krzywą, przy zmianie wlotu dopasowuje końce i styczne. Jeśli poprawiony tor nie mieści się w jezdni lub jest zbyt ciasny, operacja jest odrzucana zamiast zastępować go inną krzywą bez zgody. Automatyczne tory mają ograniczony dobór długości ramion kontrolnych do kąta i dostępnej powierzchni.

## Format i ograniczenia

Format **v7** dodaje `corners` oraz flagi autorstwa przejazdów. Migracja v6→v7 dodaje puste nadpisania i domyślne flagi, zachowując istniejące krzywe, ID, połączenia i reguły. Wcześniejsze migracje pozostają obsługiwane. Wersja kompilatora wynosi **4**; snapshot nadal nie zależy od renderera ani typów bibliotek wielokątów.

Obowiązują limity 2–16 wlotów z E7.2 i do ośmiu segmentów ręcznego toru. Końce toru pozostają na pasach, skrajne uchwyty zachowują styczność, wewnętrzne punkty zachowują wspólną styczną segmentów. Od korekty E12 minimalny promień toru zwykłego skrzyżowania wynosi 1 m, bez pełnej obwiedni gabarytowej pojazdu. Bezpośrednio połączone płaskie skrzyżowania wymagają zgodnego poziomu; do zmiany wysokości pomiędzy nimi potrzebny jest odcinek najazdu. Niejednakowe szerokości pasów na jednym wlocie drugiego węzła wymagają osobnej drogi przejściowej.

To edycja parametryczna z ręcznymi narożnikami, nie dowolny edytor wierzchołków wielokąta. Nie dodano automatycznych przecięć (E7.4), wysp (E7.5), rond (E8), pełnej infrastruktury ani docelowego UI (E12). Początkowym szablonem pozostaje T; układy nieregularne powstają przez zmianę wspólnej listy wlotów.

## Weryfikacja

Poprawka po odbiorze: domyślne T ma odległości 18 m. Po dołożeniu czwartego wlotu próba piątego pod kątem 45° może naruszać ówczesny minimalny promień 6 m (od E12: 1 m na zwykłym skrzyżowaniu). Dodano świadome rozsunięcie wlotów, bez automatycznego przesuwania istniejących wlotów przy zwykłym dodawaniu. Regresja sprawdza dokładnie sekwencję domyślne T → czwarty → piąty z rozsunięciem oraz zachowanie ID, kątów, kompilację i historię.

Wstępny pomiar w tym samym Editorze wykazał duplikację triangulacji oraz kwadratowy koszt kontroli zwrotów w domyślnej puli LibTessDotNet w konfiguracji DEBUG. Adapter `PolygonBackend` korzysta teraz z lokalnej puli kontrolującej tożsamość obiektów przez HashSet; nadal wykrywa podwójny zwrot, nie wyłącza diagnostyki i nie zmienia źródeł vendora. `JunctionEditPlan` przekazuje już wyliczoną geometrię do walidacji i podglądu zamiast ponownie ją triangulować.

Pomiar samego `JunctionEditing.Rebuild` dla czterech wlotów, obrót o 2°:

| Odległość wlotów | Przed poprawką | Po poprawce |
|---|---:|---:|
| 35 m | 804 ms | 111 ms |
| 45 m | 1359 ms | 185 ms |

To orientacyjny pomiar lokalnego modelu w Editorze, bez renderowania i dużej sieci, nie benchmark skalowania ani gwarancja czasu klatki. Szersze profilowanie i praca asynchroniczna pozostają dalszym zakresem; nie obniżono tolerancji geometrii ani walidacji. Skrypty pomiarowe pozostają w `.agent-work/scripts/`.

217/217 testów Edit Mode po poprawce odbioru. Regresje obejmują dodawanie/usuwanie wlotów i historię, edycję kąta/szerokości przy podłączeniu 1+1 i 2+2 z zachowaniem odległego końca, bezpośrednie połączenie węzłów, ręczne narożniki i wielosegmentowe tory, dodatkową parę pasów i blokadę Enabled, nieregularne pięć wlotów, asystowane dodanie piątego wlotu do domyślnego T, migrację v6 oraz odrzucanie niepoprawnej operacji bez zmiany dokumentu.

Celowana kontrola Play Mode sprawdziła dodanie czwartego i piątego wlotu oraz usunięcie w panelu, zmianę kąta podłączonego wlotu bez przesuwania odległego końca drogi, przeciąganie uchwytu wlotu, narożnika i punktu toru, gest zielony wjazd→niebieski wyjazd, undo/redo oraz zapis/odczyt v7 z identycznym fingerprintem sieci. Obejrzano Game View z nowymi uchwytami. Kompilacja skryptów bez błędów i ostrzeżeń; bieżąca konsola Unity również 0/0. Nie wykonano samodzielnego buildu. Tymczasowe skrypty, mapa i zrzut są wyłącznie w `.agent-work/`.

Po poprawce odbioru powtórzono tylko celowaną kontrolę nowej ścieżki UI: domyślne T, czwarty wlot zwykłym przyciskiem, piąty przez „Dodaj i rozsuń wloty”, stabilne ID, undo/redo i kompilacja sieci bez błędów. Pełny zestaw 217 testów obejmuje także wspólną geometrię zmienionego adaptera triangulacji.
