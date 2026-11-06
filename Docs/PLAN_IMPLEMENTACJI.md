# TrafficSim — plan implementacji edytora dróg

Data opracowania: 2026-10-25. Aktualizacja: 2026-10-29. Status: E1–E6 zaakceptowane; prototyp E7.1 i kierunek uniwersalnych skrzyżowań zapisane w `4f406506`. E7.2 zaakceptowany i zapisany w `1976b28b`; E7.3 zaakceptowany i zapisany w `d646e3e`; E7.4 zaakceptowany i zapisany w `1591744`; E7.5 i kompaktowe wloty zaakceptowane i zapisane w `fa689eb`. E7.6 i korekty odbioru zaakceptowane i zapisane w `afc8a0a`. E7 zamknięty po odbiorze; E8.1 i poprawki zaakceptowane w `95718c3`; E8.2 zaakceptowany w `88bf792`; E8.3a zaakceptowany w `8f23c40`; E8.3b zaakceptowany w `12a1f17`; E8.3c zaakceptowany, 326 zaliczonych testów i kontrola Play Mode; E8 zamknięty w udokumentowanym zakresie. E9.1 zaakceptowany i zapisany w `4e3998a9`; E9.2 zaimplementowany z poprawkami odbioru i uproszczeniem do presetów Liniowy/Gładki S; 365 zaliczonych testów i kontrola Play Mode uproszczonego UI, zaakceptowane przez użytkownika. E9.2 zapisano w `c2aed22`; E9.3 zaakceptowano: automatyczne podpory, przekrój i widok poziomów; 376 zaliczonych testów i kontrola Play Mode. E9.3 zapisano w `b321c55`; E10.1 zaakceptowano mechanicznie, 391 zaliczonych testów i kontrola Play Mode; poprawiono wygląd końca z opcjonalną liczbą. E10.1 zapisano w `ca22563`; E10.2 zaimplementowano, 405 zaliczonych testów pełnej regresji, 14 testów końcowej korekty, kontrola Play Mode i audyt bez powtórzeń. Zaakceptowano po poprawkach odbioru i zapisano w `390b397`. E10.3 zaimplementowano; 426/426 testów regresji, audyt jednego przebiegu bez duplikatów oraz kontrola Play Mode, w tym wyjście bez wyjątków. E10.3 zaakceptowano; drobne problemy wizualne azylu odłożono na później. E10.3 zapisano w `4c47908`. Uproszczone E10.4 zaimplementowano; 444/444 testów i kontrola Play Mode, zaakceptowano — grupy i ręczne stany sygnałów; E10.4 zapisano w `e21d5d5`; E11 zaimplementowano w doprecyzowanym zakresie; 24 testy modułu, 468/468 pełnej regresji oraz kontrola Play Mode; zaakceptowano. Makieta HTML E12 została uzgodniona; checkpoint przed rozpoczęciem przenoszenia UI do Unity.

Dokument obejmuje drogę od pustego projektu Unity 6.7 beta do samodzielnej aplikacji Windows z kompletnym trybem budowania dróg. Uwzględnia wymagania przyszłej symulacji o dużej liczbie pojazdów, importu rzeczywistych sieci i wykonywania pomiarów. Nie obiecuje automatycznej rekonstrukcji dowolnego miejsca ani konkretnej wydajności przed wykonaniem benchmarków.

Uzgodniona polityka weryfikacji: podczas implementacji sprawdzać działanie w Unity Editor, kompilację skryptów i celowane testy. Samodzielny build Windows wykonywać wyłącznie na wyraźną prośbę użytkownika; historyczne punkty planu o buildach nie są automatycznym upoważnieniem do ich ponawiania.

Konfiguracja Unity, URP, Codex/MCP, Git, LFS i Smart Merge jest zamknięta i usunięta z aktywnego TODO. Stan wyjściowy opisują [PROJECT_SETUP.md](PROJECT_SETUP.md) i [UNITY_INTEGRATION.md](UNITY_INTEGRATION.md). Nie odtwarzać projektu, sceny startowej ani konfiguracji przy rozpoczynaniu następnego zadania.

Aktywna lista etapów:

- [x] E1 — rdzeń danych, jednostki, zapis i historia (zaakceptowany).
- [x] E2 — współrzędne, interaktywna kamera, mapa i wskazywanie (zaakceptowany).
- [x] E3 — geometria osi i pierwsza droga (zaakceptowany po poprawkach).
- [x] E4 — narzędzie budowy, przyciąganie i podgląd poprawności (zaakceptowany po poprawkach wizualnych).
- [x] E5 — przekroje, pasy i ich edycja (zaakceptowany).
- [x] E6 — topologia i kompilacja sieci (zaakceptowany).
- [x] E7 — uniwersalne skrzyżowania: niezależne wloty, obrys i pobocza, edycja ręczna, automatyka i wyspy (zaakceptowany w opisanych granicach).
- [x] E8 — ronda i złożone połączenia zbudowane z tego samego modelu.
- [ ] E9 — wysokości, mosty i wiadukty.
- [x] E10 — znaki, przejścia i ręczna sygnalizacja (zaakceptowane; programy odłożone).
- [x] E11 — punkty pojawiania/znikania i względne wagi (kotwice pomiarów odłożone).
- [ ] E12 — pełny interfejs i wygoda edycji.
- [ ] E13 — niezawodny zapis i odzyskiwanie.
- [ ] E14 — duże mapy i wydajność.
- [ ] E15 — sprawdzenie granic przyszłych integracji.
- [ ] E16 — stabilizacja i wydanie.

Pierwszy build funkcji aplikacji, panel UI, działająca krzywa i zadania Burst nie były częścią zakończonej konfiguracji. Weryfikować je przy implementacji odpowiednich funkcji, bez tworzenia jednorazowej aplikacji demonstracyjnej ani dodatkowego bootstrappera.

## 1. Wynik obecnego projektu

Wersja 1.0 ma pozwalać zbudować, edytować, sprawdzić, zapisać i ponownie otworzyć sieć dróg w uruchomionej aplikacji, bez korzystania z Unity Editor.

Zakres wersji 1.0:

- Płaska, pusta mapa bez jezior, zabudowy i przeszkód; rozmiar edytowalny.
- Świat 3D z domyślną ortograficzną kamerą z góry i pomocniczym widokiem skośnym do kontroli wysokości.
- Swobodne drogi oparte na splajnach, opcjonalna drobna siatka i przyciąganie do istniejącej sieci.
- Drogi jedno- i dwukierunkowe, osobna konfiguracja pasów i szerokości, także przekroje asymetryczne.
- Dodawanie, usuwanie, łączenie i rozdzielanie pasów, pasy włączenia, wyłączenia i skrętu.
- Automatyczna propozycja skrzyżowania oraz ręczna edycja wlotów, obrysu, narożników i przejazdów między pasami.
- Ukośne T, nieregularne skrzyżowania cztero-/pięciowlotowe i większe poprawne układy, asymetryczne drogi oraz mały wjazd wewnętrzny przy szerokiej drodze głównej.
- Gotowe T/X i ronda jako szablony inicjalizujące wspólny edytowalny model; niezależna konfiguracja każdego wlotu i podłączanie istniejących dróg.
- Rzeczywiste powierzchnie poboczy, chodników i dróg rowerowych oraz wyspy wyniesione, przejezdne i obszary wyłączone z ruchu.
- Edytowalne przejścia dla pieszych, linie zatrzymania, ograniczenia prędkości, pierwszeństwo, STOP i sygnalizacja.
- Punkty lub odcinki źródeł i ujść ruchu, bez generowania pojazdów.
- Mosty, wiadukty i płynne najazdy obsługiwane między innymi przez Page Up / Page Down.
- Zielony/czerwony podgląd budowy i opis przyczyny błędu, ostrzeżenia dotyczące jakości sieci.
- Wybieranie, przesuwanie, edycja, duplikowanie, usuwanie oraz wielokrokowe undo/redo.
- Wyszukiwana biblioteka szablonów, panel właściwości, konfigurowalne skróty.
- Zapis wersjonowanej mapy, automatyczny zapis, odzyskiwanie i diagnostyka.
- Walidacja i kompilacja danych pasów do niezależnego od renderowania obrazu sieci.
- Udokumentowane testy funkcjonalne i wyniki wydajności na podanej konfiguracji sprzętu.

Poza obecną wersją: jadące samochody, piesi jako agenci, pomiary przepustowości, modele kierowców, pełny import OSM/OpenDRIVE, pobieranie map z internetu, realistyczna zabudowa, fizyka zderzeń, multiplayer i edytor terenu. Obecna wersja przygotowuje i sprawdza granice integracji tych funkcji.

„Kompletny” nie oznacza automatycznego rozwiązania każdej możliwej geometrii. Aplikacja jasno pokazuje obsługiwane przypadki, umożliwia ręczne połączenia i bezpiecznie odrzuca układy geometrycznie niewykonalne. Wielopoziomowy węzeł można zbudować z ramp, dróg i skrzyżowań; specjalistyczne szablony każdego rodzaju węzła nie są warunkiem 1.0.

Zatwierdzona decyzja: [JUNCTION_DESIGN.md](JUNCTION_DESIGN.md). Celem jest odtworzenie zdecydowanej większości spotykanych układów przy użyciu wspólnych narzędzi. Nietypowy przypadek może wymagać ręcznej pracy lub kompozycji kilku węzłów. Nazwa szablonu nie ogranicza liczby wlotów ani ich kątów. Historyczne ograniczenia prototypu T nie są kontraktem produktu. E7.2 usunął stałe kąty i wspólny przekrój oraz dodał powierzchnie poboczy. E7.3 zastępuje blokadę geometrii po podłączeniu lokalną walidowaną transakcją i dodaje ręczne nadpisania.

## 2. Ustalenia technologiczne

| Obszar | Decyzja |
|---|---|
| Silnik | Unity `6000.7.0b5`, wersja przypięta w ProjectVersion.txt |
| Platforma pierwsza | Windows x64, klawiatura i mysz |
| Rendering | Universal 3D / URP, proste materiały, bez zależności od nowych eksperymentalnych efektów |
| Język | C# |
| Interfejs aplikacji | UI Toolkit; najpierw test działania w buildzie, adapter prezentacji niezależny od domeny |
| Sterowanie | Input System z mapami akcji i możliwością zmiany przypisań |
| Krzywe | Własny model geometrii; Unity Splines jako adapter/narzędzie, bez zależności formatu mapy od pakietu |
| Obliczenia równoległe | Jobs + Burst + Collections + Mathematics, po weryfikacji zgodności pakietów |
| ECS | Granica integracji i eksperyment techniczny; brak wymogu przepisywania całego edytora na Entities |
| Testy | Unity Test Framework oraz testy czystego rdzenia bez uruchamiania sceny |
| Dane mapy | Własny wersjonowany format, stabilne identyfikatory, jawne jednostki |
| Szablony | ScriptableObject jako wygodny format autorski, eksportowalne definicje niezależne od obiektów sceny |
| Docelowa symulacja | Niezależny backend, własny lub adapter zewnętrzny, np. SUMO |

Unity 6.7 jest w fazie beta [S1]. Obecny zestaw to edytor `6000.7.0b5`, URP/Core RP `17.7.0` i Pipeline `0.9.1-exp.1`, z opisaną lokalną poprawką Core RP. Wersje są zapisane w projekcie. Aktualizacja Unity lub pakietu jest osobnym zadaniem z weryfikacją dotkniętych funkcji. Przed wydaniem 1.0 ponownie ocenić przejście na stabilne wydanie 6.7, jeśli jest dostępne. Nowe zależności dodawać dopiero wtedy, gdy implementowana funkcja rzeczywiście z nich korzysta.

Pakiety firm trzecich do triangulacji lub geometrii wybierać po eksperymencie na trudnych przypadkach. Odizolować je adapterem i zapisać wersję oraz warunki użycia. Nie uzależniać grafu dróg od konkretnego generatora siatki.

W E7.2 zweryfikowano i przypięto Clipper2 do operacji logicznych oraz LibTessDotNet w double do triangulacji konturów z otworami. Źródła z licencjami i sumami są odizolowane za PolygonBackend. Nie korzystamy z triangulatora Clipper2. Rewizje, precyzja i testy: [JUNCTION_GEOMETRY.md](JUNCTION_GEOMETRY.md). Prosty algorytm obrysu T i triangulacja prostego wielokąta nie stanowią docelowego rozwiązania dla wysp. Operacje pomocnicze wykonuje się w lokalnym układzie z jawną precyzją; autorstwo splajnów i dane pomiarowe pozostają w double, niezależnie od kwantyzacji backendu geometrii.

## 3. Architektura i kierunek zależności

```text
UI aplikacji / narzędzia myszy / skróty
                |
                v
Komendy i transakcje -> Edytowalny dokument mapy -> Zapis/odczyt
                              |
                  Walidacja i analiza zmian
                         /             \
                        v               v
             Geometria widoku     Kompilator sieci
                        |               |
                        v               v
                  Unity / URP     NetworkSnapshot
                                        |
                          przyszły backend symulacji

Przyszły importer -> model pośredni + raport -> komendy / dokument mapy
```

