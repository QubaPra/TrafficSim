# E7.2 — wspólny model wlotów i rzeczywiste pobocza

Punkt wyjścia: checkpoint `4f406506` i [zatwierdzony projekt](JUNCTION_DESIGN.md). E7.2 jest zaakceptowany i zapisany w `1976b28b`. Ten dokument opisuje jego fundament; aktualną ręczną edycję E7.3, format v7 i przebudowę podłączonych dróg opisuje [JUNCTION_EDITING.md](JUNCTION_EDITING.md). Cały E7 pozostaje otwarty.

## Co sprawdzić w grze

1. W Play Mode wybierz **T**, wstaw obiekt i wybierz go. Panel ma wspólny obrót/poziom oraz zwijane pozycje **Wlot 1/2/3**. Wloty nie są już ograniczone do jednego przekroju i stałych kątów.
2. Rozwiń Wlot 3, ustaw kąt np. 260° zamiast 270°. Jeśli potrzeba więcej miejsca, zwiększ odległości wlotów np. do 28 m. Kąt zmienia tylko wybrany wlot; wspólny obrót obraca wszystkie. Nie każdy kąt i przekrój dają poprawną geometrię — odrzucona zmiana zostawia poprzednią mapę i raportuje powód.
3. Zmień liczbę pasów wjazdowych i wyjazdowych jednego wlotu oraz ich szerokość. Sprawdź pozycje portów, tory i strzałki. Pozostałe przekroje zachowują własne wartości. Liczby wjazd/wyjazd odnoszą się do ruchu do/ze środka, a lewa/prawa strona do osi wychodzącej ze skrzyżowania.
4. Ustaw różne szerokości lewego i prawego pobocza, np. 1,2 i 0,4 m. Wokół narożników ma istnieć rzeczywista powierzchnia łącząca pobocza, a biała linia wyznacza jej granicę z jezdnią. Zniknęła zbędna druga linia na zewnętrznym brzegu pobocza drogi. Warto obejrzeć bez zaznaczenia lub z bliższej kamery, bo kolor zaznaczenia zmienia kontrast.
5. Sprawdź Ctrl+Z/Y po zmianach i przełącznik wybranego przejazdu. Poprawne zachowane pary mają te same ID i stany Enabled. Zmiana, która usunęłaby ręcznie wyłączoną parę, jest blokowana z opisem. Jeśli przebieg wymaga regeneracji, pasek stanu podaje liczbę przebudowanych torów i usuniętych automatycznych przejazdów.
6. Podłącz drogę zewnętrznym zaczepem lub przez C i sprawdź kompilację. Historyczna blokada edycji podłączonego węzła z E7.2 została zastąpiona transakcją E7.3: zmiana przebudowuje zależne drogi lub odrzuca całość przy sprzecznych ograniczeniach. Przełączniki przejazdów pozostają dostępne.
7. **Bezpośrednie połączenie dwóch skrzyżowań:** w trybie Wybierz przeciągnij zewnętrzny pierścień wolnego wlotu na zgodny pierścień drugiego obiektu. Dla współosiowych wlotów zmienia się długość wybranego wlotu (10–500 m), a środek i pozostałe ramiona zostają na miejscu. Jeśli potrzeba obrotu/przesunięcia, całe źródłowe skrzyżowanie może się dopasować tylko wtedy, gdy nie ma jeszcze zewnętrznych połączeń ani zakotwiczonych reguł. Pełny kandydat jest sprawdzany i pokazywany przed puszczeniem myszy.
8. Wybrana para ustala dopasowanie wszystkich pokrywających się zgodnych pasów. Dla 2+2 pary odpowiadających sobie pasów dają cztery połączenia; celowe przesunięcie pary może dać ich mniej. Nie powstaje droga pośrednia. Zajęty zaczep, kolizja, niewłaściwy kierunek lub próba przesunięcia innych połączeń dają czerwony podgląd i anulowanie po puszczeniu. Ctrl+Z/Y obejmuje cały obiekt i połączenia. Lasso oraz Shift+lasso obsługują także skrzyżowania, bez zakładania, że każde ID jest zwykłą drogą.

Dodawanie/usuwanie wlotów i ręczne narożniki uzupełniono w E7.3; wyspy w UI i automatyka przecięć pozostają dalszymi krokami. Inicjalizacja to nadal szablon T. Model/generator nie są ograniczone do trzech wlotów — nie wymaga to wprowadzania drugiego typu skrzyżowania.

## Model i zachowanie geometrii

