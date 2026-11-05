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

Zaakceptowaną nawigację 2a i powyższe korekty zapisano w `6ab2bfb3`.

## Krok 2b — lokalne parametry i podglądy

`BuildUiDraft` i `BuildWorkspaceProperties` przechowują osobne ustawienia każdego szablonu w bieżącej sesji UI. Nie są encjami mapy i nie korzystają z historii dokumentu. Przebudowa drzewa/ponowne uruchomienie Play Mode przywraca wartości początkowe; zapis do mapy będzie częścią integracji.

- Właściwości są rzeczywistymi kontrolkami TextField/PopupField/Toggle. Liczby zatwierdza Enter lub opuszczenie pola, w formacie z kropką. Nieprawidłowa wartość przywraca poprzednią zamiast modyfikować szablon.
- Przekrój jest natywnym, klikalnym rzutem. Każdy element ma typ i szerokość; właściwe typy mają kierunek/przebieg, pas ruchu dostęp pojazdów, linia rodzaj oznakowania. Działają dodawanie/usuwanie, przesuwanie i wysokość. Profil rampy pozostaje ukrytym Gładkim S.
- Wloty skrzyżowania/ronda wybiera się na podglądzie. Działają indywidualne liczby zaczepów, liczba wlotów, promień łuków/średnica wyspy i pasy obwiedni. Wszystkie demonstracyjne pary pasów, w tym zawracanie, pozostają dostępne do wyboru/blokowania. Przycisk ścieżek ukrywa ich widok, nie usuwa ustawień. Bez objazdów ani edytora wysp.
- Światła mają stany, niezależną obecność i stan strzałki prawego skrętu, tworzenie/przypisywanie grup. Grupa nie zmienia innych świateł. Piesi mają tylko czerwone/zielone/wyłączone.
- Przejście ma poprawnie obrócone białe pasy, źródłowe D-6, parametry wymiarów oraz opcję sygnalizatora. Rysunek zmienia się bez generowania tekstur lub kamer.
- Znaki mają wariant początku/końca tam, gdzie istnieje. Koniec prędkości z pustą wartością/0 jest bez liczby. Standardowe znaki korzystają ze źródłowych SVG; zmienne wartości prędkości wymagają natywnego rysunku z liczbą. Nie jest to dodanie nowych reguł ruchu do gry.
- Punkt ruchu ma jedną wagę start/end. Nie dodano ręcznego wyboru roli ani samochodów.
- Cofnij/Ponów na górnym pasku dotyczy obecnie historii lokalnych parametrów UI. Ctrl+Z/Y jest obsługiwane w kontekście skupienia UI; kliknięcie mapy oddaje fokus. Historia może wrócić do szablonu, na którym wykonano zmianę. Widoczne parametry i fokus nie mogą uruchamiać skrótów starego narzędzia drogowego.
- Podglądy są poglądowymi schematami interakcji, bez kopiowania walidatora geometrii. Nie gwarantują, że każda kombinacja zostanie zaakceptowana przez model świata w kroku 3.

Nadal poza krokiem 2b: podłączanie szablonu do narzędzia budowania, zastosowanie parametrów do zaznaczenia, pliki mapy, kamera, siatka/przyciąganie i inne ustawienia świata. Przełącznik ścieżek wpływa tu na schemat UI, nie na renderowane połączenia na mapie.

### Odbiór techniczny 2b

Celowane kontrole w Play Mode zaliczyły parametry/kolejność/liczbę pasów, pamięć ustawień szablonów, walidację liczb z kropką, historię UI, konfigurację wlotów i blokad tras, stany i grupowanie świateł (bez synchronizacji), wymiary/sygnalizację przejścia, znaki końca z liczbą i bez oraz pojedynczą wagę ruchu. Osobna kontrola zdarzeń PointerDown i KeyDown potwierdziła wybór pasa na rysunku oraz Ctrl+Z/Y. Referencja i serializowana mapa pozostały identyczne w obu kontrolach. Potwierdzono postęp klatek (1251 i dalsze, wcześniej 23329), a podglądy pieszych/przejścia obejrzano w 1920×1080.

Kompilacja poprawna; konsola po wyjściu 0 błędów i 0 ostrzeżeń, Play Mode zatrzymany. Nie czyszczono diagnostyki; usunięto użycie przestarzałego PreventDefault z nowego kodu. Skrypty kontroli pozostały w .agent-work. Bez buildu i pełnej regresji geometrii, której nie zmieniano. Krok 2b oczekuje odbioru bez commita. Następny krok 3a: podłączenie dróg i zaznaczenia do rzeczywistych operacji edytora.

### Korekta polskich znaków, przejścia i zwężeń

- B-33 10/20/50 i B-34 50 korzystają ze źródłowych SVG. Koniec bez liczby korzysta z B-42. Nie odtwarzamy już ręcznie skosu dla tych wariantów. Nagłówek zmienia kod na B-34/B-42. Pozostałe liczby nadal mają dynamiczny podgląd zastępczy; lista brakujących źródeł jest w UI_ASSETS_TO_DOWNLOAD.md. Zablokowanych żądań HTTP 429 nie ponawiamy.
- P-9 ma źródłowy wektor Bandurr (public domain), z pochodnym wariantem pozbawionym szarego tła. Strzałka zanikającego pasa wskazuje w bok do zachowanego pasa. P-8a jest wypełnionym kształtem o polskich proporcjach, a nie ikoną nawigacji; źródłowy SVG pozostaje do dostarczenia.
- Stały pas jest kotwicą podglądu: jego granice X nie zmieniają się wzdłuż zwężenia. Zmienia się szerokość tylko dodawanego/kończonego pasa; pobocze podąża za zewnętrzną krawędzią. Zwężenie/rozdzielenie uwzględnia kierunek podróży. Granice pasów pokazują białe linie ciągłe lub przerywane zamiast samych obrysów komponentów UI.
- Kafelek przejścia ma D-6 wycentrowany ponad zebrą. Duży podgląd zakłada drogę 1 + 1: dwa znaki i dwa sygnalizatory piesze po przeciwnych stronach; poza jezdnią. Widoczność sygnalizatorów zależy od checkboxa.
- BuildSystemCursor ładuje natywny zasób IDC_HAND z user32.dll na Windows, respektując systemowy schemat kursora. Zastępuje usuniętą teksturę click-cursor.png. Obsługuje przyciski, podglądy, dropdowny i checkboxy; nie instaluje ani nie zmienia ustawień systemu. Na innych platformach pozostaje domyślny kursor. Zasób systemowy jest współdzielony i nie jest niszczony przez aplikację.
- Są to poprawki prezentacji UI, nie modyfikacje oznakowania i walidacji świata gry. Zachowano mapę i wcześniejsze dane.

Weryfikacja korekty: celowane sprawdzenie potwierdziło niezmienne granice stałego pasa, kierunek zwężenia/rozdzielenia, P-9 na zanikającym pasie, wybór oryginalnych B-33/B-34/B-42 oraz dwa znaki przejścia. Uchwyt systemowej dłoni jest identyczny z zasobem zwracanym przez Windows dla IDC_HAND. Mapa pozostała bez zmian. Zrzuty 1920×1080 sprawdzono dla 2->1, końca 50 i przejścia; na kafelku jest jeden znak nad zebrą, w dużym podglądzie dwa. Licznik klatek rósł (1189 → 4402). Kompilacja poprawna; po zatrzymaniu Play Mode konsola 0 błędów i 0 ostrzeżeń. Nie czyszczono diagnostyki. Zachowanie kursora przy fizycznym najechaniu myszą pozostaje krótką kontrolą ręczną użytkownika. Korekty nie zostały scommitowane.

### Dostarczona kolekcja SVG i usunięcie migotania kursora

