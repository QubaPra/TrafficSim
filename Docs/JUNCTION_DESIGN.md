# Zatwierdzony kierunek — uniwersalny edytor skrzyżowań

Decyzja użytkownika z 2026-10-27: plan ma wspierać możliwie szeroki zakres rzeczywistych układów, w szczególności polskich skrzyżowań. Wybrano **automatyczne propozycje z pełną ręczną korektą**, oparte na jednym modelu wlotów, powierzchni i przejazdów. Gotowe T, X i ronda będą szablonami startowymi tego modelu.

Decyzję i prototyp zapisano w `4f406506`. E7.2 jest zaakceptowany i zapisany w `1976b28b`: [JUNCTION_GEOMETRY.md](JUNCTION_GEOMETRY.md). E7.3 jest zaakceptowany i zapisany w `d646e3e`: [JUNCTION_EDITING.md](JUNCTION_EDITING.md). E7.4 jest zaakceptowany i zapisany w `1591744`: [AUTOMATIC_JUNCTIONS.md](AUTOMATIC_JUNCTIONS.md). E7.5 i kompaktowe zaczepy są zaakceptowane i zapisane w `fa689eb`: [JUNCTION_ISLANDS.md](JUNCTION_ISLANDS.md). E7.6 jest zaimplementowany i czeka na odbiór: [JUNCTION_STABILIZATION.md](JUNCTION_STABILIZATION.md). Następny krok po akceptacji to E8. Dalsze punkty tej decyzji nie oznaczają ukończenia całego E7.

## Stan zastany i zachowanie wykonanej pracy

E1–E6 są zaakceptowane. Prototyp T z E7.1 jest checkpointem: ma trzy stałe kierunki, jeden wspólny przekrój, geometrię edytowalną przed podłączeniem dróg i osobne tory przejazdów. Jego obrót nie zmienia kąta pojedynczego wlotu. [T_JUNCTIONS.md](T_JUNCTIONS.md) opisuje działającą implementację i poprzednią weryfikację 183 testów.

Zachowujemy graf pasów, jawne `JunctionMovement`, stabilne ID, Enabled i ręczne decyzje, konflikty, historię, walidację oraz kompilację niezależną od renderera. Uogólnienia wymagają model wlotów, generator powierzchni i reguły przebudowy połączonych dróg. Nie mnożymy osobnych sztywnych implementacji T/X/5-wlotów.

**Brak prototypu uzupełniony w E7.2:** osobny region pobocza zastąpił samą linię obrysu jako jego reprezentację. Jezdnia, linie i pobocze mają odrębne grupy geometrii, z ciągłością narożników względem przekrojów wlotów. To wykonany fundament, nie ukończenie wysp lub innych rodzajów boków skrzyżowania.

## Co użytkownik ma móc zbudować

| Układ | Sposób odwzorowania |
|---|---|
| T pod kątem | Niezależne położenie i styczna każdego wlotu; automatyczne narożniki i ręczna korekta |
| Nieregularne pięć dróg | Lista wlotów bez ograniczenia wynikającego z nazwy typu, różne szerokości i liczby pasów |
| Wąska droga wewnętrzna przy głównej | Mały indywidualny wlot, bez wymuszania symetrycznego poszerzenia całego węzła; reguły ruchu konfigurowane osobno |
| Rozdzielone jezdnie i przesunięte wloty | Indywidualne osie, separatory oraz jeden lub kilka powiązanych węzłów |
| Wyspa centralna / kanalizująca | Kontur wyspy, rzeczywista powierzchnia i wysokość, otwór w jezdni oraz przejazdy wokół niej |
| Prawoskręt omijający węzeł | Zwykły pas lub droga z własnymi połączeniami i wyspą; ten sam edytor i graf |
| Rondo | Jezdnia obwiedniowa z pasami, lokalne wloty/wyjazdy, wyspa centralna i opcjonalny przejezdny pierścień |

Celem jest zdecydowana większość typowych i wiele nietypowych układów. Nie obiecujemy automatycznego rozwiązania każdej geometrii jednym kliknięciem. Trudne przypadki mogą wymagać ręcznej korekty lub kompozycji kilku węzłów. Granice wynikają z wykonalności geometrycznej i przyjętych klas pojazdów, nie z listy nazw gotowców.

## Rozdzielenie danych

1. **Wloty i graf:** powiązanie z istniejącą drogą i stacją przycięcia, indywidualna pozycja/styczna/przekrój, porty oraz dozwolone przejazdy. Liczba wlotów jest daną, a nie stałą trzech lub czterech elementów.
2. **Powierzchnie:** obrys zewnętrzny z konturami wewnętrznymi oraz regiony jezdni, poboczy, chodników, dróg rowerowych, wysp i powierzchni wyłączonych. Różne regiony mogą mieć różną wysokość i dostępność.
3. **Tory przejazdu:** jawne splajny między pasami, propozycje generatora i trwałe ręczne nadpisania. Każdy tor podlega sprawdzeniu ciągłości, kierunku, dostępnej przestrzeni i obwiedni pojazdu.
4. **Oznakowanie i zasady:** linie, strzałki, przejścia, znaki, sygnalizacja i pierwszeństwo mają własne dane. Ich pozycje wynikają z geometrii, ale reguł nie wyprowadza się z kąta skrętu lub rozmiaru drogi.

