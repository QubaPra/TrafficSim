# E9.1 — parametry fizyczne i prześwity dróg

Stan: zaakceptowane po odbiorze użytkownika. E8 zaakceptowano i zamknięto w `5fa9772`. E9 jest podzielone na E9.1 (parametry i kolizje przestrzeni dróg), E9.2 (płynne najazdy i edycja profilu) oraz E9.3 (konstrukcje, skrajnia podpór i widoczność poziomów).

## Parametry i obsługa

Kontekstowy panel **Pomost i prześwit** zawiera **Grubość pomostu** i **Wymagany prześwit**. Dla zaznaczenia zmieniają dane istniejących odcinków, także wielu naraz; zaznaczony węzeł obejmuje jego drogi własne. Rozbieżne wartości są oznaczone pauzą. W trybie budowy parametry dotyczą nowych odcinków, a C przejmuje je z kontynuowanej drogi. Zmiana jest atomowa i ma undo/redo.

Domyślne 0,45 m grubości oraz 4,5 m wolnej wysokości są edytowalnymi założeniami tego modelu. Nie stanowią automatycznej interpretacji polskiej normy ani projektu konstrukcyjnego. Grubość oznacza wymiar pionowy od nawierzchni do spodu pomostu. Wolna wysokość oznacza żądaną pionową przestrzeń nad całym przekrojem danej dolnej drogi. Przy przejeździe pod inną drogą od różnicy wysokości nawierzchni odejmowana jest grubość drogi górnej.

Wartości są częścią `RoadPhysicalProfile`, niezależnie od GameObjects. Podział, odwrócenie, remapping i przebudowa zachowują profil; scalanie wymaga jednakowych profili. Nowe wloty/odcinki obwiedni przejmują konserwatywną obwiednię parametrów właściciela, a w automatycznym skrzyżowaniu wlot przejmuje parametry ciętej drogi. Parametry pomostu węzła są konserwatywnie wyznaczane z jego dróg własnych.

## Kontrola powierzchni

`RoadClearance` przecina rzuty rzeczywistych trójkątów nawierzchni na X/Z. Wspólny wielokąt służy do obliczenia liniowej wysokości obu powierzchni. Minimum różnicy wysokości jest szukane na jego wierzchołkach, zatem pochylenie i krawędzie drogi mają znaczenie; samo przecięcie osi nie wystarcza. Sprawdzane są także drogi o równoległych osiach, których przekroje zachodzą na siebie, oraz nieprzylegające fragmenty jednej drogi.

Nawierzchnia węzła i jego wloty należą do jednego właściciela; zamierzone kontakty wewnętrzne nie są kolizją. Obwiednia ronda jest pokryta powierzchnią węzła, a nie liczona ponownie jako niezależny obiekt. Zachodzące na siebie, niepołączone nawierzchnie na tym samym poziomie wymagają skrzyżowania. E7 nadal tworzy je automatycznie przy wspieranej budowie. Zbyt mały odstęp pionowy daje konflikt prześwitu; fizyczne przenikanie nawierzchni ma osobną diagnostykę.

Walidacja korzysta z indeksów przestrzennych powierzchni i trójkątów. Przy edycji sprawdza zmieniane obiekty i ich otoczenie; istniejący błąd w odległym szkicu nie blokuje niezależnej poprawki. Geometrie i konserwatywne granice mają słabe bufory związane z niezmiennymi danymi. Kompilator przekazuje już zbudowane geometrie, aby nie wykonywać tej samej triangulacji drugi raz.

To kontrola próbkowanej reprezentacji z tolerancją geometrii. Dodatnie pola wspólne do 0,01 m² są traktowane jako kontakt numeryczny, jak w istniejącej kontroli powierzchni węzłów; tolerancja pionowa wynosi 1 mm. Nie jest to analityczny dowód prześwitu dla dowolnej krzywej ani dokładność pomiaru terenowego.

## Przepływ edycji i zapis

Budowa i przeciąganie korzystają z tej samej kontroli w workerze podglądu. Niepoprawny kandydat jest czerwony, z informacją o dostępnej i wymaganej wysokości. Zmiany parametrów są sprawdzane przed historią, więc nie zapisują częściowo niepoprawnego podniesienia lub pogrubienia pomostu. Dla węzłów kontrola działa na końcowej transakcji z dopasowanymi dojazdami.

