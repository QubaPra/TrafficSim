# E10.3 — typowe przejścia i azyle

Stan: zaimplementowano; 18 testów modułu i 426/426 pełnej regresji. Niezależny audyt: jeden przebieg, 426 różnych testów, brak powtórnych uruchomień. Kontrola Play Mode zaliczona: pola, azyl, zebra i D-6 (widok/wybór), historia, zapis/otwarcie, umieszczenie z wlotu, poziomy, floating origin oraz usuwanie samego przejścia. Wyjście z aktywnym A-7/linią zatrzymania i przejściem nie zgłosiło wyjątku; bieżąca konsola 0 błędów i 0 ostrzeżeń. E10.3 zaakceptowano przez użytkownika; zgłoszone drobne problemy wizualne azylu odłożono na późniejszą korektę. E10.2 i poprawki odbioru zapisano w `390b397`.

## Obsługa

W trybie Wybierz kliknij zwykłą drogę w miejscu przejścia, rozwiń **Przejścia dla pieszych** i użyj **+ Przejście**. Na zaznaczonym skrzyżowaniu lub rondzie wybierz wlot i odległość od wejścia do węzła (domyślnie 8 m). Narzędzie idzie po zapisanym połączeniu na zwykły dojazd; nie maluje przejścia na placu ani na obwiedni ronda. Po dodaniu wybiera drogę z przejściem.

Zebra jest prostokątna w rzucie X/Z: jeden przekrój i kierunek prostopadły do lokalnej osi w środku przejścia. Na łukach nie rozszerza się ani nie wygina za krzywizną drogi; wysokość nadal pochodzi z profilu odcinka. Pola **Stacja s** i **Szerokość** zmieniają ją od razu; szerokość 2–10 m jest wymiarem wzdłuż ruchu samochodów, domyślnie 4 m. D-6 pojawia się przy kierunkach ruchu. Kliknięcie zebry albo D-6 otwiera właściwości; lista pozwala wybrać pozostałe przejścia na tym odcinku. Usuń przejście lub Delete usuwa tylko przejście, z historią Ctrl+Z/Y.

**Azyl na separatorze** wymaga istniejącego separatora szerokości co najmniej 1,5 m, np. profilu 2+2 z separatorem. Na takim profilu dodanie przejścia domyślnie włącza azyl. Nie zwężamy automatycznie pasów i nie zastępujemy pasa ruchu wyspą. Azyl jest wyznaczony wewnątrz niejezdnego separatora; zebra składa się z dwóch fragmentów, a środkowy punkt jest miejscem oczekiwania pieszych. Nie dodano jeszcze modelu krawężników i ramp dostępności. Do usunięcia separatora należy najpierw usunąć lub przenieść przejście z azylem.

## Dane i przyszły ruch

`PedestrianCrossing` jest encją dokumentu ze stabilnym ID, drogą, poziomą stacją osi, szerokością i opcją azylu. Geometria i obiekty Unity są odtwarzalne z dokumentu. Snapshot udostępnia `PedestrianCrossings`: faktyczne pasy przecięte przejściem, stacje oczekiwania pojazdów, dojścia po obu stronach, jeden lub dwa odcinki piesze oraz kontur azylu. Nie istnieją jeszcze piesi, ich źródła ani globalny graf chodników. Wyeksportowane końce i odcinki są kontraktem do jego późniejszego połączenia.

Graf pojazdów dodaje dokładne stacje krawędzi przejścia i punktów oczekiwania. Nie zmienia tras aut i nie skraca ich przez wyspę. Reguły oczekiwania i kolizji z pieszymi będą konsumowane przez przyszłą symulację; fazy przejść należą do E10.4. Nie dodano pustego modułu pieszych ani automatycznej symulacji.

## Walidacja i edycja dróg

