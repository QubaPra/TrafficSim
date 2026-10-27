# E4 — prowadzenie, przyciąganie i podgląd budowy

Aktualizacja E6: domyślnie łączymy zaczepy pasów bez Ctrl. Historyczne cele końca/węzła osi i osi nie służą już do dołączania dróg. Świadome dołączenie do wnętrza drogi powstanie z generatorem skrzyżowań w E7. Parametry stosują się automatycznie, a Shift+klik/obrys dodaje zaznaczenie. Aktualna obsługa i sieć: [NETWORK_TOPOLOGY.md](NETWORK_TOPOLOGY.md); poniżej pozostaje opis pierwotnego odbioru E4.

E4 rozbudowuje narzędzie E3. Mapa startuje pusta, wszystkie operacje wykonuje się w Game / Play Mode. B i N nadal przełączają prostą i ciąg krzywych, a ponowne naciśnięcie wraca do wyboru. Zatwierdzone punkty pozostają w historii; Escape odrzuca wyłącznie bieżącą, niezatwierdzoną propozycję. E4 zaakceptowano i zapisano w commicie `6eac336`. Nowe przekroje i pasy E5 opisano w [LANES_AND_PROFILES.md](LANES_AND_PROFILES.md).

## Sterowanie i ręczny odbiór

| Wejście | Działanie podczas budowania |
|---|---|
| C / „Kontynuuj zaznaczoną drogę” | Rozpocznij od końca bliższego miejscu zaznaczenia; przejmij wysokość i poziomy kierunek stycznej |
| Tab | Przełącz pobliski cel przyciągania |
| Alt | Chwilowo wyłącz przyciąganie do dróg i siatki; jawne blokady liczbowe pozostają aktywne |
| Ctrl | Udostępnij do świadomego wyboru porty na końcach pasów |
| Shift | Pomoc w ustawieniu kąta co 15°; w trybie wyboru nadal służy do wspólnego przesuwania kotwic |
| K | Zamroź / zwolnij bieżący kąt |
| L | Zamroź / zwolnij poziomą odległość od ostatniego punktu |
| Escape / zmiana narzędzia | Anuluj podgląd i ewentualne oczekujące zatwierdzenie |

W „Parametry drogi” można wpisać kąt i długość, zatwierdzając Enterem lub opuszczeniem pola. Wpisanie wartości włącza odpowiednią blokadę. Długość jest cięciwą w poziomie, nie długością łuku Béziera. W „Widok i mapa” przyciąganie do dróg i stycznych ma osobne przełączniki. G steruje liniami siatki, H przyciąganiem do siatki; te ustawienia są niezależne.

Do sprawdzenia przez użytkownika:

1. Utwórz drogę. Zaznacz ją blisko końca i użyj C, następnie dodaj fragment krzywej. Początek powinien pokrywać się z istniejącym końcem, a pierwsza styczna zachować jego poziomy kierunek.
2. W trakcie budowy zbliż kursor do końca, węzła i osi drogi. Cel ma znacznik oraz podświetlenie. Sprawdź Tab przy kilku pobliskich celach i Alt do swobodnego wskazania. Przesunięcie kursora poza sąsiedztwo zwalnia ręczny wybór celu.
3. Przytrzymaj Ctrl nad końcem pasa. Cel „port pasa” powinien wyrównać środki odpowiednich pasów. Przy różnych szerokościach przeczytaj ostrzeżenie o brakującym przejściu przekroju; nie jest to jeszcze generator zwężeń.
4. Sprawdź Shift, K/L i wartości liczbowe. Następnie anuluj Escape. Potwierdź, że nie dodano niezatwierdzonego fragmentu. Oceń też szybkość i czytelność podglądu przy szybkim klikaniu.