Trzy różne reprezentacje są konieczne:

1. Dokument autorski: czytelny, elastyczny i wygodny do edycji, z identyfikatorami i pochodzeniem danych.
2. Skompilowana sieć: zwarte tablice, indeksy, długości i relacje, zoptymalizowane do odczytu przez przyszłą symulację.
3. Widok: siatki, materiały, obiekty znaków, zaznaczenia i poziomy szczegółowości. Możliwy do całkowitego odtworzenia z dokumentu.

Ani Mesh, ani Transform, ani GameObject nie są źródłem prawdy o sieci. Zmiana kamery nie zmienia topologii. Widoczność fragmentu mapy nie decyduje o jego istnieniu w przyszłej symulacji.

Proponowane moduły / assembly definitions:

| Moduł | Odpowiedzialność | Dopuszczalne zależności |
|---|---|---|
| `TrafficSim.Core` | Identyfikatory, jednostki, wersje, podstawowe typy liczbowe | Biblioteka standardowa C# |
| `TrafficSim.Geometry` | Krzywe, profile, przecięcia, odległości, obwiednie | Core |
| `TrafficSim.Network` | Drogi, pasy, węzły, reguły, dokument | Core, Geometry |
| `TrafficSim.Commands` | Transakcje, historia, zestawy zmian | Network |
| `TrafficSim.Validation` | Diagnostyka geometrii i topologii | Network, Geometry |
| `TrafficSim.Persistence` | Serializacja DTO, migracje, integralność | Network, Core |
| `TrafficSim.Compilation` | Deterministyczna kompilacja obrazu sieci | Network, Validation |
| `TrafficSim.RuntimeData` | Kontrakty skompilowanej sieci i przyszłej symulacji | Core |
| `TrafficSim.UnityAdapters` | Splines, Jobs/Burst, natywne bufory, współrzędne renderera | Moduły rdzenia + Unity |
| `TrafficSim.Rendering` | Generowanie nawierzchni, oznakowanie, LOD, picking | Network, UnityAdapters |
| `TrafficSim.App` | Narzędzia budowania, UI, kamera, konfiguracja | Moduły usług + Unity |
| `TrafficSim.ImportContracts` | Pośredni format importu, źródła i niepewność | Core, Network |

Kompilator zależy od kontraktów RuntimeData; RuntimeData nie zależy od dokumentu autorskiego. Rdzeń nie korzysta z `UnityEngine` ani `UnityEditor`. Narzędzia developerskie Unity Editor są opcjonalnym dodatkiem, nie miejscem implementacji trybu budowania.

Nie tworzyć dziesiątek pustych abstrakcji. Interfejsy wydzielać na rzeczywistych granicach: zapis, geometria, projekcja współrzędnych, kompilacja, importer i backend symulacji.

Proponowany układ projektu Unity w katalogu repozytorium:

```text
Assets/TrafficSim/
  Core/ Geometry/ Network/ Commands/ Validation/
  Persistence/ Compilation/ RuntimeData/ ImportContracts/
  UnityAdapters/ Rendering/ App/
  Content/RoadProfiles/ Signs/ Materials/ Templates/
  Scenes/Bootstrap.unity
  Scenes/RoadEditor.unity
  Tests/EditMode/ PlayMode/ Fixtures/ Performance/
Packages/
ProjectSettings/
Docs/
```

Każdy moduł ma własny asmdef; testy osobne assemblies. Zależności tylko w ustalonym kierunku. Artefakty generowane, cache i buildy mają osobne katalogi. Nie traktować katalogów Library/Temp jako części kodu projektu.

## 4. Model danych, który trzeba ustalić przed edytorem

### 4.1. Współrzędne i precyzja

- Jednostki wewnętrzne: metry, sekundy, radiany; prędkość w m/s, prezentacja km/h.
- Autorska geometria w `double`, niezależna od `Vector3` i `Transform`.
- Mapa syntetyczna od początku posiada lokalny metryczny układ współrzędnych. Nie musi posiadać fikcyjnej geolokalizacji.
- Metadane umożliwiają późniejsze zapisanie CRS, położenia geograficznego początku, osi, jednostek, pionowego układu odniesienia i historii transformacji.
- Renderowanie używa lokalnych współrzędnych `float` względem przesuwanego początku świata. Zmiana tego początku nie zmienia dokumentu ani zapisu.
- Długie drogi dzielą się na fragmenty renderowania, ale podział widoku nie tworzy dodatkowych logicznych skrzyżowań.
- Dla odległego obszaru lub rozległego importu wybiera się odpowiednią projekcję i kontroluje zniekształcenia; nie przelicza stopni geograficznych na metry jednym globalnym mnożnikiem.
- Rozdzielić długość poziomą osi referencyjnej `s` od rzeczywistej długości przestrzennej toru pasa. Pozycje znaków, profile i przyszły ruch muszą używać jawnie określonej miary.
- Wprowadzić `GeometryToleranceProfile`: osobne tolerancje przecięć, ciągłości połączeń, próbkowania widoku i kompilacji sieci. Roboczy cel dokładności łączenia punktów to centymetr w lokalnym układzie, do sprawdzenia na prototypie; promień przyciągania interfejsu jest odrębną, większą wielkością.
- Tolerancja splajnu nie dowodzi dokładności danych źródłowych. Zachować rozdzielenie błędu aproksymacji i niepewności pomiaru/importu.

### 4.2. Główne encje

| Encja | Najważniejsze dane |
|---|---|
| `MapDocument` | ID, wersja schematu, wersja edycji, układ współrzędnych, katalog obiektów, metadane |
| `Road` | Stabilne ID, oś referencyjna, profil wysokości, odcinki przekroju, relacje z końcami |
| `ReferenceAlignment` | Łańcuch odcinków geometrycznych, parametry, tabele długości, tolerancja aproksymacji |
| `RoadSection` | Przedział osi z określonym przekrojem i przejściami szerokości |
| `Lane` | Stabilne ID, kierunek względem osi, funkcja szerokości, typ, dostęp pojazdów, oznakowanie |
| `LaneTransition` | Początek/koniec pasa, taper, rozdzielenie lub scalenie, dozwolone powiązania |
| `LanePort` | Koniec pasa, orientacja, wysokość, szerokość, identyfikator właściciela |
| `LaneConnection` | Jawne połączenie portów lub ruch przez węzeł, geometria i ograniczenia |
| `Junction` | Lista niezależnych wlotów, obrys z otworami, regiony powierzchni, ruchy i ręczne nadpisania; szablon jest metadanymi inicjalizacji |
| `JunctionApproach` | Referencja rzeczywistej drogi i miejsca przycięcia, pozycja i styczna, indywidualny przekrój oraz porty pasów |
| `SurfaceRegion` / `Boundary` | Jezdnia, pobocze, chodnik, droga rowerowa, krawężnik, wyspa lub oznakowanie; geometria, wysokość i uprawnienia są osobnymi właściwościami |
| `ConflictZone` | Nakładające się obszary ruchu i uczestniczące przejazdy; reguły rozstrzygania mają odrębne powiązania |
| `Roundabout` | Szablon wyspy, jezdni obwiedniowej i wlotów; wynikowo zwykłe pasy, lokalne włączenia/wyłączenia i węzły |
| `Crosswalk` | Obszar przejścia, końce, powiązane pasy, konflikty i sterowanie |
| `TrafficRule` | Rodzaj reguły, kierunek, zakres, warunki, wartość i źródło |
| `SignalHead` / `SignalGroup` | Ruchy wlotu lub etap przejścia, grupa i ręczny kolor; przyszły sterownik programów po ukończeniu edytora dróg |
| `TrafficBoundary` | Źródło/ujście, powiązane pasy, miejsce wejścia i wyjścia, dane do przyszłego scenariusza |
| `MeasurementAnchor` | Typ lokalizacji pomiaru, obiekt, przedział/pozycja, ID; bez wyników symulacji |
| `SourceReference` | Dostawca, zewnętrzne ID i wersja, data, dane pierwotne, status jakości |

Road nie musi być skierowany: kierunki mają poszczególne pasy. Dwie osobne jezdnie rozdzielone fizycznie mogą być dwoma Road powiązanymi logicznie. Umożliwić nieparzyste i asymetryczne przekroje, zmiany szerokości i nieregularne wloty.

Pierwszy backend geometrii: odcinki proste i sześcienne krzywe Béziera. Model powinien umożliwiać zachowanie przyszłych polilinii, łuków i klotoid albo ich aproksymację z zapisaną tolerancją. Nie deklarować bezstratnego importu geometrii, której obecny backend nie reprezentuje dokładnie.

### 4.3. Stabilność identyfikatorów i edycja

- Identyfikator pasa nie jest jego numerem w tablicy ani indeksem od lewej.
- Zmiana szerokości i kolejności nie tworzy nowych ID istniejących pasów.
- Rozcięcie drogi tworzy jednoznaczną mapę starych przedziałów na nowe; przenosi znaki, przejścia, źródła, połączenia i kotwice pomiarowe.
- Scalenie posiada analogiczną mapę; niezgodne reguły trafiają do diagnostyki.
- Usunięcie pasa wymaga policzenia skutków i pokazania ich w podglądzie. Pozostawienie wiszącego odwołania jest błędem implementacji.
- Kopia fragmentu otrzymuje nowe ID i zachowuje relacje wewnątrz kopii. Połączenia z obiektami poza kopią nie powstają automatycznie.
- Reguły są zakotwiczone w drodze/pasie i odległości wzdłuż niego, nie tylko w punkcie świata.
- Ręczne poprawki połączeń skrzyżowania mają pierwszeństwo przed generatorem. Niemożliwa do zachowania poprawka jest raportowana; generator nie usuwa jej po cichu.

### 4.4. Reguły i nieznane dane

Znak graficzny i reguła ruchu są osobnymi elementami. Przestawienie modelu znaku przy poboczu nie musi zmieniać miejsca obowiązywania ograniczenia.

Wartość może mieć status: określona ręcznie, zaimportowana, wywnioskowana, domyślna, nieznana. Tam, gdzie to potrzebne, przechowywać pochodzenie na poziomie właściwości, nie tylko całej drogi. Przykład: liczba pasów pochodzi z OSM, szerokość jest domyślna, sygnalizacja pochodzi z pomiaru terenowego.

Nie zastępować brakującej wartości zerem. Dla przyszłego eksportu do symulacji powstaje raport przyjętych założeń. Niektóre braki blokują kompilację trybu badawczego, inne wymagają jawnego profilu wartości domyślnych. Zapis szkicu jest zawsze możliwy.

### 4.5. Wspólny model skrzyżowań i powierzchni

- Wloty mają niezależne kąty, pozycje, styczne, liczbę i rodzaje pasów, szerokości, pobocza i pozostałe elementy przekroju. Obrót całego szablonu nie zastępuje edycji kąta pojedynczego wlotu.
- Graf powiązań pasów, krzywe przejazdów, powierzchnie oraz oznakowanie/reguły są odrębnymi danymi. Ręcznie narysowana nawierzchnia sama nie tworzy przejazdu; poprawny graf nie legalizuje toru przez fizyczną wyspę.
- Obrys może być wklęsły i zawierać otwory. Każda krawędź ma własny sposób zakończenia, wyokrąglenie i rodzaj pobocza/krawężnika; nie narzucać jednego promienia całemu węzłowi.
- Pobocze jest pasem powierzchni o szerokości i typie odziedziczonym z drogi. Linia krawędziowa jest oznakowaniem granicy jezdni i pobocza, nie zastępuje tego pasa. Geometria musi prawidłowo kończyć pobocze przy odgałęzieniach i nie prowadzić go przez tory ruchu.
- Wyspa wyniesiona, powierzchnia wyłączona z ruchu i przejezdny pierścień mają różną semantykę. Wymuszają właściwy przebieg pasów i walidację dostępnej przestrzeni; nie są samą dekoracją na asfalcie.
- Generator proponuje obrys, narożniki i przejazdy. Użytkownik może edytować je niezależnie oraz wrócić do automatyki dla wybranego elementu, z podglądem skutków. Zachowane, poprawne nadpisania nie znikają przy regeneracji.
- Zmiana podłączonego wlotu obejmuje lokalną przebudowę dróg, portów, powierzchni, przejazdów, reguł i kotwic. Tymczasowa blokada prototypu T zostanie zastąpiona walidowaną transakcją i pełnym undo/redo.
- Liczba wlotów nie jest zakodowana w nazwie typu. Złożone, przesunięte układy mogą składać się z kilku powiązanych węzłów; nie wymuszać jednego wielkiego obszaru dla każdej grupy pobliskich dróg.
- Migracja obecnego v5 zachowuje ID, wloty, krzywe przejazdów, stany Enabled i reguły. Nie zastępować istniejących map świeżo wygenerowanym domyślnym T. Nowy schemat wprowadzić jawnie, gdy zmieni się rzeczywisty kontrakt danych.