Zmiana wlotu lub wyspy regeneruje lokalnie zależne dane. Ręczne nadpisanie pozostaje, jeśli jest poprawne; konflikt jest raportowany przed zatwierdzeniem. Nie gubimy ustawień po cichu. Tymczasowa blokada geometrii podłączonego T zostanie zastąpiona przebudową obejmującą wszystkie zależne drogi i reguły w jednej transakcji undo/redo.

## Pobocza i granice

- Pobocze posiada szerokość i rodzaj powierzchni; jego początek/koniec oraz krawędzie pochodzą z rzeczywistego przekroju drogi.
- Domyślne pobocze ma być zachowane także w narożnikach, z płynnym przejściem szerokości między drogami. Nie tworzyć szczelin, nakładających się pasów powierzchni ani skoku linii na styku.
- Biała linia krawędziowa może leżeć na granicy jezdni i pobocza. Nie traktujemy jej jako fizycznego pobocza ani jako zewnętrznej krawędzi każdej powierzchni naraz.
- Przy odgałęzieniach pobocze musi być właściwie przycięte lub zakończone; nie może przecinać jezdni przejazdowej. Chodnik, droga rowerowa i krawężnik mają własne połączenia narożników.
- Wyspa wyniesiona, przejezdny pierścień i malowana powierzchnia wyłączona mają różne właściwości. Tylko jawnie dopuszczony ruch może korzystać z regionu przejezdnego; fizyczna wyspa nie może być ignorowana przez tory.
- Przy korekcie istniejącego T zachować ID i intencję geometrii pasów. Jeśli poprawna geometria wymaga zmiany toru, musi być to widoczne w propozycji, a nie wykonane bez informacji.

## Backend geometrii i przyszła symulacja

Zweryfikowane i przypięte w E7.2: [Clipper2](https://github.com/AngusJohnson/Clipper2) do operacji logicznych/odsunięć oraz [LibTessDotNet](https://github.com/speps/LibTessDotNet) lub równoważny backend do triangulacji konturów z otworami. Rewizje, licencje, lokalny wariant double i wyniki testów są w [JUNCTION_GEOMETRY.md](JUNCTION_GEOMETRY.md). Dołączono wyłącznie źródła bibliotek C# i assembly bez zależności od Unity; backend nie używa triangulatora Clipper2.

Backend należy ukryć za adapterem. Punkty wielokątów przeliczać w lokalnym układzie z ustaloną precyzją; oryginalne splajny, stacje, pochodzenie danych i układ CRS pozostają niezależne. Kwantyzacja geometrii pomocniczej nie zmienia całej mapy w siatkę kafelków ani nie zastępuje dokładności danych źródłowych. Walidować wklęsłe obrysy, otwory, styki, małe krawędzie i odległe współrzędne.

Rondo jest generatorem zwykłej sieci pasów na obwiedni i lokalnych włączeń. Przyszłe pojazdy jadą po tej obwiedni z rzeczywistą długością trasy. Nie powstaje osobny model ruchu, który omija standardowe połączenia, konflikty lub reguły.

Obecny snapshot i graf nadal są podstawą przyszłego backendu. Gabaryty pojazdów, dokładność danych, prędkości, kierunki i pierwszeństwo pozostają jawnymi właściwościami. Sam poprawny render nie dowodzi gotowości do rzetelnych pomiarów ruchu.

## Zmieniona kolejność

- **E7.1:** istniejący prototyp T jako checkpoint; zachowujemy użyteczną implementację i testy.
- **E7.2 — zaakceptowany, commit `1976b28b`:** uogólnienie modelu wlotów, regiony powierzchni, ciągłość poboczy, backend geometrii z otworami i migracja v5.
- **E7.3 — zaakceptowany:** ręczna edycja ukośnych i nieregularnych węzłów, pięciu i większej liczby dróg, małych wjazdów oraz podłączonych wlotów. Kategorie uchwytów, autorskie pary pasów i krzywe, lokalna transakcja podłączonych dróg, format v7.
- **E7.4 — zaakceptowany:** automatyczne propozycje T/X i ukośnych przecięć podczas budowania; podział/przycięcie/remapping używają tych samych usług. Możliwe jest dołączenie końca nowej drogi do powierzchni istniejącego węzła. Ograniczenia przekrojów, wysokości i reguł w wycinanym środku opisano w instrukcji etapu.
- **E7.5 — zaakceptowany, commit `fa689eb`:** wyspy, kanalizacja ruchu, powierzchnie wyłączone i wydzielone tory. Nowe węzły mają przekroje zaczepów przy krawędzi placu zamiast długich prostych dojazdów. Wyspy respektują referencyjną obwiednię samochodu, a przejezdne regiony ograniczają klasy pojazdów w grafie; trudniejsze gabaryty pozostają do rozszerzenia przed symulacją.
- **E7.6 — wykonany, do odbioru:** szablony na wspólnym modelu, styki krzywych, okrągłe/eliptyczne wyspy, podgląd uchwytów w tle, stabilizacja regeneracji i diagnostyki, referencyjne testy całego E7. [Obsługa i ograniczenia](JUNCTION_STABILIZATION.md).
- **E8:** ronda z tego samego modelu powierzchni i pasów, najpierw jedno-, następnie wielopasowe i nieregularne.

Dokładne kryteria odbioru są w [PLAN_IMPLEMENTACJI.md](PLAN_IMPLEMENTACJI.md). Każdy krok podlega przeglądowi użytkownika; szablon czterowlotowy nie jest już następną samodzielną implementacją przed uogólnieniem fundamentu.