- `Junction` zastępuje `TJunction`; `JunctionSettings`, `JunctionGenerator` i `JunctionProposal` są wspólne. Przeniesiono odpowiednie pliki przez AssetDatabase z zachowaniem GUID-ów.
- `JunctionApproach` przechowuje kąt, odległość, długość, przesunięcie X/Z, liczbę pasów w obu kierunkach, szerokość pasa i oba pobocza. `Arms` nadal wiąże ustawienia z konkretnymi ID dróg. Kolejność w danych i panelu jest stabilna; sortowanie kątowe służy wyłącznie budowie obrysu.
- Dane przyjmują 2–16 wlotów, 0–8 pasów w kierunku z co najmniej jednym pasem, szerokość 2–5 m, pobocza 0–5 m, odległość 1–200 m, długość 0,25–500 m i przesunięcia ±100 m. To limity początkowe, nie obietnica automatycznej wykonalności każdej kombinacji. Zbyt ciasne narożniki, kolidujące wloty i tory poza jezdnią są odrzucane.
- Każdy wlot generuje swój przekrój, z osią pośrodku pasów ruchu. Asymetria poboczy nie przesuwa istniejących środków jezdni. Aktualnie obsługiwane regiony generatora to jezdnia i pobocze; inne typy boków będą rozwijane na tym samym modelu.
- Obrys powstaje z rzeczywistych krawędzi kolejnych wlotów i kubicznych narożników ze stycznością na końcach. Osobno wylicza się granicę jezdni i zewnętrzną granicę całej powierzchni. Obrysy mogą być wklęsłe, a ich poprawność jest sprawdzana przed triangulacją.
- `JunctionSurface` ma rodzaj, wiele konturów oraz siatkę. Pobocze jest różnicą całej powierzchni i jezdni, dzięki czemu nie dubluje asfaltu ani nie kończy się na samej linii. Nie stosujemy jednej stałej szerokości dla całego obwodu; oba sąsiednie przekroje wyznaczają powierzchnię narożnika.
- `EdgeLines` to otwarte odcinki granicy jezdni; nie zamykają otworów wlotowych i nie zastępują zewnętrznego obrysu. Renderer ma osobne grupy trójkątów jezdni, oznakowania i pobocza. Picking i kontrola nakładania używają pełnej powierzchni, a ruchy są sprawdzane względem jezdni.
- Długości ramion krzywych przejazdu wynikają z kąta skrętu, zamiast stałego współczynnika dla 90°. Poprawne istniejące krzywe są zachowywane, gdy końce i styczne pozostają zgodne — np. przy samej zmianie pobocza. Zmiana pozycji wlotu może wymagać nowego toru. Pełna ręczna edycja torów jest zakresem E7.3.

## Biblioteki i precyzja

`PolygonBackend` jest jedynym adapterem produktu do Clipper2 i LibTessDotNet. Publiczne kontrakty geometrii i grafu nie zawierają typów tych bibliotek. `TrafficSim.Geometry` odwołuje się do ich odrębnych assembly z `noEngineReferences`; biblioteki nie są automatycznie referencjonowane przez całe Assets.

