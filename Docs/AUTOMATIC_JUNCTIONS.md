# E7.4 — automatyczne skrzyżowania podczas budowania

Stan: zaakceptowany, commit `1591744`. E7.3 zaakceptowano i zapisano w `d646e3e`. Ten etap używa wspólnego modelu [Junction](JUNCTION_EDITING.md), bez osobnych klas gotowców T/X. W E7.5 uzupełniono [kompaktowe zaczepy i wyspy](JUNCTION_ISLANDS.md); obecny format mapy to v8.

## Obsługa i odbiór ręczny

1. Zbuduj prostą drogę np. długości 250–300 m. Narysuj drugą przez jej środek, z końcami dostatecznie daleko od przecięcia. Podgląd powinien pokazać pełne skrzyżowanie i przycięte drogi; kliknięcie zatwierdza cały zestaw. Działa również skrzyżowanie ukośne oraz przecięcie obsługiwanej krzywej. Nie każdy ostry kąt lub mały promień jest wykonalny.
2. Zakończ nową drogę na środku istniejącej. Przyciąganie do osi działa wewnątrz odcinka; na wolnych końcach pierwszeństwo mają zaczepy pasów. E7.6 dodaje osobny cel przyciągania dla styku już połączonych odcinków oraz lokalne cięcie przez zgodny łańcuch krzywej — [szczegóły](JUNCTION_STABILIZATION.md). Powinien powstać węzeł trójwlotowy. Można również rozpocząć drogę na osi i rysować ją na zewnątrz.
3. Zakończ drogę w wolnej części powierzchni już istniejącego skrzyżowania. O ile jest miejsce na narożniki, powstaje dodatkowy wlot tego samego węzła, z zachowaniem ID wcześniejszych ramion i przejazdów. Zewnętrzne zaczepy dotychczasowych wlotów nadal służą do zwykłej kontynuacji, bez dodawania wlotu.
4. Jedna długa droga może przeciąć kilka istniejących dróg. Powstaje jeden zatwierdzany plan wszystkich skrzyżowań. Sprawdź Ctrl+Z/Y: cofnięcie przywraca całe wcześniejsze drogi i usuwa całą nową operację. Zbyt bliskie przecięcia dają czerwony podgląd i powód, bez częściowej zmiany mapy.
5. Przeprowadź drogę na Y=8 nad drogą na Y=0. Nie powinien powstać wspólny węzeł. Następnie zaznacz zwykłe automatyczne skrzyżowanie i sprawdź ręczną edycję jego wlotów, narożników i torów z E7.3.

Potrzebne jest miejsce na powierzchnię środka, krótki przekrój zaczepów 0,25 m oraz co najmniej 1 m pozostałego odcinka zewnętrznego. E7.5 zastępuje wcześniejsze obowiązkowe 10 m wlotu i rozpoczyna dobór placu od 10 m zamiast 18 m. Proste X 1+1 przechodzi test na drogach długości 48 m; ostry kąt lub szeroka droga nadal mogą wymagać więcej. Po utworzeniu skrzyżowania aktualny rysowany ciąg kończy się i narzędzie przechodzi do Wybierz. Dalszą drogę można kontynuować z zewnętrznego zaczepu przez C.

Pełna propozycja liczy się w istniejącym workerze podglądu; podczas oczekiwania wyświetlana jest geometria robocza. Zatwierdzenie czeka na aktualny, poprawny wynik. Esc i zmiana dokumentu anulują oczekującą operację. Nie dobudowuje się kolejnych skrzyżowań przy samym przeciąganiu uchwytów starych dróg; automatyka tego kroku jest w ścieżce budowania prostej/krzywej.

## Geometria i transakcja

`AutomaticJunctions.Propose` pracuje wyłącznie na danych. Indeks szerokiej fazy ogranicza wyszukiwanie do sąsiadów zmienianych dróg. Przecięcia próbek osi są doprecyzowane na oryginalnych krzywych, a wysokości porównuje się osobno. Zbieżne wykrycia przy granicach próbek są grupowane; prawdziwe powtórne przecięcie tej samej drogi w jednym miejscu jest odrzucane jako niejednoznaczne.