5. Dla połączonego łańcucha A–B–C zaznacz B, w „Parametry drogi” wpisz poziom Y=8 i kliknij **Ustaw poziom odcinka**. Cały B ma być na 8 m, A ma przechodzić ze swojej dotychczasowej wysokości do 8 m, a C z 8 m do swojej dotychczasowej wysokości. Użyj V do kontroli, a Ctrl+Z do cofnięcia całej operacji. Osobne **Zastosuj szerokość** nie zmienia profilu wysokości. Siatka pozostaje na gruncie Y=0, a kamera nie podąża automatycznie za zmianą poziomu. Pod uniesionymi odcinkami widać podpory, grubość pomostu i cień; miarka przy zaznaczeniu porównuje wysokość drogi z gruntem.

Bardziej złożone węzły i skrzyżowania nie są scenariuszem odbioru E4. **Następny etap E5** dotyczy przekrojów, liczby/kierunków/szerokości pasów oraz przejść zwężających i poszerzających drogę.

## Cele i ograniczenia

Wyszukiwanie używa promienia 12 pikseli i większego promienia zwalniania 17,4 px. Odległości są mierzone po projekcji kamery, więc zoom nie zmienia ekranowej wielkości obszaru chwytania. Histereza utrzymuje poprzedni cel w jego sąsiedztwie. Kolejność: świadomie włączony port pasa, koniec/węzeł lub punkt prowadzonego ciągu, oś, siatka. Tab umożliwia ręczny wybór innego celu; opuszczenie sąsiedztwa kończy ten wybór.

Wskazany port ma osobną pozycję i referencję pasa. Punkt osi nowej drogi jest wyliczany z kierunku i offsetu właściwego pasa, zamiast umieszczać oś drogi na środku starego pasa. Przy identycznych przekrojach osie pokrywają się, a przy innych szerokościach mogą być przesunięte. Przyciągnięcie do osi wstawia geometryczną kotwicę bez zmiany jej dotychczasowego przebiegu.

Styczna jest dopasowywana w poziomie. Wysokość punktu jest zachowana; płynne przejścia nachylenia i prześwity mostów są zakresem E9. Blokady kąta i długości mają pierwszeństwo przed niezgodnym celem. Własny profil nowej drogi nadal ma dwa pasy; warianty i pełna edycja przekrojów są w E5.

Edycja poziomu istniejącego odcinka stosuje **wariant A**: cały wybrany odcinek przyjmuje podaną wysokość, a wspólne kotwice sąsiadów podążają za nim. Ich pozostałe kotwice i klucze profilu zachowują wysokości, aby nie odrywać dalszych przyłączy i bocznych dróg. Rozpoznawane są współpołożone kotwice osi i porty końcowe pasów, na podstawie pierwotnej migawki i tolerancji 1 cm w 3D. Droga na innym poziomie nie jest dopasowywana tylko dlatego, że ma te same X/Z. Formalna tożsamość połączeń pozostaje zakresem E6. Wariant B, czyli podniesiony środek przy końcach pozostających na ziemi, wymaga osobnego profilu wiaduktu i nie jest domyślnym działaniem tego przycisku.

Nowa droga nadal używa pola Y jako wysokości następnego punktu. W trybie wyboru pole oznacza docelowy poziom całego zaznaczonego odcinka. Rozdzielono przyciski wysokości i szerokości, żeby sama zmiana szerokości nie prostowała istniejącego najazdu. Zmiana poziomu zaznaczenia i dopasowanie wszystkich sąsiadów przechodzą wspólną walidację i zapisują się jako jeden wpis historii. Aktywny poziom wskazywania przechodzi na nową wysokość zaznaczenia.

### Czytelność wysokości

Poziom wskazywania jest odrębny od punktu, wokół którego pracuje kamera. Zmiana Y nie przesuwa kamery ani siatki gruntu. F nadal celowo centruje widok na zaznaczeniu, a Home/R przywraca odniesienie do środka mapy. Dzięki temu ustawienie drogi na 8 m pokazuje jej ruch w górę zamiast pozornego opadania całego świata.

