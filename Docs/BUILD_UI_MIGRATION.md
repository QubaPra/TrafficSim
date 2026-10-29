# E12 — migracja uzgodnionej makiety do Unity

Checkpoint gry i makiety przed migracją: `ef24b9cf`. Wzorzec: `Docs/Prototypes/road-editor/`, w tym `UI_DECISIONS.md`.

## Krok 1 — wygląd i układ

Stan: przygotowany do odbioru. Brak nowych powiązań z poleceniami edycji świata.

- `BuildWorkspace.uxml` i `.uss` zawierają natywną warstwę UI Toolkit, osadzoną w istniejącym `ViewportPanel.uxml`. Nie dodano sceny, bootstrapa, diagnostycznego komponentu ani nowego pakietu.
- Wykorzystujemy istniejący UIDocument, ponieważ jego wymiana na PanelRenderer wymaga przepięcia kodu edytora. Migracja komponentu nie jest warunkiem odtworzenia wyglądu i nie jest wykonywana przy okazji prac wizualnych.
- Outfit Regular/Medium/Semibold, ikony Lucide, miniatury i podglądy są lokalnymi zasobami. Licencje są obok plików. Ikony/minatury to eksporty PNG z uzgodnionej makiety; interfejs nie korzysta z przeglądarki ani HTML w runtime. Podgląd przekroju jest natywną hierarchią elementów; pozostałe statyczne podglądy zostaną zastąpione dynamicznymi w kroku 2.
- Przygotowano katalogi odcinków, skrzyżowań, znaków, świateł, przejść i punktów ruchu oraz warianty właściwości. Domyślnie widać tylko odcinki i parametry drogi 1+1; przełączanie kategorii i edycja wartości są poza krokiem 1.
- Pola są na razie wizualnymi elementami z przykładowymi wartościami. Przyciski mają stany hover, ale bez nowych callbacków. Nie należy sprawdzać budowania mapy tym UI na tym etapie.
- Stary panel i komunikaty są ukryte arkuszem nadrzędnego dokumentu; ich nazwy i powiązania pozostają dostępne podczas migracji. Nie usunięto istniejących operacji i danych świata.
- PanelSettings skaluje ekran względem szerokości referencyjnej 1280 px, co zachowuje powierzchnię mapy również w małym Game View. Katalog ma dwie kolumny; długie panele przewijają się. Tła są półprzezroczyste; dopracowanie rozmycia i cieni można wykonać po ocenie czytelności w prawdziwej scenie.
- Pełnoekranowy host ignoruje picking; środek mapy nie przechwytuje kliknięć. Widoczne panele przechwytują kliknięcia przez dotychczasowe `IsPointerOverUI`.
- Usunięto tymczasowy wpis MCP `ui_playwright` z `.codex/config.toml` oraz ignorowany katalog `.agent-work/browser/`. HTML i jego lokalne zasoby pozostają wzorcem.

### Weryfikacja

Sprawdzono natywny widok w Game View, dwie kolumny kafelków, załadowany Outfit, ukrycie starego panelu, picking pustej mapy i rosnący licznik klatek w Play Mode. Nie zmieniono C#, geometrii ani serializacji; nie uruchamiano pełnej regresji i nie budowano exe. Końcowy import UXML/USS poza Play Mode zakończył się powodzeniem, kompilacja nie zgłasza błędów.

W konsoli pozostał jeden komunikat `Import Error Code:(4)` z 14:30:29 UTC o rozbieżności czasu pliku `BuildWorkspace.uxml` z SourceAssetDB podczas importu. Po ponownym imporcie i kontroli działającego widoku nie powtórzył się. Nie czyszczono konsoli ani bufora logów. Bieżący stan na zakończenie: Play Mode zatrzymany, 0 błędów, 1 ostrzeżenie. Wcześniejsze ostrzeżenia brakujących grafik/fontów były skutkiem kolejności importu; zasoby są kompletne i załadowane w widoku.

## Następne odbierane kroki