- Użytkownik dostarczył kolekcję źródłowych znaków. Kopie i opisane pochodne są w Art/Signs; oryginały pozostały w Temp. Dawna lista brakujących pobrań w UI_ASSETS_TO_DOWNLOAD.md jest zamknięta.
- Wszystkie 15 standardowych B-33 (5–140) oraz B-34-40/-50 korzystają z oryginalnych SVG. Dla innych liczb utworzono RoadNumerals.ttf z oryginalnych konturów cyfr 0–9, zamiast Outfit. Szare cyfry i skos wariantu końca pozostają; odstęp dostosowuje się do liczby cyfr, żeby trzycyfrowe wartości mieściły się na tablicy.
- P-8a jest teraz otrzymanym SVG; pochodna usuwa tylko szare tło. P-9 i kierunki mają źródłowe/pochodne wektory, a linie przerywane mają proporcję kreska/przerwa 1:2. Pozostałe oznakowanie zachowano w banku do dalszej integracji; nie dodawano nowych narzędzi ani nie zmieniano świata.
- Sylwetki stojącego/idącego pochodzą z otrzymanego S-5. Wyodrębniono maski, zachowując geometrię i transformacje, a kolor ustala stan podglądu. Źródła/licencje i modyfikacje są opisane w Art/SOURCES.md i Signs/SOURCES.json.
- Migotanie miało dwie konkurujące obsługi: natywne SetCursor i domyślną obsługę Unity. Usunięto cały BuildSystemCursor i jego timer. UI Toolkit sam ustawia teksturę stockowej dłoni Windows (jednorazowy eksport, 32×32, hotspot 6,0) przez USS. Nie ma natywnych wywołań kursora podczas gry, ani timera nadpisującego wskaźnik. Styl obejmuje również etykiety i ikony przycisków oraz kontrolki, aby nie wracał domyślny wskaźnik na ich dzieciach.
- Sprawdzono w Play Mode wszystkie standardowe znaki i oryginalny koniec 40, font zmiennych wartości, P-8a/P-9, dwie sylwetki S-5, brak natywnego kontrolera kursora i poprawny importer tekstury Cursor. Mapa pozostała niezmieniona. Widoki 1920×1080 sprawdzono dla końca 75 oraz zielonego S-5; klatki postępowały (533 → 6154). Fizyczne najechanie i brak migotania kursora należy jeszcze krótko potwierdzić ręcznie.

Końcowy stan tej korekty: po ostatniej zmianie odstępu cyfr kompilacja poprawna, Play Mode zatrzymany, rzeczywista konsola 0 błędów i 0 ostrzeżeń. Wszystkie referencje USS i pliki .meta są kompletne. Nowy zakres bez commita; fizyczny brak migotania dłoni wymaga krótkiego potwierdzenia użytkownika po najechaniu myszą.

### Korekta granic pasów i końcowy przegląd podglądów

- Linie są klikalnymi granicami między fizycznymi pasami, nie osobnymi pasami o szerokości. Granica należy do prawej krawędzi lewego pasa, zgodnie z przyszłym mapowaniem `Lane.RightMarking`; zewnętrzna lewa krawędź ma osobne ustawienie. Zmiana rodzaju lub grubości kreski nie przesuwa pasów i nie zmienia szerokości drogi. Fizyczna wyspa/rozdzielenie pozostaje elementem o rzeczywistej szerokości.
- Domyślne 2 + 1 ma pięć fizycznych części: pobocze, pas przeciwny, dwa pasy zgodne i pobocze. Granice otrzymują P-7b, P-4, P-1 i P-7b. Pobocze ma kolor asfaltu. Granicę można wybrać także po usunięciu linii; kosz usuwa wtedy oznakowanie, a nie pas. Historia obejmuje te zmiany.
- Cyfry generowanych znaków porównano obok oryginalnych SVG 50 i 100 w rzeczywistym widoku 1920×1080. Font z konturów źródłowych ma osobny rozmiar dla dwóch/trzech cyfr oraz korektę centrowania, w tym przesunięcie obecne w oryginalnym znaku 50.
- Wloty mają numery zgodne z etykietami połączeń. Wybrany wlot i źródło wybranej trasy są zsynchronizowane. Na rondzie trasy biegną wokół wyspy, są rozdzielone i można je wybierać/blokować; najmocniej widoczne są trasy wybranego wlotu. Pozostałe mają subtelny poglądowy przebieg, a pełna lista pozostaje w polu Połączenie. Zwykłe skrzyżowania mają rozróżnione łuki i zawracanie.
- Końcowy przegląd wykrył stare kontrolki pozostające w ukrytych panelach po zmianie kategorii. Nieaktywne drzewa właściwości są teraz usuwane, a wartości pozostają w szkicu szablonu. Dzięki temu wyszukiwanie kontrolki nie zwraca pola poprzedniego skrzyżowania zamiast ronda.
- Osobnym późniejszym dopracowaniem pozostają miniatury dróg w lewym katalogu. Powiązanie z rzeczywistymi pasami, geometrią i walidacją mapy należy do kroku 3; bieżące zmiany nadal dotyczą UI.

Weryfikacja korekty: celowana kontrola Play Mode zaliczyła domyślne oznakowanie 2 + 1, stałą szerokość 12 m i niezmienne granice fizycznych pasów przy wszystkich wariantach linii, usuwanie/cofanie oznakowania, numery wlotów, rozdzielenie tras, właściwe 64 połączenia ronda po zmianie panelu, blokowanie tras i niezmienność serializowanej mapy. Potwierdzono postęp klatek (1 → 1083 → 4125), porównano SVG/generowane 50 i 100 oraz wygląd 2 + 1 w 1920×1080. Pierwsze połączenie podczas przeładowania domeny zostało przerwane; po zakończeniu przeładowania kontrola przeszła. Po zatrzymaniu Play Mode: kompilacja poprawna, rzeczywista konsola 0 błędów i 0 ostrzeżeń; komplet .meta, diff bez błędów. Zmiany oczekują odbioru, bez commita.

Korekta torów po odbiorze: zwykłe skrzyżowania mają prosty dojazd/wyjazd i wewnętrzny łuk zależny od rozmiaru placu. Zawracanie jest półokręgiem z równoległymi stycznymi dojazdu zamiast przecinających się uchwytów Béziera. Powrót na rondzie do tego samego wlotu wymaga pełnego obiegu wyspy; usunięto krótki łuk zawracania. Dotyczy wyłącznie schematu UI, nie geometrii mapy.

Dojazdy i wyjazdy schematu ronda są prostymi zgodnymi z osią pasa, przecinającymi okrąg obwiedni. Kąty na obwiedni zawsze maleją (przeciwnie do wskazówek zegara w ekranowych współrzędnych Y w dół), również przy pełnym obiegu do tego samego wlotu. Kompilacja bez błędów/ostrzeżeń; kontrola kierunku dla 3–8 wlotów.

Korekta stron ruchu: End używa prawej strony względem kierunku dojazdu, także na zwykłych skrzyżowaniach. Dolny wlot ma wjazd po prawej ekranu. Rondo nadal objeżdżane CCW; powrót do tego samego wlotu to jeden obieg zamiast dodatkowego koła. Proste dojazdy łączą się z obwiednią krótkimi krzywymi o stycznych zgodnych z dojazdem i okręgiem. Kompilacja poprawna.

## Krok 3a — podłączenie dróg do mapy
Zaakceptowane 2b zapisano w a4ffc650. Wybór szablonu odcinka uruchamia Curve z przekrojem UI; edycja właściwości zmienia przekrój nowych dróg albo zaznaczonych odcinków przez istniejące ApplyProfile/ApplySelectedParameters. Zaznaczenie odczytuje rzeczywiste pasy, kierunki, dostęp i oznakowanie. Zachowuje identyfikatory oraz istniejące profile szerokości i relacje ocalałych pasów. Cofnij/Ponów w kontekście dróg używa historii mapy. Wysokość jest osobnym poleceniem dostosowującym połączonych sąsiadów. Panel pokazuje odmowę walidacji i przywraca poprzednią wartość. Grubość linii inna niż 0.12 m i P-6 są na razie jawnie odrzucane, bo obecny model nie przechowuje tych parametrów. Pozostałe katalogi nadal są szkicami UI; ich integracja jest następną częścią. Wybór wielu odcinków korzysta z dotychczasowego dopasowania profilu do pasów; prezentacja wartości mieszanych wymaga dalszego dopracowania.

