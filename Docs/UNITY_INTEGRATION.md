# Unity / Codex i Antigravity — konfiguracja i poprawka zgodności

Sprawdzone 2026-10-26 (zaktualizowane 2026-11-05 pod `agy-tests` i `6000.7.0b8`):

- Unity Editor: `6000.7.0b8` (`0bc2e945afca`, wcześniej `6000.7.0b5`).
- Unity CLI: `1.0.0-beta.16`.
- Oficjalny plugin agentowy (`unity@unity-agent-plugin` / Antigravity `unity`): `0.1.8-beta`.
- Unity Pipeline: `com.unity.pipeline@0.10.0-exp.1` (wcześniej `0.9.1-exp.1`).
- URP i SRP Core: `17.7.0` (`builtin` z edytora `6000.7.0b8`).

## Zasięg konfiguracji

`.codex/config.toml` w tym projekcie włącza oficjalny serwer `unity` przez stdio, z argumentem `--project-path` wskazującym TrafficSim. Plugin jest włączony w konfiguracji projektu. W sprawdzonej konfiguracji użytkownika plugin i stary serwer `unityMCP` są wyłączone.

Dla Antigravity IDE / 2.0 / CLI (`agy`) katalog `.agents/` w repozytorium śledzi analogiczną konfigurację projektu:

- `.agents/plugins.json` wskazuje wtyczki projektu (`unity` oraz `context7` z `~/.gemini/config/plugins`).
- `.agents/mcp_config.json` oraz lokalna paczka `.agents/plugins/trafficsim-unity/` przechowują przypiętą konfigurację serwera `unity` (`unity.exe mcp --project-path <PATH_TO_TRAFFICSIM>`). Gdy serwer `unity` jest już aktywny w globalnym `~/.gemini/config/mcp_config.json`, lokalna paczka `trafficsim-unity` pozostaje domyślnie wyłączona (`"disabled": true`), aby uniknąć kolizji nazw serwerów MCP.
- `.agents/rules/antigravity.md` opisuje reguły pracy w Antigravity (korzystanie z bezpośrednich narzędzi MCP `unity` oraz granice piaskownicy terminala Windows).
- `.agents/skills/unity-pipeline/SKILL.md` oraz `.agents/skills/trafficsim-workflow/SKILL.md` dostarczają skille projektowe dla pracy z serwerem MCP/Pipeline oraz architekturą i procesem weryfikacji TrafficSim.
- Rozmiar `AGENTS.md` utrzymujemy poniżej limitu 24 000 bajtów na plik reguł w Antigravity, aby końcowe sekcje (`## Efficient investigation and tool output` oraz `## Git and verification`) nie były obcinane.

Na wyraźne polecenie użytkownika serwer w Codex ma projektowe `default_tools_approval_mode = "approve"`: wszystkie jego narzędzia mają stałą zgodę w tym projekcie. Nie zmieniono globalnej polityki zgód ani ustawień innych serwerów. Nowa sesja Codex lub Antigravity w zaufanym TrafficSim wczyta tę konfigurację.

Pliki projektu zawierają ścieżki właściwe dla tego komputera. Na innym komputerze trzeba dostosować ścieżkę do `unity.exe` oraz ścieżkę projektu.

## Poprawka UUM-154795

Zainstalowany w Unity 6.7 beta 5 SRP Core 17.7.0 odwołuje się do `Unity.Pipeline`, lecz jego adapter Render Graph używa atrybutów `CliCommand` i `CliArg`, przeniesionych w Pipeline 0.8 do osobnego assembly `Unity.Pipeline.Attributes`.

Skutek: 94 błędy kompilacji CS0246 w `RenderGraphDebugCLI.cs` po dodaniu Pipeline 0.9.1. Działające połączenie Pipeline nie dowodzi poprawnej kompilacji całego projektu: jego wcześniej załadowane assembly mogło nadal odpowiadać.

Trwała poprawka projektu:

1. Pakiet Core RP 17.7.0 skopiowano bez zmiany jego źródeł do `Packages/com.unity.render-pipelines.core` jako pakiet embedded.
2. Do tablicy `references` w `Editor/CLI/Unity.RenderPipelines.Core.Editor.CLI.asmdef` dodano `Unity.Pipeline.Attributes`.
3. W teście `Tests/Runtime/ScriptableCullingVisibleLightsTests.cs` zastąpiono przestarzałe wywołanie `FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)` aktualnym `FindObjectsByType<Light>(FindObjectsInactive.Include)`. Nadal uwzględnia nieaktywne obiekty i nie wymaga sortowania; nie wyłączono ostrzeżeń ani testu.
4. Pozostałe pliki zachowują treść oryginalnego pakietu. Nie zmodyfikowano pakietu w `Library/PackageCache`.

Embedded package ma pierwszeństwo przed wersją dostarczoną z edytorem. Jego pełną zawartość, wraz z plikami `.meta` i licencją, należy przechowywać w repozytorium; dodaje około 61 MB. Samo zachowanie zmienionego asmdef bez pozostałych plików nie wystarcza.