Plan dobiera ograniczony zestaw rozmiarów węzła (po korekcie E7.5: 10–100 m). Dla każdego rozmiaru wyznacza cięcia, kierunki i przekroje wlotów, a następnie używa `JunctionGenerator`. Wlot jest dopasowany do środka rzeczywistych pasów ruchu i stycznej oryginalnej drogi, również przy asymetrycznych poboczach lub kotwicy osi przy krawędzi. Zachowane części są dokładnymi podkrzywymi; ich odległe końce pozostają na wcześniejszych pozycjach. Wycięty środek zastępuje wspólna powierzchnia, krótkie przekroje przyłączeniowe i jawne przejazdy pasów.

`RoadTopologyEditing.Restrict` i `SliceRelations` są wspólne dla ręcznego podziału i automatyki. Odtwarzają ograniczone profile szerokości, wysokości i relacje pasów. Pierwsza zachowana część utrzymuje ID źródłowej drogi i pasów; dalsze mają nowe ID. `JunctionEditPlan.Remapping` podaje przedziały źródłowe, docelowe drogi, mapowanie pasów i stacji. Reguły na zachowanych częściach utrzymują ID, wartość i pochodzenie pomiaru, a zewnętrzne połączenia aktualizują referencje z zachowaniem ID. Nowe połączenia wlotów wynikają z dopasowanych zaczepów całych grup pasów.

Walidacja obejmuje referencje dokumentu, geometrię wszystkich zmienionych dróg i węzłów, granice mapy, zajętość powierzchni, zgodność pasów i minimalny promień torów. Wynik zawiera komplet upsertów, usunięć i gotowej geometrii podglądu. Publikacja w historii następuje jeden raz, po kontroli zgodności dokumentu źródłowego. Kilka przecięć nie tworzy kilku częściowo wykonanych komend.

## Bieżące ograniczenia

- Automatyczne wloty obsługują uporządkowane kierunkami pasy ruchu o jednakowej szerokości na danym cięciu i pobocza po obu stronach. Zmienne przekroje pozostają na zewnętrznych częściach; czynny taper, separator, chodnik lub inny nieobsługiwany przekrój w samym wlocie wymagają ręcznej korekty. Ograniczenia są zgłaszane, bez zamiany tych regionów w pobocze.
- Obszar węzła i nowe proste wloty muszą być płaskie na wspólnym poziomie. Nachylenie może pozostać na dalszych odcinkach. Nie tworzy się automatycznego węzła między osiami różniącymi się wysokością o więcej niż 0,1 m; dokładna geometria wlotów podlega ostrzejszej tolerancji 1 mm.
- Ograniczenie prędkości wewnątrz usuwanego środka blokuje operację z prośbą o przeniesienie reguły. Nie usuwa się jej ani nie przesuwa na zgadywany pas. W kolejnych etapach nowe typy reguł będą wymagały własnej polityki przenoszenia do węzła.
- Dołączenie do istniejącego węzła dotyczy końca nowej drogi wewnątrz rzeczywistej powierzchni jego środka. Przecięcie starego węzła drogą z oboma końcami na zewnątrz, kolizja z jego ramieniem, nakładające się wloty lub utrata autorskiego narożnika są odrzucane. Istniejące ręczne poprawki zachowują zasady E7.3.
- To pierwszy zakres automatyki. Wyspy pozostają w E7.5, ronda w E8, szczegółowe najazdy/prześwity w E9, a szersza stabilizacja regeneracji i trudnych układów w E7.6. Nie deklaruje się gotowości dowolnej geometrii ani skalowania do całego miasta bez dalszych pomiarów.

## Weryfikacja

229/229 testów Edit Mode, w tym 12 nowych przypadków automatyki: T/X, 1+1 i 2+2, wlot jednokierunkowy, krzywa i skośny kierunek, koniec na niespróbkowanym punkcie krzywej, różne wysokości i garb wewnątrz cięcia, dwa przecięcia w jednej operacji, historia i zapis, zachowanie reguły z pochodzeniem oraz odległego połączenia, dodanie wlotu do istniejącego węzła, odrzucenie zbyt bliskich przecięć/reguły wewnętrznej i anulowanie tokenem. Kompilacja bez błędów i ostrzeżeń. Nie wykonywano samodzielnego buildu Windows.

Celowana kontrola Play Mode: zbudowanie X myszą i osobno T przez przyciągnięcie do wewnętrznej osi istniejącej drogi, przejście do Wybierz, jedno undo całego cięcia, redo oraz zapis i odczyt z identycznym fingerprintem skompilowanej sieci. Obejrzano rzeczywisty Game View z automatycznym T. Tymczasowe skrypty i zapis pozostają w `.agent-work/`.
