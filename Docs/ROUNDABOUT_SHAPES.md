# E8.3b — niekołowa obwiednia ronda

Stan: zaakceptowane po odbiorze użytkownika. Konwersję E8.3a zaakceptowano w `8f23c40`; odbiór odnotował odrzucanie części nieregularnych czterowlotowych skrzyżowań. Ten krok rozszerza geometrię obwiedni, nie obiecuje konwersji każdej istniejącej konfiguracji.

## Model i geometria

`RoundaboutShape` przechowuje dwie skale osi, obrót względem wlotów i osiem wag promienia. Wagi opisują okresowy radialny spline kubiczny B-spline o ciągłości C2, następnie skalowany do elipsy i obracany. Wymagana jest wypukłość bez lokalnych wcięć. Koło pozostaje dokładnie dotychczasową ścieżką generowania, aby nie regenerować dróg przy wczytywaniu starych map.

Krzywa bazowa odpowiada obrysowi wyspy przed autorskimi korektami jej konturu. Pierścień, osie pasów, granice jezdni i pobocze są odsuwane od niej w metrach po normalnej. Nie skaluje się szerokości całej gotowej jezdni. Referencyjna oś drogi leży pośrodku wszystkich pasów; poszczególne pasy kompilatora korzystają z jej normalnych, zachowując metryczną szerokość. `LaneRadius` i `RadiusAt` oznaczają nominalne promienie koła; dla kształtu niekołowego należy używać `RoundaboutCurve` i odsunięć. `OuterRadius` jest konserwatywnym promieniem ograniczającym do przygotowania wlotów, a nie granicą elipsy. Geometria kontroluje również promienie i obwiednię referencyjnego samochodu na poszczególnych pasach.

`RoundaboutCurve` przybliża krzywe równoległe segmentami Hermite'a/Beziera z kontrolą błędu położenia do 0,5 mm. Podziały uwzględniają węzły spline i maksymalny krok kąta 7,5°. Koło zachowuje dotychczasowe łuki. Autorski kontur wyspy zachowuje istniejący limit 128 punktów; nowa wyspa niekołowa używa 128 wierzchołków, a powierzchnie obwiedni i automatycznego pierścienia mają osobne dokładniejsze próbkowanie. Punkty przyłączenia obwiedni wynikają z fizycznego kierunku do wlotu; dla krzywej niekołowej parametr jest znajdowany na danym odsuniętym konturze. Łączniki korzystają z rzeczywistych stycznych, nadal wymagając min. promienia 3,5 m, a pasy obwiedni co najmniej 6,5 m.

Zmiana kształtu najpierw próbuje zachować pozycje wlotów. Jeśli pełna walidacja odrzuci ten wariant, drugi ograniczony wariant odsuwa wloty promieniowo, dopasowując podłączone drogi przez `JunctionEditing`. Każdy wynik jest pełną transakcją: ID pasów i odcinków obwiedni, kolejne kontynuacje, ręczne ruchy i blokady pozostają, a stacje reguł na zmienionych łukach są remapowane proporcjonalnie. Konflikt lub niemożliwy ręczny tor odrzuca całą operację.

Centralna wyspa deformuje się razem z krzywą. Jej istniejące autorskie wierzchołki zachowują położenie względne w lokalnym układzie kształtu, zamiast być zastępowane nowym konturem. Pozostałe wyspy zachowują swoje kontury. Dotychczasowa edycja wysp pozostaje niezależna i nadal wymaga zmieszczenia konturów poza pasami.

Walidacja zmienionych dróg własnych nie ufa samemu ID węzła ani buforowi geometrii: oś musi odpowiadać modelowi krzywej. Powierzchnie łączników są pojedynczymi zamkniętymi wstęgami, zamiast setek stykających się czworokątów; zmniejsza to liczbę wielokątów operacji union i usuwa szwy pomiędzy próbkami tej samej wstęgi. Jeśli wynik ma dodatkowy oddzielony obszar, stosowane jest domknięcie morfologiczne Clipper2 z budżetem 1 mm, po którym ponownie wymaga się jednej połączonej jezdni. Nie odrzuca się po prostu dodatkowych konturów według pola; większa szczelina nadal jest błędem. Granica obwiedni używana do kontroli krzyżowania łączników oraz pasów omijających jest rzeczywistą krzywą, nie kołem o promieniu ograniczającym elipsę.

## Obsługa

