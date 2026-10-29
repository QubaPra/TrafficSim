# E10.2 — pierwszeństwo, STOP i linie zatrzymania

Stan: zaakceptowano mechanikę i poprawiono zgłoszenia odbioru. E10.1 zaakceptowano i zapisano w `ca22563`, razem z poprawionym znakiem końca i wariantem bez liczby.

## Obsługa

Zaznacz skrzyżowanie lub rondo i rozwiń **Pierwszeństwo i zatrzymanie**. Wybierz numer wlotu i zakres: cały wlot albo pojedynczy pas wjazdowy. Reguły to **Nieustalone**, **Równorzędne**, **D-1 — pierwszeństwo**, **A-7 — ustąp** i **B-20 — STOP**. Edycja stosuje się od razu. Nadpisanie pasa ma pierwszeństwo przed regułą całego wlotu; usunięcie nadpisania przez Nieustalone przywraca dziedziczenie.

Przycisk **Równorzędne / typowe rondo** jawnie zastępuje wszystkie reguły: zwykły węzeł staje się równorzędny, a wszystkie wloty ronda dostają ustąp. Usuwa również nadpisania pasów; Ctrl+Z cofa całość. Nie narzucamy pierwszeństwa przypadkowej parze wlotów na podstawie szablonu T/X.

STOP rysuje białą linię ciągłą, ustąp — trójkąty. **Automatyczna linia** próbuje odległości 1 m przed wejściem do węzła. Wloty są krótkimi gniazdami, dlatego pozycja może przechodzić po zapisanym połączeniu na zewnętrzną drogę dojazdową. Przy braku dojazdu automatyczny wariant pozostaje na wejściu węzła. Wyłączenie automatu pozwala wpisać poziomą odległość stacji osi 0–50 m; niepoprawna odległość odrzuca zmianę zamiast rozciągania wlotu lub częściowego zapisu.

**Znak dalej na bok** dotyczy grafiki tablicy i nie zmienia reguły ani linii. Znaki są czytelnymi symbolami edytora zwróconymi do kamery, z minimalnym rozmiarem ekranowym. Nadpisanie pojedynczego pasa wyświetla tablicę nad tym pasem; reguła całego wlotu przy jego prawej krawędzi. Nie jest to projekt docelowych słupów i wysięgników.

## Dane i sieć

`Junction.Controls` przechowuje niezmienne reguły z ID, referencją wlotu i opcjonalnego pasa, typem pierwszeństwa, automatycznym lub ręcznym odsunięciem linii i oddzielnym odsunięciem grafiki. Reguły wskazują pasy wjazdowe, więc obejmują wszystkie ich aktywne manewry, a nie przypadkowy wizualny słupek. Nie włączają zabronionych ruchów.

Snapshot eksportuje `JunctionControls` z faktyczną drogą, pasem, stacją i końcami linii oraz `JunctionPrecedence` między rzeczywiście kolidującymi manewrami. STOP zachowuje obowiązek zatrzymania niezależnie od relacji ustępowania. Ruchy z tego samego wlotu nie otrzymują sztucznej wzajemnej relacji pierwszeństwa; ich konflikty i łączenie pozostają w geometrii sieci.

Podstawowa polityka: ruch z drogi podporządkowanej ustępuje drodze z pierwszeństwem; w tej samej klasie użyta jest zasada prawej strony i ustąpienie przy lewoskręcie ruchowi z przeciwka. STOP nie podnosi pierwszeństwa nad ustąp. Na rondzie lokalny wjazd ustępuje rzeczywistej obwiedni: relacje z PriorityIsLane wskazują ID pasa, nie wymyślony manewr. Zwykłe relacje wskazują ID manewrów. To model podstawowych konfiguracji prawostronnych, nie kompletny kodeks ruchu. Nie wyznacza kolejności obsługi kolejek, luk, uprzejmości kierowców, tramwajów, służb uprzywilejowanych ani dodatkowych tabliczek przebiegu drogi z pierwszeństwem. Dwa wloty D-1 mogą być nieprzeciwległe: w tej samej klasie pierwszeństwa nadal stosowane są relacje prawej strony i lewoskrętu. Te przypadki wymagają przyszłych jawnych konfiguracji i symulacji; nie są uznane za gotowe.

Brak reguły dla aktywnego pasa wjazdowego, niemożliwe położenie ręcznej linii oraz wlot ronda z pierwszeństwem dają ostrzeżenie szkicu i błąd gotowości. Snapshot szkicu pozostaje dostępny. Oznakowanie nie zastępuje geometrii konfliktów, dostępu ani zakazów ruchu.

## Trwałość

