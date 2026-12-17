# P5. Format scenariusza LIGHTWEAVE

Plik scenariusza oddziela fabułę i parametry rozgrywki od kodu. Dzięki temu Mistrz Gry może przygotować nową grę, np. o innej tematyce lub z innymi czasami napraw, bez programowania. Ten blok opisuje budowę pliku i jest punktem odniesienia dla programisty, który dodaje nowe pole scenariusza. Poradnik pisania scenariuszy dla Mistrza Gry zawiera Podręcznik Mistrza Gry.

## P5.1. Wczytywanie scenariusza

Scenariusze są plikami JSON w katalogu `HERALD/Scenarios`. Klasa `ScenarioDeserializer` wczytuje je do obiektu `ScenarioConfig` według następujących zasad:
* Klucze zapisuje się w stylu `snake_case`, np. `header_title`.
* Parser dopuszcza komentarze i przecinek po ostatnim elemencie listy.
* Pole pominięte w pliku zachowuje wartość domyślną z klasy modelu.
* Plik wzorcowy `scenario_template.json` nie jest pokazywany na liście scenariuszy.

## P5.2. Pola scenariusza

Najważniejsze pola scenariusza zestawiono w Tabeli P5.1.

Tabela P5.1. Pola pliku scenariusza LIGHTWEAVE
| Klucz | Wartość domyślna | Znaczenie |
| :--- | :--- | :--- |
| `scenario_id`, `game_mode` | `""`, `"INCIDENT_SIMULATOR"` | Identyfikator i tryb gry, pola wyłącznie opisowe, nieużywane w kodzie. |
| `header_title` | `"ARES-OS // BRIDGE COMMAND"` | Tytuł ekranu graczy i panelu. |
| `startup_message` | `""` | Komunikat po uzbrojeniu sesji. |
| `mission_start_message` | `""` | Komunikat po starcie misji. |
| `console_title`, `sender_name` | `"TERMINAL // LOGI OPERACYJNE"`, `"MISTRZ GRY"` | Tytuł konsoli i podpis wiadomości MG. |
| `vitals.hull_label`, `vitals.initial_hull_hp` | `"PASEK ŻYCIA STATKU"`, `100` | Pasek kadłuba. |
| `vitals.subsystems[]` | pusta lista | Trzy paski: `station_id`, `label`, `initial_hp`. |
| `stations[]` | pusta lista | `station_id`, `title`, `system_id_label`, słownik `texts`. |
| `game_over.*` | teksty domyślne | Napisy ekranu porażki i trzy powody `reason_*`. |
| `incident_generator.min_interval_minutes`, `max_interval_minutes` | `15`, `25` | Odstęp między awariami w minutach. |
| `incident_generator.min_interval_seconds`, `max_interval_seconds` | `0`, `0` | Odstęp w sekundach, nadrzędny, gdy minimum jest większe od zera. |
| `incident_generator.panic_mode_seconds` | `60` | Czas przed końcem naprawy, w którym alarm wraca. |
| `incident_generator.default_repair_time_seconds`, `default_penalty_hull_hp`, `default_penalty_subsystem_hp` | `600`, `10`, `25` | Pola zapasowe w `IncidentGeneratorConfig`; silnik używa wartości domyślnych bezpośrednio z klasy `Incident`. |
| `incidents[].target_station` | `""` | Moduł MODULE_02_POTEN, MODULE_03_SW lub MODULE_04_AI, na którym trwa awaria. |
| `incidents[].id`, `alarm_title`, `terminal_alert` | `""` | Identyfikator, nazwa i opis fabularny awarii. |
| `incidents[].repair_time_seconds` | `600` | Czas na naprawę. |
| `incidents[].penalty_hull_hp`, `penalty_subsystem_hp` | `10`, `25` | Ubytek wytrzymałości przy nienaprawionej awarii. |

Źródło: opracowanie własne.

## P5.3. Napisy widżetów

Słownik `texts` w obiekcie stacji pozwala podmienić napisy na widżecie. Obsługiwane klucze oraz znaczniki, które widżet zastępuje bieżącymi wartościami, zestawiono w Tabeli M6.2. Klucze są określone w kodzie każdego widżetu, a klucz pominięty zachowuje napis domyślny.

Programista zmieniający widżety powinien pamiętać o dwóch szczegółach:
* Widżet modułu MODULE_02_POTEN wyświetla osie X i Z odwrócone, czyli znaczniki `{x}` i `{z}` pokazują wartości `100 - x` i `100 - z` względem ramki `POS`.
* Widżet modułu MODULE_03_SW nie wyświetla pola `system_id_label` ani kluczy `energy_label`, `rails_wait` i `rails_live` ze znacznikami od `{a}` do `{f}`, więc zmiana tych napisów nie ma widocznego skutku.

Pole `widget` w obiekcie stacji ma charakter wyłącznie opisowy. Układ ekranu graczy jest stały, a przypisanie widżetów do modułów wynika z kodu okna głównego (P3.1).