W panelu ronda rozwiń **Kształt obwiedni**. Skale X/Z i obrót zmieniają geometrię, **Szablon elipsy** daje proporcje 1,4:1, a **Przywróć koło** usuwa skale i modelowanie. Średnica wyspy jest średnicą bazową przed skalowaniem.

**Modeluj ośmioma uchwytami** albo kategoria uchwytów **Obwiednia ronda** pokazuje osiem punktów krzywej bazowej. Przeciąganie działa promieniowo w lokalnym układzie kształtu; punkt wpływa łagodnie na sąsiedni obszar. Alt pomija siatkę. Podgląd korzysta z dotychczasowego workera ostatniego żądania; puszczenie czeka na końcowe przeliczenie, Esc anuluje. Ctrl+Z/Y obejmuje całe rondo, dojazdy i reguły.

## Zapis i granice

Format **v11** dodaje kształt. Migracja v10 dopisuje koło (skale 1, obrót 0, osiem wag 1), bez regeneracji ID, dróg, torów i wysp. Fixture v10 pochodzi z rzeczywistego wcześniejszego zapisu. Kompilator **v8** uwzględnia parametry kształtu i rzeczywiste geometrie pasów w fingerprintcie.

Obsługiwane są gładkie wypukłe obwiednie z jednolitą liczbą 1–3 pasów. Lokalne zanikanie pasów, wklęsłe pierścienie i dowolne zamknięte spline z niezależnie przesuwanymi węzłami nie są częścią tego modelu. Wagi wynoszą 0,5–2, skale osi 0,5–3; limity krzywizny, konturów i połączeń są dodatkowe. Większa swoboda wymaga osobnych lokalnych węzłów, jawnych przejść pasów albo dalszej pracy. Weryfikacja kompozycji oraz ograniczeń konwersji należy do E8.3c; E9 nie jest rozpoczęte.


## Weryfikacja

Pełny zestaw Edit Mode: **313/313** testów zaliczonych, w tym 12 nowych przypadków dla elips 1–3-pasmowych, stałej metrycznej szerokości i ciągłości, lokalnego uchwytu i stabilnych ID, blokad i reguł, powrotu do koła bez pierścienia i z pierścieniem, niepoprawnych kształtów, zmienionej drogi własnej/bufora, migracji v10, granicy naprawy szczelin, ręcznego toru z dojazdem oraz omijania eliptycznej obwiedni.


Play Mode: postawiono szablon elipsy dwupasmowej, zmieniono obrót względem wlotów, sprawdzono osiem uchwytów oraz rzeczywiste przeciągnięcie i puszczenie uchwytu myszą. Potwierdzono zakończenie workera, kompilację bez błędów, undo/redo, powrót do koła i zapis/otwarcie v11 z niezmienionym fingerprintem. Niedozwolone przeciągnięcie zostało anulowane po puszczeniu, z identycznym dokumentem jak przed operacją. Obejrzano renderowanie i potwierdzono postęp klatek. Skomplikowane układy pozostawiono do odbioru użytkownika; nie wykonywano samodzielnego buildu.

Do sprawdzenia ręcznie: skale i obrót własnego ronda, uchwyty z Alt przy włączonej siatce, połączone dojazdy oraz Ctrl+Z/Y. Następny krok: E8.3c — kompozycje i ograniczenia podłączania/konwersji, w tym zgłoszone nieregularne węzły czterowlotowe.


Końcowa kompilacja i bieżąca konsola: 0 błędów, 0 warningów. Play Mode wyłączony, scena bez niezapisanych zmian. E8.3b zaakceptowano do zapisania commitem.


## Automatyczna edycja wlotami (korekta E12)

Nowe BoundaryDriven używa RoundaboutSettings.AutomaticShape. Wyspa oraz kierunki wlotów są wyprowadzane z obwiedni i nie mają ręcznych uchwytów. Asymetryczne rozciąganie aktualizuje wagi istniejącego radialnego splajnu C2. Normalne wlotów i miejsca łączenia ścieżek uwzględniają metrykę owalu. Układ T ma trzy otwarcia i pełny łuk po stronie bez wlotu. Model nadal przechowuje rzeczywiste pasy obwiedni i lokalne ruchy, bez skrótów przez wyspę.

Stary tryb pozostaje zgodny z zapisami. W automatycznym nie stosuje się preskryptywnego minimum promienia 6,5 m; pozostają dodatnia krzywizna, brak przecięć i kontrola przestrzeni pojazdu. Szczegóły bieżącego zakresu/testów: BUILD_UI_MIGRATION.md. Nie dodano trójkątnych wysepek ani programów świateł/symulacji.
