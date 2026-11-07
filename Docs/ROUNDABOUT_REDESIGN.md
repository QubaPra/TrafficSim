# Przebudowa systemu budowy rond (`RoundaboutPlan`)

Dokument opisuje docelową architekturę i plan wdrożenia nowego, wizualnego systemu budowy rond w **TrafficSim**, zaprojektowanego pod polskie układy drogowe (od rond mini i zwykłych jednopasowych, przez ronda owalne i zaokrąglone kwadraty, po ronda turbinowe 2- i 4-ramienne oraz duże ronda rozbudowane z sygnalizacją świetlną w stylu Ronda Czyżyńskiego w Krakowie).

---

## 1. Założenia projektowe i decyzje użytkownika

1. **Złoty środek: bogate szablony + szeroka edycja graficzna**
   - Gracz nie musi ręcznie rysować skomplikowanego ronda (np. małego ronda turbinowego) od zera ze zwykłych odcinków dróg.
   - Katalog zawiera gotowe szablony pokrywające główne typy rond w Polsce, a każdy postawiony szablon można płynnie dostosować graficznie (uchwytami na mapie oraz prostymi przełącznikami wizualnymi, bez wpisywania surowych kątów i współrzędnych).
2. **Wloty pod kątem i trójkątne wysepki dzielne (`wysepka dzielna`)**
   - Wloty nie muszą celować sztywno pod kątem 90° w środek koła — mogą wchodzić pod kątem (z odchyleniem stycznym / *entry deflection*), zapewniając płynny najazd na obwiednię.
   - Przed wjazdem na rondo jezdnie wjazdowa i wyjazdowa mogą się lekko rozchodzić (*flare*), tworząc trójkątną wysepkę dzielną (malowaną `P-21` lub wyniesioną w krawężnikach), przez którą w praktyce często przechodzi przejście dla pieszych.
3. **Kształty wyspy centralnej i obwiedni**
   - Obsługa czterech rodzin kształtów:
     - **Koło (`Circle`)** — klasyczne rondo kołowe lub mini.
     - **Owal / Jajo (`Oval`)** — wydłużona elipsa lub asymetryczne jajko dopasowane do osi głównej.
     - **Zaokrąglony kwadrat (`RoundedSquare`)** — superelipsa o regulowanym stopniu wyoblania naroży (`Squareness`), bardzo częsta na skrzyżowaniach miejskich przebudowanych na ronda.
     - **Wyspa turbinowa / gwiazdka (`TurboStar`)** — wyspa ze schodkowymi uskokami spiralnymi prowadzącymi pasy turbinowe (w wariancie **2-osiowym** dla kierunku głównego lub **4-ramiennej gwiazdki** dla wszystkich czterech wlotów).
4. **Ronda turbinowe z edycją korytarzy**
   - Możliwość obracania/przesuwania układu turbiny względem wlotów oraz zmiany liczby pasów/ramion turbinowych (np. 2 pasy spiralne na osi głównej vs 4 w układzie gwiazdki), z wyraźnym malowaniem i separatorami prowadzącymi ruch.
5. **Kompatybilność pod przyszły tramwaj**
   - Bez wdrażania linii tramwajowych na tym etapie, ale z jawną rezerwacją prostego korytarza tranzytowego (`RoundaboutTransitCorridor`: kąt osi + szerokość korytarza przechodzącego na wprost przez wyspę centralną i obwiednię), aby w przyszłości można było przeciągnąć torowisko tramwajowe przez środek ronda bez przebudowy modelu danych.
6. **Sygnalizacja świetlna i oznakowanie**
   - Rondo może działać na samych znakach (`A-7` + `C-12`) albo posiadać sygnalizację świetlną.
   - Zgodnie z decyzją projektową nie wdrażamy teraz logiki faz świateł: włączenie sygnalizacji na rondzie automatycznie tworzy sygnalizatory przypisane do **jednej wspólnej grupy (`SignalGroup`)** dla tego ronda.
7. **Priorytet wizualny i brak balastu starych map**
   - Priorytetem jest **wizualne budowanie dróg, skrzyżowań i rond** (czytelna nawierzchnia, wyspy, wysepki trójkątne, pasy, oznakowanie poziome i pionowe oraz światła).
   - Ścieżki symulacji ruchu samochodów oraz kompatybilność wsteczna ze starymi zapisami map nie stanowią ograniczenia na tym etapie.

---

## 2. Architektura docelowa (`Approach B — RoundaboutPlan`)