Szkic z kolizją można zapisać i otworzyć w celu naprawy. Kompilacja robocza raportuje problem jako ostrzeżenie, a **Gotowość sieci** jako błąd blokujący gotowość. `CompiledLane.Physical` i fingerprint kompilatora zawierają fizyczne parametry; także profile niedrogowych pasów/nieczynnych nawierzchni wpływają na fingerprint jako przeszkody.

Format **v12** dopisuje jawny profil fizyczny. Migracja v11 dodaje domyślne wartości bez zmiany geometrii, ID lub reguł. Fixture v11 pochodzi z rzeczywistego wcześniejszego zapisu. Kompilator ma wersję **9**.

## Teren i dalszy zakres

`IGroundSurface` ma działającą implementację `FlatGroundSurface` i służy do odniesienia widoku pomostu/podpór do podłoża. Aktualna mapa pozostaje płaska na Y=0; model danych i kontrola drogi–droga nie zależą od Unity Terrain. Rzeźbienie gruntu, wykopy, tunele i kolizja z masą terenu pozostają dalszym zakresem.

Widoczna grubość pomostu odpowiada profilowi. Podpory pozostają poglądowe: pełne wyznaczanie ich położenia poza skrajnią dolnych dróg jest krokiem E9.3. Obecny krok nie zamyka E9. Najazdy nadal korzystają z dotychczasowych odcinków liniowych wysokości; płynne przejścia spadku oraz widok profilu należą do następnego kroku.


## Weryfikacja

Pełny zestaw Edit Mode: **345/345** testów zaliczonych, w tym 19 nowych przypadków: grubość pomostu i próg prześwitu, krawędź pochylonej nawierzchni, równoległe osie/nakładające przekroje, czerwony kandydat i brak zmiany dokumentu, automatyczne skrzyżowanie, zapis szkicu/kontrola gotowości, niezależna poprawka odległej mapy, historia i zapis profili, podział/scalanie/odwrócenie, dziedziczenie węzła i nowych wlotów, samoprzejazd na dwóch wysokościach, niedrogowy pomost w fingerprintcie, migracja v11, podniesiony plac węzła i profile źródeł automatycznego skrzyżowania.


Play Mode: sprawdzono pola fizyczne i natychmiastową historię po Enter, odrzucenie pogrubienia naruszającego prześwit, undo/redo, rozbieżne wartości i zmianę grupową. Rzeczywisty kontroler budowy pokazał czerwony kandydat na Y=5 m przy grubości 0,6 m (4,4 m dostępne wobec wymaganych 4,5 m), a następnie pozwolił zbudować drogę na Y=8 m. Potwierdzono poprawny profil nowej drogi, kompilację, zapis/otwarcie v12 z tym samym fingerprintem i postęp klatek. Obejrzano czerwony podgląd z diagnozą liczbową. Nie wykonywano samodzielnego buildu.

Do ręcznego odbioru: zbuduj cały odcinek na 8 m nad drogą na poziomie 0; następnie sprawdź zbyt niski wariant na 5 m z pomostem 0,6 m i wymaganiem dolnej drogi 4,5 m. Zmień parametry na zaznaczeniu i użyj Ctrl+Z/Y. Następny krok E9.2 — płynne najazdy i profil wysokości; podpory pozostają poglądowe do E9.3.


Końcowa kompilacja i bieżąca konsola: 0 błędów, 0 warningów. Play Mode wyłączony, scena bez niezapisanych zmian. E9.1 zaakceptowano do zapisania commitem.

Aktualizacja E9.3: RoadSupports dodatkowo sprawdza bryły automatycznych podpór względem powierzchni i wymaganej przestrzeni dróg; brak miejsca daje pominięcie i komunikat. Pomosty węzłów mają spód/boki, a profil i widok poziomu pomagają ocenić wysokości. Nie zmienia to formatu ani reguł walidacji sieci opisanych wyżej. [Konstrukcje i granice](BRIDGE_STRUCTURES.md).