Shader dróg obsługuje teraz światło główne oraz rzucanie i odbieranie cieni. Światło sceny i zasięg cieni są dobrane do pomocniczego widoku z góry/skosu; stare 150 m nie obejmowało podłoża oglądanego kamerą oddaloną o około 300 m. Przy bardzo dużym oddaleniu cienie mogą zanikać poza zakresem 800 m, bez wpływu na dane dróg.

`RoadStructureView` tworzy poglądowe krawędzie i spód pomostu oraz proste podpory do płaskiego gruntu Y=0. Są to wyłącznie odtwarzalne obiekty widoku, bez colliderów, reguł sieci ani dodatkowych danych w mapie. Rozstaw podpór jest prosty i nie analizuje kolizji z innymi drogami; właściwe projektowanie mostów, prześwity i podpory omijające jezdnie należą do E9. Nie jest to realizacja tego etapu na zapas. Dla zaznaczonej drogi miarka i etykieta pokazują rzeczywiste, podpisane Y względem gruntu; ujemne wartości mają czerwone oznaczenie.

To geometria dokumentu, a nie skompilowana sieć ruchu. E4 nie tworzy automatycznie węzła skrzyżowania, reguł pierwszeństwa ani `LaneConnection`. Także wizualne przecięcie dróg nie oznacza gotowego skrzyżowania. Formalne porty/topologia są w E6, skrzyżowania w E7. Shift z E3 nadal działa na współpołożonych kotwicach osi, nie na przyszłej tożsamości węzła topologii.

## Stany podglądu i zatwierdzenie

- **Bursztynowy**: większa propozycja czeka na sprawdzenie. Nie jest to pozwolenie na zapis. Typowe krótkie propozycje są sprawdzane w tej samej klatce, także w ruchu; nie ma celowego oczekiwania na zatrzymanie kursora.
- **Zielony**: geometria i granice mapy zostały sprawdzone dla aktualnej migawki i tej wersji propozycji.
- **Czerwony**: propozycja została odrzucona; zwięzły powód jest przy kursorze, a pełniejszy opis w parametrach budowy.
- Dopuszczalna propozycja z ostrzeżeniem pozostaje zielona, ze znacznikiem „uwaga” i objaśnieniem. Dotyczy to m.in. różnych szerokości i geometrycznego przyłączenia przed implementacją topologii.

Kliknięcie podczas sprawdzania zapamiętuje dokładnie wybrany punkt i przyspiesza rozpoczęcie walidacji. Zatwierdzenie następuje dopiero po poprawnym wyniku dla tej samej generacji i dokumentu. Ruch myszy nie podmienia wtedy zapamiętanego kliknięcia. Escape, zmiana narzędzia, dokumentu lub parametrów unieważnia oczekującą operację. Częściowo zmodyfikowany dokument nie jest publikowany.

## Implementacja