## 5. Przepływ każdej operacji budowania

```text
Wskazanie -> wybór celu przyciągania -> kandydat geometrii
 -> wstępna analiza przestrzenna -> propozycja zmian topologii
 -> dokładna walidacja -> podgląd wyniku i skutków
 -> zatwierdzenie jedną transakcją -> aktualizacja lokalnych zależności
 -> regeneracja widoku i unieważnienie właściwych cache
```

- Podgląd nie modyfikuje trwałego dokumentu.
- Kandydat obejmuje też podział istniejących dróg, połączenia pasów i przeniesienie oznakowania.
- Ten sam kod waliduje podgląd i zatwierdzenie; nie mogą dawać sprzecznych wyników.
- Zielony oznacza dozwoloną operację; czerwony błąd blokujący. Dopuszczalna operacja z ostrzeżeniem pozostaje zielona i ma osobny znacznik oraz opis.
- Samo przecięcie nawierzchni nie oznacza błędu, jeśli kandydat prawidłowo zamienia je w skrzyżowanie.
- Undo/redo odtwarza pełną transakcję, a nie listę efektów wizualnych.
- Komenda zwraca `ChangeSet`: zmienione/usunięte ID, obszar, zależności, mapę przekształceń pozycji i diagnostykę.
- Zadanie w tle pracuje na migawce i numerze rewizji. Wynik dla nieaktualnej rewizji jest odrzucany.
- Transakcje mają semantyczny opis, np. „Dodaj drogę i utwórz dwa skrzyżowania”.

Maszyna stanów narzędzia drogi: bezczynność, wybór początku, wybór końca, ustawianie krzywizny, podgląd wysokości, zatwierdzenie/anulowanie. Każdy stan ma jawne działanie Escape, kliknięcia i zmiany narzędzia. Przeciąganie uchwytu jest jedną operacją undo, a nie setkami wpisów.

## 6. Etapy implementacji i kryteria odbioru

Kolejność jest istotna. Nie przechodzić do rozbudowanej biblioteki skrzyżowań przed sprawdzeniem transakcji, ID i połączeń pasów.

### E1 — rdzeń danych, jednostki, zapis i historia

Wykonano i zaakceptowano: niezależne assemblies, niezmienny dokument, ID i jednostki, statusy i źródła wartości, podstawowe dane osi/pasów/połączeń/reguły, atomowe komendy i undo/redo, format v1 i jawny punkt migracji, trwały fixture oraz 28 testów EditMode. Istniejąca scena ma właściwy punkt uruchomienia `RoadEditorApplication`. Kontrakty i ograniczenia: [CORE_DATA.md](CORE_DATA.md). Renderowanie dróg i UI pozostają w kolejnych etapach.

Zadania:

- Wprowadzać moduły Core, Network, Geometry, Commands i Persistence wraz z rzeczywistym kodem danego kroku; nie tworzyć pustych klas i katalogów na zapas.
- Zaimplementować stabilne ID, dokument, rewizje, jednostki i statusy danych.
- Wprowadzić komendy Create/Delete/Update, grupowanie i atomowe transakcje.
- Opracować pierwszy schemat mapy i round-trip zapisu, bez serializowania obiektów Unity.
- Wprowadzić migrator schematu, nawet jeśli istnieje początkowo tylko jedna wersja.
- Dodać minimalny syntetyczny dokument dwóch dróg, kilku pasów, połączenia i znaku.
- Dodać celowane testy niezmienników zapisu, referencji i transakcji, gdy te mechanizmy powstaną. Jednorazowe dane robocze i raporty trzymać w `.agent-work/`; stałe fixture potrzebne do regresji są częścią testów produktu.
- Podłączyć pierwszy potrzebny punkt uruchamiania aplikacji w istniejącej scenie `RoadEditor`; kolejne usługi dodawać wraz z funkcjami, które ich używają.

Odbiór: zapis/odczyt zachowuje dane, ID i referencje. Cofnięcie całej serii operacji odtwarza dokument początkowy, redo odtwarza końcowy. Błąd w środku transakcji nie pozostawia częściowych zmian.

### E2 — współrzędne, mapa, kamera i wskazywanie

Wykonano i zaakceptowano: nawigację z mapą akcji Input System, zoom pod kursorem, obrót i widok skośny, wybór punktu/fokus, niezależne przełączniki siatki i snappingu, wysokość wskazywania, bramkę UI, przesuwany początek świata, obszar mapy z undo/redo i zapisem v2 oraz migracją v1, indeks obwiedni dróg i rejestr dokładnych wskazań widoków. Testy podstawowe zaliczone. Rzeczywiste widoki dróg/pasów/uchwytów i węzłów korzystają z tego rejestru po ich dodaniu w E3–E7; w E2 nie ma niewidocznych atrap do zaznaczania. Sterowanie, ograniczenia i lista ręcznego odbioru: [WORLD_VIEW.md](WORLD_VIEW.md).

Zadania:

- Wykorzystać istniejące płaskie podłoże i kamerę sceny `RoadEditor`. Dodać konfigurowalne granice oraz interfejs odpytywania wysokości terenu, początkowo zwracający zero.
- Kamera ortograficzna: przesuwanie, zoom pod kursorem, obrót, wycentrowanie zaznaczenia, powrót do widoku z góry.
- Pomocniczy widok skośny oraz filtr aktywnej wysokości przy wskazywaniu nakładających się dróg.
- Transformacja współrzędnych dokumentu na lokalny układ renderowania i przesuwanie początku.
- Siatka zależna od zoomu; jej widoczność jest niezależna od aktywnego przyciągania.
- Wskazywanie punktu świata, obiektów, pasów i uchwytów; priorytety między UI i światem.
- Indeks przestrzenny na obwiedniach dróg, węzłów i elementów, aktualizowany lokalnie.

Odbiór: przejście do odległego fragmentu mapy i przesunięcie początku nie zmienia zapisanej geometrii; brak widocznego skoku. Kamera działa tak samo niezależnie od FPS. Kliknięcie UI nie buduje drogi pod panelem.

### E3 — geometria osi i pierwsza droga

Implementacja i ręczny odbiór: [ROAD_GEOMETRY.md](ROAD_GEOMETRY.md). Etap obejmuje własną geometrię, profil wysokości, nawierzchnię, oznakowanie, podstawowe tworzenie drogi i edycję uchwytów. Pełna biblioteka i zaawansowany proces budowania pozostają w E4/E5. Użytkownik zaakceptował E3 po poprawkach.

Weryfikacja: 41/41 testów EditMode, rendering prostej/S-łuku/najazdu i dokładny test trafienia w Play Mode; build Windows x64 zakończony sukcesem oraz sprawdzony start aplikacji. 7 ostrzeżeń dostarczonych testów strippera Core RP opisano w dokumencie etapu. Ręczny odbiór dotyczy zwłaszcza klikania i przeciągania; automatyczna symulacja myszy Pipeline nie dała wiarygodnego wyniku, więc nie jest traktowana jako zaliczony test interakcji.

Poprawki z odbioru użytkownika: stałe wskazanie trybu i togglowanie B/N; interpolowany ciąg klikanych punktów z zakończeniem na istniejącej geometrii; opóźnione zatwierdzanie liczb, jawna edycja parametrów zaznaczonego odcinka i czytelne jednostki; Shift do wspólnego przesuwania kotwic na tej samej wysokości; mocniejszy widok skośny oraz naprawa zwalniania widoku po Play Mode. Łącznie 47 zaliczonych przypadków testowych i celowana kontrola panelu/kontrolera w edytorze. Bez kolejnego buildu. Poprawki zaakceptowane przez użytkownika.

Zadania:

- Proste i sześcienne Béziery, uchwyty, edycja stycznych, wstawianie i usuwanie punktów.
- Osobny profil wysokości; na początku stała wysokość i prosty najazd.
- Adaptacyjne próbkowanie z tolerancją błędu, tablica długości, konwersja parametru krzywej na odległość i odwrotnie.
- Odnajdywanie najbliższego punktu, dzielenie krzywej, ograniczanie odcinka i obliczanie obwiedni.
- Profile przekroju i generowanie pierwszej nawierzchni, początkowo bez skrzyżowań.
- Rama drogi stabilna na łukach i podjazdach; kontrola odwróconych normalnych i skoków orientacji.
- Rozpoznawanie samoprzecięć i zbyt ciasnych łuków; offset pasa nie jest zwykłym przesunięciem pojedynczych wierzchołków.
- Ciągłość materiału i oznakowania zależna od odległości, a nie liczby próbek.
- Jeśli implementacja korzysta z Unity Splines, dodać i sprawdzić pakiet na tym etapie. Bieżące sprawdzenie prowadzić w edytorze. Build Windows i jego raport umieszczać w `.agent-work/` dopiero po wyraźnym żądaniu użytkownika.

Odbiór: prosta, S-łuk, ciasny łuk, droga długa i profil wzniesienia renderują się poprawnie. Długość zbliża się do rozwiązania referencyjnego wraz z zaostrzaniem tolerancji. Niepoprawna krzywa daje diagnostykę, bez NaN i zawieszeń.

### E4 — narzędzie budowy, snapping i podgląd

Wykonano: kontynuację od zaznaczonego końca, cele końców/węzłów/osi i świadomie wybieranych portów pasów, histerezę i Tab, wyłączenie Alt, pomoc kąta Shift, blokady K/L i liczby, marker celu/stycznej oraz podgląd z natychmiastową ścieżką dla krótkich propozycji i pracą w tle dla większych, anulowaniem i kontrolą migawki/generacji. 60 testów zaliczonych; celowana kontrola w Play Mode bez błędów i ostrzeżeń. Kontynuacja i porty są geometryczne — topologia ruchu pozostaje w E6/E7. Szczegóły, granice i ręczny odbiór: [ROAD_BUILDING.md](ROAD_BUILDING.md). Bez buildu i bez commita do akceptacji. Następny etap: E5.

Poprawki z odbioru E4: usunięto oczekiwanie na bezruch kursora — typowe krótkie propozycje walidują się od razu, większe pozostają w tle. Dla edycji wysokości przyjęto wariant A: cały zaznaczony odcinek na wskazanym poziomie i dopasowanie wspólnych kotwic sąsiadów z zachowaniem dalszych przyłączy. Oddzielono zmianę szerokości od wysokości. Łącznie 60 zaliczonych testów i kontrola renderowanego A–B–C z zerowymi szczelinami. E4 nadal oczekuje akceptacji; bez commita i bez buildu.

Na prośbę użytkownika pozostano w E4 i poprawiono czytelność wysokości: kamera i siatka nie podążają za poziomem edycji, shader dróg ma cienie, uniesione odcinki mają poglądowy pomost/podpory i miarkę względem gruntu. Zmiana dotyczy widoku, nie dodatkowych reguł mostów E9. Sprawdzono wizualnie i dwoma celowanymi testami renderowania; nadal bez buildu i bez commita.

E4 wraz z poprawkami wizualnymi został następnie zaakceptowany przez użytkownika. Dalsza implementacja przechodzi do E5.

Zadania:

- Narzędzie odcinka prostego, krzywej i kontynuowania istniejącej drogi.
- Przyciąganie pozycji, kąta, stycznej, wysokości, końca drogi i portów pasów.
- Hierarchia kandydatów: jawnie wskazany port, koniec drogi, oś/odcinek, siatka; jawne przełączanie kandydatów.
- Promień wyszukiwania oparty na pikselach ekranu i przeliczany na świat; histereza zapobiegająca przeskakiwaniu między celami.
- Podgląd przyszłego połączenia i pokazanie elementu, do którego następuje przyciąganie.
- Chwilowe wyłączenie snappingu, blokada kąta i długości, ręczne wartości liczbowe.
- Walidacja wstępna w każdej aktualizacji; kosztowna analiza z debouncingiem, anulowaniem i kontrolą rewizji.
- Kolory podglądu, zwięzły błąd przy kursorze i pełna diagnostyka w panelu.

Odbiór: można zbudować ciąg dróg bez mikroszczelin i ręcznego wyrównywania. Escape nie zmienia dokumentu. Brakujące obliczenie walidacji jest oznaczone jako oczekujące, nie jako zielone pozwolenie.

### E5 — przekroje, pasy i ich edycja

