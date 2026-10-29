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
