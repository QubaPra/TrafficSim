# Konfiguracja projektu i środowiska pracy

Stan konfiguracji: 2026-10-26, zakończona. Ten dokument opisuje przygotowanie środowiska; aktualny postęp implementacji określa [plan](PLAN_IMPLEMENTACJI.md). Rdzeń E1 opisano w [CORE_DATA.md](CORE_DATA.md).

## Scena i jednostki

- Scena startowa: `Assets/TrafficSim/Scenes/RoadEditor.unity`, jedyna scena w Build Settings.
- X/Z: powierzchnia mapy, Y: wysokość. 1 jednostka = 1 metr.
- Płaskie podłoże 2048 × 2048 m na wysokości 0. To powierzchnia startowa, nie trwały limit modelu mapy.
- Kamera ortograficzna na wysokości 200 m, skierowana pionowo w dół; orthographic size 100 m.
- Jedno światło kierunkowe, neutralne oświetlenie otoczenia, brak mgły, skyboxa i postprocessingu.
- Ziemia ma własny materiał URP Lit. Nie dodano kosztownego terenu, wypalania oświetlenia ani elementów otoczenia.

## Player i rendering

- Windows desktop; okno 1920 × 1080 z możliwością zmiany rozmiaru.
- Nazwa aplikacji i namespace: TrafficSim; wersja produktu 0.1.0.
- Linear Color Space, praca w tle, API Compatibility .NET Standard.
- Jeden poziom jakości `Desktop`. URP: render scale 1, MSAA 4×, HDR wyłączone, bez dodatkowych kopii depth/opaque texture, VSync 1. Po poprawce czytelności wysokości E4: cienie światła głównego do 800 m, atlas 4096 i dwie kaskady; wcześniej 150 m nie obejmowało gruntu w pomocniczym widoku kamery.
- Są to ustawienia początkowe. Docelową liczbę pojazdów i budżet renderowania należy ustalić benchmarkami, nie tym profilem.
- Warstwy użytkownika: Ground, Roads, RoadPreview, EditorHandles, Vehicles. Ich nazwy nie zastępują przyszłego modelu danych pasów.

## Unity Editor

- Force Text i Visible Meta Files: sceny i assety nadają się do kontroli wersji, GUID-y pozostają zachowane.
- Nowe skrypty: zakończenia linii Unix/LF, namespace TrafficSim.
- Włączona asynchroniczna kompilacja shaderów.
- Pełne przeładowanie domeny i sceny przy Play Mode. Na tym etapie niezawodny reset stanu jest ważniejszy niż skrócenie wejścia w Play Mode.
- Scene View: widok z góry, ortograficzny, widoczna siatka. Ruch snapping 0,5 m, obrót 15°, skala 0,1. To ustawienia narzędzi Unity, nie gotowe sterowanie przyszłego edytora w grze.
- Zapisano lokalne układy okien `UserSettings/Layouts/BeforeTrafficSim.wlt` i `TrafficSim.wlt`; nie są śledzone przez Git.
- VS Code pozostaje zewnętrznym edytorem. Assety są widoczne w eksploratorze, `.meta` ukryte, generowane `.csproj` zagnieżdżone pod rozwiązaniem. Cache Unity i źródła vendora są pomijane w domyślnym wyszukiwaniu VS Code.

## Porządek w assetach i pakietach

- Własne assety przeniesiono przez AssetDatabase do `Assets/TrafficSim/`, zachowując pliki `.meta` i GUID-y.
- Zachowano standardowy Input Actions asset: zawiera użyteczne akcje UI dla przyszłego UI Toolkit. Docelowe akcje budowania zostaną opracowane z właściwym edytorem.
- Zachowano globalne ustawienia URP i jego domyślny profil, pakiet Input System, Pipeline oraz integrację IDE obsługującą VS Code.
- Pipeline pozostaje narzędziem edytora: sprawdzono, że dołączanie do buildów development i release jest wyłączone. Debugowanie przyszłego playera można włączyć osobno.
- Z domyślnego profilu Volume usunięto przez AssetDatabase 9 osieroconych podobiektów z brakującymi skryptami. W rendererze wyczyszczono 7 nieaktualnych referencji do nieużywanych zasobów diagnostycznych probe volumes. Zachowano działające komponenty profilu i GUID-y assetów.
- Szablonową scenę, jej profil Volume oraz mobilne assety renderowania przeniesiono do systemowego Kosza.
- Usunięto pakiety `com.unity.collab-proxy` i `com.unity.ide.rider`: projekt używa Git i VS Code.
- Nie wycinano automatycznie wbudowanych modułów Unity ani fragmentów embedded Core RP. Mogą być zależnościami pakietów, testów lub przyszłych etapów projektu.
- Stary katalog roboczy poprzedniej naprawy `Temp/TrafficSimRepair` nie był już obecny podczas porządkowania; nie usuwano pozostałej zawartości aktywnego `Temp`.