```mermaid
flowchart TD
    subgraph UI["Warstwa UI i uchwytów (BuildWorkspace + JunctionControls)"]
        T["Galeria szablonów rond\n(Mini, 1-pas, 2-pas, Owal, Kwadrat, Turbina 2/4, Rozbudowane)"]
        H["Uchwyty na mapie\n(pozycja/kąt wlotu, wysepka trójkątna, obrót turbiny, kształt wyspy)"]
        P["Panel właściwości ronda\n(kształt wyspy, pasy/turbina, wysepki dzielne, Znaki vs Światła 1-grupa)"]
    end

    subgraph Model["Deklaratywny model ronda (TrafficSim.Network)"]
        RS["RoundaboutSettings + RoundaboutShape\n- Kind: Circle | Oval | RoundedSquare | TurboStar\n- AxisX, AxisZ, Rotation, Squareness\n- TurboArms (0 | 2 | 4), TurboStep\n- ApproachDeflectionDegrees, SplitterLength, SplitterWidth\n- ControlMode: None | Signs | SignalsSingleGroup\n- TransitCorridor (rezerwacja pod tramwaj)"]
        RC["RoundaboutCurve\nAnalityczna obwiednia i wyspa (koło, owal, superelipsa, turbina-gwiazdka)"]
        RG["RoundaboutGenerator & RoundaboutGeometry\nNawierzchnia obwiedni, odchylone wloty z trójkątem, oznakowanie i wyspy"]
    end

    UI --> RS
    RS --> RC
    RC --> RG
```

### Kluczowe elementy modelu danych

1. **`RoundaboutShape` i `RoundaboutShapeKind`**:
   - `Circle` — klasyczny okrąg ($R(\theta) = R_0$).
   - `Oval` — elipsa / asymetryczny owal C2 ($x = a R(\theta)\cos\theta,\; z = b R(\theta)\sin\theta$).
   - `RoundedSquare` — gładka superelipsa (zaokrąglony kwadrat) sterowana parametrem `Squareness` $\in [0, 1]$ (wykładnik $p \in [2, 6]$):
     $$r(\theta) = \left(|\cos\theta|^p + |\sin\theta|^p\right)^{-1/p}$$
     zapewniająca ciągłą krzywiznę, płaskie boki i zaokrąglone naroża bez ręcznego ustawiania 8 wag splajnu.
   - `TurboStar` — profil wyspy turbinowej z $N \in \{2, 4\}$ symetrycznymi uskokami spiralnymi (`TurboArms = 2` dla klasycznej turbiny dwukorytarzowej lub `TurboArms = 4` dla czteroramiennej „gwiazdki”), gdzie promień wyspy narasta spiralnie między kolejnymi wlotami o `TurboStep`, wizualnie wyprowadzając pas wewnętrzny na zewnętrzny.
2. **Parametry wlotów i wysepek dzielnych (`SplitterIsland`)**:
   - Odchylenie najazdu (`EntryDeflectionDegrees`) pozwalające wprowadzić wlot pod łagodnym kątem względem obwiedni zamiast skrętu 90°.
   - Trójkątna wysepka dzielna między pasami wjazdowymi i wyjazdowymi przed obwiednią (`SplitterIslandLength`, `SplitterIslandWidth`), rozsuwająca pasy w charakterystyczny „lejek/trójkąt” spotykany na polskich rondach przed przejściem dla pieszych.
3. **Rezerwacja pod tramwaj (`RoundaboutTransitCorridor`)**:
   - Opcjonalna struktura w `RoundaboutSettings` przechowująca `Enabled`, `AngleDegrees` oraz `WidthMetres` (domyślnie nieaktywna, gotowa pod przyszłe przecięcie wyspy centralnej prostym torowiskiem tramwajowym).
4. **Organizacja ruchu (`RoundaboutControlMode`)**:
   - `Signs` (znaki `A-7` + `C-12` przed obwiednią),
   - `Signals` (sygnalizatory na wlotach/obwiedni spięte automatycznie w **1 grupę `SignalGroup`** należącą do ronda),
   - `None` (brak automatycznych znaków/świateł).

---

## 3. Plan realizacji krok po kroku (R1–R5)

### Krok R1 — Fundament `RoundaboutShape` / `RoundaboutSettings`, nowe kształty wyspy (`Circle`, `Oval`, `RoundedSquare`, `TurboStar`), rezerwacja pod tramwaj i szablony [ZREALIZOWANE]
- Rozszerzenie `RoundaboutShape` o jawny typ kształtu (`RoundaboutShapeKind`: `Circle`, `Oval`, `RoundedSquare`, `TurboStar`), parametr zaokrąglonego kwadratu (`Squareness`), parametry wyspy turbinowej (`TurboArms`: `2` lub `4`, `TurboStep`) oraz pomocnicze konstruktory fabryczne (`RoundaboutShape.Circle()`, `RoundaboutShape.Oval(...)`, `RoundaboutShape.RoundedSquare(...)`, `RoundaboutShape.TurboStar(...)`).
- Dodanie w `RoundaboutSettings` opcjonalnej rezerwacji korytarza tramwajowego (`RoundaboutTransitCorridor`) oraz identyfikatora presetu/wariantu.
- Dostosowanie `RoundaboutCurve`, `RoundaboutGeometry` i `RoundaboutGenerator` tak, aby wszystkie cztery kształty wyspy i obwiedni (w tym zaokrąglony kwadrat oraz 2- i 4-ramienna gwiazdka turbinowa) generowały spójną nawierzchnię, wyspę centralną, pierścień przejezdny (`Apron`) oraz oznakowanie poziome pasów.
- Rozbudowa `JunctionTemplates` o presety rond (w tym rondo mini, 1-pasowe, 2-pasowe, owalne, zaokrąglony kwadrat, turbinowe 2-korytarzowe i turbinowe 4-ramienne „gwiazdka”).
- Aktualizacja serializacji JSON (`MapFileDtos`, `MapJson`) oraz testów jednostkowych EditMode.