Wykonano: 12 parametrycznych presetów, edycję listy pasów i ich metadanych z zachowaniem ID, profile szerokości i zakotwiczenie przekroju, Merge/Split/LaneChange, oznakowanie i strzałki oraz raport skutków edycji referencji z atomowym undo/redo. Zapis v4 z migracją starszych map, dostosowane porty/kontynuacja i poglądowe podpory. Weryfikacja: 136 zaliczonych przypadków testowych, kontrola panelu/konstrukcji w Play Mode i rendering; bez buildu. Instrukcja i granice: [LANES_AND_PROFILES.md](LANES_AND_PROFILES.md). Bez commita przed akceptacją. Poprawki odbioru: automatyczna edycja parametrów, obrys dowolnego kształtu z zastępowaniem zaznaczenia, pola mieszane i wspólna historia wyboru oraz danych. Drugi odbiór: boki drogi, białe oznakowanie, stałe krótkie tapery, strzałka naprowadzająca, domyślne zaczepy pasów z bezpośrednimi LaneConnection i diagnostyką końców, poprawki szablonów i kotwic krzywej. Trzeci odbiór: wspólna rama łączenia dla budowania i przeciągania, utrzymanie stycznych sąsiadów i pętli, blokada zajętych grup, czerwony podgląd nawierzchni i anulowanie błędnego dropu, pobocza domyślne i siatka G/H 5 m. Czwarty odbiór: propagacja przez cały wspólny węzeł 4+2+2, filtrowanie niezgodnych zaczepów przed wyborem, edycja niezależna od wysokości nowych punktów i reset stycznej odłączanego końca. Następny E6 — topologia i kompilacja sieci.

Zadania:

- Parametryczna biblioteka dróg, początkowo jedno- i dwukierunkowych, z wariantami liczby pasów.
- Panel listy pasów: kierunek, szerokość, typ, dozwolone klasy pojazdów, oznakowanie granic.
- Asymetryczne układy, pas rozdzielający i osobne jezdnie; brak założenia symetrii wokół osi.
- Zmiana liczby pasów wzdłuż drogi przez sekcje i ciągłe funkcje szerokości.
- Dodawanie i kończenie pasa, taper, połączenie i rozwidlenie; odcinki do zmiany pasa jako osobna relacja dostępności.
- Oznakowanie linii ciągłych/przerywanych oraz strzałek zgodne z kierunkiem pasa.
- Edycja kierunku z raportem wpływu na istniejące połączenia i reguły.
- Widok debug: ID, kierunki, szerokości, sekcje, połączenia.

Odbiór: da się utworzyć 1->2, 3->2, wydzielony pas skrętu i pas włączenia. Zwężający się pas kończy się poprawnym przejściem, a nie zerowej długości połączeniem. Zmiana kierunku nie pozostawia połączeń prowadzących pod prąd.

### E6 — topologia, porty i kompilacja pierwszej sieci

E5 zaakceptowano i zapisano w `0b4c0a5d`. E6 zaakceptowano i zapisano w `eb00fe8`. E6 wykorzystuje istniejące zaczepy i `LaneConnection`: nie dodaje drugiego sposobu łączenia. Wykonano deterministyczny snapshot CSR z geometrią i zakresem manewrów, konsumenta osiągalności bez sceny, diagnostykę oraz podział/scalanie z remappingiem reguł i połączeń. Dodano kontrolę szkicu/gotowości i ochronę zapisu wymagającego gotowej sieci. Interfejs plików pozostaje w E13. Szczegóły i ręczne sprawdzenie: [NETWORK_TOPOLOGY.md](NETWORK_TOPOLOGY.md).

Aktualizacja wizji: łączenie istniejących dróg odbywa się przez zaczepy pasów. Snap do końca/węzła osi oraz osi nie konkuruje z nim. Dołączenie do wnętrza drogi wymaga topologii i geometrii skrzyżowania w E7. Shift dodaje kliknięcia i obrysy do wyboru, a Shift+przeciąganie kotwicy nadal przenosi wspólny węzeł. Zmienna wysokość jest pokazywana jako „—”, z zakresem w tooltipie. Nie wdrażamy poprzednich skrótów geometrycznych jako pozornych połączeń ruchu. Weryfikacja: 162 zaliczone przypadki testowe, kontrola w Play Mode i aktualna konsola bez błędów/ostrzeżeń; bez buildu.

Zadania:

- Połączenie dróg port-do-portu z kontrolą kierunku, szerokości, wysokości i stycznej.
- Jawny graf pasów oraz dozwolone zmiany pasa odróżnione od następstwa pasów.
- Podział i scalenie drogi z przenoszeniem zakotwiczonych obiektów.
- Rozpoznawanie ślepych końców, odłączonych składowych i brakujących połączeń.
- Pierwszy kompilator: mapowanie stabilnych ID na zwarte indeksy, tablice sąsiedztwa, geometria pasów i długości.
- Wynik deterministyczny przy tej samej mapie, konfiguracji i wersji kompilatora.
- Osobny tryb zapisu szkicu i sprawdzenia gotowości do przyszłej symulacji.

Odbiór: testowy konsument bez sceny Unity potrafi odczytać skompilowaną sieć i znaleźć połączenia między wybranymi pasami. Zapis i ponowny odczyt nie zmieniają osiągalności.

### E7 — skrzyżowania automatyczne i parametryczne

Zatwierdzono podejście **automatyka + pełna ręczna korekta na wspólnym modelu**. Nie budować osobnych, sztywnych modeli dla T, X i kolejnych liczb wlotów. Szczegóły decyzji, granice i status prototypu: [JUNCTION_DESIGN.md](JUNCTION_DESIGN.md).

**E7.1 — checkpoint prototypu, wykonany.** Zachować obecne T, jego graf, stabilne ID, przejazdy, Enabled, konflikty, rendering, historię i zapis v5 jako punkt wyjścia. Poprzednia weryfikacja: 183 testy oraz Play Mode/Game View, bez buildu. [T_JUNCTIONS.md](T_JUNCTIONS.md) opisuje stan działającego prototypu. Historyczny brak pobocza wewnątrz węzła został uzupełniony w E7.2 przez osobny region powierzchni. Ten checkpoint nie oznacza ukończenia docelowego edytora skrzyżowań.

Kolejne kroki, każdy z odbiorem użytkownika przed commitem:

1. **E7.2 — uniwersalne wloty, obrys i pobocza (zaakceptowany).**
   - Stan: commit `1976b28b`; wspólny Junction/JunctionApproach, niezależne kąty i przekroje w panelu, regiony jezdni/pobocza, backend wielokątów z otworami, migracja v5→v6 bez regenerowania starych dróg i krzywych. 204 zaliczone testy i celowana kontrola Play Mode/Game View, bez buildu. [Instrukcja i granice](JUNCTION_GEOMETRY.md).
   - Uogólnić `TJunction` do wspólnego modelu o zmiennej liczbie wlotów, z niezależnym kątem, pozycją, styczną i przekrojem każdego z nich. Zachować działający szablon T jako pierwszego konsumenta tego modelu i migrację istniejących map.
   - Rozdzielić nawierzchnię jezdni, powierzchnie poboczy i pozostałe regiony od białych linii. Naprawić ciągłość rzeczywistego pobocza przez narożniki i styki; domyślnie zachować pobocza wynikające z dróg.
   - Wprowadzić backend operacji na wielokątach i triangulacji z otworami za adapterem, z testami precyzji i trudnych konturów. Nie zmieniać surowych splajnów ani grafu w format konkretnej biblioteki.
   - Odbiór: dawny T działa na nowym modelu bez utraty ID/przejazdów; można ustawić ukośny wlot i inne przekroje, a pobocze ma szerokość i powierzchnię, nie samą linię. Podgląd oraz undo/redo obejmują pełną zmianę.
2. **E7.3 — ręczna edycja nieregularnych węzłów (zaakceptowany).**
   - Stan: dodawanie/usuwanie wlotów, uchwyty pozycji/kierunku, ręczne narożniki i tory, konkretne pary pasów X–Y, atomowa przebudowa podłączonych dróg i wlotów sąsiada, zachowanie reguł/ID, migracja v6→v7. Poprawka odbioru dodaje jawne rozsunięcie przy dodawaniu wlotu oraz usuwa kwadratowy koszt puli triangulatora i część powtórnych obliczeń. 217 zaliczonych testów i celowana kontrola panelu oraz gestów w Play Mode, bez buildu i bez commita przed odbiorem. [Obsługa, transakcje, pomiar i ograniczenia](JUNCTION_EDITING.md).
   - Bezpośrednie łączenie zewnętrznych zaczepów z poprawki odbioru E7.2 pozostaje dostępne. E7.3 rozszerza je o późniejszą edycję podłączonego wlotu z walidacją zależnego otoczenia; nie wymaga sztywnego gotowca X ani drogi pośredniej przy zgodnych przekrojach i wysokościach.
   - Dodawać, usuwać, przesuwać i obracać wloty; obsłużyć nieregularne pięć dróg i większe geometrycznie poprawne układy, a także mały wjazd do drogi głównej.
   - Edytować obrys i narożniki oraz podpięcia pasów X–Y i krzywe przejazdów. Przebudowywać połączone drogi lokalnie, zachowując stabilne ID, reguły i ręczne nadpisania.
   - Odbiór: ukośne T, asymetryczny węzeł pięciowlotowy i małe odgałęzienie powstają bez tworzenia nowego typu gotowca. Po edycji podłączonego wlotu nie ma rozerwań, a historia odtwarza całą operację.
3. **E7.4 — automatyka na istniejącej sieci (zaakceptowany).**
   - Stan: automatyczne T/X i ukośne przecięcia podczas budowania, przyciąganie do wnętrza osi drogi, dodatkowy wlot po zakończeniu drogi w powierzchni istniejącego węzła, cięcia splajnów, remapping zachowanych pasów/reguł i zewnętrznych połączeń. Wiele przecięć jest jedną transakcją; różne poziomy pozostają rozdzielone. 229 zaliczonych testów i celowana kontrola myszy w Play Mode, bez buildu; commit `1591744`. [Obsługa i bieżące ograniczenia](AUTOMATIC_JUNCTIONS.md). Dalsze trudne układy i stabilizacja pozostają w E7.6; wyspy są kolejnym E7.5.
   - Tworzyć propozycje T/X i skośnych skrzyżowań po przecięciu dróg lub dołączeniu końca do środka drogi. Obsłużyć dołączenie do wolnego miejsca istniejącego węzła.
   - Wykonać cięcia, przycięcia i remapping pasów/reguł, wspólną powierzchnię oraz propozycję przejazdów tą samą usługą co edycja ręczna. Respektować wysokość i nie tworzyć połączenia pod wiaduktem.
   - Odbiór: automatyczne układy można dalej ręcznie poprawiać. Kilka przecięć jednej operacji jest kompletną transakcją albo zostaje odrzucone z jednoznacznym powodem; mapa nie jest częściowo zmieniona.
4. **E7.5 — wyspy i kanalizacja ruchu (zaakceptowany).**
   - Zatwierdzona korekta: nowe węzły są placem z krótkimi przekrojami zaczepów (0,25 m) zamiast obowiązkowych prostych dojazdów. Drogi zewnętrzne prowadzić zwykłymi krzywymi. Automatyka próbuje mniejszych placów; zachowuje promień minimalny i dokładną walidację. Starsze mapy zachowują długości; opcjonalny przycisk skraca je atomowo z dopasowaniem sąsiadów.
   - Stan: lokalne kontury wysp wyniesionych, przejezdnych i wyłączonych oznakowaniem, otwory jezdni, powierzchnie/boki/kreskowanie, edycja punktów i przesuwanie całości. Referencyjna obwiednia 4,5 × 1,8 m blokuje kolidujące tory; wyspa przejezdna ogranicza dostęp klas pojazdów w grafie. Zachowane tory można poprawiać ręcznie lub próbować dwusegmentowego objazdu. Zapis v8 i migracja v7 zachowują stare dane; snapshot kompilatora v5 zawiera wyspy. 238 zaliczonych testów. [Obsługa i granice](JUNCTION_ISLANDS.md). Pełne obwiednie zestawów ciężarowych oraz dowolny planer omijania przeszkód nie są ukończoną funkcją.
   - Dodawać edytowalne kontury wysp i otwory w powierzchni jezdni. Rozdzielić wyspę wyniesioną, przejezdną i obszar wyłączony oznakowaniem.
   - Umożliwić pas omijający, wydzielony prawoskręt i rozdzielone wloty; przejazdy oraz obwiednie pojazdów muszą respektować dostępne powierzchnie.
   - Odbiór: wyspa pośrodku węzła i wysepka prowadząca prawoskręt mają faktyczną geometrię i wpływ na dozwolone tory, można je zapisać, skompilować i cofnąć. Detale przejść i sterowania pozostają w E10.
