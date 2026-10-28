# E8.1 — rondo jednopasmowe

Stan: zaakceptowane wraz z poprawkami odbioru i zapisane w `95718c3`. Ten dokument opisuje bazowe rondo jednopasmowe; rozwinięcie wielopasmowe opisuje [MULTILANE_ROUNDABOUTS.md](MULTILANE_ROUNDABOUTS.md). Konwersja istniejącego skrzyżowania pozostaje w E8.3.

## Obsługa i odbiór

1. Otwórz narzędzie **Węzeł**, wybierz szablon **Rondo · jeden pas**, ustaw parametry i wstaw je w wolnym miejscu.
2. Panel pokazuje średnicę wyspy centralnej, szerokość pasa obwiedniowego oraz szerokość/wysokość przejezdnego pierścienia. Wartość pierścienia 0 usuwa ten region. Rozwinięcie dostępu pozwala wskazać dopuszczone klasy pojazdów; domyślnie są to ciężarowe i uprzywilejowane.
3. W kategorii Wloty zmień kąt, odległość lub pozycję pojedynczego wlotu. Zewnętrzne zaczepy i C służą do podłączania zwykłych dróg. Przekroje przyłączeniowe nadal są krótkie, a dojazdy prowadzi się niezależnymi krzywymi.
4. Zaznacz rondo i włącz podgląd torów. Widać lokalne wjazdy/wyjazdy i kierunek na rzeczywistym pierścieniu. Wyłączenie wjazdu lub wyjazdu nie przerywa jazdy po pozostałej obwiedni. Nie ma bezpośrednich skrótów od jednego wlotu do drugiego.
5. W kategorii Wyspy edytuj kontur lub wysokość wyspy centralnej. Musi pozostać wyniesiona i zmieścić się wewnątrz obwiedni. Przejezdny pierścień jest generowany osobno z parametrów ronda, nie jest drugim nałożonym kołem asfaltu. Nie wolno go traktować jako dodatkowego pasa.
6. Połącz drogę z wlotem, następnie zmień kąt lub średnicę wyspy. Cała przebudowa jest jedną transakcją, ze sprawdzeniem odległego końca sąsiada, połączeń i ręcznych torów. Sprawdź Ctrl+Z/Y i zapis/otwarcie.

Wloty są rozmieszczane niezależnie, ale wymagają miejsca na bezpieczne łuki. Pierwszy krok dopuszcza najwyżej jeden pas w każdym kierunku na każdym wlocie. Zbyt ciasne kąty, wyspa przecinająca pas obwiedniowy albo niepoprawny łącznik dają powód odrzucenia; nie usuwa się ręcznych zmian, aby wymusić poprawność.

## Model i graf

Rondo korzysta z tego samego obiektu `Junction`, wlotów, wysp, historii i zapisu. `RoundaboutSettings` przechowuje parametry pierścienia, a `RoundaboutLayout` przypisuje stabilne ID odcinków obwiedni do lokalnych miejsc wjazdu/wyjazdu. Drogi wewnętrzne są własnością całego ronda; nie wybiera się ich jako zwykłych luźnych odcinków do przesuwania lub usuwania.

Jezdnia obwiedniowa składa się z rzeczywistych dróg z jednym skierowanym pasem, połączonych zamkniętym łańcuchem. Łuki kubiczne są dzielone co najwyżej na 45° i walidowane względem promienia oraz stycznych. Ruch jest przeciwny do wskazówek zegara w płaszczyźnie X/Z. Każdy wlot ma lokalny łącznik wjazdu do pierścienia oraz łącznik wyjazdu z niego. Poszukiwanie drogi w skompilowanym CSR przechodzi przez pasy obwiedniowe; model nie generuje osobnej długiej krzywej dla każdej pary wlotów.

Snapshot zawiera `CompiledRoundabout`: uporządkowane pasy obwiedni i miejsca połączenia wjazdu z ruchem obiegowym. Przejazdy mają role `RoundaboutEntry` i `RoundaboutExit`. Jest to struktura do późniejszej symulacji, nie działająca logika ustępowania pierwszeństwa. Reguły, znaki i sygnały pozostają zakresem E10; samo rondo nie zastępuje ich konfigurowania.