2. Obsługa kategorii, szablonów, kontrolek oraz dynamiczne, klikalne podglądy przekroju, wlotów, ścieżek, znaków, świateł i przejść. Jeszcze bez zmieniania mapy. Wydzielony stan UI, bez kopii silnika geometrii.
3. Podłączanie istniejącego edytora partiami: drogi, skrzyżowania/ronda, następnie organizacja ruchu i punkty ruchu. Zmiany modelu wynikające z nowych decyzji oddzielić od samego wyglądu i zachować dane starych map.
4. Integracja zaznaczenia, skrótów/fokusu, anulowania i wydajności; usunięcie zastąpionego starego UI dopiero po odbiorze jego zamiennika.

Każdy krok wymaga odbioru użytkownika przed commitem.

## Korekta wyglądu po pierwszym odbiorze

- Referencja skalowania to teraz 1920×1080 zamiast 1280×800. Układ przy Full HD odpowiada rozmiarom makiety przeglądarkowej; 4K zachowuje te same proporcje do ekranu, a nie dwukrotnie mniejsze panele. Kontrola wizualna używała rzeczywistej rozdzielczości Game View 1920×1080, bez rozciągania obrazu 900×506.
- Krycie paneli i pasków wzrosło do 98,5%. Separator kategorii jest słabszy i leży poniżej przycisków; kategorie mają zabezpieczoną wysokość. Pola mają wspólną szerokość i kolumnę jednostek. Kosz ma czerwony kolor samej ikony, nie tylko pustego tła. Strzałki dropdownów są osobnym chevronem. Scrollbar jest węższy i przygaszony. Dodaj pas wypełnia pozostałą przestrzeń, a kosz kończy się na tej samej prawej krawędzi co podgląd.
- Liczby prezentacyjne używają kropki (`0.75`, `8.65`), a nazwy zapisu `1 + 1`, `2 + 2`, `1->2`, `2->1`. Obsługa wpisywania w rzeczywistych kontrolkach należy do kroku 2 i powinna również stosować format niezmienny kulturowo.
- **Miniatury dróg, skrzyżowań i rond pochodzą z renderera gry.** Mały edytorowy `BuildThumbnailCache` korzysta z RoadProfiles/JunctionTemplates, RoadRenderWorld i istniejących materiałów. Generuje 12 PNG tylko po zmianie źródeł; hash cache pozostaje w ignorowanym Library. W samodzielnej grze UI wyświetla tekstury: brak dodatkowych kamer, renderowania i generowania geometrii dla katalogu. Nie dodano MonoBehaviour ani pakietu. Jest to produktowy generator potrzebny do synchronizacji wyglądu katalogu, nie narzędzie diagnostyczne agenta.
- Polskie znaki SVG są w `Art/Signs`, wraz ze źródłami. Sześć znaków katalogu używa natywnych VectorImage zamiast uproszczonych rysunków HTML. Wikimedia zwraca HTTP 429 dla oryginalnego B-20 (STOP); pozostaje eksport roboczy do podmiany po uzyskaniu pliku. Pobranie B-34-50 również było zablokowane; nie jest obecnie używany przez statyczny ekran. Nie zmieniano oznakowania świata gry.
- Podczas prac wykryto i naprawiono błąd budowania próbnego dokumentu ronda w generatorze: dokument musi zawierać rzeczywiste kontynuacje pasów obwiedni. Bez zmiany algorytmów ronda. Pierwszy eksport liniowego bufora wymagał też konwersji do sRGB, żeby PNG zachowało jasność materiału.

Sprawdzenie tej korekty obejmuje kompilację edytorowego generatora, poprawne wygenerowanie miniatur, ponowne wywołanie korzystające z cache oraz kontrolę wyglądu drogi i znaków w Play Mode. Brak nowych powiązań z edycją świata; kontrolki nadal są wizualną warstwą kroku 1.

Końcowy wynik korekty: kompilacja poprawna, Play Mode zatrzymany, rzeczywista konsola 0 błędów i 0 ostrzeżeń. Ponowne generowanie przy niezmienionych źródłach zwraca cache hit; po podglądach pozostaje 0 obiektów `Road catalog preview`. Potwierdzono import i renderowanie SVG oraz kompletność referencji USS i plików .meta. Zmiany nadal oczekują odbioru, bez commita.