### Krok R2 — Wloty pod kątem (deflekcja najazdu) i trójkątne wysepki dzielne przed obwiednią [ZREALIZOWANE]
- Rozszerzenie geometrii wlotów ronda o kąt odchylenia najazdu (`DeflectionDegrees`) oraz rozszerzenie kielichowe (*flare*) przed obwiednią, eliminujące wymuszony skręt o 90°.
- Automatyczne generowanie trójkątnych wysepek dzielnych (`wysepka dzielna` — malowana lub wyniesiona w krawężnikach) rozdzielających pasy wjazdowe i wyjazdowe tuż przed obwiednią, z wycięciami nawierzchni oraz wstrzykiwaniem pasa dzielącego (`Median`), który automatycznie tworzy azyl pieszy na przejściu (`D-6` / `P-10`) przy szerokości $\ge 1.5$ m.
- Uchwyt graficzny `SplitterApex` na wierzchołku wysepki dzielnej do szybkiego przeciągania długości i szerokości wysepki oraz uchwyt kierunkowy `ApproachDirection` do obracania wlotu pod kątem.
- Pełna integracja z panelem właściwości inspektora (`BuildWorkspaceProperties.cs`), podglądem planu 2D (`BuildPlanPreviews.cs`) oraz serializacją mapy (`MapJson.cs`).
- 100% testów jednostkowych EditMode (129/129 testów rond) oraz pełna weryfikacja w Play Mode w widoku 2D i 3D.

### Krok R3 — Ronda turbinowe i edycja pasów spiralnych (2-korytarzowe i 4-ramienna gwiazdka) [ZREALIZOWANE]
- Generowanie spiralnych pasów i separatorów turbinowych (ciągłych/podwójnych linii P-2b oraz fizycznych wyniesionych/trawersowalnych separatorów krawężnikowych) dla wariantów 2-korytarzowych i 4-ramiennych („gwiazdka”), wykluczających przeplatanie się strumieni na obwiedni (automatyczne wyłączenie relacji zmiany pasa na obwiedni `rule.Enabled = false`).
- Dedykowany interaktywny uchwyt `TurbineOrientation` (koralowy/pomarańczowy znacznik na wyspie centralnej) do płynnego obracania kąta turbiny względem wlotów myszą bezpośrednio na mapie.
- Pełna integracja z panelem właściwości inspektora (`BuildWorkspaceProperties.cs`): wybór liczby ramion turbiny (2 vs 4), suwak/pole kąta obrotu turbiny (`0°–360°`), uskok turbiny (`0.05–0.45`) oraz przełącznik separatorów turbinowych (fizyczne krawężniki wyniesione, trawersowalne lub malowane podwójne linie P-2b).
- Dynamiczny podgląd 2D planu (`BuildPlanPreviews.cs`) z obracaną wyspą turbinową i zaznaczonymi spiralnymi korytarzami pasów.
- Aktualizacja serializacji JSON (`MapFileDtos`, `MapJson`) o `TurbineSeparators`, `TurbineSeparatorKind` oraz `TurbineSeparatorIds`.
- 100% testów jednostkowych EditMode (nowe testy obrotu uchwytem `RotateTurbine`, 2- vs 4-ramiennej gwiazdki, separatorów wyspowych i serializacji) oraz pomyślna weryfikacja w Play Mode ze zrzutem ekranu `.agent-work/screenshots/roundabout_turbine.png`.

### Krok R4 — Oznakowanie poziome, strzałki i przełącznik Znaki vs Światła (1 grupa `SignalGroup`) [ZREALIZOWANE]
- Usunięcie błędu logicznego w `JunctionTrafficLayer.cs` (`!circles.Contains(c.Junction)`), który wykluczał wloty rond z renderowania oznakowania pionowego i poziomego. Przywrócono renderowanie masztów ze znakami `A-7` + `C-12` oraz trójkątów warunkowego zatrzymania `P-13` na wlotach rond.
- Realistyczne strzałki kierunkowe `P-8` na wlotach rond (`RoundaboutArrows` w `Roundabout.cs`):
  - Wlot 1-pasowy: `Straight | Right` (`P-8d`).
  - Wlot 2-pasowy: pas zewnętrzny/prawy `Straight | Right` (`P-8d`), pas wewnętrzny/lewy `Straight | Left` (`P-8e`).
  - Wlot 3-pasowy: pas prawy `Right` (`P-8b`), środkowy `Straight` (`P-8a`), wewnętrzny/lewy `Straight | Left` (`P-8e`).
  - Wydzielona łącznica/bypass: `Right` (`P-8b`).