Wewnętrzne końce pierścienia mają jawne połączenia i nie pojawiają się jako wolne żółte porty. Edycja zachowuje ID istniejących wlotów, pasów, odcinków obwiedni, zgodnych połączeń, blokad oraz autorskich łączników. Reguły zakotwiczone na obwiedni są przenoszone według ułamka długości jej odcinka. Dodanie/usunięcie wlotu przebudowuje lokalne segmenty i referencje w tej samej transakcji.

## Powierzchnie i ograniczenia

Osobno wyliczane są nawierzchnia jezdni, pobocze, wyniesiona wyspa centralna i przejezdny pierścień z otworem. Renderer pokazuje fizyczną wysokość i krawędzie; graf eksportuje różne uprawnienia i wysokości wyspy oraz pierścienia. Obwiednia referencyjnego auta musi ominąć oba regiony. Dostęp ciężarówek do pierścienia jest metadanymi do przyszłego modelu gabarytów, nie dowodem sprawdzenia obwiedni naczepy.

Wlot może być odsunięty lub obrócony niezależnie, lecz powierzchnie i łączniki muszą pozostać poprawne. W pierwszym kroku kształt pasa obwiedniowego pozostaje kołowy; nieregularna obwiednia jest w E8.3. Można edytować kontur wyspy centralnej w dostępnym wnętrzu. Kolejny pas obwiedni, turbinowe prowadzenie, wydzielony pas omijający i zmiany pasów nie należą do E8.1.

Nie ma automatycznej konwersji starego węzła ani dołączania drogi wprost do środka ronda. W tym kroku używa się zewnętrznych zaczepów istniejących wlotów. Rondo jest płaskie na zadanej wysokości; najazdy prowadzi się na drogach zewnętrznych.

## Zapis

Format mapy **v9** dodaje parametry i układ ronda. Migracja v8→v9 zachowuje dawne skrzyżowania bez regeneracji. Wyspy w snapshotcie mogą mieć wiele konturów, dzięki czemu przejezdny pierścień pozostaje pierścieniem z otworem. Wersja kompilatora **6** uwzględnia role lokalnych ruchów i kontury z otworami. Całość pozostaje niezależna od GameObjects i bibliotek renderowania.

## Weryfikacja

### Korekta łuków i kontynuacji po kolejnym odbiorze

Wydłużanie jednego kubicznego łącznika dla każdego kierunku niezależnie powodowało przewężenie dojazdu: osie potrafiły zbiegać się pomiędzy wlotem a obwiednią. Automatyczne łączniki składają się teraz z prostej i stycznego łuku kołowego (aproksymowanego kubiczną krzywą). Proste obu kierunków mają stały odstęp odpowiadający szerokości pasa; zmiana odległości wlotu wydłuża prosty dojazd, a nie rozciąga całego skrętu.

Dotychczasowy globalny limit 6 m dla łączników był zbyt restrykcyjny dla niewielkiego ronda. Lokalne niskoprędkościowe łączniki mają obecnie minimalny promień osi 3,5 m, z nadal sprawdzaną referencyjną obwiednią auta 4,5 × 1,8 m, stycznymi i brakiem kolizji. To parametr geometryczny tego etapu, a nie zapewnienie wykonalności dla dowolnego pojazdu lub prędkości. Sama obwiednia ronda nadal zachowuje dotychczasowy minimalny promień osi 6,5 m. Docelowa symulacja będzie wymagała profili skrętu dla różnych klas pojazdów.

Przypadek pięciu regularnych wlotów, a także układ z odstępem 45° pomiędzy pełnymi dwukierunkowymi wlotami przechodzą test przy standardowej wyspie o promieniu 8 m. Nie jest wymagany promień 19,531 m. Przy większym ścisku nadal może zabraknąć fizycznego miejsca. Opcja **Dodaj i rozmieść wloty** najpierw próbuje zachować dotychczasowy układ. Jeśli jest zbyt ciasny, próbuje równomiernych odstępów kątowych przy tym samym rozmiarze wyspy; dopiero później większej obwiedni. Może więc przestawić wloty i dopasować podłączone drogi, ale całość podlega undo. Zwykłe dodawanie nie przestawia innych wlotów.

