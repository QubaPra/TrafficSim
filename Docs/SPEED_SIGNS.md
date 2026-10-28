# E10.1 — znaki i zakresy prędkości

Stan: mechanika zaakceptowana; poprawiono wygląd końca ograniczenia zgodnie z odbiorem. E9.3 zaakceptowano w `b321c55`. Pierwszeństwo, przejścia i sygnalizacja stanowią kolejne oddzielne kroki E10.

## Edycja

W trybie **Wybierz** kliknij zwykłą drogę w miejscu planowanego znaku i rozwiń **Znaki prędkości**. **+ Limit** dodaje B-33, a **+ Koniec** B-34. Domyślnie znak dotyczy wszystkich pasów w kierunku osi; na drodze wyłącznie przeciwnej użyty jest jej kierunek. Nie powstaje automatycznie znak dla obu stron.

Wybierz znak z listy lub kliknij jego tablicę na mapie. Pola rodzaju, prędkości, kierunku, pasa i stacji stosują zmianę od razu, po zatwierdzeniu wpisanej liczby. Strzałki na jezdni pomagają odróżnić kierunek osi. Zakres to wszystkie pasy wskazanego kierunku albo jeden konkretny pas. Zmiana kierunku resetuje zakres do wszystkich pasów tego kierunku, aby nie pozostawić odwołania do pasa jadącego odwrotnie. Starsze reguły bez kierunku zachowują opcję obu kierunków.

**Stacja s** to kotwica reguły w poziomej odległości wzdłuż osi. **Położenie grafiki** przesuwa wyłącznie tablicę i słupek: wzdłuż kierunku ruchu oraz dalej od jego prawej krawędzi. Zaznaczony znak ma linię do kotwicy. Taka zmiana nie zmienia fingerprintu skompilowanej sieci ani zakresu ograniczenia. Grafika jest czytelnym symbolem edytora, zwróconym do kamery i utrzymującym minimalny rozmiar ekranowy; nie jest pełnowymiarowym modelem prefab znaku.

Przycisk **Usuń znak** usuwa regułę. Delete po kliknięciu tablicy działa tak samo; samo zaznaczenie drogi zachowuje zwykłe usuwanie drogi. Zmiany, dodawanie i usuwanie należą do historii Ctrl+Z/Y. Dane nie są przechowywane w GameObjectach.

## Semantyka zakresów

Model rozdziela Limit i End. Dla B-34 liczba oznacza odwoływane oznaczenie, nie nową prędkość. Kompilator zwraca `SpeedSections`: przedziały stacji każdego pasa, ID źródłowej reguły i wartość albo jawny reset. Brak ograniczenia oraz reset nie wstawiają domyślnej prędkości 50/90 km/h; przyszłe reguły scenariusza i klas pojazdów rozstrzygną tę wartość.

Kolejny znak obowiązuje od swojej stacji w kierunku jazdy. Późniejszy zastępuje poprzedni na objętych pasach. W tej samej stacji reguła jednego pasa ma pierwszeństwo przed regułą całego kierunku. Sprzeczne reguły o takim samym priorytecie dają błąd kompilacji; identyczne duplikaty ostrzeżenie. Wybór jest deterministyczny, niezależny od kolejności encji. Brak zgodnego czynnego pasa daje diagnostykę, nie pozorną aktywną regułę.

Przez zapisane zwykłe kontynuacje pasów prędkość przechodzi na kolejne odcinki aż do następnego znaku lub końca łańcucha. Zmiana pasów nie jest osobną kotwicą. Węzeł jest granicą propagacji: nie dziedziczymy reguły przez jego manewry ani obwiednię ronda. E10.1 nie rozstrzyga wszystkich polskich wyjątków skrzyżowań dwujezdniowych, stref, terenu zabudowanego i ograniczeń różnych klas pojazdów. To jawnie ograniczony model edytora, a nie kompletny silnik przepisów.