## Odbiór kroku 1 i przejście do nawigacji

Użytkownik zaakceptował wygląd. Dostarczony B-20.svg zastępuje ostatni roboczy znak STOP. Dodano małe odstępy przycisków nawigacji i kwadratowe przyciski strzałek/kosza. Stan kroku 1 jest checkpointem przed kodem interakcji.

Krok 2 odbieramy w dwóch częściach: **2a — kategorie, zakładki, szablony i właściwy kontekst podglądów**, **2b — edytowalne parametry i dynamiczne klikalne schematy**. Priorytetem bieżącego zadania użytkownika jest nawigacja. W obu częściach nie zmieniamy mapy ani zasad symulacji; dopiero krok 3 podłączy polecenia edytora świata.

Zaakceptowany wygląd, oryginalny STOP, odstępy oraz kwadratowe przyciski zapisano w `009d5ee6`.

## Krok 2a — nawigacja

`BuildWorkspaceNavigation` jest zwykłym obiektem prezentacji utworzonym przez istniejący ViewportPanel. Nie ma referencji do dokumentu mapy, narzędzia budowania ani historii poleceń. Rejestruje callbacki raz dla danego drzewa UI i odłącza je przy wymianie drzewa lub niszczeniu panelu.

- Działają Drogi/Elementy/Teren oraz Odcinki/Skrzyżowania i Znaki/Światła/Przejścia/Spawny.
- Drogi i Elementy pamiętają własną ostatnią zakładkę. Każda zakładka pamięta ostatni wybrany szablon przez bieżącą sesję Play Mode.
- Wybór szablonu aktualizuje zaznaczenie kafelka, nagłówek, widoczny panel i podgląd. W katalogu oraz inspektorze widoczny jest jeden odpowiedni wariant, bez nakładania poprzednich paneli.
- Podgląd przekroju pokazuje liczbę i kierunki pasów wybranego szablonu. Dla przejść 1->2/2->1 pokazuje jeszcze przekrój maksymalny; edytowalny kształt przebiegu pasa będzie częścią 2b. Skrzyżowania/ronda pokazują odpowiadające im renderowane miniatury; tory i zaczepy będą interaktywne w 2b.
- Znaki pokazują właściwy SVG. Prędkość jest widoczna tylko dla B-33, a fikcyjny wariant końca nie pojawia się dla A-7 i STOP. Sygnalizator pieszy ma właściwy podgląd i nie pokazuje opcji strzałki pojazdów.
- Teren ma pusty katalog i ukrywa poprzednie właściwości. Nie dodano narzędzi terenu. Symulacja jest niedostępna i nie udaje działającego trybu.
- Pola parametrów, przyciski edycji przekroju oraz górne ustawienia świata nie mają jeszcze nowych powiązań. Następna część 2b doda lokalną edycję parametrów i schematów, a nie edycję mapy.

Weryfikacja 2a: sprawdzono callbacki wszystkich 23 szablonów, pamięć kategorii/zakładek, jeden widoczny katalog i panel, właściwy SVG STOP oraz ponowne włączenie ViewportPanel. Referencja dokumentu i serializowana mapa pozostały identyczne. Potwierdzono postęp klatek (1 → 8186 i kolejne) oraz wygląd w 1920×1080. Kompilacja poprawna; po zatrzymaniu Play Mode konsola 0 błędów/ostrzeżeń. Nowa nawigacja oczekuje odbioru bez commita; 009d5ee6 zawiera wyłącznie poprzedni zaakceptowany krok wyglądu i drobne korekty odbioru.

Krok 2a zaakceptowany z korektą wizualną: prostokątne głowice z daszkami i sylwetkami pieszych, P-10 równoległe do ruchu pojazdów, źródłowe D-6.svg i własny kursor dłoni na przyciskach. Podglądy są natywnymi elementami repaint-on-change. Rozpoczynamy część 2b.