- `PlacementSnapping` definiuje tożsamość i hierarchię celów, selektor z histerezą oraz liczbowe ograniczenia położenia. `LanePortPlacement` wyrównuje wybrany port i oblicza kierunek kontynuacji.
- `RoadSnapResolver` jest adapterem kamery i indeksu przestrzennego. Oblicza odległości ekranowe, uwzględnia poziom wysokości i korzysta z istniejących tabel osi widoku. Przy wyłączonym filtrze wysokości szersze zapytanie obejmuje też podniesione obiekty widoczne w kamerze.
- `RoadPlacement` utrzymuje ustawienia interakcji, bieżący cel i marker. Nie zmienia dokumentu. Nie używa obiektów sceny jako źródła danych dróg.
- `RoadBuildProposal` generuje i sprawdza propozycję na niezmiennej migawce. Buduje geometrię i sprawdza granice wszystkich zmienianych dróg przed przekazaniem transakcji do historii.
- `RoadPreviewValidator` sprawdza krótkie propozycje bezpośrednio, bez 60 ms debounce. `CanValidateImmediately` ocenia zakres zmienianej geometrii: do 600 m oszacowanej pracy, 32 odcinków, 8 pasów i 64 kluczy wysokości na drodze oraz 12 punktów prowadzenia. To konserwatywny wybór ścieżki, nie pomiar czasu procesora. Większe przypadki startują w tle bez czekania na bezruch kursora; najwyżej jedna praca trwa naraz, a oczekuje jedynie najnowsze żądanie. `CancellationToken` przechodzi przez próbkowanie, generowanie nawierzchni i badanie samoprzecięć. Wynik nadal jest przypisany do konkretnej migawki i generacji; nie używa się starego zielonego wyniku jako zgody dla nowego punktu.
- `RoadElevationEditing` poziomuje zaznaczenie i tworzy profile najazdów sąsiadów na podstawie pierwotnych połączeń geometrycznych. Zachowuje ID dróg i pasów; uwzględnia także osie przesunięte względem siebie przy wyrównaniu portów o różnych szerokościach. Rendering stosuje wspólne przesunięcie pionowe siatek, dzięki czemu różne nachylenia sąsiednich dróg nie rozsuwają ich rzędów końcowych.
- Operacje na Mesh, Material, kamerze i UI pozostają na głównym wątku. W tle używa się wyłącznie własnych typów C#, bez UnityEngine/UnityEditor. Nie dodano pakietów ani pustych modułów Jobs/ECS.

Indeks i tabele osi mają ograniczać liczbę kandydatów. Bardzo duże mapy, dokładniejsze przyspieszanie wskazywania i pomiary czasu reakcji nadal należą do E14. Ten etap nie deklaruje wydajności ogromnej sieci bez benchmarków.

## Weryfikacja

Zaliczono **60 testów EditMode**. Po pierwszym odbiorze dołożono regresje podglądu bez bezruchu kursora, A–B–C z jednym undo/redo, zachowania bocznych przyłączy i innego poziomu, połączeń przez przesunięte porty oraz prawidłowej wysokości bezwzględnej dla starych osi XYZ.

W Play Mode celowana kontrola potwierdziła: stan oczekujący bez prawa zatwierdzenia, kontynuację bez szczeliny i z właściwą styczną, unieważnienie oczekującego kliknięcia po anulowaniu i zmianie parametrów oraz przyciągnięcie do końca drogi. Dane tej kontroli nie są mapą startową i nie zostały zapisane w Assets. Konsola po zakończeniu cyklu jest bez błędów i ostrzeżeń. Raporty i jednorazowy skrypt są w `.agent-work/`.

Po poprawkach sprawdzono też rzeczywisty kontroler i rendering: A 0→8 m, B 8→8 m, C 8→0 m, zerowy odstęp renderowanych rzędów na obu połączeniach, zachowanie najazdu po zmianie samej szerokości i wspólne cofnięcie. Osiem różnych położeń krótkiej propozycji uzyskało zweryfikowany wynik w tej samej klatce bez czekania; podglądy nie zmieniły dokumentu. Jest to kontrola typowego przypadku, nie obietnica zerowego opóźnienia dowolnej dużej mapy.

Przy poprawce wizualizacji uruchomiono dwa celowane testy widoku: bezpieczne sprzątanie oraz podpory od gruntu bez zmiany dokumentu. W Play Mode sprawdzono niezmienność pozycji kamery i ekranowego położenia gruntu po zmianie Y, siatkę na Y=0,025 (drobne odsunięcie od gruntu przeciw migotaniu), trzy poglądowe struktury A–B–C i brak błędów shaderów. Obejrzano rzeczywisty podgląd kamery oraz Game z etykietą wysokości. Nie powtarzano pozostałych testów danych, bo dane ani geometria autorska nie były zmieniane w tej poprawce.

Nie wykonywano buildu Windows. E4 pozostaje bez commita do akceptacji użytkownika.
