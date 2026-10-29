# Uzgodniony zakres UI i późniejszej integracji

To decyzje dla docelowego interfejsu, nie opis zmian wykonanych w Unity. Nadal pracujemy wyłącznie w HTML. Główny plan implementacji i model gry pozostają bez zmian do wyraźnego powrotu do Unity.

## Aktualnie widoczne w makiecie

- Jedyny krój: Outfit, lokalne pliki i licencja. Usunięte pozostałe rodziny i selektor.
- Sygnalizator pojazdów ma niezależne pola: obecność strzałki prawego skrętu oraz jej ręczny stan Włączona/Wyłączona. Brak strzałki usuwa moduł z podglądu. Wyłączona strzałka pozostawia zgaszony moduł.
- Kliknięcie zaczepu/wlotu na podglądzie wybiera jego liczbę pasów. To całkowita liczba zaczepów, bez ręcznej konfiguracji kierunków. Każdy wlot może mieć inną liczbę. Nowe wloty dostają wartości szablonu.
- Rondo ma tę samą edycję wlotów; kliknięcie środka/obwiedni wybiera liczbę pasów ruchu wokół wyspy. Nie eksponujemy osobnego przejezdnego fartucha. Objazdy zostały usunięte z szablonów i podglądu; użytkownik zbuduje je własnymi odcinkami.
- Górny środkowy pasek ponownie ma przycisk widoczności połączeń/ścieżek. Ukrywa też sekcję trasy w podglądzie; zapamiętane blokady pozostają bez zmian.
- Przykładowe kierunki i tory podglądu są poglądowe; docelowo kierunki wynikną z podłączonych odcinków. Schemat nie zastępuje walidacji geometrycznej ani kompilatora sieci.

## Ustalenia do wdrożenia dopiero w grze

1. Skrzyżowanie to plac z zaczepami pasów. Kierunki po podpięciu dróg mają wynikać z faktycznych połączeń. Kąt i położenie wlotu edytuje się przez przeciąganie uchwytów na mapie; nie dodajemy pól liczbowych do panelu.
2. Tory przejazdów mają dopasowywać się automatycznie; brak ręcznego modelowania ich punktów w UI. Indywidualne narożniki można edytować uchwytami na mapie. W panelu może pozostać ogólny promień łuków.
3. Osobny edytor wysp skrzyżowania jest odłożony. Nie usuwać istniejących wysp/danych dawnych map przy integracji nowego UI.
4. Kształt ronda edytuje się na mapie. Centralna wyspa nieprzejezdna, wysokość domyślnie 0,5 m. Bez parametrów przejezdnego fartucha w UI. Objazd będzie budowany wyłącznie zwykłymi odcinkami, bez specjalnej opcji w szablonie ani panelu.
5. Konwersja skrzyżowania w rondo oraz relacje pasów mają być dostępne w kontekście pracy na mapie, bez rozbudowanych paneli.
6. Podpory generują się automatycznie poza drogami poniżej. Bez ręcznej konfiguracji. Użytkownik proponuje stały minimalny prześwit 2 m. To przyszła zmiana reguły walidacji (obecnie domyślnie 4,5 m), nie tylko grafiki. Nie zmieniono jej w Unity ani w zapisanych mapach. Usunięcie przejezdnego fartucha również może zmienić poprawność ciasnych rond; przy integracji trzeba uwzględnić dotychczasowe ograniczenia promienia i istniejące mapy.
7. Filtr poziomów i diagnostyka sieci są na razie poza nowym UI. Podgląd ścieżek pozostaje na pasku ustawień. Nie przywracać panelu pomocy.
8. Znaki mają inteligentnie wyznaczać zakres reguły w przyszłej sieci (np. ograniczenie do skrzyżowania), bez rysowania stref i osobnego przesuwania grafiki. STOP ma tworzyć powiązaną linię zatrzymania. Typ reguły wciąż musi być powiązany z konkretnym kierunkiem/pasem, nie samą dekoracją.
9. Azyl przejścia ma powstawać automatycznie na podstawie drogi, ale to późniejszy etap; teraz zwykłe przejścia.
10. Światło obsługuje pojedynczy pas; umieszczanie kliknięciem z przyciąganiem do końców pasów i czytelnym pokazaniem przypisania. Swobodna pozycja grafiki nie może zgubić przypisania do pasa. Grupa oznacza skrzyżowanie, nie synchronizację.
11. Proponowane skróty: K + kliknięcie pasa inicjuje podział wskazanego fragmentu, J scala zaznaczone sąsiednie fragmenty, jeśli są zgodne. Obecnie K blokuje kąt, więc przy integracji trzeba usunąć konflikt. Nie dublować tych operacji stałymi przyciskami. W HTML nie dodajemy interakcji budowania/podziału na mapie.

Obecne mapy i ich autorskie dane wymagają zachowania przy późniejszej integracji. Ukrycie funkcji w UI nie oznacza automatycznej zgody na usuwanie ich danych z projektu.

## Weryfikacja tej iteracji

Rzeczywisty Chromium: Outfit bez selektora, strzałka nieobecna/zgaszona/zapalona, indywidualne liczby zaczepów wlotów, historia, przełącznik ścieżek, liczba pasów obwiedni i brak opcji objazdu. Bez błędów JavaScript. Skrypty i zrzuty pozostają w ignorowanym `.agent-work/`.