Przejście musi mieścić się na jednym zwykłym odcinku, z marginesem końców; potrzebuje czynnych pasów przez całą szerokość pasa zebry wzdłuż osi. Przy bardzo krótkim odcinku, czubku zwężenia, nakładającym się przejściu albo braku separatora dla azylu zmiana jest odrzucana. Przejścia na tej samej drodze wymagają co najmniej 1 m odstępu. To ograniczenia modelu, nie automatyczna kwalifikacja zgodności z normami.

Geometria przejścia nie może nakładać się na obszar węzła na tej samej wysokości, również w centralnej wyspie ronda. Droga na innym poziomie zachowuje niezależne przejście. Istniejąca ręczna linia STOP/ustąp nie może znaleźć się na zebrze; należy przesunąć linię lub przejście. Błędy wczytanego szkicu dają ostrzeżenie kompilatora, a w gotowości błąd; dane nie są usuwane przy odczycie.

Podział/scalanie oraz przebudowy dojazdów używają wspólnych `RoadStationRemap` w transakcji. Zachowują ID i parametry. Cięcie przez całą szerokość przejścia lub azylu jest odrzucane zamiast tworzenia dwóch niepełnych obiektów. Automatyczne utworzenie węzła przenosi przejścia poza wycięciem, a przecinające jego obszar odrzuca. Zmiana profilu lub kształtu zwykłej drogi przelicza geometrię w tej samej stacji metrowej; przy jawnej zmianie topologii i dojazdu stacja jest remapowana. Usunięcie drogi usuwa zależne przejścia razem z nią.

## Zapis i ograniczenia

Format **v16** dodaje encje przejść; kompilator **v13** eksportuje ich dane i uwzględnia je w fingerprintcie. Migracja v15 dodaje pustą listę przejść. Starsze ronda bez globalnej reguły wlotu dostają domyślne ustąpienie z deterministycznymi ID, bez przebudowy dróg, obwiedni czy ruchów. Ręczne globalne reguły, także jawne Nieustalone, pozostają; nadpisania pasów nadal mają pierwszeństwo. C-12 pozostaje oznaczeniem ronda nawet przy braku tablicy pierwszeństwa.

Zakres obejmuje przejścia poprzeczne po jednym odcinku i azyle na jego separatorze. Osobne jezdnie jako odrębne drogi mają osobne przejścia; wspólne połączenia ich dojść wymagają przyszłego grafu pieszego. Nie obsługujemy dowolnego prowadzenia przejścia po placu węzła, przez środek ronda, ani w poprzek jego wewnętrznych łączników. Wyspy rozdzielające wloty znajdujące się wewnątrz placu nie są automatycznie przebudowywane na azyle: przejście ustaw na dojeździe z odpowiednim separatorem. Ukośne przejścia, obniżenia krawężników, przejazdy rowerowe i szczegółowe dojścia będą osobnymi rozszerzeniami. To jawna granica E10.3, nie deklaracja pełnego edytora dowolnego ruchu pieszego.

Renderowanie P-10/D-6 jest proceduralnym oznaczeniem edytora. Pas asfaltu pod zebrą maskuje pozostałe oznakowanie w jej zakresie. Oznaczenia mają wspólny widok poziomów i floating origin. Siatki są przechowywane niezależnie od GameObjectów i sprzątane również po zniszczeniu sceny przez Unity.


Umieszczanie z nowego UI korzysta z `PedestrianCrossings.Place`: jeśli okno przejścia z dojściami przekracza zgodny styk zwykłych dróg, lokalne scalenie używa pełnego planu `RoadTopologyEditing.Merge`. Przejście nadal ma jedną drogę kotwiczącą; nie zapisuje niezależnej geometrii ani odwołań do wielu fragmentów. Podgląd jest niemutującym planem, a zatwierdzenie scala i dodaje przejście w jednej transakcji historii. Nie wolno przekraczać rozgałęzienia, wlotu należącego do skrzyżowania, niezgodnego przekroju lub wolnego końca. Zachowano ograniczony limit normalizacji i walidację footprintu, kolizji oraz istniejących reguł.