Odniesienie oznaczeń: B-33 i B-34 w §27 [rozporządzenia o znakach i sygnałach](https://eli.gov.pl/api/acts/DU/2019/454/text.html). Model danych ma własny typ reguły; numery znaków nie są zaszyte w grafie przyszłej symulacji.

## Zachowanie podczas przebudów

`SpeedLimit.WithAnchor` przenosi ID, wartość i pochodzenie, rodzaj, kierunek oraz przesunięcie grafiki. Podział, scalenie, przebudowa pionowa, automatyczne skrzyżowania i przebudowa węzła używają tego kontraktu. Przy odwróceniu osi w scaleniu kierunek zostaje odwrócony. Usunięcie drogi usuwa zależne reguły w tej samej transakcji; usunięcie pasa obsługuje istniejący raport edycji profilu. Sprzeczne kierunki pasa i reguły nie są po cichu przestawiane.

Format **v14** dodaje pola rodzaju, kierunku i przesunięć w istniejących DTO reguł. Migracja v13 zachowuje Limit, dawny brak filtra kierunku oraz zerowe przesunięcia. Kompilator **v11** eksportuje typy kotwic i wynikowe zakresy; dane wizualne nie są wejściem jego fingerprintu. Fixture v13 zapisano rzeczywistym serializerem przed zmianą schematu.

## Granice etapu

Panel służy pojedynczej zwykłej drodze. Nie dodaje znaków do wewnętrznych miniaturowych gniazd skrzyżowania ani centralnej obwiedni ronda. Umieszczenie w obrębie istniejącej drogi nie tworzy nowej geometrii ani węzła. Wartości wpisywane przez UI mają zakres 1–300 km/h; model zachowuje starsze nieznane wartości i ich źródła. Walidacja gotowości zgłasza nieznany Limit. Grafika przesunięta poza długość odcinka zatrzymuje się na jego końcu, ale logiczna kotwica nie zmienia stacji.

Reguła jednego pasa jest pokazana przy prawej krawędzi z zakresem w panelu; nie dodano jeszcze portali nad pasami ani dodatkowych tabliczek. Pokazywanie aktywnego limitu pojazdów i egzekwowanie przepisów należy do przyszłej symulacji. Znaki pierwszeństwa, linie zatrzymania, przejścia i programy świateł nie są ukończonymi funkcjami E10.1.

## Weryfikacja

391/391 przypadków EditMode, w tym 15 nowych regresji: kierunki, reset, priorytet jednego pasa, konflikty/duplikaty, dziedziczenie przez kontynuacje, cykl i granica węzła, metadane przy podziale/scaleniu/przebudowie pionowej i automatycznym przecięciu, niezależność grafiki oraz migracja v13 i roundtrip v14.

W Play Mode sprawdzono rzeczywiste kontrolki Limit/Koniec, edycję liczbową i kierunku, przesunięcie grafiki z niezmienionym fingerprintem, odrzucenie stacji poza drogą, undo/redo, zapis i otwarcie, kliknięcie tablicy otwierające właściwości, usuwanie i cofnięcie usunięcia, filtr poziomów i rebase. Obejrzano grafikę i panel w Game View, potwierdzono postęp klatek. Po końcowym skróceniu etykiet kontrolę panelu ponowiono bez powtarzania regresji danych. Kompilacja poprawna, bieżąca konsola bez błędów i ostrzeżeń. Bez samodzielnego buildu.

Poprawka odbioru: biały znak końca ma cienką ciemną obwódkę i jeden stromy pas od prawej góry do lewego dołu. Przełącznik **Z liczbą (B-34)** wybiera liczbę lub pusty wariant B-42; ten ostatni w obecnym modelu odwołuje tylko obsługiwany zakaz prędkości. ShowNumber jest daną wizualną, zachowuje się przez WithAnchor, nie zmienia fingerprintu; brak pola w starszych v14 oznacza true. Sprawdzono zmianę kontrolką, zapis/odczyt, kopiowanie kotwicy i podgląd w Play Mode bez uruchamiania powtórnej pełnej regresji.
