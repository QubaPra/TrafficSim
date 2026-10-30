# E10.4 — ręczna sygnalizacja

Stan: zaimplementowano; 18 testów modułu i 444/444 pełnej regresji. Kontrola Play Mode zaliczona: dodawanie, grupowanie, ręczne kolory, historia, zapis/odczyt, wybór głowic, usuwanie samych sygnałów, widok poziomów i floating origin. Oddzielnie sprawdzono konstrukcję panelu przed startem narzędzia. Skrót Delete pozostaje do ręcznej kontroli użytkownika — próba automatyczna była blokowana przez brak aktywnego fokusu aplikacji. Po kontroli wizualnej głowice piesze przeniesiono na przeciwne narożniki, aby nie zasłaniały D-6. Etap zaakceptowano przez użytkownika. Przejścia E10.3 zaakceptowano i zapisano w `4c47908`; drobne problemy wizualne azyli są odłożone.

## Obsługa

W trybie Wybierz rozwiń **Sygnalizacja**. Zaznacz skrzyżowanie/rondo, wybierz wlot i użyj **+ Światła**. Na zwykłej drodze z przejściem ta sama lista pokazuje etapy przejścia. Azyl ma dwa niezależne etapy; każdy logiczny sygnalizator pieszy pokazuje dwie głowice po obu stronach swojego etapu. Ponowne dodanie na ten sam wlot/etap wybiera istniejący sygnalizator.

Lista zaznaczeń obejmuje światła całej mapy, co pozwala łączyć różne wloty lub sąsiednie węzły. Zaznacz pola przy światłach, wpisz opcjonalną nazwę i użyj **+ Grupa z zaznaczonych**. Nowa grupa zachowuje indywidualne kolory świateł. Istniejącą grupę wybierz w polu **Grupa**, a następnie użyj **Przypisz zaznaczone**. „Bez grupy / zaznaczone” odłącza światła od grup, zachowując bieżący kolor. Grupy piesze i samochodowe są rozdzielone.

W nowym UI E12 pole **Stan** zmienia tylko wybrane światło. Grupa oznacza przynależność do skrzyżowania i nie synchronizuje stanów. W starszym panelu jawne polecenie ustawienia koloru całej grupy pozostaje operacją zbiorczą; zmiana wybranych świateł nie rozlewa się na pozostałych członków. Pojazdy: wyłączone, czerwone, czerwone z żółtym, żółte, zielone. Piesi: wyłączone, czerwone, zielone. Stan pozostaje stały aż do ręcznej zmiany. Kliknięcie głowicy otwiera panel i wybiera jej pozycję na liście.

**Usuń grupę** pozostawia światła z aktualnym kolorem. **Usuń światła** usuwa zaznaczone sygnalizatory. Delete po kliknięciu głowicy usuwa jej sygnalizator (lub zaznaczone światła zawierające ten sygnalizator), nigdy skrzyżowanie ani przejście. Operacje grupowania, kolorów i usuwania zapisują się w historii Ctrl+Z/Y i w pliku mapy.

## Dane i geometria

`SignalHead` jest osobną niezmienną encją: stabilne ID, rodzaj, ID wlotu albo przejścia, numer etapu, opcjonalna grupa i lokalny kolor. `SignalGroup` przechowuje nazwę i rodzaj. Pole koloru grupy zachowano jako dane historyczne, ale od E12 nie nadpisuje kolorów członków. Bezpośrednie odniesienia do wlotu/przejścia zachowują tożsamość przy przebudowie; po podziale drogi sygnał pieszy nadal odnosi się do tego samego przejścia. Usunięcie wlotu lub przejścia usuwa zależne sygnalizatory w tej samej transakcji. Puste grupy mogą pozostać do ponownego użycia. Usunięcie drugiego etapu azylu wymaga wcześniejszego usunięcia jego świateł.

Głowica samochodowa to ogólny sygnał dla wszystkich czynnych ruchów jej wlotu. Kotwica linii i głowicy wynika z rzeczywistych pasów dojazdu, w tym połączeń zewnętrznych. Korzysta z istniejącej linii STOP/ustąp, a przy jej braku próbuje umieścić linię 1 m przed wejściem do węzła; na wolnym krótkim gnieździe zostaje jego początek. W warstwie widoku sygnalizowanego wlotu linia P-14 zastępuje trójkąty ustąpienia. Znaki pierwszeństwa nadal pozostają danymi potrzebnymi do pracy po wyłączeniu świateł. Głowice są billboardami czytelnymi z góry; nie są pełnymi modelami słupów.

Snapshot `Signals` eksportuje rzeczywiste ID obsługiwanych ruchów, pasy i stacje zatrzymania, a dla pieszych etap, jego trasę i przecinane pasy. `SignalGroups` zachowuje grupy. Dane nie zależą od GameObjectów. Światła respektują widok poziomów i floating origin, a ich zasoby są sprzątane bez odwoływania się do zniszczonych obiektów.

Historycznie format mapy **v17** dodaje światła i grupy; migracja v16 dodaje puste kolekcje bez przebudowy geometrii. Kompilator **v14** uwzględnia rodzaje, przypisania i ręczne stany w fingerprintcie. Nazwa grupy jest opisem i nie zmienia fingerprintu.

## Granice i kolejny krok

Obecne sygnały samochodowe obejmują cały wlot węzła. Indywidualne pasy, strzałki kierunkowe S-3 oraz samochodowe kotwice przy samodzielnym przejściu poza węzłem pozostają rozszerzeniami tego modelu. E12 dodaje niezależny moduł prawej strzałki S-2: obecność i stan on/off, bez zmiany koloru głównego światła. Piesze sygnały nie mogą mieć S-2.

Nie ma programu, zegara, automatycznego przełączania, detektorów ani edycji faz. Ręczne jednoczesne zielone dla znanych kolidujących ruchów pojazdów daje ostrzeżenie, lecz podgląd nadal jest dostępny. To nie jest pełna walidacja programu ani konfliktów pieszych. Diagnostyka `ManualSignalsOnly` jest ostrzeżeniem szkicu i błędem gotowości symulacji; snapshot pozostaje dostępny. Ręczne kolory nie certyfikują gotowego sterownika.

Zgodnie z decyzją użytkownika programy, okresy międzyzielone, pełne konflikty i automatyka powstaną **po ukończeniu kodu budowania dróg, przed uruchomieniem ruchu pojazdów**. Nie dodano pustego modułu sterownika. Bieżący odbiór dotyczy umieszczania, grupowania, ręcznych kolorów i trwałości danych. Następny etap edytora: E11, źródła i ujścia. Kotwice pomiarów odłożono do symulacji zgodnie z decyzją użytkownika.


E12: format **v19** migruje dawny wspólny kolor każdej grupy v18 do indywidualnych pól jej świateł. Dotychczas widoczny stan pozostaje taki sam po wczytaniu. Nowe pliki v19 zachowują niezależne kolory członków. Kompilator **v16** ignoruje historyczny kolor grupy w fingerprintcie; uwzględnia przypisania i kolory głowic. Zmiana formatu nie przebudowuje dróg.

Format v20 dodaje tablice obszarowe RoadSign oraz pola RightArrowPresent/RightArrowOn (domyślnie false przy migracji v19). Compiler v17 uwzględnia stan strzałki w fingerprintcie i eksporcie SignalHead. Grupy wciąż nie synchronizują kolorów ani strzałek.