5. **E7.6 — szablony, regeneracja i stabilizacja wspólnego edytora (zaakceptowany).**
   - Stan: inicjalizacje T/X/wjazdu lokalnego na jednym modelu, koła i elipsy obok trójkątów/prostokątów wysp, osobny snap styku krzywych i lokalne złączenie zgodnego łańcucha na potrzeby cięcia. Złożony remapping zachowuje reguły, odniesienia i odległe końce. Uchwytami steruje istniejący worker ostatniego żądania, z oczekiwaniem na wynik po puszczeniu i anulowaniem. Picking nakładających się punktów wybiera najbliższy kursorowi. [Opis, obsługa i granice](JUNCTION_STABILIZATION.md).
   - Przegląd architektury obejmuje nieregularne pięć wlotów i syntetyczny fixture georeferencyjny EPSG:2180. Nie dodano importera ani osobnego modelu X. Zapis v8 i kompilator v5 pozostają bez zmian. Pełne zamknięcie E7 nastąpi po odbiorze użytkownika; dalsze ronda należą do E8.
   - Weryfikacja: 250 zaliczonych testów, kontrola myszy w Play Mode (szablon X, koło/elipsa/trójkąt, ostatnia pozycja po puszczeniu, anulowanie, styk dwóch krzywych, undo/redo i zapis). Aktualna kompilacja/konsola bez błędów i ostrzeżeń. Bez buildu Windows i bez commita przed odbiorem E7.6.
   - Uzupełnić szybkie szablony T, X i typowych wjazdów jako ustawienia początkowe, zawsze odblokowane do dalszej edycji na wspólnym modelu.
   - Domknąć regenerację z podłączonymi drogami, zachowanie ręcznych krzywych i blokad przejazdów, czytelną diagnostykę, deterministyczny zapis oraz wydajność lokalnego podglądu.
   - Odbiór: testy referencyjne obejmują kąty, różne liczby i szerokości pasów, zmianę liczby wlotów, zapis/migrację, wysokości, brak miejsca i ręczne nadpisania. Cały E7 zamknąć dopiero po tych sprawdzeniach.

W każdym kroku geometria, ruchy i reguły pozostają osobne. Konflikty wyliczać z zajmowanych obszarów i jawnych gabarytów, nie tylko z przecięć osi. Pierwszeństwo nie wynika z kąta skrętu ani wielkości drogi; jego edytor jest w E10. Niemożliwe zakręty, samoprzecięcia i zbyt ciasne wloty zgłaszają błąd, zamiast po cichu zmieniać projekt użytkownika. Zestaw odbioru stopniowo rozszerzać wraz z implementowanymi krokami, bez budowania rozbudowanych układów ręcznie przez agenta.

### E8 — ronda i bardziej złożone połączenia

E8 wykorzystuje wloty, regiony, wyspy, ręczne przejazdy i regenerację z E7. Rondo tworzy jezdnię obwiedniową z pasami i lokalnymi włączeniami/wyłączeniami. Nie zastępuje obwiedni skrótami łączącymi każdy wjazd z wyjazdem.

- **E8.1 — zaakceptowany:** rondo jednopasowe, rzeczywiste pasy obwiedni i lokalne wjazdy/wyjazdy, edytowalna wyspa centralna i opcjonalny przejezdny pierścień, niezależne wloty. Snapshot zawiera uporządkowaną obwiednię i miejsca łączenia ruchu; pierścień i wyspa mają różne uprawnienia i wysokości. Zapis v9, migracja v8, kompilator v6. 275 zaliczonych testów po poprawkach odbioru: bufor geometrii, niezależny kierunek wlotu, pięć wlotów bez wymuszania dużej wyspy, stała szerokość dojazdu, C na zewnątrz, centralna wyspa od 1 m średnicy i przyciski zapisu/otwierania mapy. [Obsługa, architektura i ograniczenia](ROUNDABOUTS.md).
- **E8.2 — zaakceptowany:** kołowe ronda z 1–3 pasami obwiedni, asymetryczne przekroje wlotów/wylotów, dopasowanie szerokości łączników, jawne zmiany pasów i ich blokady oraz wydzielony prawoskręt omijający. Wybór pasa pierścienia dla lokalnego przejazdu zachowuje nadpisania autorskie. Zapis v10 z migracją v9, kompilator v7; ciągłość każdego pasa, blokady i omijanie są częścią grafu. Cała obwiednia ma jednakową liczbę pasów; lokalne zanikanie pasów pierścienia wymaga dalszej pracy E8.3, a zewnętrzne przejścia przekroju używają profili E5. [Obsługa, architektura i ograniczenia](MULTILANE_ROUNDABOUTS.md).
- **E8.3:** podłączanie istniejących dróg i przekształcanie węzła w rondo z pełnym podglądem/remappingiem; nieregularny obrys, ręczne korekty i kompozycje kilku lokalnych węzłów. Ze względu na zmianę topologii i osobną walidację kształtu etap ma poniższe kroki odbioru. Układy turbinowe odwzorowywać wspólnymi narzędziami, jeśli model je obsługuje; wyspecjalizowany generator nie jest warunkiem 1.0.
- **E8.3a — zaakceptowany:** konwersja istniejącego T/X/nieregularnego węzła w kołowe rondo, asynchroniczny podgląd pełnej transakcji, dopasowanie dojazdów i sąsiednich węzłów, jawny remapping stacji/pasów, zatwierdzenie/anulowanie i historia. Zachować reguły i metadane; odrzucać nieprzenoszalne zakazy, ręczne pary/tory i obrys. [Obsługa i kontrakt](ROUNDABOUT_CONVERSION.md).
- **E8.3b — zaakceptowany:** eliptyczna i modelowana ośmioma uchwytami gładka wypukła obwiednia. Skale osi, obrót względem wlotów i lokalny spline zmieniają rzeczywiste pasy z metrycznymi odsunięciami i zachowaniem ID, blokad oraz reguł. Walidacja krzywizny, obwiedni auta i przyłączeń odrzuca konflikt atomowo. Zapis v11, migracja v10, kompilator v8; 313 zaliczonych testów i kontrola Play Mode. [Obsługa, model i ograniczenia](ROUNDABOUT_SHAPES.md). Wklęsłe pierścienie, swobodne zamknięte spline oraz lokalnie zanikające pasy wymagają dalszej jawnej topologii i nie są uznane za wdrożone.
- **E8.3c — zaakceptowany:** kompozycje dwóch rond i zwykłego węzła, dokowanie wolnego wlotu już podłączonego węzła do przesuniętej/pochylonej w planie drogi oraz opcjonalne promieniowe/równomierne dopasowanie konwersji. Zachowanie wybranej wyspy, dojazdów, pomiarów, dostępu i starych relacji; ochrona wewnętrznych kontynuacji pierścienia i rozdzielonych wysokości. [Obsługa i ograniczenia](ROUNDABOUT_COMPOSITIONS.md). Odbiór zamknął E8 w udokumentowanym zakresie. Wklęsłe/swobodne pierścienie, lokalne zanikanie pasów i generator turbinowy pozostają dalszym rozwojem; E9 nie jest rozpoczęte.
- **Przebudowa rond (R1–R5 — w toku):** nowy system budowy polskich rond (`RoundaboutPlan` — szablony, kształty wyspy koło/owal/zaokrąglony kwadrat/turbina-gwiazdka, odchylone wloty z trójkątnymi wysepkami dzielnymi, sygnalizacja w 1 grupie i rezerwacja pod tramwaj). [Plan i architektura](ROUNDABOUT_REDESIGN.md).

Odbiór: rondo jedno- i dwupasowe z nierównymi kątami wlotów zachowuje kierunki, rzeczywistą długość obwiedni i wszystkie dozwolone ruchy. Zmiana wyspy/wlotu aktualizuje powiązane regiony i konflikty, zachowuje ręczne korekty i undo/redo. Brak torów przechodzących przez nieprzejezdną wyspę. Przyszłe pierwszeństwo włączania jest konfigurowane jako reguła, a nie wnioskowane z geometrii generatora.

### E9 — wysokości, mosty i wiadukty

E8 zaakceptowano w `5fa9772`. E9 ma trzy kroki odbioru: **E9.1** — profile pomostu i wymaganej przestrzeni, kontrola rzeczywistych powierzchni i zapis; **E9.2** — gotowe profile najazdów Liniowy/Gładki S i podgląd wysokości (zaakceptowano; [opis](ROAD_ELEVATION_PROFILES.md)); **E9.3** — konstrukcje, automatyczne podpory poza drogami poniżej, przekrój i wybór poziomów (zaakceptowano; [opis](BRIDGE_STRUCTURES.md)). Ręczne ustawianie, liczba i wymiary podpór są poza bieżącym zakresem zgodnie z odbiorem użytkownika. E9.1 zaimplementowano: fizyczne profile dróg, dokładna w reprezentacji trójkątowej kontrola prześwitu, kontekstowe pola i edycja grupowa, zachowanie profili w topologii, zapis v12/migracja v11 i kompilator v9. Zaliczone 345 testów i kontrola Play Mode; E9.1 zaakceptowano. [Kontrakt i ograniczenia](ROAD_CLEARANCE.md).

Zadania:

- Page Up / Down zmienia wysokość docelową końca lub aktywnego fragmentu; krok konfigurowalny, np. początkowo 5 m.
- Poziom narzędzia jest ułatwieniem interfejsu, a geometria zapisuje ciągłą wysokość w metrach.
- Gotowe profile najazdu: Liniowy i Gładki S, poziom początku/końca oraz opcjonalny zakres i limit spadku. Zmiany stosowane od razu; wykres jest podglądem, bez ręcznej edycji kluczy i stycznych.
- Rozdzielić podniesienie całej drogi od tworzenia najazdu. Podgląd pokazuje dokładny zakres operacji.
- Sprawdzanie wolnego prześwitu uwzględnia wysokość dolnej drogi, grubość pomostu i obrys wymaganej przestrzeni, nie tylko różnicę osi.
- Konstrukcja mostu: nawierzchnia, krawędzie, bariery i automatycznie rozmieszczane proste podpory. Podpory nie mogą wejść w skrajnię drogi poniżej; kolidujące miejsca trzeba ominąć lub pominąć z czytelnym komunikatem. Bez ręcznej konfiguracji podpór w obecnym zakresie.
- Przyłączanie do istniejących dróg na tej samej wysokości z tolerancją; brak automatycznego skoku pionowego.
- Tryb przekroju/profilu i przygaszanie innych poziomów; łatwy wybór drogi pod wiaduktem.
- Interfejs terenu od początku pozostaje niezależny od płaskiej implementacji, aby przyszły teren mógł zmienić ocenę wysokości i kolizji.

Odbiór: można zbudować drogę nad inną, łagodny najazd i zjazd. Niedostateczny prześwit daje czerwony podgląd. Ta sama wysokość i poprawna geometria mogą tworzyć skrzyżowanie; różna wysokość bez prześwitu nie staje się automatycznie poprawnym wiaduktem.

Otwarte po odbiorze E9.2: użytkownik zgłasza częste odrzucanie Linear jako zbyt krótkiego. Diagnoza jest świadomie odłożona; nie uznaje się jej za naprawioną w E9.3.

### E10 — znaki, przejścia i sygnalizacja

E9.3 zaakceptowano i zapisano w `b321c55`. E10 dzieli się na osobne kroki odbioru:

- **E10.1 — znaki prędkości:** B-33/B-34, kierunek i zakres pasa, kotwica niezależna od grafiki, wynikowe przedziały w sieci i zachowanie reguł podczas przebudów. Zaakceptowano mechanikę i poprawiono wygląd końca; 391 zaliczonych testów i kontrola Play Mode. [Obsługa i ograniczenia](SPEED_SIGNS.md).
- **E10.2 — pierwszeństwo i zatrzymanie:** D-1, A-7, B-20, przypisanie do wlotu/manewrów, linie zatrzymania oraz diagnostyka. Zaakceptowano z poprawkami sprzątania i polskiego oznakowania rond; 405 zaliczonych testów, 14 testów końcowej korekty, kontrola Play Mode i audyt bez powtórzeń: kontekstowy panel, reguły wlotów/nadpisania pasów, linie na wlocie lub dojeździe, relacje ustępowania, zapis v15 i kompilator v12. [Kontrakt i granice](JUNCTION_TRAFFIC_CONTROLS.md).
- **E10.3 — typowe przejścia (zaakceptowane):** zebra P-10 i znaki D-6 na zwykłej drodze/dojeździe, kontekstowe dodawanie z wlotu, azyl na istniejącym separatorze, natychmiastowa edycja, historia i usuwanie samego przejścia. Dane zawierają przecięte pasy, stacje oczekiwania i jeden/dwa etapy piesze. Wspólne remapowanie zachowuje przejścia przy podziale/scalaniu i przebudowie dojazdów; przecięcie ich obszaru jest odrzucane atomowo. Zapis v16, migracja v15 i kompilator v13. [Obsługa i granice](PEDESTRIAN_CROSSINGS.md). Zgodnie z decyzją użytkownika nie rozwijać dowolnych przejść przez centralny plac ani przez środek ronda; przejścia przy rondzie umieszczać na zwykłych dojazdach poza obwiednią. Geometria nadal wymaga sprawdzenia, lecz nie trzeba budować uniwersalnego edytora dowolnych tras pieszych w węźle.
- **E10.4 — ręczna sygnalizacja:** sygnalizatory wlotów i etapów przejść, wybór wielu świateł, przypisywanie do grup oraz ręczne stany Wyłączone/Czerwone/Czerwone+żółte/Żółte/Zielone (piesi: czerwone/zielone/wyłączone). Bez automatycznego przełączania, zegara ani edytora faz w tym kroku. 18 testów modułu i 444/444 pełnej regresji oraz kontrola Play Mode; zaakceptowano. Zapis v17, migracja v16 i kompilator v14. [Obsługa i granice](MANUAL_SIGNALS.md).

