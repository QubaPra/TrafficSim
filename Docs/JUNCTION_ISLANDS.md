# E7.5 — kompaktowe skrzyżowania, wyspy i tory omijające

Stan: zaakceptowany, commit `fa689eb`. Automatyka E7.4 jest zaakceptowana i zapisana w `1591744`. Ten etap obejmuje również zatwierdzoną zmianę kierunku: skrzyżowanie jest przede wszystkim placem z przekrojami pasów na krawędzi; nie narzuca długich prostych dróg dojazdowych. Korekty kształtów i stabilizację E7.6 opisano w [JUNCTION_STABILIZATION.md](JUNCTION_STABILIZATION.md).

## Kompaktowe zaczepy zamiast obowiązkowych dojazdów

Nowe T i nowe wloty mają przekrój przyłączeniowy długości **0,25 m**, zamiast dawnych 30 m dla szablonu i 10 m dla automatyki. Jest to krótka część nawierzchni przy granicy placu. W danych zachowuje istniejące identyfikatory pasów, kierunki, porty i połączenia; nie jest modelem drogi dojazdowej ani odcinkiem długości zero, który łamałby pomiary stacji. Zwykły dojazd można prowadzić dowolną krzywą od jego zewnętrznych zaczepów, w tym przez C.

Automatyka próbuje odległości od 10 m zamiast zaczynać od 18 m i nie dodaje do nich 10 m prostego dojazdu. Typowe 1+1 można przeciąć na odcinkach długości 48 m; dokładny rozmiar nadal zależy od kąta, szerokości i minimalnego promienia skrętu 6 m. Zmiana nie oznacza, że każdy ciasny układ będzie wykonalny. Rozmiar samego placu określają pozycje przekrojów i narożniki.

**Stare mapy zachowują dotychczasowe pozycje, ID, długości i krzywe.** W kategorii Wloty przy obiekcie ze starymi przedłużeniami dostępny jest przycisk **Skróć wloty do krawędzi placu**. Zachowuje wewnętrzne kotwice placu, skraca proste przedłużenia i dopasowuje podłączone drogi z zachowaniem ich odległych końców. Operacja jest atomowa i podlega Ctrl+Z/Y. Świadomie wydłużone wloty, np. przez bezpośrednie dokowanie dwóch węzłów, pozostają obsługiwane; przycisk jest opcją użytkownika, nie migracją.

## Obsługa wysp

1. Zaznacz skrzyżowanie i wybierz kategorię uchwytów **Wyspy**. Wybierz rodzaj i kształt: **prostokąt, trójkąt, koło lub elipsę**. Ustaw szerokość/długość (dla koła średnicę), następnie **Dodaj wyspę na środku**. Kontur można później dowolnie zmienić; początkowy szablon nie jest trwałym ograniczeniem kształtu. Koła/elipsy dodano w korekcie E7.6.
2. Przeciągnij środkowy uchwyt, aby przenieść całą wyspę, albo narożniki, aby zmienić jej kontur. H i Alt działają tak jak przy innych uchwytach. Pola środka i punktu podają lokalne X/Z względem skrzyżowania. Przy aktywnej siatce 5 m małe korekty wygodniej wykonywać z Alt.
3. Wybierz punkt konturu w panelu. Możesz zmienić współrzędne, dodać punkt w połowie następnej krawędzi lub usunąć punkt (pozostają co najmniej trzy). Kontur może być wklęsły. Samoprzecięcie, wyjście poza jezdnię lub nakładanie na inną wyspę odrzucają operację.
4. **Wyniesiona** ma podniesioną powierzchnię i boki. **Przejezdna** ma odmienną nawierzchnię oraz maskę dopuszczonych klas pojazdów (domyślnie uprzywilejowane); jej wysokość można zmienić. **Wyłączona oznakowaniem** pozostaje płaska i ma biały obrys oraz ukośne kreskowanie. To różne rodzaje danych i powierzchni, nie tylko różne kolory.
5. Dodanie/przesunięcie wyspy może wyłączyć przejazdy, których obwiednie w nią wchodzą; pasek stanu podaje liczbę. Nie usuwa ich ID ani autorskich krzywych. W kategorii **Tor przejazdu** zablokowane tory są czerwone. Wybierz tor i użyj **Proponuj objazd wysp i włącz**, albo popraw go ręcznymi punktami, a następnie włącz w Dozwolonych przejazdach.
6. Propozycja objazdu szuka ograniczonego zestawu dwusegmentowych krzywych po obu stronach przeszkód. Waliduje pozycje końców, styczne, minimalny promień, dostępny plac i obwiednię. Wynik jest ręcznym torem do dalszej edycji. Jeśli nie ma miejsca, pojawia się powód, bez zmiany mapy. Nie jest to dowolny planer jazdy wokół wielu przeszkód.
7. Usuń wyspę lub cofnij zmianę. Usunięcie nie włącza samoczynnie wcześniejszych zakazów; Ctrl+Z odtwarza cały wcześniejszy stan, w tym Enabled. Zapis/otwarcie zachowuje rodzaje, kontury, wysokości, dostęp i tory.

