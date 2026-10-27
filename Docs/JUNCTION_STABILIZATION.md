# E7.6 — szablony, styki krzywych i responsywna edycja

Stan: zaimplementowany, do odbioru użytkownika przed commitem. E7.5 zaakceptowano i zapisano w `fa689eb`. Etap obejmuje również korekty odbioru: okrągłe/eliptyczne wyspy oraz automatyczne skrzyżowanie na styku odcinków krzywej. Ronda nadal należą do E8.

## Co sprawdzić

1. W narzędziu **Węzeł** wybierz szablon **T**, **X** lub **Wjazd lokalny**. Wstaw obiekt i zmień jego wloty. To ustawienia początkowe wspólnego modelu, bez blokady dalszej edycji ani osobnego typu X. Wjazd lokalny ma węższy przekrój drogi bocznej.
2. W kategorii **Wyspy** wybierz **Prostokąt**, **Trójkąt**, **Koło** lub **Elipsę**. Koło używa średnicy; jego pole długości jest wyłączone. Elipsa używa niezależnej szerokości i długości. Kontur można później edytować jak inne wyspy. Duży kształt musi w całości zmieścić się w jezdni.
3. Zbuduj krzywą z kilkoma punktami. Doprowadź nową drogę do styku jej odcinków. Cel **styk dróg · skrzyżowanie** nie próbuje użyć zajętego portu pasa ani narzucać nowej drodze starej stycznej. Powinien powstać węzeł. Tab nadal pozwala wybrać zwykły port, jeśli celem jest dopasowanie konkretnych pasów.
4. Sprawdź to również przy krótkich fragmentach krzywej obok styku. Zgodne, ciągłe odcinki mogą zostać złączone roboczo na potrzeby cięcia, z zachowaniem rzeczywistego splajnu i odległych końców. Niekompatybilne przekroje, istniejące rozgałęzienie albo niewystarczające miejsce nadal dają diagnozę i anulują całość.
5. Przeciągnij punkt wlotu, narożnika, toru lub wyspy. Obliczenia odbywają się w tle, a nie w obsłudze ruchu myszy. Podczas oczekiwania ostatni gotowy podgląd jest bursztynowy. Puszczenie myszy czeka na wynik dla ostatniej wskazanej pozycji; Esc anuluje operację. Sprawdź szybki ruch, puszczenie i Ctrl+Z/Y.

## Kształty wysp

`JunctionIsland.Create` tworzy zwykły autorski kontur. Koła i elipsy są próbkowane adaptacyjnie do 24–128 punktów (liczba podzielna przez cztery, więc osie mają dokładny zadany wymiar). Dla typowych rozmiarów odstęp od matematycznego łuku wynosi około 2 cm lub mniej; przy maksymalnych rozmiarach obowiązuje budżet punktów. To przybliżenie obrysu, nie zmiana precyzji backendu wielokątów 0,1 mm. Po przeciągnięciu pojedynczego punktu kształt może stać się nieregularny. Zapis v8 pozostaje bez zmian i przechowuje wynikowy kontur, niezależnie od początkowego szablonu.

## Styki odcinków krzywych

`RoadJoint` jest oddzielnym celem przyciągania dla fizycznie zgodnego styku zwykłych, już połączonych dróg. Resolver odtwarza listę styków po zmianie dokumentu, nie w każdej klatce. Zaczepy istniejących skrzyżowań nadal używają dotychczasowych zasad. Styk ma priorytet przy budowaniu; nie udaje wolnego portu i nie zmienia zasad kierunków przy jawnie wybranym porcie pasa.

`AutomaticJunctions` może przed cięciem roboczo połączyć zgodne fragmenty C1 w pobliżu miejsca przyszłego węzła. Używa istniejącego `RoadTopologyEditing.Merge`, który wymaga zgodnych przekrojów, kierunków, stycznych i pełnego połączenia aktywnych pasów, a także odrzuca rozgałęzienia. Przeszukiwanie jest ograniczone do styków w odległości 18 m od wykrytego przecięcia i maksymalnie 64 połączeń, nie scala całej sieci.

Po cięciu wynik jest porównywany z oryginalnym dokumentem i publikowany jedną transakcją. Mapowanie stacji/pasów jest złożeniem mapowań złączenia i podziału, także dla odwróconych osi. Reguły i zewnętrzne połączenia zachowują ID, wartości i pochodzenie; znikające wewnętrzne styki są usuwane. ID drogi reprezentującej przycięty łańcuch może się zmienić — remapping wskazuje jej następców. Nie przesuwa się końców poza obszarem operacji i nie stosuje uproszczenia oryginalnych krzywych. Nieudana propozycja pozostawia źródło bez zmian.

