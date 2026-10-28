# E8.2 — ronda wielopasmowe i wydzielony prawoskręt

Stan: zaakceptowane po odbiorze użytkownika. E8.1 i poprawki zaakceptowano w 95718c3. Ten etap rozwija tę samą obwiednię i wloty; nie tworzy osobnego modelu dla każdej liczby pasów.

## Co sprawdzić w grze

1. W narzędziu **Węzeł** wybierz **Rondo · dwa pasy**. Panel **Pasy obwiedni** pozwala ustawić 1, 2 lub 3. Przy wyspie jest pas 1, przy zewnętrznej krawędzi ostatni. Wloty zachowują własne liczby pasów i szerokości, zamiast automatycznie kopiować każdą zmianę obwiedni.
2. Zmień przekrój jednego wlotu na 2 pasy wjazdowe i 1 wyjazdowy. Możesz też zmienić szerokość pasa tego wlotu. Łącznik dopasowuje szerokość do pasa obwiedni; długi dojazd zachowuje proste, rozdzielone osie. Zmiany liczby pasów na zewnętrznych dojazdach wykonuje się dotychczasowymi profilami drogi. Przy zmniejszaniu liczby pasów obwiedni najpierw dopasuj liczby pasów wlotów i ręczne podpięcia — sprzeczna operacja jest odrzucana.
3. Rozwiń **Zmiany pasów na obwiedni**, następnie odcinek i odznacz wybraną relację. Znika ona z grafu, ale zachowuje ID i flagę blokady w zapisie. Zmiany są tylko między sąsiednimi pasami, w oknie 10–90% odcinka, z wymaganą długością co najmniej 12 m osi referencyjnej. Na krótkich odcinkach obok wjazdów kontrolka jest niedostępna; nie powstaje natychmiastowy skok boczny.
4. W kategorii **Tor przejazdu** etykiety pokazują numery pasów wjazdu/wyjazdu i obwiedni. **Podpięcie do pasa** ustawia konkretny pas pierścienia dla wybranego lokalnego łącznika. Wybrana para jest nadpisaniem autorskim i pozostaje po regeneracji. Przycisk **Domyślne podpięcie pasa** usuwa to nadpisanie. Nie każda para daje poprawną geometrię.
5. Rozwiń **Wydzielony prawoskręt omijający**, wybierz wlot i kliknij dodanie do następnego wlotu przeciwnie do wskazówek zegara. Operacja rezerwuje skrajny pas wjazdowy źródła i skrajny wyjazdowy celu, w razie potrzeby tworzy przekroje co najmniej dwupasmowe i odsuwa te dwa wloty. Pas pozostaje poza całą obwiednią i ma własny tor. Pozostały ruch wciąż korzysta z pierścienia.
6. Sprawdź blokadę/edycję toru omijającego, usunięcie go, Ctrl+Z/Y i zapis/otwarcie mapy. Usunięcie nie odblokowuje samoczynnie starych zakazów — wcześniej wyłączony łącznik w Dozwolonych przejazdach może wymagać ponownego włączenia. Niepoprawna geometria zostawia wcześniejszy dokument.

## Pas po pasie w grafie

Każdy odcinek pierścienia jest rzeczywistą drogą z 1–3 skierowanymi pasami. Oś referencyjna biegnie przez środek całej jezdni; indywidualne promienie wynikają z szerokości i indeksu pasa. Poszerzenie obwiedni dodaje pasy od zewnątrz, zachowując ID i fizyczne promienie istniejących wewnętrznych pasów, jeśli pozostałe parametry są stałe. Długości w grafie wynikają z rzeczywistej geometrii każdego pasa; zewnętrzna pętla jest dłuższa od wewnętrznej.

Kontynuacje odcinków zachowują indeks pasa. Przepięcie kontynuacji na inny pas jest błędem dokumentu, a nie domyślną zmianą pasa. RoundaboutLaneChange przechowuje stabilne ID, odcinek, pas źródłowy/docelowy, flagę Enabled i okno w ułamku osi. Dostępne i włączone relacje stają się zwykłymi LaneRelation i krawędziami LaneChange kompilatora E6. Krótkie okna pozostają w danych jako ustawienia, ale nie tworzą krawędzi.