Pole panelu nazywa się **Wyspa: średnica [m]** i dopuszcza minimum **1 m**. Dane nadal przechowują promień dla zgodności formatu v9. Jest to średnica centralnej wyspy, a nie całej nawierzchni ronda. Test obejmuje również metrową wyspę z pięcioma równomiernymi wlotami bez powiększania wyspy.

Uchwyt obrotu wlotu ronda obraca go wokół środka przy zachowaniu odległości; nie wygina już dwóch kierunków niezależnie wokół nieruchomej kotwicy. Pola pozycji i przesunięć nadal podlegają walidacji. **C** na wlocie należącym do węzła zawsze rozpoczyna drogę od jego zewnętrznego końca w kierunku od ronda, także gdy zaznaczenie leżało nieco bliżej końca wewnętrznego.

Po wczytaniu wcześniejszej mapy przycisk **Regeneruj automatyczne tory** przelicza stare automatyczne łączniki. Zachowuje ręczne tory, ID i zakazy, a Ctrl+Z odtwarza poprzedni stan. Sam odczyt pliku nie zastępuje autorskiej geometrii bez polecenia.

Po tej korekcie: 275/275 testów Edit Mode, w tym stały odstęp pasów wydłużonego wlotu, pięć wlotów bez wzrostu wyspy i ciasne rozmieszczenie pełnych wlotów. Format v9 i kompilator v6 pozostają bez zmian.

Kontrola w Play Mode obejmuje pole średnicy (1 m → promień 0,5 m), pięć wlotów przy standardowej wyspie bez jej wzrostu, przycisk regeneracji torów oraz rzeczywisty klawisz C po zaznaczeniu bliżej wewnętrznego końca wlotu. Zweryfikowano punkt startu na zewnętrznym końcu i styczną skierowaną od ronda, zapis/odczyt oraz kompilację sieci. W Game View obejrzano pięć wlotów i dojazd wydłużony do 80 m — pasy pozostają równoległe na prostej części.

### Poprawki po odbiorze E8.1

- Bufor geometrii przechowuje do około 32 ostatnich niezmiennych węzłów. Weryfikuje referencje wszystkich należących do nich dróg, więc nie pomija zmiany geometrii. Dane współdzielone nie zawierają GameObjects; bufor nie zatrzymuje nieograniczonej historii map. Powtórne sprawdzanie niezmienionego ronda przy budowaniu drogi korzysta z gotowej geometrii.
- Obwiednie pojazdu używają uprzednio obliczonych trójkątów i ich zakresów, zamiast tworzyć tablice oraz liczyć zakresy w każdej próbce. Ramki wlotów do rysowania obrysu wyliczane są raz na przebudowę.
- W lokalnym porównaniu podgląd tej samej drogi przy rondzie skrócił się z ok. 471 do 29 ms, odczyt geometrii istniejącego ronda z 226 do 2,4 ms, a pojedyncza edycja z 286 do 139 ms. To pomiar danych w Editorze, bez gwarancji czasu całej klatki lub dużej mapy. Pierwsza budowa nadal wymaga pełnych obliczeń.
- Kąt miejsca włączenia do obwiedni wynika z fizycznej pozycji wlotu. Bieżąca korekta obrotu wlotu utrzymuje radialny dojazd i obraca jego parę pasów razem wokół środka. Nadal odrzucane są niepoprawne promienie, kolizje i pętle.
- Historyczna poprawka używała przycisku powiększania ronda; aktualne **Dodaj i rozmieść wloty** najpierw próbuje zachować średnicę i poprawić rozmieszczenie kątowe. Nie wydłuża już bez końca samych dojazdów. Zwykłe **Dodaj wlot** zachowuje wcześniejsze parametry i może zostać odrzucone, gdy brak miejsca. Łączniki przecinające się poza obwiednią lub tworzące pętle są blokowane.
- Przy zmianie liczby wlotów przejazd jest identyfikowany przez wlot i rolę wjazd/wyjazd. Dzięki temu zmiana poprzedzającego odcinka pierścienia nie usuwa ID ani zakazu istniejącego wyjazdu.
- Promień centralnej wyspy można zmniejszyć do **0,5 m, czyli średnicy 1 m**. Pole w panelu podaje promień. Przy zmniejszaniu wyspy pierścień przejezdny może się automatycznie poszerzyć, aby promień osi jazdy pozostał co najmniej 6,5 m. To nie jest zgoda na nierealistyczny skręt auta wokół osi o promieniu 0,5 m. Jawne zwężenie pierścienia do niepoprawnej wartości jest odrzucane. Kontury małych wysp dopuszczają odstęp punktów 0,01 m.
- Panel **Mapa · zapisz / otwórz** nad narzędziami udostępnia istniejący zapis dokumentu mapy. Podaj nazwę, kliknij Zapisz; do odczytu wybierz plik z listy i Otwórz. Folder można zmienić w rozwinięciu Folder zapisu; domyślnie jest to katalog Maps danych aplikacji. Zastąpienie innego istniejącego pliku lub niezapisanej mapy wymaga potwierdzenia. To pliki układu dróg i reguł, niezależne od sceny i plików projektu Unity. Wcześniejszy etap sprawdzał zapis przez API aplikacji, nie przez nieistniejący wtedy przycisk.