Zadania:

- Katalog ograniczeń prędkości, końca ograniczenia, pierwszeństwa, ustąpienia i STOP.
- Wskazywanie zakresu reguły: droga/pas, kierunek i przedział. Rozstrzyganie nakładających się reguł według jawnej polityki.
- Automatyczne lub ręczne linie zatrzymania, poprawnie zakotwiczone po zmianie kształtu wlotu.
- Przejścia przez jeden lub kilka pasów, opcjonalne azyle, połączenia do przyszłego grafu pieszego.
- Korzystać z regionów i wysp E7/E8: azyl, krawężnik, przejezdny pierścień i malowana powierzchnia mają różne właściwości. Oznakowanie nie zastępuje fizycznej powierzchni ani jej dostępności.
- Sygnały przypisane do ruchów i grup, a nie tylko do wizualnego słupa.
- Grupy jednego rodzaju i ręczna zmiana ich koloru, zapis, historia oraz zachowanie referencji przy przebudowie geometrii. Programy faz i okresy międzyzielone są odłożone.
- Ostrzeżenie dla jednoczesnego ręcznego zielonego kolidujących ruchów pojazdów. Pełna walidacja programów, konfliktów z pieszymi i ruchów warunkowych należy do późniejszego sterownika.
- Statyczny podgląd aktualnego ręcznego stanu świateł; bez automatyki.
- Profile reguł drogowych, początkowo ruch prawostronny. Dane nie kodują na stałe jednej jurysdykcji.

Odbiór: zmiana limitu wpływa na dane sieci; przestawienie grafiki znaku nie zrywa reguły. Da się skonfigurować skrzyżowanie ze światłami i przejściem oraz wyświetlić przypisania ruchów. Ręczne stany nie oznaczają gotowego programu sterowania.

**Odłożone decyzją użytkownika — po ukończeniu budowania dróg, przed symulacją pojazdów:** edytor programów i faz, czasy, automatyczne przełączanie, okresy międzyzielone, pełna kontrola kolizji z pieszymi i dopuszczonych warunkowo ruchów. To osobna bramka przed uruchomieniem ruchu, nie warunek odbioru bieżącego E10.4.

### E11 — końcowe punkty ruchu i względne wagi

Stan: zaakceptowane przez użytkownika; 24/24 testy modułu i 468/468 pełnej regresji, kontrola Play Mode. Zapis v18, migracja v17, kompilator v15. [Obsługa i granice](TRAFFIC_BOUNDARIES.md).

Zakres doprecyzowany przez użytkownika: końce dróg służą przyszłemu pojawianiu i znikaniu aut oraz jako początki i cele tras. Bez pojazdów, generatora czasowego ani pomiarów w tym kroku.

- Punkt przypisany do końca drogi; rzeczywiste wolne pasy źródłowe/docelowe wynikają z kierunków i uprawnień. Jeden koniec może obsługiwać obie role.
- Względna waga źródła i opcjonalnie atrakcyjność celu; 0 wyłącza rolę w przyszłym wyborze. Waga należy do punktu, a nie do każdego pasa osobno. Godzinowe natężenia, macierze OD i rozkłady kierowców należą do przyszłego scenariusza.
- Wybór źródeł i osiągalnych celów z normalizacją wag, z zachowaniem klasy pojazdu przez całą trasę. Kontrolna ścieżka grafu bez generowania ruchu.
- Zapis, historia, zachowanie ID, końca i wag przy podziale/scalaniu oraz przebudowie. Nie przenosić po cichu punktu do środka scalonej drogi.
- Celowo oznaczony koniec nie jest brakiem kontynuacji. Nieprawidłowe punkty, brak aktywnych źródeł/celów i źródła bez osiągalnego celu mają diagnostykę szkicu/gotowości.
- Kontekstowy panel i znaczniki źródła/celu; diagnostyka dostępności bez pojazdów.

**Odłożone do symulacji decyzją użytkownika:** kotwice/detektory pomiarów (liczba przejazdów, prędkości, czasy, kolejki). Nie dodawać obecnie encji pomiarowych ani pustych modułów. Strefy podróży, generatory w środku obszaru i przedziały emisji są późniejszym rozszerzeniem, nie bieżącą końcówką drogi.

Odbiór: na końcach sieci można oznaczyć źródła i cele, ustawić różne wagi, uzyskać osiągalne cele oraz cofnąć/zapisać zmiany. Podział zachowuje punkty na właściwych zewnętrznych końcach. Nieosiągalny cel i brak właściwego kierunku są wykrywane.

### E12 — pełny interfejs i wygoda edycji

Aktualny priorytet korekty: zwykłe skrzyżowania jako minimalne T/kwadrat/wielokąt foremny, rozsuwane i obracane przekrojami wlotów bez wystających dojazdów. Układ 5–16 boków zastępuje wcześniejsze dokładanie piątego wlotu do kwadratu. Przebudowa rond pozostaje osobnym, odłożonym krokiem; automatyczne znaki na rondach wyłączone na prośbę użytkownika. Szczegóły i wyniki bieżącego zakresu: `BUILD_UI_MIGRATION.md`.


Krok 1 migracji: natywny układ UXML/USS, Outfit, katalogi i wizualne właściwości zaakceptowane po korektach. Bez nowych powiązań z edycją świata. [Zakres i weryfikacja](BUILD_UI_MIGRATION.md). Krok 1 zapisano w `009d5ee6`. Krok 2a zaakceptowany i zapisany w `6ab2bfb3`, wraz z korektą podglądów świateł/przejść i kursorem. Krok 2b zaimplementowany: lokalne parametry, historia UI i dynamiczne podglądy; poprawiono granice pasów bez wpływu na szerokość drogi, cyfry znaków oraz numerację i wybór tras skrzyżowań/rond. Zaakceptowano w a4ffc650. Krok 3a dróg zaakceptowano w 2a53a22. Krok 3b i korekty zaakceptowano w `04fb32d`. Krok 3c i korekty Elementów zaakceptowano w `1942b423`. Format v20 / kompilator v17 zachowuje niezależne stany głowic, prawe strzałki S-2 i wizualne tablice obszarowe (bez logiki prędkości). Krok 3d podłącza górny pasek ustawień, kamerę i menu mapy; zaakceptowano poleceniem zapisania obecnej wersji projektu. Następnie końcowe dopracowanie integracji i porządki zastąpionego UI.

Uzgodniony wzorzec: [makieta HTML](Prototypes/road-editor/index.html) i [decyzje UI](Prototypes/road-editor/UI_DECISIONS.md). Migracja w czterech odbieranych krokach: (1) wygląd i układ, (2) interakcje UI i dynamiczne podglądy, (3) podłączenie istniejących operacji edytora partiami, (4) dopracowanie integracji oraz usunięcie zastąpionego UI i tymczasowych narzędzi przeglądarkowych. Checkpoint zapisuje grę i makietę przed zmianami UI w Unity.

Zadania:

- Pasek narzędzi, biblioteka szablonów z wyszukiwaniem i filtrowaniem, panel właściwości, diagnostyka i pomoc skrótów.
- Biblioteka T/X/rond inicjalizuje wspólny edytor. Właściwości rozdzielić na wloty, regiony/krawędzie, przejazdy i reguły, z kontekstowymi uchwytami oraz tooltipami; szablon nie zamyka dalszej ręcznej edycji.
- Zastąpić roboczy panel E2 przejrzystym UI gry: niewielki pasek z rozpoznawalnymi ikonami, zakładki/kategorie i kontekstowy panel właściwości. Opisy i skróty pokazywać w podpowiedziach po najechaniu, zamiast stale wyświetlać instrukcje i dublować każdy skrót przyciskiem. Biblioteka dróg ma miniatury. Rozbudowane ustawienia ujawniać stopniowo, zachowując czytelność i dostępność.
- Jedno- i wielokrotny wybór, zaznaczenie obszarem, filtrowanie dróg/pasów/znaków/poziomów.
- Przesuwanie, obracanie, duplikowanie fragmentu, kopiowanie parametrów i zapis własnego szablonu.
- Podgląd skutków usunięcia węzła/pasa; jawne zachowanie: usunięcie fragmentu lub rozłączenie.
- Obsługa wartości mieszanych w wielokrotnym zaznaczeniu.
- Edycja wartości liczbowych z jednostkami, walidacja pól, przywrócenie wartości domyślnych.
- Widoki: wizualny, pasy i kierunki, połączenia, pierwszeństwo, sygnalizacja, wysokości i błędy.
- Wskaźnik zmodyfikowanego dokumentu, pasek trwających operacji, możliwość anulowania długiej operacji.
- Czytelne komunikaty i instrukcja pierwszej drogi, skrzyżowania i mostu.

Odbiór: kompletna sieć demonstracyjna powstaje w samodzielnym buildzie bez Unity Inspector. Zmiana narzędzia, utrata fokusu i anulowanie nigdy nie pozostawiają aktywnego przypadkowego przeciągania.

### E13 — niezawodny zapis, odzyskiwanie i migracje

Zadania:

- Kontener projektu z manifestem, dokumentem, definicjami szablonów i metadanymi źródeł. Na początek format czytelny tekstowo; dzielenie na partycje bez zmiany logiki dokumentu.
- Osobne dane użytkownika, mapa i odtwarzalne cache. Brak cache nie uniemożliwia odczytu mapy.
- Zapis do pliku tymczasowego, weryfikacja, atomowa podmiana tam, gdzie wspiera ją system plików, i kopia ostatniego poprawnego zapisu.
- Autozapis z ograniczeniem częstotliwości i rotacją; nie nadpisuje ręcznie nazwanej wersji bez kontroli.
- Obliczanie sum integralności i obsługa przerwanego zapisu, braku miejsca, nowszej wersji formatu i brakującego szablonu.
- Migracje z zachowaniem pliku źródłowego; nieznany nowszy format nie jest po cichu przepisywany.
- Mapa może otworzyć się z błędami domenowymi jako szkic; uszkodzony plik i niepoprawna sieć to różne komunikaty.
- Zachowanie pełnego dokumentu autorskiego niezależnie od tego, które fragmenty są obecnie widoczne.

Odbiór: testy przerwania zapisu zachowują ostatnią poprawną mapę; plik można przenieść na inny komputer; migracja testowego starszego formatu zachowuje ID i relacje.

### E14 — duże mapy i wydajność

Zadania:

- Podział przestrzenny widoku, aktywowanie fragmentów wokół kamery i uproszczenia geometrii zależne od zoomu.
- Obiekty logiczne nie są usuwane przy wyłączeniu ich renderowania. Partycjonowanie dokumentu i strumieniowanie widoku to osobne mechanizmy.
- Lokalne unieważnianie cache według ChangeSet i grafu zależności; brak pełnej regeneracji mapy po edycji jednego pasa.
- Generowanie geometrii i analiza w tle; tworzenie/aktualizacja obiektów Unity na właściwym wątku.
- Grupowanie siatek i materiałów; unikanie osobnego GameObject dla każdej linii przerywanej i każdej próbki pasa.
- Rendering instancjonowany dla powtarzalnych obiektów i przyszłych pojazdów.
- Limity czasu pracy głównego wątku, progresywne odświeżanie po dużej zmianie i anulowanie.
- Pomiar alokacji, pamięci, kosztu picking/snapping, walidacji i kompilacji osobno od renderingu.
- Optymalizacje Jobs/Burst dla potwierdzonych w profilerze wąskich gardeł. System Jobs może działać bez ECS [S3].
- Wprowadzić spójną politykę własności i zwalniania buforów natywnych; testy wielokrotnego otwarcia mapy.

Odbiór: opublikowana macierz benchmarków dla trzech rozmiarów map; edycja lokalna nie wykonuje globalnego przeszukiwania wszystkich par dróg. Brak narastającego zużycia pamięci po cyklach edycja/cofnięcie/otwarcie.

### E15 — sprawdzenie rozszerzalności bez budowania symulacji

Zadania:

- Stabilny `NetworkSnapshot`: wersja, hash mapy, konfiguracja kompilacji, tablice pasów i połączeń, reguły, konflikty, sygnały i granice.
- Próbkowanie toru pasa na żądanej odległości, dostęp do długości, sąsiadów, dozwolonych zmian pasa i ograniczeń.
- Kontrakty `ISimulationBackend` i danych scenariusza jako minimalny projekt integracyjny, bez udawanej logiki kierowców.
- Konsument testowy odczytuje snapshot bez renderera; sprawdza trasy i przypisania sygnałów.
- Syntetyczne bufory 10 tys., 100 tys. i 1 mln rekordów agentów do oceny pamięci i przepływu danych. Raport wyraźnie zaznacza, że to nie benchmark rzeczywistego ruchu.
- Minimalny format pośredni importu: polilinie, kierunki, pasy, węzły, wysokości, źródła i nieznane właściwości.
- Mały ręcznie przygotowany fixture georeferencyjny przechodzi przez adapter modelu pośredniego do dokumentu, bez pełnego parsera OSM.
- Fixture zawiera dwie drogi przecinające się w rzucie, ale rozłączne topologicznie oraz jeden punkt łączący drogi.
- Sprawdzić zachowanie zewnętrznych ID, CRS, zakresów i statusów niepewności po zapisie i edycji.
- Opisać mapowanie własnego modelu do pojęć OpenDRIVE i SUMO wraz z listą obecnych strat i braków.