Reguły są zachowywane przy przebudowie węzła, zmianie narożników, wysp, torów, położenia oraz przebudowie ronda. Referencja do usuwanego pasa nie jest po cichu przenoszona na inny pas: edycja musi najpierw usunąć takie nadpisanie. Jawne usunięcie całego wlotu usuwa jego reguły razem z nim. Pozycja linii jest liczona z kotwicy i bieżącej geometrii, więc nie trzyma osieroconej stacji starego dojazdu.

Format **v15** migruje v14 do pustych konfiguracji pierwszeństwa bez regeneracji geometrii. Kompilator **v12** uwzględnia reguły i logiczne odsunięcia linii w fingerprintcie; przesunięcia samej grafiki nie zmieniają sieci. Undo/redo obejmuje reguły oraz ich usuwanie w tej samej transakcji węzła.

## Granice

E10.2 obejmuje reguły wlotów istniejących węzłów. Samodzielne oznaczenie D-1 na dowolnym odcinku, tabliczki przebiegu pierwszeństwa, osobne końce D-2 i portale nad pasami wymagają dalszego rozszerzenia katalogu. Nie dodaje pieszych ani sygnalizacji. Przejścia na typowych drogach i wlotach należą do E10.3; sygnalizacja i fazy do E10.4. Nie tworzymy przejść przez środek ronda.

Oznaczenia odpowiadają D-1, A-7 i B-20; linie są wizualizowane jako P-12/P-13. Punktem odniesienia jest [rozporządzenie o znakach i sygnałach](https://eli.gov.pl/api/acts/DU/2019/2310/text.html), a ograniczenia modelu opisano powyżej.

## Weryfikacja kodu

Pełna regresja: 405/405 przypadków EditMode. Niezależny kolektor uruchomiony tylko na czas testów zapisał jeden start i jeden koniec przebiegu, 405 startów dla 405 różnych nazw i brak duplikatów. Raport: .agent-work/reports/e102-full-suite-audit.json. Powtarzane wcześniej komunikaty Pipeline nie stanowią same w sobie dowodu dwukrotnego wykonania testu; kod jego asynchronicznego kolektora rejestruje dodatkowy odbiornik po przeładowaniu domeny. W tym zadaniu użyto synchronicznych przebiegów EditMode i nie zmieniano ani nie czyszczono pakietu lub konsoli.

Po końcowym przeglądzie usunięto zbyt restrykcyjne odrzucenie D-1 na nieprzeciwległych wlotach; taki układ może reprezentować łamane pierwszeństwo. Uruchomiono wtedy tylko 14 testów modułu, wszystkie zaliczone, także z audytem jednego przebiegu i bez powtórzeń. Zmiany samego panelu i grafiki sprawdzane są przez kompilację i kontrolę Play Mode, bez ponownego uruchamiania całej regresji.

Kontrola Play Mode potwierdziła rzeczywiste pola D-1/A-7/STOP, linię automatyczną na zewnętrznym dojeździe i ręczne odsunięcie, odrzucenie błędnej wartości, niezależność grafiki od fingerprintu, undo/redo oraz zapis/otwarcie v15. Sprawdzono kliknięcie tablicy, właściwy panel, widok poziomów i rebase. Obejrzano znaki i oznakowanie w Game View i potwierdzono postęp klatek. Końcowa poprawka widoku zachowuje identyfikator wybranej tablicy przy edycji oraz zabezpiecza Delete przed skasowaniem właściciela nieistniejącego znaku; kontrola tej ścieżki jest osobna od regresji danych. Potwierdzono zachowanie wyboru po edycji, rzeczywisty klawisz Delete usuwający wyłącznie regułę i undo przywracające znak bez utraty węzła.

Kompilacja poprawna, bieżąca konsola Unity: 0 błędów i 0 ostrzeżeń. Nie wykonywano samodzielnego buildu. Skrypty audytu i sprawdzeń znajdują się wyłącznie w ignorowanym .agent-work/.

Poprawki odbioru: A-7 ma żółtopomarańczowy środek. Nowe oraz dodawane wloty rond dostają domyślne ustąpienie bez nadpisywania ręcznych reguł. C-12 jest osobnym niebieskim znakiem pod tablicą pierwszeństwa, widocznym także po ręcznej zmianie jej typu. Sprzątanie widoku przechowuje własne referencje siatek i jest idempotentne; nie pobiera komponentów z już zniszczonych obiektów. Zaliczone 17 testów modułu, w tym zniszczenie rodzica sceny przed Dispose i ponowne Dispose.

Sprawdzono w Play Mode: domyślne A-7/C-12 na czterech wlotach, ciepły środek A-7, C-12 pod nim i poprawne wyjście z Play Mode bez wyjątku. Dotychczas ręcznie skonfigurowane typy pierwszeństwa są zachowywane; jawne Nieustalone na rondzie jest zapisywane, aby regeneracja nie zastępowała go domyślnym ustąpieniem.
