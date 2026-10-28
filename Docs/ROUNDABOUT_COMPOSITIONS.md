# E8.3c — kompozycje, dokowanie i dopasowanie konwersji

Stan: zaakceptowane po odbiorze użytkownika. E8.3b zaakceptowano i zapisano w `12a1f17`. Ten krok sprawdza złożenie istniejących narzędzi i usuwa ograniczenia wykryte na ich styku; nie dodaje nowego modelu skrzyżowania.

## Konwersja nieregularnego węzła

Panel **Przekształć w rondo** ma opcję **Dopasuj kierunki i rozstaw wlotów**. Jest domyślnie włączona w UI. API `RoundaboutConversion.Plan` pozostawia domyślnie zachowanie ścisłe (`assist=false`) dla istniejących wywołań.

Nawet z opcją włączoną najpierw sprawdzany jest dotychczasowy układ. Jeśli nie pasuje, drugi kandydat ustawia kierunki promieniowo do fizycznych pozycji wlotów. Trzeci i ostatni kandydat równomiernie rozsuwa wloty z zachowaniem kolejności wokół środka i obrotem dopasowanym do średniego kierunku starego układu. Nie powiększa wyspy ani nie zmienia parametrów obwiedni wybranych przez użytkownika. Przed kolejną próbą respektuje anulowanie workera.

Wszystkie próby używają tej samej walidacji i atomowego `JunctionEditPlan`. Zielony podgląd obejmuje także dojazdy i dotknięte sąsiednie węzły. Podsumowanie podaje liczbę zmienionych kierunków. Dalsze końce zwykłych dojazdów, ich pasy, połączenia oraz reguły pozostają zachowane. Żaden kandydat nie zmienia dokumentu przed zatwierdzeniem.

Opcja nie usuwa ręcznych torów, par, narożników ani zakazów skrętu; nieprzenoszalne nadpisania nadal blokują konwersję. Nie przycina obcych dróg i nie przenosi dojazdów między poziomami. Bardzo krótkie, splątane lub zbyt bliskie połączenia nadal mogą nie mieć poprawnego rozwiązania w tych trzech układach. Elipsę/modelowanie obwiedni można zastosować po konwersji narzędziami E8.3b.

## Dokowanie do istniejącej drogi

Przeciągnięcie wolnego zewnętrznego zaczepu wlotu do zgodnego zaczepu istniejącej drogi nadal łączy pasy grupami. Dla całkowicie wolnego węzła zachowane jest przesunięcie/obrót całego obiektu lub wydłużenie prostego wlotu.

Gdy węzeł ma już inne połączenia, a docelowa droga jest przesunięta bocznie lub ma inny kierunek, dopasowywany jest wyłącznie wolny wlot: jego pozycja i kierunek. Środek i pozostałe podłączone zaczepy pozostają. Pełna geometria i stare połączenia przechodzą walidację przed zatwierdzeniem; niepoprawne lokalne łuki, zajęty zaczep, inna wysokość i konflikt reguł odrzucają operację. Droga docelowa pozostaje na miejscu. Zgodny zaczep i wysokość nie gwarantują poprawnego lokalnego łuku ronda przy dowolnej stycznej; w razie odrzucenia można zmienić geometrię wlotu lub poprowadzić zwykłą drogę pośrednią. Dłuższe dojazdy wymagające niezależnych parametrów wygodniej pozostawić zwykłymi drogami.

## Ochrona danych i kontynuacji

Przebudowa wlotów zachowuje nazwy dróg, niezmienione pomiarowe szerokości wraz ze statusem/źródłem, dostęp klas pojazdów, indeks jezdni (`Carriageway`) i istniejące relacje między zachowanymi pasami. Rzeczywista zmiana szerokości otrzymuje status Manual. Brak starej relacji nie jest zastępowany nową domyślną; nowe pasy mogą otrzymać nowe domyślne relacje. Relacje obwiedni nadal wynikają z jawnych konfiguracji E8.2 i ich blokad. Nietypowy profil szerokości w drodze własnej jest odrzucany, zamiast być usuwany.

Przy przekazanym kontekście właścicieli `RoadPorts` dopasowuje wewnętrzne porty obwiedni tylko do kolejnego odcinka tego samego pierścienia i tego samego pasa. Zbieżny zewnętrzny koniec drogi nie może przejąć kontynuacji. Edycja końców dodatkowo odrzuca dokowanie do obu końców wewnętrznego odcinka obwiedni; podłączenia zewnętrzne należą do wlotów.

Format v11 i kompilator v8 pozostają bez zmian. Dane mapy, graf i operacje nadal są niezależne od GameObjects.


## Weryfikacja

Pełny zestaw Edit Mode: **326/326** testów zaliczonych, w tym 13 nowych przypadków: dwa warianty nieregularnego czterowlotowego węzła, dojazdy i reguły z historią, ochrona zakazów/anulowania, kompozycja dwóch rond i skrzyżowania dla 1–2 pasów, lokalne dokowanie do przesuniętej istniejącej krzywej (zwykły węzeł oraz rondo 1–2-pasmowe), pomiarowe szerokości i dostęp/relacje pasów, ochrona kontynuacji przed zbieżnym portem zewnętrznym oraz odrębne wysokości.


Play Mode: nieregularny węzeł czterowlotowy odrzucony w trybie ścisłym, po włączeniu dopasowania uzyskał poprawny zielony podgląd przy tej samej wyspie o promieniu 8 m. Sprawdzono brak zmiany mapy przed zatwierdzeniem, unieważnienie starego wyniku po przełączeniu opcji, zachowanie rozwinięcia panelu, zatwierdzenie, kompilację bez błędów, undo/redo i zapis/otwarcie z zachowaniem fingerprintu. Potwierdzono postęp klatek i obejrzano podgląd. Złożone interakcje dokowania pozostawiono użytkownikowi; logikę pokrywają testy danych.

Do odbioru: porównaj konwersję swojego nieregularnego węzła z opcją dopasowania i bez niej; sprawdź podgląd połączonych dojazdów. W już podłączonym rondzie spróbuj przeciągnąć wolny zaczep na koniec istniejącej drogi z innym kierunkiem. Sprawdź Ctrl+Z/Y. E8 jest gotowy do odbioru w opisanych granicach, a po akceptacji następny etap to E9 — wysokości, mosty i prześwity. Nie wykonywano samodzielnego buildu.


Końcowa kompilacja i bieżąca konsola: 0 błędów, 0 warningów. Play Mode wyłączony, scena bez niezapisanych zmian. E8.3c zaakceptowano do zapisania commitem.