Odbiór: konsument symulacyjny i fixture importu działają bez zmian w schemacie podstawowych dróg/pasów. Nie jest wymagany pełny importer, backend SUMO ani jadące pojazdy. Wynik eksperymentu może wymusić korektę modelu przed zamrożeniem 1.0.

### E16 — stabilizacja i wydanie 1.0

Zadania:

- Kompletny zestaw map referencyjnych, automatyczna walidacja i wizualne sprawdzenie builda.
- Przegląd błędów krytycznych, ograniczeń generatorów, zachowania skrótów i odzyskiwania dokumentu.
- Ostateczna weryfikacja wersji Unity i pakietów oraz odtwarzalności builda.
- Instrukcja użytkownika, pomoc wewnątrz aplikacji, opis formatu mapy, przykłady i znane ograniczenia.
- Raport wydajności z numerem wersji, sprzętem, rozdzielczością i ustawieniami jakości.
- Test od zera: utworzenie mapy, droga, zmiana liczby pasów, skrzyżowanie, rondo, most, znaki, światła, źródła, zapis, restart i ponowna edycja.

Odbiór: spełniona lista końcowa z rozdziału 15, dostępny samodzielny build i dane przykładowe. Sam plan nie obejmuje publikowania aplikacji w sklepie.

## 7. Skróty klawiszowe — proponowany zestaw

Wszystkie skróty mapowane przez Input System i pokazane w pomocy. Skróty świata są blokowane podczas pisania w polu tekstowym.

| Akcja | Domyślne przypisanie |
|---|---|
| Ruch kamery | WASD / strzałki / przeciąganie środkowym przyciskiem |
| Zoom pod kursorem | Kółko myszy |
| Obrót kamery | Q / E |
| Skupienie na zaznaczeniu | F |
| Widok z góry / pomocniczy skośny | Home / End |
| Wybieranie | V |
| Droga | B |
| Edycja pasów i połączeń | L |
| Zatwierdzenie / anulowanie | Enter / Escape |
| Wysokość docelowa | Page Up / Page Down |
| Zmiana kroku wysokości lub siatki | Modyfikator + kółko, zależnie od aktywnego narzędzia |
| Siatka widoczna | G |
| Przyciąganie do siatki | Ctrl+G |
| Chwilowe wyłączenie przyciągania | Alt podczas budowania |
| Blokada kierunku/kąta | Shift podczas budowania |
| Następny kandydat przyciągania | Tab w aktywnym narzędziu świata |
| Cofnij / ponów | Ctrl+Z / Ctrl+Y |
| Duplikuj | Ctrl+D |
| Usuń zaznaczenie | Delete |
| Zapis / otwarcie / zapis jako | Ctrl+S / Ctrl+O / Ctrl+Shift+S |
| Pomoc skrótów | F1 |

Tab nie przechwytuje nawigacji po UI, gdy panel ma fokus. Skróty zależne od narzędzia muszą mieć bieżący opis na ekranie.

## 8. Plan wydajności pod przyszłą dużą liczbę pojazdów

### 8.1. Co trzeba przygotować teraz

- Dane logiczne bez MonoBehaviour na każdy pas, połączenie czy próbkę geometrii.
- Zwarte indeksy i tablice, mapowanie ID dokumentu do indeksów tylko na granicy kompilacji.
- Rozdzielenie statycznego NetworkSnapshot od dynamicznego stanu agentów.
- Lokalny układ pasa: identyfikator, odległość wzdłuż pasa, ewentualne przesunięcie boczne i parametry ruchu.
- Tabele długości i wyszukiwanie odcinka, zamiast kosztownego całkowania splajnu dla każdego auta w każdej klatce.
- Oddzielenie zegara symulacji od renderowania; przyszłe interpolowanie obrazu między krokami.
- Oddzielne kontrakty dla headless, renderowania i eksportu danych.
- Numer wersji sieci i bezpieczna wymiana snapshotu; początkowo przyszła symulacja może wymagać pauzy przy zmianie topologii.
- Modelowanie edycji działającej symulacji i przenoszenia pojazdów po zmianie pasów pozostawić jako osobny przyszły etap.

### 8.2. Czego nie można uczciwie obiecać teraz

„Bardzo dużo aut” nie jest specyfikacją wydajności. Docelowy limit zależy od CPU, modelu kierowcy, kroku czasu, złożoności skrzyżowań, zmian pasa, trasowania i liczby widocznych pojazdów.

Po dodaniu rzeczywistego backendu testować co najmniej 10 tys. i 100 tys. aktywnych agentów; 1 mln traktować jako eksperyment skali, nie obietnicę czasu rzeczywistego. Osobno raportować:

- Liczbę agentów w całej sieci i liczbę widocznych.
- Czas kroku symulacji, routing, koszty synchronizacji i zużycie pamięci.
- Czas GPU i głównego wątku renderowania.
- Współczynnik czasu symulowanego do rzeczywistego i zachowanie bez renderera.

Nie zmniejszać dokładności logiki poza kamerą w trybie badawczym bez jawnie zdefiniowanego, zweryfikowanego modelu wielorozdzielczego. LOD graficzny jest bezpiecznie odrębną sprawą. Samo ECS nie gwarantuje ani wydajności, ani poprawności modelu.

## 9. Przygotowanie pod rzeczywiste mapy

### 9.1. Decyzje w obecnej wersji

- CRS i georeferencja jako metadane, geometria w metrach i double.
- Źródła danych, wersje, zewnętrzne ID, surowe atrybuty i statusy niepewności.
- Interfejs importu do modelu pośredniego, a następnie do tych samych komend i dokumentu co ręczna budowa.
- Możliwość przedstawienia nieregularnych skrzyżowań i ręcznych połączeń bez korzystania ze sztywnej biblioteki prefabów.
- Brak założenia, że każdy punkt przecięcia w rzucie łączy drogi.
- Możliwość zachowania polilinii źródłowej i tolerancji dopasowania splajnu.
- Rozdzielenie wysokości fizycznej od względnej warstwy/topologii.
- Zewnętrzne źródło nie zastępuje identyfikatora wewnętrznego, ponieważ jeden obiekt źródłowy może stać się wieloma odcinkami.
- Model dokumentu dopuszcza dane o klasach pojazdów i warunkowych regułach; nie trzeba implementować wszystkich ich edytorów w 1.0.

### 9.2. Późniejszy potok importu

```text
Plik / pobrany wycinek / zestaw danych
 -> rozpoznanie formatu i zachowanie surowych danych
 -> projekcja geograficzna do lokalnych metrów
 -> budowa topologii według danych źródłowych
 -> odtworzenie kierunków, przekrojów i ograniczeń
 -> wstępna geometria oraz wysokości
 -> węzły, połączenia pasów, znaki i sygnały
 -> raport braków, założeń i miejsc wymagających korekty
 -> zatwierdzenie do dokumentu
 -> ręczna korekta i walidacja
```

Potok musi obsługiwać anulowanie, postęp, import w obszarze roboczym oraz powtarzalność przy tej samej wersji danych i konfiguracji. Reimport wymaga porównania źródła z ręcznymi zmianami, a nie bezwarunkowego nadpisania mapy.

OpenStreetMap jest dobrym kandydatem do pierwszego importera, ale jego model i kompletność nie gwarantują dokładnego przekroju każdego miejsca. `lanes` opisuje liczbę pasów, a `turn:lanes` dostępne kierunki [S5, S7]. Rzeczywistą obecność tych danych trzeba sprawdzić w wybranym wycinku. `layer` opisuje względny porządek obiektów, nie wysokość mostu w metrach [S6]. Brak danych o fazach świateł albo szerokościach musi pozostać widocznym brakiem lub oznaczonym założeniem.

Import wycinka wymaga obszaru buforowego, ponieważ obcięcie mapy usuwa powiązania i ruch spoza granic. Na cięciach tworzyć jawne granice sieci i później dobrać potoki wejściowe/wyjściowe. „Dowolny wycinek” oznacza możliwość pracy z obszarem dostępnym w danym źródle, a nie automatyczną rekonstrukcję każdego szczegółu.

OpenDRIVE warto uwzględnić jako przyszły format wymiany, ponieważ obejmuje drogi, pasy, profile wysokości i połączenia [S4]. Własny format pozostaje dokumentem autorskim, a adapter opisuje straty konwersji. Sama inspiracja OpenDRIVE nie oznacza zgodności ze standardem. Osobny importer danych GIS może pojawić się później po określeniu konkretnego dostawcy i schematu.

## 10. Przygotowanie pod rzetelne pomiary

Prawidłowo narysowana mapa i duża liczba aut nie wystarczą do wiarygodnego wyniku. Potrzebne są dane wejściowe, kalibracja i niezależna walidacja. W narzędziach takich jak SUMO dopasowanie potoków w punktach pomiarowych nie gwarantuje poprawności tras i ruchu pomiędzy nimi [S9].

Docelowo rozdzielić trzy artefakty:

1. `Map`: infrastruktura i reguły statyczne.
2. `Scenario`: potoki w czasie, macierze źródło-cel, typy pojazdów, parametry kierowców, programy sterowania i zakłócenia.
3. `Experiment`: wersje mapy/scenariusza/backendu, konfiguracja, krok czasu, ziarna losowości, rozgrzewka, czas obserwacji i wyniki.

Teraz wdrożyć mapę i trwałe ID punktów ruchu. Kotwice pomiarów odłożono decyzją użytkownika do symulacji; nie tworzyć ich teraz ani nie budować pustego panelu analiz.

Przyszła kolejność badawcza:

- Wybrać rodzaj pomiarów i odpowiedni do niego model ruchu.
- Zebrać rzeczywiste natężenia, udziały skrętów i typów pojazdów, czasy przejazdu, programy sygnalizacji i dane o kolejkach.
- Oddzielić zbiór kalibracyjny od walidacyjnego.
- Ustalić metryki błędu i progi akceptacji przed dopasowaniem parametrów.
- Skalibrować potoki i zachowania, sprawdzić przepełnienia, efekty granic mapy i okres rozgrzewki.
- Przeprowadzić serię niezależnych powtórzeń z zapisanymi ziarnami, raportować rozrzut i niepewność.
- Porównać model z obserwacjami, a nie tylko z inną symulacją.
- Weryfikować wpływ kroku czasu i uproszczeń na wyniki.
- Zapisać pełną konfigurację i identyfikatory wersji, aby odtworzyć eksperyment.

Powtarzalność przy stałym buildzie i sprzęcie jest pierwszym celem. Identyczności bitowej między platformami, różnymi procesorami i różnymi wersjami Burst nie zakładać bez osobnego projektu deterministyczności. Dla analiz można oprzeć walidację na ustalonych tolerancjach i statystyce.

Ze względu na cel pomiarowy SUMO należy potraktować jako realną opcję pierwszego backendu, a nie tylko inspirację [S8]. Decyzję własny silnik / SUMO podjąć po edytorze i eksperymencie integracyjnym. Utrzymać mapowanie ID i diagnostykę utraconych cech przy eksporcie. Modele prowadzenia, zewnętrzny interfejs i koszty integracji wymagają osobnego benchmarku.

## 11. Zapis i format skompilowanej sieci

Przykładowa struktura projektu użytkownika:

```text
ExampleMap.trafficsim/
  manifest.json
  map.json
  catalog/
  sources/
  previews/
```

To propozycja logiczna; kontener może być katalogiem lub archiwum. Autozapisy i cache przechowywać osobno. Partycjonowane pliki geometrii można dodać przy dużych mapach, zachowując ten sam model ID.

Manifest: wersja formatu, ID mapy, konfiguracja osi/jednostek, wersja aplikacji zapisującej, referencje katalogu i źródeł. Czasy zapisania są metadanymi i nie muszą wchodzić w hash treści sieci.

Snapshot do przyszłej symulacji powinien zawierać:

- Indeksy pasów, stałe parametry, tabele geometrii i długości.
- Poprzedniki/następniki, dozwolone zmiany pasa i przedziały dostępności.
- Ruchy w węzłach, strefy konfliktu i reguły.
- Grupy sygnałowe, kontrolery i referencje programów.
- Granice ruchu i mapowanie do autorskich ID; kotwice pomiarów dopiero przy symulacji.
- Wersję schematu, hash wejścia, wersję kompilatora i konfigurację aproksymacji.
- Diagnostykę i wykaz przyjętych wartości domyślnych.