Po poprawkach: 272/272 testów Edit Mode, w tym regresje pamięci podręcznej, zmiany kierunku uchwytem, średnicy wyspy 1 m oraz dodania piątego wlotu z zachowaniem ID i zablokowanego wyjazdu. Format mapy pozostaje v9, kompilator v6.

Kontrola poprawek w Play Mode obejmuje rzeczywiste pola panelu i gest kierunku, dodanie piątego wlotu nowym przyciskiem oraz przyciski Zapisz/Otwórz. Plik kontrolny powstał w ignorowanym folderze roboczym, otwarcie po zmianie mapy wymagało potwierdzenia, anulowanie zachowało bieżący dokument, a ponowny odczyt odtworzył identyczny fingerprint. Obejrzano pięciowlotowe rondo w Game View.

263/263 testów Edit Mode. Trzynaście nowych przypadków ronda obejmuje rzeczywiste trasy przez obwiednię między wszystkimi wlotami, kierunek CCW, obrót i wysokość, wariant z pierścieniem przejezdnym i bez niego, osobne uprawnienia/wysokości/otwory, stabilne ID po regeneracji, blokadę wjazdu, historię i zapis, zachowanie odległego końca podłączonej drogi, zmianę promienia/kąta/liczby wlotów, ręczny łącznik, edycję wyspy, odrzucenie nieprawidłowych przekrojów, przerwanej/przepiętej obwiedni oraz odczyt rzeczywistej mapy v8 z wyspami. Po końcowej kontroli stycznych łączników powtórzono wszystkie 13 testów ronda.

Celowany Play Mode sprawdził menu i wstawienie myszą, połączenia pierścienia, wyzerowanie/przywrócenie przejezdnego pierścienia, promień, niezależny kąt wlotu, usunięcie wlotu i undo, wysokość wyspy, ręczny tor oraz blokadę przejazdu. Sprawdzono zapis/odczyt v9 z identycznym fingerprintem, usunięcie całego ronda bez pozostawienia wewnętrznych dróg i jego odtworzenie przez undo. Renderer nie rysuje obwiedni podwójnie: dane pasów pozostają dostępne, a nawierzchnię prezentuje wspólna geometria ronda. Obejrzano rzeczywisty Game View.

Aktualna kompilacja i konsola bez błędów/ostrzeżeń; Play Mode zakończono. Nie wykonano standalone buildu. Skrypty i mapy robocze są wyłącznie w `.agent-work/`.
