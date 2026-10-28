# E8.3a — konwersja istniejącego skrzyżowania w rondo

Aktualizacja E8.3c: panel ma opcjonalne dopasowanie kierunków i rozstawu wlotów. Najpierw zachowuje dotychczasowy układ, potem może go zmienić w podglądzie bez powiększania wyspy. [Kompozycje i dopasowanie](ROUNDABOUT_COMPOSITIONS.md). Zachowanie kierunków opisane poniżej dotyczy trybu bez dopasowania.

Stan: zaakceptowane po odbiorze użytkownika. E8.2 zaakceptowano i zapisano w `88bf792`. Ten krok obejmuje konwersję z podglądem i zachowaniem sieci zewnętrznej; nieregularna obwiednia pozostaje osobnym krokiem E8.3b.

## Obsługa

1. Zaznacz istniejące skrzyżowanie, np. T, X albo węzeł o pięciu wlotach. W panelu skrzyżowania rozwiń **Przekształć w rondo**.
2. Ustaw liczbę pasów obwiedni, średnicę wyspy, szerokość pasa i pierścienia. Podpowiadana liczba pasów wynika z największego wjazdu/wyjazdu; konwersja nie usuwa pasów wlotu.
3. Kliknij **Pokaż podgląd**. Obliczenia odbywają się w istniejącym workerze ostatniego żądania. Zielony podgląd pokazuje rondo i wszystkie zmieniane dojazdy/węzły, bursztynowy oznacza oczekiwanie. Odrzucona operacja podświetla istniejący węzeł na czerwono i podaje przyczynę. Mapa pozostaje niezmieniona do zatwierdzenia.
4. Parametry podczas podglądu automatycznie żądają nowego przeliczenia. Nie można zatwierdzić wcześniejszego wyniku ani wyniku dotyczącego innej wersji mapy.
5. **Zatwierdź konwersję** zapisuje całą operację w jednej pozycji historii. **Anuluj** albo Esc usuwa podgląd. Ctrl+Z/Y cofa/przywraca całość, wraz z regułami i połączeniami. Zapis i otwarcie mapy działają dotychczasowymi przyciskami.

## Zachowanie danych

`RoundaboutConversion.Plan` buduje niezmienny `JunctionEditPlan`, korzystając z przebudowy E7.3. Zachowuje ID węzła, wlotów, wszystkich pasów wlotów i zewnętrznych połączeń. Powstają rzeczywiste odcinki zamkniętej obwiedni i lokalne wjazdy/wyjazdy E8.2, a wcześniejsze automatyczne przejazdy między wlotami zostają zastąpione nową topologią. Ich ID nie są przenoszone na odmienne semantycznie ruchy.

Wloty zbyt blisko środka są odsuwane do co najmniej 10 m poza zewnętrzną krawędź pierścienia. Odstęp dodatkowo rośnie z promieniem najdalszego pasa, tak aby zmieścić styczny łuk wjazdu/wyjazdu przy większej wyspie. Przekroje pozostają; kierunki pozostają w trybie bez dopasowania; ta sama transakcja dopasowuje podłączone drogi i sąsiednie węzły. Dalsze końce zwykłych dojazdów pozostają na miejscu. Zbyt krótkie lub sprzecznie podłączone drogi odrzucają operację. Nie ma automatycznego przycinania obcych dróg w celu zmieszczenia ronda.

Reguły prędkości zachowują ID i wartości wraz ze statusem/źródłem pomiaru; stacje podążają za parametrem osi, a na przebudowanych odcinkach obwiedni są proporcjonalnie przenoszone według długości. `Remapping` planu jawnie opisuje zakres starej osi, nową stację i identyczności pasów dla zmienionych istniejących dróg. Zachowane zostają nazwy wlotów, metadane szerokości, dostęp klas pojazdów i relacje pasów. Nowe strzałki wynikają z lokalnych wjazdów/wyjazdów.

## Konflikty i zakres

Wyłączony skręt pomiędzy dwoma wlotami nie jest równoważny wyłączeniu pojedynczego wjazdu lub wyjazdu wspólnej obwiedni. Konwersja odrzuca węzły z zakazami, ręcznymi parami/torami albo ręcznymi narożnikami, zamiast usuwać lub rozszerzać ich znaczenie. Obecny krok nie dodaje ograniczeń tras zależnych od poprzedniego wjazdu. Pozostałe wyspy są zachowywane i muszą przejść walidację w nowej geometrii. Niestandardowy profil szerokości w krótkim wlocie wymaga osobnego odcinka przejściowego.

Operacja działa na istniejącym płaskim węźle. Istniejące drogi można podłączać do jego zewnętrznych zaczepów dotychczasowymi narzędziami; konwersja sama nie rozpoznaje dowolnej paczki luźnych dróg jako skrzyżowania. Automatyczne T/X i łączenie końca z wnętrzem drogi nadal zapewnia E7.4. Model zachowuje format v10 i kompilator v7.

Podział dalszego E8.3: E8.3b obejmuje niekołową obwiednię i ręczne korekty, a E8.3c weryfikację złożonych kompozycji i ograniczeń połączeń. Ten dokument nie oznacza zamknięcia całego E8 ani przejścia do E9.

## Weryfikacja

Pełny zestaw 298/298 testów przeszedł przed ostatnią korektą odstępu wlotów. Po korekcie zaliczono wszystkie 14 przypadków konwersji, w tym trzy nowe regresje ciasnego X i powiększania wyspy. Wcześniejsze 287 przypadków dotyczy niezmienionych mechanizmów. Testy obejmują T/X/pięć wlotów, rzeczywistą obwiednię i trasy, reguły/pomiary i stacje, podłączone drogi z zachowaniem dalszych końców, sąsiedni węzeł, nieaktualne propozycje, kolizję z obcą drogą, zakazy/ręczne nadpisania, wysokość, undo/redo i zapis/otwarcie. Nie wykonywano samodzielnego buildu.
Play Mode: sprawdzono rzeczywiste postawienie X i dojazdu, niezmienność dokumentu podczas podglądu, blokadę zatwierdzania oczekującego wyniku, serię zmian średnicy (22 → 26 m) i przyjęcie tylko ostatniego wyniku, anulowanie, zatwierdzenie, undo/redo oraz zapis/otwarcie z zachowaniem fingerprintu. Sprawdzono też czerwony podgląd odrzucenia węzła z zakazem, diagnostykę, blokadę zatwierdzenia i brak zmiany mapy. Potwierdzono postęp klatek i obejrzano zielony podgląd ronda oraz zmienionego dojazdu.

Do ręcznego odbioru: konwersja własnego węzła z dojazdami, zmiana rozmiaru w podglądzie, anulowanie/zatwierdzenie i Ctrl+Z/Y. Przy ręcznych torach lub zakazach oczekiwane jest odrzucenie z opisem, nie ich usunięcie. Następny krok to E8.3b — nieregularna obwiednia.

Końcowa kontrola po dopasowaniu remappingu obwiedni: 14/14 testów konwersji zaliczonych. Kompilacja i bieżąca konsola: 0 błędów, 0 warningów. Opis transakcji nie jest traktowany jako ostrzeżenie UI. Play Mode zakończono przed ostatnimi zmianami C#.


Odbiór użytkownika: działa; niektóre nieregularne skrzyżowania czterowlotowe nadal odrzucają konwersję. Ograniczenie zaakceptowano do dalszej pracy nad geometrią i kompozycjami E8.3b/c.