## Podgląd i picking

Przeciąganie uchwytów używa istniejącego `RoadPreviewValidator`: jeden worker, ostatnie żądanie, kontrola generacji i zgodności dokumentu. Worker oblicza wyłącznie dane; tworzenie obiektów i siatek Unity pozostaje na głównym wątku. Zakończony wynik dla nieaktualnej pozycji nie może zostać opublikowany. Anulowanie odrzuca wynik trwającego obliczenia; głębsze przerwanie każdego pojedynczego wywołania biblioteki geometrii nie jest jeszcze dostępne.

Usunięto też zbędne ponowne wpisywanie niezmienionych uchwytów do indeksu pickingu w każdej klatce. W miejscach nakładania się uchwytów wybierana jest pozycja najbliższa kursorowi, a nie losowa kolejność ID. Pierwszeństwo widocznego górnego poziomu nad schowanymi uchwytami pod nim pozostaje zachowane. To szczególnie ważne dla gęstego konturu koła/elipsy.

Przeniesienie obliczeń do workera poprawia responsywność obsługi myszy, nie jest obietnicą krótszego czasu samych obliczeń. Duży węzeł może nadal wymagać oczekiwania na zielony podgląd. Wydajność całego miasta i różne gabaryty pojazdów wymagają dalszych pomiarów i rozszerzeń.

## Sprawdzenie granic architektury przed E8

Referencyjne przypadki nieregularnych pięciu wlotów, ręcznych narożników, wysp i autorskich torów korzystają z jednego modelu `Junction`. Nie dodano klasy dla każdej liczby wlotów. `map-georeferenced-junction.json` jest małym **syntetycznym** fixture pięciowlotowym z metadanymi EPSG:2180, początkiem układu i datum wysokości. Sprawdza zapis, kompilację, edycję wlotu oraz zachowanie kontraktu współrzędnych bez zależności od sceny. Nie jest importem rzeczywistej mapy ani pomiarem terenowym; pełny importer i kalibracja pozostają dalszym zakresem.

Format mapy pozostaje v8, kompilator v5. Podstawowy mechanizm jest gotowy do odbioru tego etapu, ale nie gwarantuje automatycznej obsługi dowolnego układu. Pozostają udokumentowane ograniczenia przekrojów automatyki, płaskiego placu, dopuszczalnych krzywizn i referencyjnego gabarytu auta. Docelowe UI jest w E12. Zamknięcie E7 wymaga odbioru użytkownika, a następny etap to E8 — rondo z rzeczywistą jezdnią obwiedniową.

## Weryfikacja

250/250 testów Edit Mode. Nowe regresje obejmują cztery kształty wysp z ich wymiarami, trzy szablony węzłów i zachowanie zakazów/ID przy edycji, cięcie na styku dwóch krzywych wraz ze złożonym remappingiem reguły, łańcuch krótkich fragmentów, priorytet snapu styku, syntetyczny fixture EPSG:2180 oraz wybór bliższego uchwytu przy nakładaniu również w widoku ukośnym. Dotychczasowe testy geometrii, topologii, współrzędnych, zapisu, historii, anulowania podglądu i wcześniejszych etapów nadal przechodzą.

Celowany Play Mode: wstawienie X przez menu szablonów, utworzenie koła/elipsy/trójkąta przez panel, puszczenie uchwytu w stanie Pending i późniejsze zastosowanie ostatniej pozycji, anulowanie ruchu, undo/redo i zapis/odczyt z identycznym fingerprintem. Osobno zbudowano myszą drogę do styku dwóch krzywych: snap RoadJoint, kompletny T, kompilacja bez błędów i historia. Obejrzano rzeczywisty Game View z nowym paskiem narzędzi i obiektami.

W jednym lokalnym pomiarze obsługa ruchu myszy zlecająca przebudowę węzła z trzema wyspami zajęła ok. 2,6 ms na głównym wątku. To pomiar samego żądania, nie czasu gotowości geometrii ani całej klatki i nie benchmark dużej mapy. Kompilacja i aktualna konsola bez błędów/ostrzeżeń; zakończono Play Mode. Nie wykonano standalone buildu. Skrypty, mapy robocze i wyniki pozostają w `.agent-work/`.