Weryfikacja 3a: celowana kontrola Play Mode potwierdziła szablon 2 + 1 w narzędziu Curve, zastosowanie szerokości 4 m na istniejącym pasie, zachowanie jego ID oraz Cofnij/Ponów w dokumencie. Kontrolny odcinek wycofano; brak zapisu pliku mapy. Klatki 1 → 2644. Przed Play Mode kompilacja i rzeczywista konsola 0 błędów/ostrzeżeń. Końcowe zabezpieczenia obejmują także grubość lewej linii, odwrócenie kierunku profilu i ponowny odczyt zaznaczenia po zmianie zakładki. Ten krok oczekuje odbioru; bez nowego commita.

Stan końcowy 3a: kompilacja zakończona, compilationFailed=false, 0 ostrzeżeń, 1 bieżący błąd konsoli: Mismatched state in DefaultScenario, was Stopping but expected Idle (znane UUM-154172 bety). Wystąpił po stopie Play Mode i zapisie ostatnich zabezpieczeń przed pełnym zakończeniem przejścia; nie czyszczono konsoli ani nie zmieniano preferencji. Kontrola mapy/ID/Cofnij/Ponów przed wyjściem przeszła. Ponowne uruchomienie Play Mode i docelowy test użytkownika pozostają częścią odbioru.

## Krok 3b — skrzyżowania i ronda
Drogi 3a zaakceptowano i zapisano w 2a53a22. Ponowny klik aktywnego szablonu wyłącza budowanie; zakończenie ciągu drogi lub postawienie skrzyżowania usuwa zaznaczenie kafelka. Kolejne punkty niezakończonej krzywej zachowują tryb budowania. Zaznaczenie na mapie przełącza inspektor między drogą i węzłem. Szablony T/X/ronda uruchamiają rzeczywiste narzędzie. Liczby zaczepów, wlotów, rozmiar placu/wyspy i pasy obwiedni korzystają z SetJunctionSettings i istniejącej walidacji/transakcji. Zmiana liczby wlotów proponuje równy rozstaw; kolizje i ograniczenia mogą ją odrzucić. Odczyt istniejącego węzła zachowuje jego ustawienia bazowe i geometrię przy zmianach parametrów. Istniejące przejazdy mają listę rzeczywistych relacji i włącznik działający przez SetJunctionMovement. Na rondzie są to oddzielne wjazdy/zjazdy obwiedni, nie niezależne bezpośrednie trasy między każdą parą wlotów. W szablonie przed ustawieniem blokady przejazdów są niedostępne; konfigurujemy je po zaznaczeniu postawionego węzła. Schemat pozostaje uproszczony (nie odwzorowuje jeszcze geometrii nieregularnych wlotów ani podświetlenia rzeczywistego przejazdu). Bez rozszerzania formatu mapy i bez Play Mode na życzenie użytkownika. Następne: integracja znaków/świateł/przejść/punktów ruchu i dopracowanie podglądu rzeczywistych przejazdów.

Weryfikacja 3b: kompilacja poprawna; końcowy odczyt rzeczywistej konsoli 0 błędów i 0 ostrzeżeń, compilationFailed=false, compiling=false. Diff bez błędów. Sprawdzono przepływ zaznaczenia, powtórnego kliku i wybierania relacji bez dodatkowego polecenia geometrii. Bez Play Mode i pełnej regresji zgodnie z preferencją użytkownika. Ręczny odbiór: powtórny klik szablonu/zakończenie krzywej; T/X/rondo, parametry i cofanie; lista realnych przejazdów i blokowanie. Nowe zmiany bez commita.

## Korekty po odbiorze 3b — edycja w świecie
Rezygnujemy ze schematu istniejących dróg i węzłów; zostaje tylko dla nowych szablonów. Drogowy inspektor zachowuje wybór pasa listą. Stały LaneWidthProfile nie oznacza zwężenia; zachowujemy jego dane. Wykryto i poprawiono także zamienione bity dostępu Rowery/Ratunkowe oraz zachowanie typu pasa po zmianie z pobocza na jezdnię. Węzły mają kontekst uchwytu na mapie (wlot/narożnik/obwiednia), wybór rzeczywistej widocznej trasy przez odległość ekranową oraz wybór wyspy/obwiedni kliknięciem powierzchni. Inspektor odczytuje wskazany element, a górny przycisk tras steruje również światem. Kontekstowe uchwyty obejmują wloty, narożniki i kształt ronda. Rzeczywista geometria zastępuje drugi, niezgodny schemat UI. Pole niebędące promieniem narożnika przemianowano na Rozmiar placu i powiązano z rzeczywistym odsunięciem wlotów; indywidualne narożniki edytuje się uchwytami. Zmiana innych parametrów zachowuje asymetryczne kierunki wlotów, zamiast ponownie dzielić sumę pasów na połowy.
Nowe szablony mają o 5 m krótsze dojazdy (T/X 13 m od środka, ronda outer+7 zamiast outer+12); istniejących map nie przebudowujemy. Domyślne A-7/C-12 przy rondzie są wizualnie ustawiane około 2 m przed wejściem na obwiednię; ręczne odsunięcia znaków/linii pozostają. Usunięto odrębny kolor i obrys przejezdnego pierścienia ronda; wizualnie pozostaje jedna wyspa o ustawionej średnicy. Techniczne dane dawnego pierścienia zachowujemy dla zgodności map i minimalnego promienia obwiedni, nie dodajemy ich do UI. Szablonowy rysunek także nie ma dodatkowego pustego pierścienia.

Weryfikacja korekt: bez Play Mode, siedem bezpośrednich prób generatora (5 szablonów, X 2+2 i rondo z wyspą 1 m) zakończonych valid=true. Dodano regresję poprawności geometrii pięciu zwartych szablonów w istniejącym JunctionTests; nie uruchamiano całej suity. Końcowa kompilacja bez błędów/ostrzeżeń, diff bez błędów. Kontrola kodu obejmuje wybór części bez poleceń edycji, zachowanie asymetrii wlotów oraz faktyczne publikowanie dodawania/usuwania/przestawiania pasów. Ręczne sprawdzenie użytkownika: zaznaczyć węzeł, kliknąć wlot/trasę/wyspę/obwiednię i zmienić parametr, przeciągnąć narożnik/wlot, sprawdzić kompaktowe szablony i znaki. Zmiany nie są jeszcze zaakceptowane ani commitowane.

Końcowy stan po ostatnim zabezpieczeniu granicy pasa: kompilacja zakończona poprawnie, compilationFailed=false, compiling=false; rzeczywista konsola 0 błędów i 0 ostrzeżeń. Play Mode pozostawał zatrzymany. Kontrole generatora 7/7; dodana regresja kompaktowych szablonów czeka na następne uruchomienie testów EditMode. Nie wykonano commita ani builda exe.