Domyślnie prawy pas wjazdowy trafia na zewnętrzny pas pierścienia; kolejne lewe trafiają na kolejne wewnętrzne. Jeden pas wjazdowy trafia na zewnętrzny, niezależnie od liczby pasów obwiedni. Przy wylocie wybierane są odpowiednie zewnętrzne pasy — jeden wyjazd korzysta z zewnętrznego pasa, kilka wyjazdowych może mieć połączenia z różnymi pasami. Nadpisania są jawne, walidowane i mają historię. Są to połączenia geometryczne, nie rozstrzygnięcie pierwszeństwa przy przecinaniu sąsiedniej trajektorii.

Snapshot eksportuje pasy, relacje i ich blokady, role lokalnych wjazdów/wyjazdów oraz aktywne pasy omijające. Dla wjazdu i wyjazdu podaje także pasy obwiedni, przez które może przechodzić dany łącznik. Przyszła symulacja i edytor reguł E10 muszą wykorzystać tę informację do kontroli konfliktów; nie dodano teraz pojazdów ani automatycznej interpretacji polskich zasad pierwszeństwa.

## Pas omijający

RoundaboutBypass wskazuje parę sąsiednich wlotów i trwałe ID osobnego przejazdu. To dozwolony wyjątek od braku skrótów między wlotami: rzeczywista droga omijająca całą obwiednię, nie krawędź przechodząca przez wyspę. Wygenerowany tor składa się z prostych i stycznego łuku; sprawdza się odległość od zewnętrznej krawędzi pierścienia, szerokość, styczne i obwiednię auta. Ręczna korekta nie może przeciąć wnętrza obwiedni.

Skrajne pasy są dedykowane omijaniu. Ich dawne łączniki do pierścienia pozostają wyłączone, jeśli istniały wcześniej, aby zachować ID i autorską geometrię, ale nie tworzą dodatkowego kanału asfaltu do pierścienia. Dozwolone przejazdy umożliwiają zablokowanie samego omijania. Nie można równocześnie włączyć konkurencyjnego przejazdu do pierścienia z zarezerwowanego pasa. Dodanie/usunięcie i przebudowa podłączonych dróg jest jedną transakcją.

## Zapis, zakres i granice

Format **v10** dodaje liczbę pasów, jawne relacje zmian pasów i specyfikacje omijania. Migracja v9 zachowuje stare ronda jako jednopasmowe, bez regenerowania pasów, torów i wysp. Fixture map-v9.json jest rzeczywistym wcześniejszym zapisem. Kompilator **v7** uwzględnia nowe role, blokady i relacje w fingerprintcie.

W tym kroku cała kołowa obwiednia ma jednakową liczbę pasów i ich szerokość. Asymetria i lokalne poszerzenia dotyczą przekrojów oraz łączników wlotów, a zewnętrzne zwężenia/poszerzenia nadal buduje się profilami dróg. Miejscowo zanikające pasy w pierścieniu, nieregularny obrys, konwersja istniejącego węzła i bardziej złożone kompozycje wymagają dalszej pracy E8.3. Turbinowe prowadzenie nie jest gotowym generatorem.

Relacje zmian pasów używają obecnego przybliżenia grafu E6, a nie zasymulowanego manewru kierowcy. Przed symulacją trzeba uzupełnić dynamikę, wieloedge'owe zajęcie przez pojazd, profile gabarytów i prędkości. Kontrola wysp i lokalnych łuków nadal opiera się na referencyjnym aucie 4,5 × 1,8 m. Rondo pozostaje płaskie na wybranej wysokości; najazdy prowadzi się poza nim.

## Weryfikacja

287/287 testów Edit Mode zaliczonych, w tym 12 nowych przypadków regresyjnych: geometria i długości pasów 2/3, ciągłość bez przepięć i duplikatów, trasy do wyjazdów, blokady zmian pasów i krótkie okna, asymetria z dołączoną drogą, ręczne przypisanie pasa, omijanie dla 1–3 pasów, historia, zapis oraz migracja v9.

Kontrola Play Mode objęła postawienie szablonu myszą, asymetryczny przekrój, przełącznik blokady i brak krawędzi w grafie, etykiety pasów i wybór podpięcia, dodanie/usunięcie omijania, Ctrl+Z/Y oraz zapis/otwarcie v10 z zachowaniem fingerprintu. Obejrzano renderowanie dwupasmowego pierścienia i pasa omijającego. Końcowa kompilacja i bieżąca konsola: 0 błędów, 0 warningów; Play Mode wyłączony. Złożone układy i wygoda edycji wymagają odbioru użytkownika według listy powyżej. Nie wykonywano samodzielnego buildu.
