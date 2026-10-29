# Klikana makieta UI budowania

Otwórz `index.html` w przeglądarce desktopowej. Całość działa offline, bez serwera i Unity.

## Bieżący zakres

Makieta służy wyłącznie sprawdzaniu interfejsu: katalogu, właściwości i ich podglądów. Mapa jest nieruchomym tłem. Usunięto rysowanie, stawianie obiektów, zaznaczanie na mapie i wcześniejszy demonstracyjny silnik danych.

- Mapa/plik oraz historia są w lewym górnym rogu, obok przełącznika trybu.
- Katalog nie ma wyszukiwarki, licznika ani instrukcji. Znaki mają jednakowe kwadratowe kafelki, z obrazkiem i podpisem polskiego kodu (D-42, D-7, D-9, B-33, D-1, A-7, B-20); nazwa pozostaje w tooltipie i opisie dostępności.
- Prawy panel edytuje aktualnie wybrany szablon. Bez przypisków roboczych i instrukcji stale widocznych w UI.
- Przekrój drogi jest klikalnym rzutem z góry. Szerokości elementów są proporcjonalne do parametrów, a wymiar pod spodem pokazuje sumę. Dodaj pas wstawia element po wybranym; ikona kosza usuwa wybrany element.
- Każdy element ma własny typ i szerokość. Typy: pas ruchu, pobocze, chodnik, rowery, piesi i rowery, pas awaryjny, linia oraz wyspa/separator. Pas ruchu ma indywidualne uprawnienia pojazdów. Kierunek i przebieg są dostępne dla odpowiednich typów. Zwężenie kończy pas na drugim końcu podglądu; rozdzielenie rozszerza go od początku. To szkic interakcji, bez obliczeń geometrii Unity.
- Droga ma wysokość. Profil rampy pozostaje Gładki S; nie jest eksponowany w panelu.
- Skrzyżowanie pokazuje wszystkie pary pasów wlotowych/wylotowych, w tym zawracanie. Dla 1+1×4 są 16 relacji, dla 2+2×4 są 64. Kliknięcie linii lub wybór z listy wskazuje trasę; przełącznik Dozwolona ją włącza lub blokuje. Zablokowane trasy pozostają widoczne.
- Światła mają ręczny kolor i organizacyjne grupy skrzyżowania; grupa nie synchronizuje stanów. W makiecie konfigurujesz szablony, nie rozmieszczone sygnalizatory.
- Zapis/Otwórz dotyczy konfiguracji UI w osobnym JSON `uiPrototype: 2`. Poprzedni format demonstracyjnej mapy nie jest obsługiwany. Historia obejmuje konfigurację elementów.
- Symulacja i Teren są wyłącznie zarezerwowanymi kategoriami. 3D pochyla tło. Przyciąganie i skrzyżowania automatyczne są przełącznikami UI, bez implementacji budowania.

## Weryfikacja i narzędzia

Sprawdzono w rzeczywistym Chromium: usunięte elementy UI, brak interakcji budowania na mapie, położenie historii, szerokości przekroju, dodawanie/usuwanie i zmianę typu elementu, zwężenie/rozdzielenie, Ctrl Z/Y, komplet tras z zawracaniem oraz równe kafelki znaków. Bez błędów JavaScript. Zrzuty pozostają w `.agent-work/screenshots/`.

Tymczasowy Playwright i Chromium są w `.agent-work/browser/`; projektowy MCP `ui_playwright` w `.codex/config.toml`. Przy powrocie do Unity usunąć sekcję MCP wraz z env i katalog narzędzia. Nowe wymagania UI nie zostały przeniesione do Unity.

## Pliki i licencja

`app.js` obsługuje wyłącznie UI i jego historię; `model.js` zawiera katalog i początkowe ustawienia szablonów. Ikony: Lucide 0.468.0 z oficjalnego pakietu `lucide`, lokalny plik `vendor/lucide.min.js` pobrany z https://unpkg.com/lucide@0.468.0/dist/umd/lucide.min.js. Licencja ISC i pochodzenie Feather/MIT są w `vendor/LUCIDE-LICENSE`. Znaki oraz miniatury są własnymi rysunkami SVG makiety.

## Ostatnie doprecyzowania

Strzałki przesuwają wybrany element przekroju w lewo/prawo i zachowują jego parametry oraz zaznaczenie; operacja ma undo/redo. Wysokość drogi jest w nagłówku właściwości. Koniec ograniczenia z pustą wartością lub 0 nie ma liczby, bez osobnego checkboxa. Światła pojazdów mają również stan czerwony+żółty i opcję strzałki prawego skrętu dla skrajnego prawego pasa. Został jeden szablon przejścia z opcją światła. Punkty ruchu pokazują jedną wagę start/end bez wyboru roli; rola ma wynikać z kierunku docelowego pasa w grze. Usunięto kropkę przy Symulacji. Sprawdzone rzeczywistymi kliknięciami Chromium bez błędów JavaScript.

Referencja oznaczeń: https://www.gov.pl/attachment/9a372081-6a9b-4843-9a39-8b38da07436d

## Podglądy i typografia

Kafelki wszystkich kategorii mają identyczną wysokość i styl podpisu. Światła mają podgląd odpowiadający kolorowi, wariantowi pieszemu i strzałce. Podgląd przejścia odpowiada szerokości przejścia i białych pasów oraz opcji sygnalizacji. W punkcie ruchu jest jedno pole Waga start/end. Usunięto przycisk pomocy i dialog skrótów; skróty pozostają aktywne.

Docelowy krój tej makiety: **Outfit**, lokalne pliki 400/500/600 i licencja OFL w `vendor/fonts/`. Pozostałe cztery rodziny i selektor porównawczy zostały usunięte.

Aktualne decyzje dotyczące skrzyżowań, rond, znaków, mostów i interakcji mapy są zapisane w [UI_DECISIONS.md](UI_DECISIONS.md).

Przy przenoszeniu do Unity konieczne jest uzgodnienie rozbieżności nowych makiet z obecnym modelem: organizacyjne grupy świateł zamiast wspólnego stanu, punkt ruchu na końcu pasa z jedną wagą zamiast końca drogi z dwiema wagami, strzałka warunkowego skrętu i nowe kategorie znaków. Makieta nie oznacza gotowej implementacji tych mechanik w Unity.