### Dalsze korekty użyteczności węzłów
Naprawiono liczbę identyfikatorów wlotów przy zmianie ich liczby w UI. Zmniejszenie liczby pasów obwiedni dopasowuje liczbę zaczepów wlotów; ręczne podpięcia i kolizje nadal podlegają walidacji. Nowe rondo ustala odległości wlotów po zastosowaniu faktycznej średnicy, eliminując niezgodność domyślnej średnicy UI z odległością z szablonu. Nowe szablony mają odległość outer+2 zamiast outer+7. Sztywny zapas 6 m zastąpiono 1,5 m; nadal obowiązują promienie łączników, brak kolizji i poprawność nawierzchni.
Przesunięty wlot ronda zwraca się ku środkowi, zamiast zachowywać niepasujący kierunek starego położenia. Gdy lokalny uchwyt obwiedni tworzy niepoprawny kolec, próbujemy szerokiej deformacji osi z ograniczoną proporcją (bez wyłączania kontroli geometrii).
Domyślny znak i P-13 mają wspólne wyznaczenie punktu graficznego 1 m przed pierwszym przecięciem toru wjazdowego z zewnętrzną krawędzią jezdni obwiedni. Znak stoi po prawej stronie toru, linia prostopadle do niego. Ręczne odsunięcie linii pozostaje respektowane. Dotyczy grafiki; dotychczasowy semantyczny StopRoad/StopStation pozostaje zachowany — przyszła symulacja musi uwzględnić punkt oczekiwania na łączniku. Nawierzchnie drogi są płaskie względem profilu wysokości; nakładki pobocza/chodnika/separatora mają tylko 1 mm technicznego odsunięcia przeciw migotaniu, oznakowanie 3 mm. Zlikwidowano osobne wyniesienie pobocza i pierścienia węzła. Wyspy centralnej nie spłaszczamy do poziomu jezdni.

Generator ronda dobiera kąt wejścia w ograniczonym zbiorze sześciu wariantów, zamiast narzucać jeden rozstaw. Próby zachowują ID węzła i wlotów, istniejące reguły oraz pełną kontrolę geometrii. Dla kompaktowego jednopasowego ronda o średnicy wyspy 20 m wykryto poprawny zakres 19–21° (wariant 20°); wcześniejsze próby 22° i większe słusznie nie mieściły łuku na krótkim dojeździe. Dodano regresje tworzenia kompaktowej wyspy 20 m w obu liczbach pasów i zmniejszania obwiedni/wlotów z kontrolą kompilatora sieci.

Odbiór techniczny dalszych korekt: po doborze kąta wejścia wszystkie 11 prób modelu przeszło (5 presetów, obie liczby pasów z wyspą 20 m, redukcja obwiedni, usunięcie wlotu, przesunięcie wlotu o 15 m, szerokie rozciągnięcie ronda). 3 nowe przypadki regresji wywołano bezpośrednio przez metody testowe NUnit; wszystkie zaliczone, w tym kompilacja zmodyfikowanych sieci. Nie uruchamiano pełnej suity.
W Play Mode utworzono T, rondo 1+1 i rondo 2+2 z ustawień rzeczywistego katalogu UI. Panel zmienił obwiednię 2→1 i wloty 4→3→5, a historia cofnęła trzy operacje. Potwierdzono 7 kontroli oraz postęp klatek 1→2907. Obejrzano w Game View znaki i P-13 przy skróconym wlocie. Bieżąca konsola w Play Mode: 0 błędów, 0 ostrzeżeń. Przed ostatnimi edycjami C# potwierdzono isPlaying=false i isPlayingOrWillChangePlaymode=false. Uporządkowano także nagłówki realnych obiektów, styl przełącznika przejazdu, usuwanie ukrytych starych kontrolek po zmianie rodzaju węzła, powrót do parametrów szablonu po utracie zaznaczenia oraz umieszczenie komunikatu odmowy na górze panelu. Końcowa kompilacja przeszła. Zmiany oczekują odbioru bez commita; brak builda exe.

Stan końcowy po ostatnich korektach prezentacji: Play Mode zatrzymany, kompilacja zakończona poprawnie; rzeczywista konsola 0 błędów i 0 ostrzeżeń, compilationFailed=false, compiling=false. Diff bez błędów. Testów geometrii i interakcji nie powtarzano po zmianach wyłącznie nagłówka/stylu/porządkowania drzewa UI. Bez commita.


### Korekta 4 → 3 → 4, P-13 i źródłowych znaków

Nowy wlot przejmuje średnią odległość dotychczasowych wlotów, z uwzględnieniem zewnętrznej krawędzi ronda; nie jest tworzony na stałych 18 m wewnątrz dużej obwiedni. Powiększanie obwiedni/wyspy odsuwa istniejące wloty o przyrost rozmiaru. Dobór kąta łączników rozpoczyna się od kandydata obliczonego z szerokości wlotu i promienia pasa, następnie korzysta z ograniczonego zbioru prób. Duże ronda nie są ograniczone do kątów sprawdzonych tylko dla małej wyspy.

P-13 ma wspólną płaszczyznę wszystkich pasów danego wlotu, prostopadłą do kierunku drogi dojazdowej. Odległość wybieramy przed pierwszym osiągnięciem obwiedni przez którykolwiek z torów wjazdowych; nie obracamy osobno każdego rzędu zgodnie z lokalną styczną zakrzywionej trasy. Domyślny słupek stoi po prawej stronie rzeczywistego obrysu, około 3 m przed linią. Cały zestaw tablic ma dodatkowe graficzne odsunięcie: jego rzuty nie mogą nachodzić na obrys nawierzchni. Wyznaczenie jest ograniczone i buforowane do zmiany skali/obrotu kamery lub dokumentu. Picking uwzględnia odsunięte tablice, a punkt zaczepienia pozostaje przy drodze.

UI wcześniej używało SVG, podczas gdy świat miał proceduralne uproszczenia. Świat używa teraz wspólnych materiałów A-7/C-12/D-1/B-20 z teksturami jednorazowo przeliczonymi z tych samych źródłowych SVG. Zasoby, źródła i licencje: Assets/TrafficSim/Resources/TrafficSigns/SOURCES.md. Nie ma konwersji SVG ani dodatkowych kamer w runtime. Usunięto stare proceduralne tarcze i osobny napis STOP.

Zwykłe skrzyżowania mają dolną granicę promienia toru 1 m i odległości wlotu 1 m, przy zachowaniu walidacji obrysu, styczności, wysp oraz połączeń. Pole Rozmiar placu oparto na rzeczywistych odległościach wlotów. Limitów kinematycznych przyszłych pojazdów nie implementowano; ronda zachowują własne wymagania promieni.

Weryfikacja: 6 prób modelu (X 4,5/5/6/8 m oraz duże ronda jedno-/dwupasowe 4→3→4), 5 nowych przypadków regresji uruchomionych bezpośrednio przez metody NUnit — zaliczone. Play Mode: rzeczywisty panel zmniejszył X do 5 m, ustawił wyspę 40 m i wykonał 4→3→4; 4 rzędy P-13 były prostopadłe do wlotów, 4 zaczepy poza nawierzchnią, materiały pochodziły z SVG. Następnie sprawdzono 16 pełnych tablic przy dwóch skalach kamery — bez nachodzenia na obrys. Obejrzano końcowy widok. Play Mode zatrzymany i potwierdzono oba znaczniki lifecycle false. Bieżąca kompilacja i konsola: 0 błędów, 0 ostrzeżeń. Bez pełnej suity, builda exe i commita.


## Krok 3c — Elementy połączone z mapą

Zaakceptowane skrzyżowania i korekty zapisano w `04fb32d`. Zmienione lokalnie PanelSettings i dodatkowy plik ProjectSettings/Packages pozostawiono poza commitem, bez nadpisywania ich wartości.

Szablony elementów uzbrajają jednokrotne stawianie na mapie; ponowny klik szablonu lub Esc wraca do wyboru. Po sukcesie zaznaczony jest rzeczywisty element, a zmiana parametrów trafia do historii dokumentu. Nie ma osobnej kopii mapy w UI. Przy błędzie pozostaje tryb stawiania i komunikat walidacji na górze inspektora. Kliknięcie istniejącego znaku/światła/przejścia/punktu otwiera jego kategorię; usuwanie przyciskiem lub Delete dotyczy elementu, nie jego drogi/węzła. Dispose panelu zwalnia przechwytywanie kliknięcia.