- Jednoklikowy przełącznik organizacji ruchu (`RoundaboutControlMode`: `Signs`, `Signals`, `None`):
  - Tryb `Światła (1 grupa)` (`Signals`): automatyczne powiązanie wlotów z 1 wspólną grupą sygnalizacji `SignalGroup` ("Sygnalizacja ronda", `SignalKind.Vehicle`), wygenerowanie głowic sygnalizatorów `SignalHead` na wjazdach oraz poprzecznych prostokątów zatrzymania `P-14` (`SignalLayer`). Wykluczenie kolidujących znaków `A-7` + `C-12` na wlotach z sygnalizacją.
  - Tryb `Znaki (A-7 + C-12)` (`Signs`): usunięcie sygnalizatorów i osieroconej grupy, przywrócenie reguł ustąpienia pierwszeństwa `Yield` ze znakami `A-7` + `C-12` oraz trójkątami `P-13`.
  - Tryb `Równorzędne` (`None`): usunięcie sygnalizatorów oraz znaków pierwszeństwa (zasada prawej ręki / równorzędne).
- Integracja z panelem właściwości inspektora (`BuildWorkspaceProperties.cs`) i draftem UI (`BuildUiDraft.cs`) w sekcji `Organizacja ruchu`.
- Aktualizacja serializacji JSON (`RoundaboutDto.ControlMode` w `MapFileDtos.cs` i `MapJson.cs`).
- 100% testów jednostkowych EditMode: 92/92 testów `RoundaboutTests` (w tym 4 nowe testy: `ApproachLanesOnRoundaboutHaveRealisticPolishDirectionalArrows`, `SwitchingControlModeToSignalsCreatesSharedSignalGroupAndHeads`, `SwitchingControlModeToSignsRemovesSignalsAndRestoresYieldControls`, `SerializationRoundtripPreservesRoundaboutControlMode`), 34/34 `AutomaticRoundaboutTests`, 19/19 `TrafficSignalTests`, 17/17 `JunctionTrafficTests` oraz pełna weryfikacja wizualna w Play Mode ze zrzutami ekranu `.agent-work/screenshots/roundabout_markings.png` i `.agent-work/screenshots/roundabout_signals.png`.

### Krok R5 — Integracja z graficznym UI (`BuildWorkspace`) i dopracowanie uchwytów na mapie [ZREALIZOWANE]
- Galeria `Skrzyżowania` zawiera 8 szablonów rond z miniaturami (1 pas, 2 pasy, mini, owalne, zaokrąglony kwadrat, turbinowe 2K, turbinowe 4K, 3 pasy); panel `buildRoundaboutProperties` udostępnia kształt wyspy, obrót/uskok turbiny, separatory, rezerwację korytarza tramwajowego, wysepki trójkątne z odgięciem wlotu oraz sekcję `Organizacja ruchu` (Znaki / Światła 1 grupa / Równorzędne). Uchwyty na mapie: wloty, wierzchołek wysepki dzielnej, obrót turbiny, punkty kształtu.
- Poprawka znaleziona podczas weryfikacji UI: `JunctionTemplates.RoundBoundary` gubił `TurbineSeparators`, `TurbineSeparatorKind` i `ControlMode` przy przepisywaniu ustawień, więc szablony turbinowe stawiały się bez separatorów. Dodano test regresji `BoundaryTemplatesKeepTurbineSeparatorsAndControlMode`.
- Testy: 94/94 `RoundaboutTests`. Weryfikacja w Play Mode: zrzuty `.agent-work/screenshots/r5_ui_turbo.png` i `r5_ui_control_mode.png` (szablon → postawienie → przełączenie na światła z poziomu panelu: 4 głowice, 1 grupa).
- Rozbudowa panelu `buildRoundaboutProperties` oraz katalogu w `BuildWorkspaceNavigation` / `BuildWorkspaceProperties` o wizualny wybór szablonu i kształtu wyspy (`Koło`, `Owal`, `Zaokrąglony kwadrat`, `Turbina 2`, `Turbina 4 — gwiazdka`), przełącznik wysepek trójkątnych oraz przełącznik `Znaki / Światła`.
- Podglądy i miniatury nowych szablonów rond oraz końcowa weryfikacja edycji graficznej.