Mały trójkąt pomiędzy torami może wydzielić prawoskręt. Oddzielne wloty można tworzyć wspólnym narzędziem E7.3, np. jako jednokierunkowe przekroje. Dostępność obu stron wyspy wynika z faktycznych torów i powierzchni; nie dodano sztywnego obiektu „prawoskręt” ani automatycznego ronda. W bardzo ciasnym T wyspa może zamknąć większość przejazdów — należy wtedy przesunąć ją, zmniejszyć lub powiększyć plac.

## Dane i geometria

`JunctionIsland` jest niezmiennym konturem w lokalnych, nieobróconych osiach węzła. Przechowuje ID, rodzaj, punkty, wysokość i dostęp. Obrót/przeniesienie skrzyżowania przenosi wyspy wraz z nim. Regeneracja, dodawanie wlotów, przełączanie ruchów i edycja narożników zachowują istniejące wyspy. Niepasujące nadpisania lub kolizje blokują transakcję.

Walidacja dopuszcza 3–128 punktów, minimum 0,1 m², co najmniej 0,1 m między kolejnymi punktami, do 32 wysp na węzeł i wysokość fizycznej wyspy 0,02–0,5 m. Sprawdza skończoność, samoprzecięcia, pełne zawieranie w jezdni i brak nakładania. `PolygonBackend` odejmuje kontury od jezdni i trianguluje otwory; osobne regiony opisują powierzchnie wysp. Pobocze nadal wynika z różnicy pierwotnej zewnętrznej granicy i jezdni, więc wyspa nie staje się poboczem.

`JunctionIslandRules` sprawdza orientowane prostokąty pojazdu **4,5 × 1,8 m** przy próbkach toru oraz obszar między próbkami. Dzięki temu sama oś toru omijająca przeszkodę nie wystarcza, jeśli wchodzi w nią bok pojazdu. Wyniesiona i oznakowana wyspa blokują przejazd; przejezdna ogranicza jego maskę do wspólnej części uprawnień pasów i wyspy. Włączony tor z pustą maską jest błędem. Kontrola dotyczy obecnego referencyjnego gabarytu; pełne obwiednie skrętu ciężarówek, naczep i wielu profili pojazdów pozostają do rozszerzenia przed wiarygodną symulacją tych klas.

Graf kompiluje tylko włączone przejazdy, z maską dostępu po uwzględnieniu wysp. `CompiledJunctionIsland` udostępnia konsumentowi bez sceny Unity ID, rodzaj, światowy kontur podstawy, wysokość i dostęp. Snapshot zawiera te wyspy i uwzględnia je w fingerprintcie, także jeśli zmiana konturu/wysokości nie zmieniła listy krawędzi grafu. Biblioteki wielokątów pozostają za adapterem; nie zmieniano źródeł vendora ani embedded SRP.

## Zapis i dalsze etapy

Format **v8** dodaje tablicę `islands`. Migracja v7→v8 dopisuje pustą listę, zachowując wszystkie dotychczasowe dane i długości. `map-v7.json` jest rzeczywistym wcześniejszym zapisem automatycznego T. Starsze migracje nadal działają. Wersja kompilatora wynosi **5**, ponieważ snapshot ma semantykę wysp i filtrowanie dostępu przejazdów.

Następny krok to **E7.6 — szablony i stabilizacja wspólnego edytora**: wygodniejsze inicjalizacje, regeneracja trudniejszych układów, diagnostyka i profilowanie lokalnych zmian. Ronda pozostają w E8; przejścia i sygnalizacja w E10. Nie wykonywać standalone buildu bez osobnej prośby użytkownika.

## Weryfikacja

238/238 testów Edit Mode. Dziewięć nowych przypadków wysp/kompaktowych wlotów sprawdza powierzchnie z otworami, oba typy blokujących wysp, maskę wyspy przejezdnej w grafie, kolizję obwiedni mimo wolnej osi, zachowanie autorskiej krzywej i ID, historię, obrót, zapis v8, odczyt rzeczywistego v7 bez zmiany długości, atomowe skracanie starego obiektu, zakaz samoprzecięcia/nakładania/wyjścia poza plac, objazd i ponowne włączenie toru, snapshot wysp oraz fingerprint po zmianie ich wysokości. Regresje E7.1–E7.4 nadal przechodzą; dawne testy z wpisanymi na sztywno końcami 30-metrowych wlotów dostosowano do rzeczywistych przekrojów.

Celowany Play Mode sprawdził panel Wyspy, dodanie i przesunięcie punktu oraz całej wyspy myszą, dodanie/usunięcie punktu, trzy rodzaje, odrzucenie edycji poza placem, przycisk objazdu, undo/redo i zapis/odczyt v8 z identycznym fingerprintem. Obejrzano Game View, w tym kreskowanie i czytelność pól. Kompilacja i bieżąca konsola bez błędów/ostrzeżeń; Play Mode zakończono. Nie wykonywano buildu Windows. Skrypty kontroli i mapa są wyłącznie w `.agent-work/`.
