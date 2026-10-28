# E9.3 — automatyczne podpory, przekrój i widok poziomów

Stan: zaakceptowano po odbiorze użytkownika. E9.2 zaakceptowano w `c2aed22`. Zgłoszone częste odrzucanie presetów Linear pozostaje odłożone na prośbę użytkownika.

## Konstrukcje

Pomosty zwykłych dróg mają grubość z `Road.Physical`. Także wyniesione skrzyżowania i ronda otrzymują spód oraz boki powierzchni, z zachowaniem otworów. Podpory są odtwarzalną projekcją dokumentu, bez własnych encji, ustawień ręcznych, zmiany ID lub formatu mapy. Aktualizują się również wtedy, gdy edytowano jedynie drogę przebiegającą poniżej. Undo/redo i otwarcie mapy odtwarzają układ z tych samych danych.

Na zwykłych odcinkach generator próbuje ram co około 24 m, z dwiema kolumnami i oczepem dopasowanym do szerokości przekroju. Szuka położenia do 10 m przed/za stacją nominalną, pilnując co najmniej 10 m odstępu między ramami. Krótkie odcinki dostają próbę w środku. Węzły używają własnej płyty zamiast podpór maleńkich gniazd wlotowych; próby są rozłożone w obrębie powierzchni z minimalnym odstępem 12 m.

Kolumny i oczepy są sprawdzane względem rzeczywistych trójkątów wszystkich lokalnych dróg i płyt, ich grubości oraz wymaganej przestrzeni nad jezdnią. Dotyczy to pełnego przekroju, także niekomunikacyjnych powierzchni, oraz dolnego przebiegu tej samej drogi. Kolumny mają dodatkowy poziomy bufor 0,25 m. Oczep może przebiegać nad dolną drogą, jeśli nie narusza jej wymaganej przestrzeni. Jego górna powierzchnia nie przekracza lokalnego spodu pomostu; na nachylonej drodze jest płaska i styka się z najniższym punktem tego fragmentu.

Gdy nie ma miejsca, podpory nie wstawia się. Licznik pominiętych miejsc jest widoczny w **Widok i mapa → Poziomy i konstrukcje**. Nie blokuje to samej drogi. To wizualny model rozmieszczenia poza drogami, a nie obliczenia nośności, długości dopuszczalnych przęseł ani projekt inżynierski. Nie ma ręcznego ustawiania liczby, położenia i rozmiaru podpór, zgodnie z zakresem wskazanym przez użytkownika.

`IGroundSurface` określa poziom stóp. Obecny teren jest płaski. Nie sprawdzamy brył gruntu, tuneli, mas ziemnych, obiektów zewnętrznych ani kolizji między różnymi podporami. Walidacja jest konserwatywna: może pominąć niektóre wykonalne miejsca, ale nie akceptuje podpory przecinającej obwiednię dolnej drogi. Tolerancja pionowa wynosi 1 mm; ślad konstrukcji przecinany jest z trójkątami w lokalnym układzie double.

## Widok poziomów

W **Widok i mapa → Poziomy i konstrukcje** włącz **Odsłoń wybrany poziom** i wpisz **Widok Y** albo użyj **Poziom zaznaczenia**. Górne powierzchnie powyżej Y+1,5 m oraz ich cienie znikają, a niższe niż Y−1,5 m są przygaszone. Kliknięcia i obrys dotyczą pasa wysokości ±1,5 m. Wyłączenie przywraca zwykły wybór najbliższej powierzchni na wszystkich wysokościach.

Widok nie zmienia wysokości nowych punktów, siatki odniesienia, dokumentu ani położenia kamery. Jest ustawieniem bieżącej sesji; nowa mapa go wyłącza. Rebase przelicza lokalną płaszczyznę renderowania bez zmiany wysokości dokumentu. Przy złożonych rampach edytowalna jest część znajdująca się w paśmie; do edycji całego przebiegu wyłącz ten widok.

## Profil

Wykres **Profil wysokości** pozostaje tylko podglądem. Dodano szare znaczniki podpór, przekroje innych powierzchni przeciętych osią zaznaczonej drogi oraz pomarańczową linię ich wymaganej przestrzeni. Obliczenia uwzględniają dokładne miejsca przecięć odcinków próbkowanej osi z trójkątami. To przekrój po osi, a nie dowód prześwitu na całej szerokości — tę kontrolę nadal wykonuje `RoadClearance` z E9.1.

## Koszt i granice

Istniejący świat renderowania przekazuje gotową geometrię. Model podpór używa indeksu przestrzennego i nie korzysta z Unity API. Na całkowicie płaskiej mapie pomija budowę indeksu konstrukcji. Przeliczenie zachodzi po zmianie geometrii, nie w każdej klatce lub po samym zaznaczeniu; niezmienione siatki konstrukcji są zachowywane. Profile przekrojów liczone są przy zmianie źródła. Liczba ram na jednym ekstremalnie długim odcinku jest ograniczona do około 8192 poprzez większy odstęp; próbki węzłów są ograniczone gęstością siatki do około 65×65. Dalsza optymalizacja dużych map i praca w tle należą do pomiarów E14.

Balustrady, przepusty, przyczółki, obliczenia konstrukcyjne i pełne wielokierunkowe przekroje terenu nie są ukończonymi funkcjami tego kroku. Zapis pozostaje v13, kompilator v10; podpory i filtr widoku nie zmieniają grafu ruchu.

## Weryfikacja

376/376 przypadków EditMode, w tym 11 nowych przypadków konstrukcji: deterministyczność bez zmiany mapy, omijanie rzeczywistych dolnych powierzchni i wymaganej przestrzeni oczepem, pomijanie przy braku miejsca, przeliczenie po zmianie dolnej drogi, adapter gruntu, przekrój, duże współrzędne, wyniesiony węzeł, pochyła droga i wybieranie dolnego poziomu.

W Play Mode sprawdzono zmianę samej dolnej drogi oraz undo/redo bez zmiany obiektu wiaduktu, siatkę spodu węzła, zapis i ponowne otwarcie mapy, kontrolki widoku poziomu, wybór i obrys dolnej drogi oraz rebase płaszczyzny renderowania. Obejrzano odsłonięty dolny poziom, podpory w widoku V i profil z prześwitem. Pomiar samego planera na małej mapie dwóch dróg i jednego T: około 12 ms, osiem ram. Nie jest to benchmark dużej mapy. Pierwsze polecenie skryptu kontrolnego przekroczyło 30 s, ale zapisało końcową mapę po wykonaniu asercji; stan odczytano bez powtarzania mutacji. Bieżąca konsola pozostała bez błędów i ostrzeżeń. Nie wykonywano buildu.

Po końcowej korekcie panelu sprawdzono w Play Mode synchronizację kontrolek z wysokością widoku oraz wyłączenie/wyzerowanie trybu po utworzeniu nowej mapy. Zmiana ta nie zmieniła planera ani danych geometrii; nie powtarzano całej regresji.