- Prędkość: kotwica na zwykłej drodze, zakres kierunkowy określony przez klikniętą stronę jezdni; początek/koniec i opcjonalna liczba, niezależne istniejące przesunięcia grafiki zachowane przy edycji.
- D-1/A-7/STOP: wybór wlotu z trafionej drogi wlotowej lub najbliższego zaczepu wskazanego węzła. Istniejące polecenie ustala regułę i jej oznakowanie. Wariant końca D-1 obecnie usuwa pierwszeństwo w modelu; osobna trwała tablica D-2 nie została dodana.
- Przejścia: zwykła droga, stacja spod kursora i szerokość 2–10 m. Zestaw z pieszą sygnalizacją i jego edycja/usunięcie głowic są jedną transakcją, z istniejącą walidacją przejścia i sygnałów. Nie dodano automatycznego azylu, a kreska zebry ma stały parametr — pole jest niedostępne.
- Światła: sygnał samochodowy na wlocie lub pieszy na istniejącym przejściu; kolory ręczne, istniejące grupy, utworzenie i przypisanie. Grupy są przynależnością, nie automatyczną synchronizacją. Zmiana stanu z nowego panelu dotyczy jednej głowicy. Stary panel zachowuje tylko jawne zbiorcze polecenie dla wszystkich członków grupy.
- Punkty ruchu: najbliższy koniec klikniętej zwykłej drogi, sprawdzenie wolnych aktywnych zakończeń i jedna waga start/end; role wynikają z kierunków. Zmiana istniejącego punktu zachowuje jego ID i nazwę.

D-42/D-7/D-9 są niedostępne, bo brakuje ich reguł w modelu. Niezależna strzałka S-2 i samochodowe głowice per pas są kolejnym rozszerzeniem modelu, nie udawaną operacją UI. Nowy panel nie dodaje automatyki świateł, pojazdów ani pomiarów. Pozostają do podłączenia ustawienia górnego paska, kamera, pliki mapy i końcowe porządki starego UI.

Format v19 zachowuje dotychczas widoczne kolory przy migracji v18: kolor dawnej grupy przepisuje się do głowic. Nowe grupy nie nadpisują kolorów. Kompilator v16 eksportuje kolory głowic i członkostwo, ignoruje historyczne pole koloru grupy w fingerprintcie. Regresja obejmuje niezależność członków, serializację bieżącego formatu oraz migrację.

Weryfikacja: 19 przypadków modułu sygnalizacji i 28 dokumentu/persistencji uruchomionych bezpośrednio przez metody NUnit — wszystkie przeszły, bez pełnej suity i duplikowania przebiegów. Jedna celowana kontrola Play Mode przez callbacki nowego panelu/trybu stawiania potwierdziła: prędkość i jej edycję 50→70 z Undo/Redo, przejście ze światłem, punkt ruchu i wagę oraz usunięcie/cofnięcie, STOP, sygnały, realną grupę i niezależne kolory. Nie symulowano fizycznego kliknięcia myszy; działanie hit-testu należy krótko odebrać ręcznie. Mapa kontrolna pozostała wyłącznie w sesji Play Mode, nie zapisano pliku. Potwierdzono klatki 6299→7576 i konsolę 0 błędów/ostrzeżeń przed wyjściem. Stop potwierdzono dwoma znacznikami lifecycle false przed dalszymi zmianami C#. Po kontroli widoku poprawiono nagłówek sygnału i dodano podpowiedzi ograniczeń. Nowe zmiany czekają na odbiór, bez commita i bez builda EXE.


### Korekty Elementów — źródłowe grafiki, prostokątne przejścia, obszary i S-2

W świecie D-6 oraz standardowe B-33/B-34/B-42 używają tych samych źródłowych SVG co UI, wypalonych jednorazowo do współdzielonych tekstur. Dla zmiennych wartości pozostaje tarcza B-33 bez cyfr, font z oryginalnych konturów oraz źródłowa nakładka końca — bez starego proceduralnego kroju i skosu. A-7/C-12/D-1/STOP już korzystały z tych zasobów. Źródła/licencje i opis pochodnych są w Resources/TrafficSigns/SOURCES.md. Zachowujemy targety pickingu przy przebudowie speed/area boards po edycji, aby nie gubić kontekstu i Delete nie usuwał drogi.

Przejście wykorzystuje prostą oś i stałe szerokości z przekroju w swojej środkowej stacji. Obrys i paski są prostokątne w X/Z, nie rozciągają się na łukach; wysokość bierze się z profilu. Pole stałej szerokości kreski pozostaje niedostępne. D-6 na mapie jest źródłowy.

Ręczna zmiana kategorii lub zakładki wyłącza stawianie, czyści zaznaczenie i aktywny kafelek. Wewnętrzne przełączenie kontekstu po wyborze elementu na mapie pozostaje odrębne. Po uzbrojeniu szablonu panel odświeża się już dla nowego trybu, bez pozostawiania inspektora poprzedniego obiektu.

RoadSign jest oddzielną niezmienną encją wizualną z drogą, stacją, kierunkiem, typem BuiltUp/Expressway/Motorway i wariantem końca. D-42/D-43, D-7/D-8, D-9/D-10 można kłaść, wybierać, zmieniać wariant i usuwać. Nie są SpeedLimit, nie eksportują reguł prędkości i nie zmieniają fingerprintu grafu. Zachowują ID i stację przez RoadStationRemap przy podziale/scaleniu/przebudowie; odwrócenie remappingu odwraca kierunek. Przesuwanie końców zwykłej drogi remapuje stację, usunięcie drogi usuwa jej tablice. Cięcie całkowicie usuwające kotwicę odrzucamy zamiast gubić znak. Nie implementowano jeszcze logiki znaków obszarowych.

SignalHead przechowuje RightArrowPresent i RightArrowOn. Strzałka jest niezależna od głównego koloru, może być zapalona przy czerwonym; jest renderowana jako boczny moduł prawej strzałki. Grupowanie zachowuje te flagi, nie synchronizuje ich. Brak strzałki wymusza off, a piesi nie obsługują S-2. Nie dodano harmonogramu ani automatyki. Format v20 migruje v19 do pustych RoadSigns i wyłączonych strzałek. Compiler v17 fingerprintuje flagi strzałki i zachowuje je w eksportowanym SignalHead.

Weryfikacja: 5 nowych regresji (obszarowe bez wpływu na szybkość/graf, zapis, remapping, flaga strzałki i niezależność od czerwonego, prostokątny łuk, stabilność pickingu), 19 sygnalizacji, 28 dokumentu/persistencji oraz 18 przejść. Jeden historyczny test syntetycznej migracji używał na sztywno wersji 18; dostosowano budowę jego starego payloadu do CurrentSchemaVersion i usunięcia nowej kolekcji, potem zaliczono sam poprawiony przypadek. Razem 70 celowanych przypadków zaliczonych, bez pełnej suity.

Scenariusz Play Mode przez callbacki panelu: 3 typy tablic obszarowych, koniec obszaru, ograniczenie obok tablic, strzałka zapalona przy czerwonym, Undo/Redo strzałki, serializacja tablic i flag, rzeczywiste materiały SVG oraz anulowanie stawiania zmianą zakładki/kategorii. Wynik pozytywny; klatki 5127→7147, potem widok prostokątnego przejścia na krzywej sprawdzony wizualnie. Play Mode zatrzymany i oba znaczniki lifecycle false przed końcowymi poprawkami C#. Brak builda exe i nowego commita; zmiany są korektą oczekującą odbioru.

Odbiór Elementów zaakceptowano. D-42/D-43 na mapie powiększono o 25% bez zmiany proporcji i kotwicy; picking używa tej samej skali. Kolejny krok: górny pasek i pliki mapy.