Utrwalać dokument, nie surowe struktury pamięci pakietu Entities. Cache kompilacji jest wersjonowane i odtwarzalne. Parser plików kontroluje rozmiary, referencje i poprawność liczb przed utworzeniem dużych buforów.

## 12. Testy, mapy referencyjne i mierniki odbioru

### 12.1. Testy algorytmiczne

- Długości krzywych, podział i scalenie, konwersja parametru na odległość.
- Symetrie i transformacje geometrii, testy daleko od początku świata.
- Przecięcia i brak przecięć przy różnej wysokości, przypadki styczne i prawie równoległe.
- Niezerowa szerokość pasa, ciągłość przejść, brak ujemnych długości i niepoprawnych liczb.
- Referencje po split/merge/delete, zachowanie ID, transakcje i historia.
- Konflikty ruchów, przypisanie reguł i faz do rzeczywistych połączeń.
- Serializacja, migracje, zapis przerwany, niekompletne dane źródłowe.
- Deterministyczna kompilacja dla ustalonego środowiska i danych.

Testy generatywne stosować tam, gdzie badają niezmienniki, np. seria losowych podziałów i undo. Każdy wykryty błąd generatora ma minimalny przypadek regresyjny.

### 12.2. Mapy referencyjne

1. Odcinki proste, S-łuki i ciasne łuki.
2. Droga dwukierunkowa z przekrojem asymetrycznym.
3. Sekwencja 1->2->3->2 pasy, włączenie i wydzielony skręt.
4. T i X z niezależnymi przekrojami wlotów, różnymi liczbami pasów i ciągłymi poboczami o różnych szerokościach.
5. Ukośne T, asymetryczny węzeł pięciowlotowy, mały wjazd wewnętrzny przy drodze głównej oraz ręcznie poprawiony narożnik/tor.
6. Rondo jedno- i dwupasowe z nierównymi kątami wlotów, wyspą i przejezdnym pierścieniem; pomiar długości po obwiedni zamiast skrótu przez środek.
7. Most, najazd i droga pod nim oraz celowo za mały prześwit.
8. Przejścia, STOP, pierwszeństwo i ręczna sygnalizacja z grupami. Programy przed symulacją pojazdów.
9. Kilka przecięć podczas jednej operacji budowania.
10. Usunięcie/zmiana wlotu po ręcznej konfiguracji połączeń.
11. Odległy obszar mapy i przesunięcie początku renderowania.
12. Syntetyczny fragment georeferencyjny z nieznanymi właściwościami.
13. Wyspa centralna i wysepka kanalizująca z pasem omijającym; tor lub obwiednia pojazdu próbujące wejść w region niedostępny.
14. Zmiana kąta/szerokości podłączonego wlotu po ręcznej korekcie przejazdów, zachowanie nadpisań i pełne undo/redo.
15. Obrys wklęsły z kilkoma otworami, stykami i małymi krawędziami; lokalne współrzędne daleko od początku i migracja prototypu v5 do wspólnego modelu.
13. Duża sieć generowana deterministycznie do testu wydajności.

### 12.3. Robocze cele wydajności, do zatwierdzenia po E2–E4

Te liczby są celami projektowymi, nie wynikiem pomiaru ani obietnicą dla dowolnego PC.

| Miernik | Cel początkowy |
|---|---|
| Sprzęt odniesienia | Jedna zapisana konfiguracja CPU/GPU/RAM, Windows, build i 1080p |
| Zwykła praca kamery | 60 FPS; raport mediany i 95./99. percentyla czasu klatki |
| Reakcja wizualna narzędzia | Najbliższa możliwa klatka, bez czekania na pełną regenerację mapy |
| Typowa lokalna walidacja | Docelowo do 50 ms w 95. percentylu na średniej mapie |
| Typowe zatwierdzenie lokalnej drogi | Docelowo do 200 ms; droższa operacja z postępem i anulowaniem |
| Mapa mała | 10 tys. skierowanych odcinków pasów w skompilowanym grafie |
| Mapa średnia | 50 tys. skierowanych odcinków pasów |
| Mapa duża | 200 tys. skierowanych odcinków pasów jako test obciążenia |
| Duży zapis / kompilacja | Pomiar rzeczywistego czasu i pamięci, bez arbitralnej obietnicy przed prototypem |

Rozmiary mapy raportować również w km dróg, liczbie węzłów, próbek, wierzchołków i widocznych obiektów. Sam licznik pasów nie opisuje kosztu. Zmierzona edycja jednego miejsca powinna zależeć głównie od lokalnych sąsiadów, nie od całej mapy.

## 13. Zależności i organizacja realizacji

Łańcuch krytyczny:

```text
E1 -> E2/E3 -> E4 -> E5 -> E6 -> E7 -> E8
                          \     \
                           E9    E10 -> E11

E12 rozwijane od E4; E13 od E1.
E14 pomiary od E2, optymalizacja na podstawie wyników.
E15 kontrakty od E1, eksperyment odbiorczy po E10/E11.
Wszystkie -> E16.
```

Pierwszy użyteczny przekrój funkcjonalny: utworzenie drogi, zapis, otwarcie i cofnięcie edycji. Drugi: droga o zmiennej liczbie pasów z poprawnym grafem. Trzeci: automatyczne skrzyżowanie. Te przekroje powinny być pokazywane jako działające buildy, nie tylko sceny i makiety.

Przed powiększaniem zakresu po E7 wykonać przegląd architektury na dwóch testach: nieregularnym skrzyżowaniu i małym georeferencyjnym fixture. Jeżeli model wymaga obejść już wtedy, poprawić go przed tworzeniem kolejnych szablonów.

Orientacyjny nakład dla jednej doświadczonej osoby pracującej pełnoetatowo:

| Pakiet prac | Rząd wielkości |
|---|---|
| E1–E2: fundament, dane, kamera | 3–5 tygodni |
| E3–E6: drogi, pasy, topologia, narzędzia | 7–11 tygodni |
| E7–E8: skrzyżowania i ronda | 7–12 tygodni |
| E9–E11: wysokości i infrastruktura ruchu | 5–8 tygodni |
| E12–E15: dopracowanie, wydajność, integracje próbne | 7–11 tygodni |
| E16: stabilizacja i dokumentacja | 3–5 tygodni |

Łącznie orientacyjnie 32–52 osobotygodnie dla opisanego zakresu. To wstępna estymacja, wymagająca ponownej oceny po E3 i E7; nie obejmuje symulacji pojazdów ani pełnego importera. Problemy bety, zaawansowane ronda i jakość oczekiwanego UX mogą istotnie zwiększyć nakład. Czas kalendarzowy zależy od dostępności i doświadczenia wykonawcy; automatyzacja kodowania nie usuwa pracy nad geometrią, testami i kalibracją.

## 14. Najważniejsze ryzyka i sposób ograniczenia

| Ryzyko | Działanie w planie |
|---|---|
| Niestabilność Unity beta | Zamrożony build, test kompatybilności, aktualizacja tylko po regresji |
| Generator skrzyżowań staje się nieutrzymywalny | Oddzielny model węzła, mały zestaw automatów na początek, edytor połączeń i przypadki regresyjne |
| Niejednoznaczne połączenia po zmianie pasów | Stabilne ID, mapowanie split/merge, transakcje i diagnostyka |
| Biblioteka prefabów ogranicza import | Szablony generują model parametryczny, a nie zastępują go |
| Niedokładność dużych współrzędnych | Double w dokumencie i lokalny renderer; test odległego obszaru |
| Pozorna gotowość na dużą liczbę aut | Rzeczywisty benchmark backendu w przyszłości; obecnie tylko struktura i pomiar buforów |
| Import „wygląda dobrze”, ale ma błędną topologię | Źródłowa topologia, walidacja, raport niepewności i ręczna korekta |
| Dane OSM uznane za kompletny pomiar | Statusy właściwości, zachowanie braków i kalibracja rzeczywistymi danymi |
| Kiepska responsywność edytora | Lokalne indeksy, asynchroniczne zadania z rewizjami, LOD i pomiary od początku |
| Nadmiar architektury na zapas | Wdrożenie małych kontraktów i dwóch rzeczywistych eksperymentów zamiast pełnych przyszłych modułów |
| Niewiarygodne wyniki badań | Osobne scenariusze i eksperymenty, walidacja, powtórzenia i dokumentacja założeń |
| Utrata map przy zmianie schematu | Wersjonowanie, migracje, plik źródłowy i atomowy zapis |

## 15. Końcowa lista odbioru wersji 1.0

- [ ] Samodzielny build Windows działa bez Unity Editor.
- [ ] Można stworzyć i edytować drogi po splajnach bez obowiązkowych kafelków.
- [ ] Działa opcjonalna siatka, przyciąganie, podgląd i diagnoza niepoprawnej operacji.
- [ ] Pas ma kierunek, szerokość, stabilne ID i jawne połączenia.
- [ ] Działa zmiana liczby pasów, taper, włączenie, wyłączenie i pas skrętu.
- [ ] Przecięcie obsługiwanych dróg tworzy poprawne skrzyżowanie, a gotowy węzeł przyjmuje nowy wlot.
- [ ] Połączenia pasów można poprawić ręcznie; regeneracja nie usuwa ich bez raportu.
- [ ] Da się zbudować ronda jedno- i wielopasowe.
- [ ] Page Up / Down, najazdy, prześwit i wybieranie poziomu działają.
- [ ] Znaki, przejścia i sygnały zapisują semantyczne reguły, nie tylko modele.
- [ ] Można grupować światła i ręcznie ustawiać ich kolor; programy i fazy są osobną bramką przed symulacją pojazdów.
- [ ] Końcowe punkty źródeł/celów i ich wagi pozostają poprawne po edycji. Pomiary odłożone.
- [ ] Undo/redo działa dla wszystkich operacji topologicznych i grupowych.
- [ ] Zapis, otwarcie, autozapis, odzyskanie i migracja przechodzą testy.
- [ ] Walidator rozróżnia błąd geometrii, ostrzeżenie jakości i brak gotowości do symulacji.
- [ ] Skompilowaną sieć można odczytać bez renderera i sceny Unity.
- [ ] Mały fixture georeferencyjny przechodzi przez kontrakt importu bez przebudowy rdzenia.
- [ ] Dostępny jest raport wydajności i lista faktycznych ograniczeń.
- [ ] Dokumentacja tłumaczy, że jadące pojazdy i pełny import należą do następnej wersji.

## 16. Kolejność po zakończeniu edytora — poza bieżącym zakresem

1. Eksperyment integracyjny SUMO oraz prototyp własnego backendu na małej sieci; decyzja według celu pomiarowego i kosztu utrzymania.
2. Scenariusze, ruch wzdłuż pasa, odstępy i hamowanie, następnie węzły, zmiana pasa i trasowanie.
3. Headless, eksport wyników, odtwarzanie, benchmark skalowania i walidacja modeli.
4. Pełny importer wybranego źródła, najpierw lokalny plik i ręczna korekta, później wybór obszaru oraz pobieranie danych.
5. Kalibracja na małym rzeczywistym obszarze i niezależna walidacja.
6. Dopiero potem większe miasta, bardziej złożone mapy i rozbudowane eksperymenty.

Nie ma architektury gwarantującej brak przyszłych zmian. Ten plan ogranicza ryzyko przez stabilny model pasów, niezależne reprezentacje, wersjonowanie i wczesne próby integracji. O powodzeniu przyszłych pomiarów zdecydują także jakość danych i walidacja modeli.

## 17. Źródła techniczne

Źródła sprawdzone podczas opracowania planu. Zainstalowane wersje i zakończoną konfigurację opisują PROJECT_SETUP.md i UNITY_INTEGRATION.md. Zależności nowych funkcji weryfikować przy ich wprowadzaniu.

- [S1: Unity 6.7 Beta — oficjalne ogłoszenie](https://discussions.unity.com/t/unity-6-7-beta-is-now-available/1736830)
- [S2: Unity Splines — dokumentacja](https://docs.unity3d.com/6000.6/Documentation/Manual/com.unity.splines.html)
- [S3: Unity Job System — dokumentacja](https://docs.unity3d.com/6000.6/Documentation/Manual/job-system-overview.html)
- [S4: ASAM OpenDRIVE — opis standardu](https://www.asam.net/standards/detail/opendrive/)
- [S5: OpenStreetMap — lanes](https://wiki.openstreetmap.org/wiki/Key:lanes)
- [S6: OpenStreetMap — layer](https://wiki.openstreetmap.org/wiki/Key:layer)
- [S7: OpenStreetMap — turn / turn:lanes](https://wiki.openstreetmap.org/wiki/Key:turn:lanes)
- [S8: SUMO — dokumentacja projektu](https://eclipse.dev/sumo/docs/)
- [S9: SUMO — kalibratory i ograniczenia dopasowania potoków](https://eclipse.dev/sumo/docs/Simulation/Calibrator.html)