Po aktualizacji Unity do `6000.7.0b8` wbudowany pakiet `com.unity.render-pipelines.core@17.7.0` zawiera już w `Editor/CLI/Unity.RenderPipelines.Core.Editor.CLI.asmdef` referencję `Unity.Pipeline.Attributes` oraz nowe typy `IUpscaler` wymagane przez URP z `6000.7.0b8`. Zgodnie z powyższą procedurą usunięto lokalną kopię `Packages/com.unity.render-pipelines.core`, wykonano `package_resolve` i potwierdzono czystą kompilację (0 błędów, 0 ostrzeżeń) oraz rejestrację poleceń `render_graph`. W `BuildThumbnailCache.cs` uporządkowano też cykl życia `PreviewRenderUtility` i kontrolę `ShaderUtil.anythingCompiling`, eliminując ostrzeżenia `TextureImporter` przy odświeżaniu miniatur.

Źródła:

- [UUM-154795 — błąd zgodności URP i Pipeline](https://issuetracker.unity.com/issues/25453/the-type-or-namespace-name-clicommandattribute-could-not-be-found-errors-are-thrown-and-project-does-not-compile-when-comunitypipeline-is-installed-in-a-urp-project)
- [Unity Pipeline 0.8: przeniesienie atrybutów i poprawka asmdef](https://discussions.unity.com/t/unity-pipeline-package-0-8-0-exp-1-is-available-now/1737832)
- [Unity: embedded packages](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/dependencies-lp/upm-embed)

## Kontrola po zmianach

Uruchamiać w katalogu projektu:

```powershell
unity status --project-path '<PATH_TO_TRAFFICSIM>' --format json
unity pipeline list --format json
unity command console status --project-path '<PATH_TO_TRAFFICSIM>' --format json
```

Sprawdzać `compilationFailed`, stan zakończenia rekompilacji i rzeczywiste błędy konsoli, nie tylko stan `ready` serwera. Starych wpisów w buforze logów nie utożsamiać z nowym błędem kompilacji. Nie kasować logów zamiast naprawiać ich przyczynę.

Wynik weryfikacji naprawy:

- Świeża rekompilacja: `completed`, `failed=false`, `errors=[]`, `compilationFailed=false`.
- Pierwsza weryfikacja: 0 błędów i 2 ostrzeżenia CS0618 w dostarczonym przez Unity teście `ScriptableCullingVisibleLightsTests.cs`. Następnie źródło ostrzeżeń poprawiono przez migrację do aktualnego API.
- Weryfikacja po migracji API: świeża rekompilacja `completed`, `failed=false`, `compilationFailed=false`; rzeczywista konsola 0 błędów i 0 ostrzeżeń. Nie zastosowano `#pragma warning disable`, filtrów ani czyszczenia konsoli.
- Uruchomiono istniejącą klasę `ScriptableCullingVisibleLightsTests` w PlayMode: 3 testy, wszystkie zaliczone, bez pominięć. Filtr EditMode nie zawiera tej klasy (0 testów); weryfikacja zachowania pochodzi z właściwego przebiegu PlayMode.
- Zarejestrowane wszystkie 16 poleceń adaptera Render Graph.
- Bezpośrednie wywołanie MCP `get_hierarchy` poprawnie odczytało `SampleScene`; scena nie została zmodyfikowana (`isDirty=false`).
- Porównano zawartość pakietu z 3208 plikami oryginału dostarczonego z tym edytorem. Lokalne poprawki obejmują referencję w asmdef i migrację jednego wywołania w teście. Metadane `package.json` przywrócono do oryginału edytora, bez technicznego pola `_fingerprint` dodanego przez cache.

Historyczny bufor Pipeline zawiera również przejściowe błędy importu shaderów powstałe podczas przenoszenia pakietu. Po uzupełnieniu wszystkich plików i odświeżeniu AssetDatabase zniknęły z rzeczywistej konsoli. Nie usuwano logów w celu uzyskania wyniku 0 błędów.

## Play Mode i zmiany skryptów — UUM-154172

Podczas weryfikacji E1 zmieniono plik testu C# w trakcie Play Mode. Przy wyjściu, z odroczoną rekompilacją, Unity `6000.7.0b5` zgłosiło `Mismatched state in DefaultScenario, was Stopping but expected Idle`. Kompilacja projektu zakończyła się poprawnie, a testy i operacje sesji przeszły. Stos asercji wskazuje `Unity.PlayMode.Editor.DefaultScenario`, bez kodu aplikacji.

To odpowiada [UUM-154172](https://issuetracker.unity.com/issues/25291/mismatch-state-in-defaultscenario-error-is-thrown-when-exiting-play-mode-with-a-modified-script-and-recompile-after-finished-playing-enabled) i [UUM-148454](https://issuetracker.unity.com/issues/23762/mismatched-state-in-defaultscenario-tried-to-enter-editmodescope-and-lifecycle-error-occur-when-exiting-play-mode-with-a-modified-script-and-recompile-after-finished-playing-enabled). Nie zmieniano źródeł edytora ani globalnych preferencji, nie kasowano komunikatu. Przed zmianą C# należy zakończyć Play Mode; ponowny cykl bez zmieniania skryptów podczas gry zakończył się bez nowych błędów, a końcowa konsola miała 0 błędów i 0 ostrzeżeń. Historyczny wpis pozostał w buforze Pipeline. Unity opisuje również obejście przez preferencję „Recompile And Continue Playing”, ale nie włączamy jej globalnie w ramach tego projektu.