## Krok 3d — górny pasek i menu mapy

Zaakceptowane Elementy i korekty (w tym większe o 25% D-42/D-43 na mapie) zapisano w `1942b423`. Wymiar tarcz zachowuje proporcje, a promień pickingu uwzględnia tę samą skalę. Drobna korekta szerokiej tablicy w inspektorze ma większy obszar rysunku.

BuildWorkspaceToolbar obsługuje istniejące stany viewportu/narzędzia, bez drugiej kopii ustawień. G/H/V nadal działają, a aktywne przyciski odczytują stan każdego odświeżenia. Siatka i przyciąganie mają wspólną odległość (domyślnie 5 m), edytowaną po kliknięciu liczby; akceptowany zakres 0.1–100 m, zapis z kropką. Nieprawidłowy wpis przywraca poprzednią wartość i pokazuje błąd w małym menu. Przycisk przyciągania do dróg zmienia RoadPlacement.RoadSnapping, używany również przy edycji końców i dokowaniu. Automatyczne skrzyżowania mają jawny przełącznik w narzędziu: flaga trafia do walidatora propozycji budowania i konfiguracji podglądu; zmiana anuluje bieżący gest. Nie wyłącza walidacji kolizji.

2D/3D wywołuje istniejące SetOblique i synchronizuje zaznaczenie. Pełny ekran w edytorze maksymalizuje Game View; w aplikacji desktopowej przełącza Windowed/FullScreenWindow. Nie uruchamiano samodzielnego builda. Przycisk ścieżek zachowuje dotychczasową obsługę w BuildWorkspaceProperties i synchronizuje zewnętrzne zmiany ShowJunctionPaths; nie rejestrujemy drugiego callbacka.

Menu Mapa przenosi istniejący MapFilePanel z ukrytego panelu do nowej rozwijanej karty, zachowując jego atomowy serializer oraz ochronę nadpisania/niezapisanych zmian. Dodano Nowa mapa z potwierdzeniem utraty zmian. Zapis/Open nie ignorują również edycji pustej mapy, która ma podwyższoną Revision. Folder zapisu można rozwinąć osobnym przyciskiem. Menu zamyka się kliknięciem poza nim lub Escape; pisanie w jego polach jest objęte istniejącą ochroną skrótów. Dispose odłącza callbacki i oddaje stary Foldout do jego poprzedniego rodzica, zamiast zostawiać zduplikowane kontrolki.

Weryfikacja przez callbacki rzeczywistego UI w Play Mode: 11 kontroli przeszło (siatka i odbicie stanu zewnętrznego, dwa przyciągania, automatyczne węzły, 2D/3D, wspólne 2.5 m i odrzucenie przecinka, menu, zapis, potwierdzenie/odmowa otwarcia, odczyt zapisanej mapy oraz nowy dokument). Zapis kontrolny utworzono wyłącznie w .agent-work/tmp/toolbar-map-qa z unikatową nazwą. Nie modyfikowano zapisów użytkownika. Przełączanie maksymalizacji Game View sprawdzono i przywrócono poprzedni stan. Po kontroli wyglądu usunięto konflikt starej klasy number z pionowym układem pól, ukryto zbędny tytuł Foldout i odświeżono style menu. Obejrzano poprawny układ w 1920×1080; klatki postępowały (3554→4694 oraz 3853→14165 podczas kontroli wyglądu i maksymalizacji). Play Mode zakończony, oba znaczniki lifecycle false. Kompilacja poprawna i bieżąca konsola 0 błędów/ostrzeżeń. Bez nowej pełnej regresji, bo nie zmieniano modelu ani serializacji. Krok 3d zaakceptowano poleceniem zapisania obecnej wersji projektu.

Po odbiorze: końcowy przegląd integracji wyboru, skrótów i anulowania, wskazanie/usunięcie zastąpionych fragmentów starego UI. Nie usuwać paneli i operacji, których nowy interfejs jeszcze nie zastąpił.


### Korekta skali i podgląd umieszczania elementów — do oceny

- Znaki drogowe, tablice pierwszeństwa/ronda, D-6 oraz światła mają stały rozmiar w świecie, bez minimalnego rozmiaru ekranowego wymuszającego powiększenie przy oddalaniu. Podniesiono zestaw tablic przed rondem tak, aby dolna tablica pozostawała nad nawierzchnią także w pochylonym widoku.
- Wybranie szablonu elementu uzbraja podgląd na drodze/wlocie/przejściu. Plan powstaje tą samą ścieżką co umieszczenie, bez publikowania dokumentu i bez wpisu historii. Osobne warstwy korzystają z produkcyjnych rendererów i przygotowanej geometrii dróg; ich cele wyboru są odizolowane od mapy. Podgląd znika nad UI, poza właściwym obiektem, po Esc, zmianie narzędzia oraz umieszczeniu.
- Nieruchomy podgląd jest pamiętany; zmiana parametrów, dokumentu lub miejsca wymusza aktualizację. Sygnalizator pieszy można wskazać również przez znak D-6 istniejącego przejścia.
- Weryfikacja: 11 wariantów podglądu w edytorze, brak zmian dokumentu/historii, pamiętanie nieruchomego wyniku i ukrywanie poza celem. Pięć testów RoadSignTests przechodzi; regresja renderowania obejmuje rozmiary kamery 10/100/1000 oraz pochylenia 55°/90°. Kompilacja bez błędów i ostrzeżeń. Bez samodzielnego buildu.


### Korekta fokusu i przejść przez styki — do oceny

- Fokus przycisku, zakładki lub kontenera nie jest już traktowany jako wpisywanie tekstu. Ochrona skrótów i zoomu dotyczy wyłącznie rzeczywistych pól tekstowych/liczbowych, również w menu mapy i ustawieniach siatki.
- Podglądy znaków prędkości/obszarowych i pierwszeństwa pokazują niebieską linię do miejsca obowiązywania/kotwiczenia na drodze.
- Umieszczanie przejścia przy styku zgodnych, połączonych odcinków normalizuje lokalny łańcuch przez istniejące RoadTopologyEditing.Merge. Zachowuje geometrię, referencje i reguły; scalenie oraz przejście (wraz ze światłami, jeśli wybrane) stanowią jedną operację historii. Nie usuwa zabezpieczeń rozgałęzień, niezgodnych przekrojów ani wolnych końców. Limit to osiem lokalnych scaleń. Podgląd uwzględnia przygotowaną geometrię scalonego odcinka, bez publikowania mapy.
- Weryfikacja: 21 przypadków PedestrianCrossingTests, w tym trzy pozycje styku na krzywej, wejście od obu stron, zapis/odczyt i atomowe undo/redo. W edytorze sprawdzono fokus przycisku/kontenera/pola liczbowego, oba rodzaje niebieskich linii oraz podgląd i umieszczenie przejścia na styku wraz z undo/redo. Aktualna kompilacja i konsola w Play Mode oraz po wyjściu: zero błędów/ostrzeżeń.


### P-14 i słupki — do oceny

Zaakceptowane podglądy, fokus, skala znaków oraz przejścia przez zgodne styki zapisano w `706888f3`. Kolejna korekta zastępuje ciągłą linię przy sygnalizacji osobnymi białymi prostokątami P-14. Źródłowe `Art/Signs/P-14.svg` jest ilustracją drogi z oznakowaniem; na mapie odwzorowano sam wzór jako geometrię dostosowaną do rzeczywistej szerokości pasa, bez tła ilustracji. Położenie punktu zatrzymania i semantyka sygnałów pozostają bez zmian.

STOP, znaki pierwszeństwa/ustąpienia, zestawy z C-12, D-6 i sygnalizatory mają szare pionowe słupki o szerokości 0,07 m, tak jak dotychczasowe znaki prędkości/obszarowe. Słupki uwzględniają wysokość drogi, floating origin i widoczność poziomu; wspólne renderery pokazują je również w podglądach. Mesh P-14 jest zwalniany wraz z widokiem.

