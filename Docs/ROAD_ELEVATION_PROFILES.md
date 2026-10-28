# E9.2 — gotowe profile najazdów

Stan: zaakceptowano z poprawkami odbioru. E9.1 zaakceptowano w `4e3998a9`. E9.3 obejmie automatyczne podpory i widoczność poziomów.

## Obsługa

Po zaznaczeniu pojedynczej zwykłej drogi rozwiń **Profil wysokości**. Wybierz **Liniowy** (stały spadek) albo **Gładki S** (łagodne rozpoczęcie i zakończenie), a następnie ustaw wysokość początku i końca. Wybór oraz wartości zatwierdzone Enterem lub opuszczeniem pola stosują się od razu, bez przycisku „zastosuj”. Wykres jest tylko podglądem zastosowanego profilu. Zrezygnowano z ręcznej edycji kluczy i stycznych zgodnie z odbiorem użytkownika.

Domyślnie najazd obejmuje cały odcinek. W **Zakres i ograniczenia** można zmienić początek i długość; poza nimi droga pozostaje płaska na odpowiednim poziomie. Przycisk **Cały odcinek** przywraca zakres. Limit spadku dotyczy tej operacji, nie jest wyborem normy drogowej. Dla S 0→8 m na 100 m maksymalny spadek wynosi 12%, a dla liniowego 8%.

Zmiana jest atomowa, razem z dopasowanymi sąsiadami i regułami; Ctrl+Z/Y cofa i przywraca całość. Niedostateczny prześwit, zbyt krótki najazd lub konflikt połączeń odrzuca operację bez zmiany mapy. Przy błędzie pola zachowują wpisane żądanie, wykres pokazuje nadal zastosowaną geometrię, a komunikat wyjaśnia przyczynę.

## Sąsiednie drogi

Najazd liniowy dopuszcza załamanie spadku na połączeniu. Zmiana samego kształtu nie wygina płaskich sąsiadów, jeśli ich wysokość pozostaje poprawna. Zmiana wysokości wspólnego końca dopasowuje sąsiada, zachowując jego dalszy koniec; nie narzuca mu nachylenia liniowego najazdu. Nowa płaska droga podłączona do liniowego najazdu także nie przejmuje jego spadku. To zapobiega sztucznym zagłębieniom i garbom.

Dwa profile Smooth zachowują zgodność spadków; nowe presety S mają zerowy spadek na końcach. Skrzyżowania i ronda pozostają płaskie, a ich zmiana poziomu jest osobną operacją. Zmiana zwykłej drogi nie może podnieść tylko jednego wlotu węzła. Reguły i fizyczne profile zachowują ID oraz wartości, a stacje reguł są remapowane w tej samej transakcji.

## Dane i granice

Model niezależny od Unity zachowuje reprezentację Linear/Smooth. Smooth używa odcinkowej interpolacji Hermite'a, z opcjonalnymi jednostronnymi stycznymi potrzebnymi do zachowania wcześniej zapisanych kształtów, podziałów i scaleń. Uproszczenie UI nie usuwa tych danych ze starszych map. Wybranie presetu jawnie zastępuje dotychczasowy profil całej drogi; zapisane dane nie są regenerowane przy samym zaznaczeniu ani wczytaniu.

Ekstrema wysokości i spadku obliczane są analitycznie. Próbkowanie pionowe uwzględnia krzywiznę, ekstrema i budżet próbek; nie zmienia poziomej długości ani stacji. Podział, scalenie, odwrócenie i rozciągnięcie zachowują odpowiednie profile. Dodatkowe stacje zakotwiczonych reguł chronią ich położenie przy remapowaniu.

Zapis **v13**, migracja v12 do Linear bez zmiany geometrii i ID; kompilator **v10** uwzględnia tryb, klucze i styczne w fingerprintcie. Profile z historycznym Y w osi są zachowane do chwili jawnego zastosowania presetu, który przenosi przebieg pionowy do profilu. Węzły i edycja grupowa nie należą do tego panelu.

## Weryfikacja

Po poprawkach odbioru: **365/365 przypadków EditMode**, w tym 20 przypadków profili pionowych. Dodatkowe regresje obejmują kontynuowanie prostą bez przebudowy poprzedniej drogi, brak zagłębień/garbów płaskich sąsiadów po zmianie na Linear, zachowanie dalszego końca przy zmianie wysokości oraz przyłączanie płaskiej drogi do liniowego najazdu. W Play Mode sprawdzono wybór Linear/S, brak odkształcenia płaskich sąsiadów, natychmiastową zmianę pola wysokości, zachowanie dalszego końca, undo/redo, atomowe odrzucenie zbyt krótkiego najazdu i zapis/odczyt. Obejrzano uproszczony panel w Game View i potwierdzono postęp klatek. Kompilacja poprawna, bieżąca konsola bez błędów i ostrzeżeń. Nie wykonuje się samodzielnego buildu.

Otwarte po odbiorze: częste odrzucanie Linear z komunikatem o długości/spadku; użytkownik świadomie odłożył diagnozę i poprosił o E9.3. Nie traktować tej uwagi jako zakończonej poprawki.