## Git, LFS i pliki lokalne

- `.codex/config.toml` oraz `.agents/` (dla Antigravity IDE/CLI) są śledzone i mają projektową konfigurację Unity MCP oraz wtyczek.
- `.agent-work/` jest ignorowany: podkatalogi scripts, reports, screenshots i tmp. Instrukcje agenta są w śledzonym `AGENTS.md` oraz `.agents/rules/antigravity.md`.
- `Library`, `Temp`, `Logs`, `UserSettings`, wyniki testów i generowane pliki IDE są ignorowane. Pliki rozwiązania i `.csproj` mogą pozostać lokalnie, bo korzysta z nich VS Code; Unity odtwarza je automatycznie.
- `.gitattributes` normalizuje tekst do LF. Sceny, prefaby, materiały, `.asset` i `.meta` pozostają tekstem, a grafika binarna, modele i media korzystają z LFS.
- Reguły LFS obejmują również binarne pliki w embedded Core RP, ponieważ cały pakiet musi być odtwarzalny po sklonowaniu repozytorium.
- Git LFS i sterownik UnityYAMLMerge skonfigurowano lokalnie w tym repozytorium. Nie zmieniono globalnej konfiguracji Git.
- Nie przepisywano historii. Nowy commit zawiera prawidłowe wskaźniki LFS i aktualny zestaw śledzonych plików; wcześniejsze commity zachowują swoją treść.

## Zmiana komputera

Po sklonowaniu użyć Git LFS, otworzyć właściwą wersję Unity, dostosować ścieżki w `.codex/config.toml` i uruchomić `unity vcs merge-setup .`. Repozytorium nie zawiera tokenów Pipeline ani lokalnych ustawień logowania.

## Weryfikacja tego przygotowania

- Konsola Unity: 0 błędów i 0 ostrzeżeń po przygotowaniu sceny i ustawień.
- Testy PlayMode `ScriptableCullingVisibleLightsTests`: 3/3 zaliczone.
- Audyt własnych assetów i ProjectSettings: brak nierozwiązanych GUID-ów; scena nie ma brakujących skryptów.
- `unity vcs doctor`: brak błędów, ostrzeżeń i usterek.
- Historyczne wyniki diagnostyki i robocze skrypty przechowywane lokalnie w `.agent-work/`, poza Git.

## Zasady dalszej pracy

- `Assets/TrafficSim/` jest przestrzenią własnych assetów. Zwykłe katalogi `Scenes`, `Materials` czy `Settings` mogą być również bezpośrednio pod `Assets`; dodatkowy katalog TrafficSim służy organizacji i nie wpływa na build ani wydajność.
- Utrzymujemy obecną strukturę. Ułatwia oddzielenie własnych plików od przyszłych assetów zewnętrznych.
- Własny kod aplikacji i potrzebne testy produktu mogą być śledzone. Jednorazowe skrypty konfiguracyjne, analizy i narzędzia używane tylko przez agenta pozostają w `.agent-work/`.
- Nie dodajemy narzędzi developerskich, pustych szkieletów ani pakietów bez aktualnej potrzeby.
- O zakresie weryfikacji decyduje rodzaj zmiany. Testy uruchomione podczas naprawy były istniejącymi testami Unity; nie utworzono dodatkowych komponentów testowych w `Assets`.
- Hooki Git są standardowymi hookami Git LFS. Nie dodano hooka automatycznie uruchamiającego testy ani skrypty agenta.