Zgodnie z aktualną preferencją użytkownika weryfikacja obejmuje kompilację i bieżącą konsolę oraz samo wejście/wyjście z Play Mode, bez odtwarzania scenariuszy interakcyjnych. Zero błędów i ostrzeżeń; wygląd P-14 i słupków pozostaje do ręcznej oceny.


### Wspólne wielopasowe punkty ruchu — do oceny

P-14 i słupki zaakceptowano oraz zapisano w `f211e8e`. Kolejny krok naprawia nadawanie wagi nieistniejącej roli podczas umieszczania punktu na jednokierunkowym końcu. Nowe UI stosuje jedną wagę punktu i wyprowadza role z czynnych wolnych pasów. Dodano obsługę wolnych zewnętrznych końców wlotów, zachowując zakaz spawnów wewnątrz skrzyżowania i obwiedni ronda.

Renderowanie zastępuje zbiorczą tabliczkę kołami +/− leżącymi na rzeczywistych końcach pasów. Wszystkie koła rejestrują jeden cel wyboru, jedno ID i wspólne właściwości. Zmiana połączeń odświeża także zbiór kółek, nawet jeśli obiekt drogi i ważność punktu pozostają takie same. Nie zmieniono formatu mapy ani nie wprowadzono wag per pas. Kontrakt przyszłej emisji i wyboru celu opisuje `TRAFFIC_BOUNDARIES.md`.

30 testów modułu przechodzi. Weryfikacja Play Mode ograniczona do wejścia/wyjścia i bieżącej konsoli, zgodnie z preferencją użytkownika; wygląd i interakcje pozostają do ręcznej oceny.


Korekta do wspólnych punktów: częściowe podłączenie końca 1+1 nie unieważnia pozostałej roli. Wagi są zachowywane w mapie, a niedostępna wskutek podłączenia rola otrzymuje efektywną wagę 0 w snapshotcie (kompilator v18). UI odczytuje wagę pozostałej wolnej roli. Regresja obejmuje podłączenie obu kierunków osobno, zapis/odczyt oraz undo/redo.

Weryfikacja korekty częściowego podłączenia: 32/32 przypadki modułu; kompilacja i konsola po wejściu/wyjściu z Play Mode bez błędów i ostrzeżeń. Bez odtwarzania interakcji w Play Mode.


Korekta pełnego podłączenia: transakcja edycji usuwa wspólny punkt, gdy jego ostatni wolny pas otrzyma kontynuację. Częściowe podłączenie zachowuje punkt dla pozostałych wolnych pasów. Undo/redo obejmuje połączenia i usunięcie punktu razem. Wczytane nieprawidłowe szkice nie są automatycznie czyszczone. Ta zasada zastępuje wcześniejsze pozostawianie czerwonego punktu po pełnym przedłużeniu. Weryfikacja: 33 testy modułu, kompilacja i konsola wejścia/wyjścia z Play Mode bez błędów/ostrzeżeń.


Na życzenie użytkownika przywrócono interaktywny przekrój zaznaczonej drogi w panelu właściwości. Kliknięcie pasa lub granicy oznakowania wybiera właściwy element tak samo jak w szablonie; zastępuje pomocniczą listę „Pas na mapie”. Pozostałe podglądy istniejących obiektów pozostają bez zmian.


### Przebudowa skrzyżowań i rond sterowanych granicą — w toku

Nowe wymaganie użytkownika zastępuje sterowanie rozmiarem placu i wydłużaniem wlotów: wlot ma być granicą samego placu/ronda, z pozycją i obrotem; minimum trzy wloty; ciasne X ma mieć prostokątne naroża; rozsunięcie zmienia łuki, a w rondzie również owal. Usunąć pola rozmiaru placu/ronda dopiero wraz z pełną obsługą geometrii przez uchwyty. Przesunięcie dopasowuje drogi, a gdy nie można ich dopasować, rozłącza je atomowo. Zachować ID, reguły, historię i zapis.

Pierwsze zmiany: zwykłe skrzyżowania nie mają minimalnego promienia toru 1 m (zachowana kontrola zerowej stycznej i wyjścia poza jezdnię). Obrys akceptuje zbiegające się narożniki i prosty odcinek zamiast wymuszonego łuku o ujemnych parametrach. MoveApproach najpierw próbuje pełnego dopasowania, potem przebudowy z odłączeniem zewnętrznych połączeń tego wlotu; nie publikuje częściowej zmiany. Kompilacja czysta. Kontrola modelu: pięć ciasnych X z odległościami 8/6/5/4,5/4,25 m oraz dwa roundtripy rond 4→3→4 przechodzi.

Pozostało: pełna geometria placu do zewnętrznych zaczepów bez widocznych odcinków wlotowych; wyznaczanie owalu ronda przez wloty; uproszczenie UI i minimum trzy; automatyczne X o minimalnym obrysie; testy nowych operacji dopasowania/rozłączania i trwałości. Aktualne zmiany są etapem roboczym, nie ukończonym wdrożeniem nowego sposobu budowy.


### Doprecyzowanie zwykłych skrzyżowań — wielokąty foremne

Aktualna decyzja użytkownika: najpierw zwykłe skrzyżowania, a dalsze dopracowanie rond w osobnym kroku. Trzy wloty zachowują minimalne T, cztery tworzą kwadrat, a 5–16 wielokąt foremny. Wlot jest prostopadły do boku. `JunctionTemplates.RegularBoundary` wyznacza apotemę jako połowę największej szerokości przekroju podzieloną przez tan(π/n); T zachowuje specjalny układ kwadratowy. Po zmianie liczby wlotów UI przebudowuje układ foremny i przypisuje istniejące wloty do najbliższych dostępnych kierunków, zachowując ich ID. Ręczne przesunięcie/obrót nie uruchamia ponownej regularyzacji: zmienia obrys i automatyczne narożniki.

Nie ma wystających dróg dojazdowych: w trybie BoundaryDriven techniczne odcinki grafu mają 0,25 m, są skierowane do wnętrza placu i niewidoczne jako osobne nawierzchnie. Naroża minimalnego placu i jego oznakowania są ostre; po rozsunięciu pojawiają się łuki. Automatyczne tory najpierw dopasowują uchwyty, a przy trudnym wieloboku mogą przebiegać przez wnętrze z zachowaniem ciągłej stycznej. Nie wyłączono kontroli wyjścia toru poza jezdnię.

Zgodnie z prośbą wyłączono automatyczne reguły/znaki nowych rond i renderowanie znaków na samym rondzie. UI nie pozwala teraz dodawać na nim znaków pierwszeństwa/STOP. Istniejące zapisane reguły zachowano jako dane; docelowe znaki na dołączonych drogach są dalszym zakresem. Wcześniejsze robocze zmiany geometrii rond pozostają nieodebrane i nie są w tym kroku rozwijane.

Weryfikacja: 31/31 testów BoundaryJunctionTests, w tym foremne figury 4–16 wlotów, prostopadłe zaczepy, łuki po przesunięciu, minimalne automatyczne X, trwałość, dopasowanie i rozłączanie. 17/17 testów reguł znaków. Kompilacja czysta. Nie powtarzano pełnej regresji modelu ani scenariuszy interakcyjnych w Play Mode; wcześniejszy szerszy raport i jego nieodebrane korekty należą do trwającej całości przebudowy.

Checkpoint użytkownika: wdrożenie robocze, lekko niestabilne i niepełne. Zmiana liczby wlotów działa, lecz przesuwanie/obrót wymaga dopracowania kolizji z sąsiednimi wlotami. Zgłoszony błąd konsoli wymaga diagnostyki. Nie jest to zakończone zadanie.


### Checkpoint i asysta sąsiadów — do oceny