| Biblioteka | Przypięta rewizja | Wykorzystanie i licencja |
|---|---|---|
| [Clipper2](https://github.com/AngusJohnson/Clipper2/tree/a6e7294703ae329576462f9471b356971f53010d) | `a6e7294703ae329576462f9471b356971f53010d` | Union/Difference/Intersection w lokalnym układzie; Boost Software License 1.0 |
| [LibTessDotNet](https://github.com/speps/LibTessDotNet/tree/bdc0b0f94904dd94c3edfb2c25aa358695276e09) | `bdc0b0f94904dd94c3edfb2c25aa358695276e09` | Triangulacja wielu konturów i otworów, double; SGI Free Software License B 2.0 |

Źródła są w `Assets/TrafficSim/ThirdParty/`, bez instalatorów, DLL, przykładów, testów dostawców i narzędzi edytora. Zachowano ich licencje. Clipper2 skopiowano bez zmiany treści źródeł; nie korzystamy z jego triangulatora. W LibTessDotNet dodano wyłącznie `#define DOUBLE` na początku każdego pliku C# (oraz normalizację końców linii), zgodnie z wariantem double biblioteki. Assembly i ich meta są lokalną integracją. [SOURCES.json](../Assets/TrafficSim/ThirdParty/SOURCES.json) zawiera rewizje, opis zmiany i sumy SHA-256 źródeł oraz lokalnej wersji przy końcach linii LF. Niczego nie modyfikowano w `Library/PackageCache`, embedded SRP ani konfiguracji UPM.

Obliczenia wejściowe są wykonywane w lokalnych współrzędnych względem środka skrzyżowania, nie bezpośrednio na miliardowych współrzędnych mapy. Clipper używa siatki 0,1 mm wyłącznie dla pomocniczych wielokątów; drogi, stacje i tory pozostają oryginalnymi danymi double. LibTess działa w double. Adapter kontroluje skończoność, wielkość lokalnych współrzędnych i budżet 100 tys. punktów oraz sprawdza zgodność pola triangulacji z konturami w tolerancji wynikającej z obwodu i precyzji. Tolerancje renderowania i autorstwa nie zmieniają się w kafelkową mapę.

Backend obsługuje otwory już teraz i jest przetestowany na kilku wycięciach. Nie oznacza to jeszcze narzędzia wysp — kontury autorskich wysp i ich uprawnienia zostaną dodane w E7.5. Generator obecnego kroku tworzy dwa regiony z ustawień wlotów; są odtwarzalnym wynikiem, nie osobno edytowanymi polygonami mapy.

## Zapis i migracja

Format **v6** dodaje tablicę niezależnych ustawień `approaches` dla każdego skrzyżowania. Dotychczasowe pola globalne są zachowane jako parametry inicjalizacji szablonu; po utworzeniu obiektu rzeczywistą geometrię definiuje lista wlotów. Edycja globalna w panelu dotyczy tylko obrotu i wysokości, więc nie resetuje lokalnych ustawień.

Migracja v5→v6 dopisuje ustawienia wlotów odpowiadające dawnym kierunkom 180°/0°/270°, szerokościom, promieniowi i długościom, z poboczami po 0,75 m. Nie regeneruje obiektów Road ani krzywych. ID skrzyżowania, dróg, pasów, ruchów, stan Enabled, zewnętrzne połączenia i reguły pozostają zachowane. Fixture `map-v5.json` zawiera rzeczywisty zapis testowego prototypu T z połączeniem zewnętrznym, a test dodatkowo wyłącza przejazdy i porównuje tekst ich krzywych przed i po migracji.

Powierzchnia pobocza jest poprawionym wynikiem renderowania po migracji. Ruchy zachowują się jak wcześniej; nowe powierzchnie nie tworzą nowych połączeń. Wersja kompilatora E7.2 wynosiła 3, a po E7.3 wynosi 4. Powtarzalny zapis/odczyt zachowuje fingerprint sieci w obrębie tej samej wersji kompilatora. Format v7 i migrację v6 opisano w [JUNCTION_EDITING.md](JUNCTION_EDITING.md).

## Weryfikacja i dalsza praca

204 testy Edit Mode zaliczone. Obejmują bazowy edytor, migracje, pola powierzchni i ich rozdzielenie, styki poboczy z rzeczywistymi krawędziami dróg, różne kąty i przekroje, dane czterech/pięciu wlotów, wklęsłe kontury i kilka otworów, małe krawędzie, odległe współrzędne, deterministyczność, historię, zachowanie krzywych i ochronę wyłączonych par. Regresje z odbioru dodają bounds/picking skrzyżowania w lasso, prawdziwe końcowe stacje niecałkowitych długości oraz bezpośrednie połączenia 1+1/2+2, obrót wolnego obiektu i zachowanie połączeń innych ramion.

Play Mode: wstawienie myszą, zmiany kąta i liczby pasów przez kontrolki, różne pobocza, blokada niepoprawnego kąta bez zmiany dokumentu, stabilne ID wlotów, zachowanie wyłączonego przejazdu przy obrocie, undo/redo, osobna siatka pobocza, zapis/odczyt v6 i odczyt v5. Obejrzano rzeczywisty panel i rendering Game View. Przeniesienie trzech plików przez AssetDatabase zachowało meta/GUID-y. Zweryfikowano sumy źródeł bibliotek względem pobranych rewizji. Tymczasowe skrypty i mapy są wyłącznie w `.agent-work/`.

Odbiór poprawek w Play Mode: lasso środka skrzyżowania i jego historia bez zmiany mapy, zakończenie gestu, przeciągnięcie pierścienia na drugie T z czterema parami pasów i bez dodatkowej drogi, undo/redo połączenia, rzeczywisty przycisk „Gotowość sieci” z długością 122,115459192586 m oraz usunięcie podglądu po błędnym dopasowaniu. Kompilator dodaje stacje 0 i `axis.Length` jawnie; nie wyprowadza końca drogi z iloczynu i dzielenia, które mogły dać odmienny bitowo klucz double. Ta poprawka zachowuje dane geometrii zamiast zaokrąglać mapę lub maskować wyjątek.

Nie wykonywano buildu Windows ani rozbudowanych układów ręcznie przez agenta. UI dodawania/usuwania, edycję krzywych i regenerację podłączonej sieci uzupełniono w E7.3. Automatyka przecięć, wyspy i ronda pozostają odpowiednio w E7.4, E7.5 i E8. Odbiór E7.2 nie zamyka całego E7.


Korekta E12: zwykłe skrzyżowania dopuszczają promień toru od 1 m zamiast 6 m. To dolna granica geometrii edytora, nie ograniczenie kinematyczne przyszłych pojazdów ani norma projektowa. Wloty mogą być blisko środka, o ile obrys jest poprawny, a tory zachowują styczność i mieszczą się na jezdni. Rozmiar placu w nowym UI oznacza średnią odległość wlotów od środka; jej zmiana przesuwa je o wspólną różnicę. Kompaktowe X sprawdzono przy odległościach 4,5–6 m. Wymagania obwiedni ronda i jego łączników pozostają odrębne.