Na prośbę użytkownika zapisano `43f1cb8` jako WIP: niestabilne i niepełne wdrożenie, wymagające poprawek przesuwania/obrotu. Następna korekta usuwa uchwyty narożników z JunctionControls. Przy edycji wlotów zwykłego skrzyżowania narożniki są wyliczane automatycznie; wcześniejsze ręczne nadpisania narożników są resetowane w tej samej transakcji.

Gdy zwykła przebudowa nie działa, AccommodateNeighbours wykonuje ograniczone projekcje przekrojów na warunki nieprzecinania. Wybrany wlot zachowuje dokładny punkt i kierunek. Pozostałe przesuwają się na zewnątrz albo wzdłuż przekroju, gdy wymaga tego nieruchomy wybrany bok. Korekta obejmuje tylko wykryte kolizje, z technicznym marginesem 2 cm i limitem 48 przebiegów. To lokalna asysta, nie globalne optimum odległości. Rebuild nadal atomowo dopasowuje podłączone drogi i zachowuje ich dalsze końce. Pozostają walidacje obrysu, torów i kolizji; skrajne obroty około ±60° w minimalnym kwadracie nadal mogą być odrzucone ze względu na tor wychodzący poza jezdnię.

Zgłoszony błąd konsoli zidentyfikowano jako InvalidOperationException generatora miniatury x-22. Zwiększano szerokość do 2+2 bez dostosowania granicy placu. Miniatura korzysta teraz z RegularBoundary po ustaleniu przekroju; błędne wydłużanie technicznych wlotów na 10 m usunięto. Sprawdzono bezpośrednio Example(x-22): poprawny przekrój i półszerokość 7,75 m. Nie czyszczono konsoli ani nie tłumiono wyjątków.

38 testów BoundaryJunctionTests przechodzi. Nowe regresje obejmują obroty ±20°/±40°, przesunięcia boczne ±5 m, zachowanie wskazanej pozycji/kąta, nieruchome niepotrzebne wloty, historię oraz dopasowanie drogi sąsiada z zachowaniem jej dalszego końca. Nowe poprawki czekają na ocenę i nie są objęte checkpointem WIP.
Korekta dokowania do granicy: AutomaticJunctions pomija końcówkę zgodną z istniejącym zewnętrznym zaczepem pasa (pozycja, styczna, przeciwne role i wspólny dostęp). Nie interpretuje jej jako dodawania nowego wlotu, choć leży na obrysie placu. 40 przypadków BoundaryJunctionTests i 12 AutomaticJunctionTests przechodzi; kompilacja i wejście/wyjście z Play Mode bez błędów/ostrzeżeń.


### Automatyczne ronda sterowane wlotami — do oceny

Poprzednie poprawki dokowania i asysty skrzyżowań zaakceptowano i zapisano w `fee9c87`. Nowy krok dotyczy rond: 3 wloty tworzą T (lewy/prawy/dolny), kolejne są rozmieszczane wokół obwiedni. Rozmiar wynika z przekrojów wlotów i liczby pasów obwiedni. Nie ma uchwytów kierunku wlotu, kształtu pierścienia ani ręcznej wyspy. Kierunki wyznacza normalna do najbliższego fragmentu obwiedni, a wyspa deformuje się wraz z nią.

FitBoundaryRoundabout używa poprzedniego obrysu i przemieszczenia wlotu, zamiast obcinać koło do bounding boxa samych wlotów. Dzięki temu brak górnego wlotu w T nie spłaszcza łuku górnego. Przemieszczenie jednego boku wyznacza owal z łagodną asymetrią ośmiu wag C2, dając ciaśniejszą krzywiznę po wyciąganej stronie. Wloty bez potrzeby przesunięcia zachowują punkty, a te zasłonięte przez nową obwiednię są odsuwane na jej brzeg. Bardzo wydłużony kształt może też wymagać zwiększenia szerokości owalu.

Punkty włączenia/wyłączenia wyznaczane są według normalnych i odległości mierzonej wzdłuż rzeczywistego łuku, nie stałej różnicy kąta polarnego. Łączniki dobierają gładkie uchwyty poza wyspą. Zachowano kontrolę przecięć, stycznych i obwiedni pojazdu; nowe automatyczne ronda nie mają dawnego arbitralnego minimum 6,5 m promienia. Starszy model zachowuje tę walidację. Zmiana liczby pasów przemieszcza wloty o zmianę grubości jezdni i atomowo dopasowuje przyłączone drogi. Zmiana liczby wlotów przebudowuje układ początkowy.

Wyspa pozostaje pojedynczą widoczną wyspą. Techniczny asfaltowy margines wewnętrzny jest płaski, bez osobnej obwódki/koloru i dostępny wszystkim pojazdom; nie jest drugim ozdobnym pierścieniem. Nie tworzymy automatycznych trójkątnych wysepek: otwory wynikające ze złożenia łączników są wypełniane nawierzchnią. Regresja pomija jedynie mikroartefakty booleanów poniżej 0,001 m², zgodnie z precyzją geometrii. Format mapy pozostaje v21, kompilator v20; automatyczny kontrakt geometrii jest wyprowadzany z BoundaryDriven także podczas odczytu.

Weryfikacja: 21 przypadków nowych rond (3–6 wlotów, 1–3 pasy, deformacja w jajo, mocniejsza krzywizna po wyciąganej stronie, trwałość, zmiana liczby wlotów i pasów, brak splitterów) oraz 40 regresji skrzyżowań/dokowania przechodzi. Zgodnie z preferencją użytkownika nie wykonywano ręcznych rozbudowanych scenariuszy w Play Mode; odbiór wyglądu i wygody przeciągania należy do użytkownika.


### Obrys ronda bez szyjek — korekta po obrazie użytkownika

Szyjki tworzyły powierzchnie rozpinane wzdłuż łączników, mimo krótkich technicznych odcinków. Nowy FlushPorts zapisuje otwarcia w samym obrysie: styk prostej drogi jest cięciwą, której końce zachowują pełną szerokość jezdni. RoundaboutCurve.Mouth wyznacza taką cięciwę na rzeczywistym owalu. Obrys powierzchni ogranicza się do głównej krzywej; nie dodaje wstęg wyjazdów. Asfalt przy otwarciach wypełnia przestrzeń do obrysu, dzięki czemu wlot nie zwęża się. Warstwa ronda zasłania oznakowanie nakładającej się końcówki drogi.

JunctionRules i RoadClearance uznają tylko ograniczony obszar dopasowanego, współpłaszczyznowego styku za dozwolone połączenie. Wymagane są zgodna styczna, przeciwne role i rzeczywista zgodność zaczepów. Pozostałe przecięcia i konflikty wysokości pozostają błędami. Testy obejmują oba kierunki rysowania, drogi proste/kręte, pojedynczy pas oraz odrzucenie drogi poprzecznej i konfliktu wysokości.

Format v22 zapisuje FlushPorts; kompilator v21 uwzględnia go w fingerprintcie. Stare pliki zachowują zapisany model podczas odczytu. Pierwsza edycja geometrii starszego ronda konwertuje je do nowych otwarć, usuwa szyjki i dostosowuje połączone drogi. Ten pierwszy gest jest przebudową; kolejne służą zwykłej deformacji. ID i historia pozostają zachowane.

Weryfikacja: 34 przypadki nowych rond oraz 19 przypadków prześwitów przechodzą. Regresje granic/dokowania: 39 wcześniejszych przypadków przechodziło, a ostatni przypadek rozłączania sprawdzono ponownie po poprawce wyboru trzymanego wlotu (wszystkie 40 pokryte). Obejrzano rzeczywistą wygenerowaną miniaturę r-22: okrągły obrys bez wystających odcinków. Nie wykonywano rozbudowanych interakcji w Play Mode; deformacja wizualna pozostaje do odbioru przez użytkownika. Nowe zmiany nie są jeszcze commitowane.
