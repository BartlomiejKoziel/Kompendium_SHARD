# P6. Modyfikacje i rozbudowa

Ten blok jest praktycznym przewodnikiem po najczęstszych zmianach w systemie, uporządkowanych od najprostszych do najbardziej złożonych. Wskazuje konkretne pliki, stałe i metody, dzięki czemu programista nie musi samodzielnie śledzić zależności w kodzie.

Zmiany fabularne, czasy napraw i wielkości kar ustawia się w pliku scenariusza bez programowania (P5). Zmiany opisane poniżej wymagają natomiast edycji kodu i ponownego zbudowania oprogramowania.

Po każdej zmianie w oprogramowaniu modułów należy wykonać dwa kroki:
1. Wgrać oprogramowanie do każdego zmienionego modułu.
2. Przeprowadzić próbną misję na scenariuszu `debug_scenario.json`, w którym odstępy między awariami są krótkie.

## P6.1. Zmiana parametrów zagadek

Parametry zagadek są zapisane w pliku `main.cpp` danego modułu (P2.3), więc ich zmiana wymaga wgrania oprogramowania tylko do tego modułu.

### P6.1.1. Moduł MODULE_02_POTEN

Trudność radaru regulują dwa parametry:
* Zwiększenie stałej `WIN_THRESHOLD` poszerza margines trafienia, przez co gra staje się łatwiejsza.
* Zmniejszenie minimalnej odległości celu, wynoszącej 35 jednostek, skraca drogę, którą gracz musi pokonać.

### P6.1.2. Moduł MODULE_03_SW

Liczbę hebelków do przestawienia ustala wywołanie `random(3, 5)`, którego drugi argument jest wyłączny, dlatego losowana jest wartość 3 lub 4.

Zmiana masek w tablicy `SWITCH_MASKS` wymaga zachowania ich liniowej niezależności, ponieważ inaczej zagadka może mieć kilka rozwiązań albo żadnego. Najprościej zapewnić ją tak, jak w obecnych maskach, czyli aby najmłodszy ustawiony bit każdej maski nie występował w żadnej z masek późniejszych (P2.3.3).

Zmiana rozmiaru zagadki obejmuje kilka miejsc naraz:
* Zmiana liczby diod wymaga zmiany stałych `NUM_LEDS` i `ALL_LEDS_ON` oraz masek. Maski są typu `uint16_t`, dlatego pasek może mieć najwyżej 16 diod.
* Zmiana liczby hebelków wymaga zmiany stałej `NUM_SWITCHES`, tablicy `SWITCH_PINS` i masek, a także długości ramki `SW`. Widżet `PowerGridWidget` ma na sztywno sześć wskaźników `Sw1`–`Sw6` w plikach XAML i C# oraz warunek `payload.Length >= 9` i wywołanie `Substring(3, 6)`. Ramkę `SW` rozbiera też panel w pliku `wwwroot/app.js`.

### P6.1.3. Moduł MODULE_04_AI

Zmiana stałej `STREAK_TARGET` wymaga poprawienia kilku dodatkowych miejsc, w których długość serii 6 jest wpisana na sztywno:
* metody wyświetlania postępów na paskach LED `updateProgressStrips`, która zakłada progi 2, 4 i 6,
* widżetu `CommsWidget`: tekstów domyślnych, metody `UpdateStreakVisuals` (dzielenie przez 6 i napis `SERIA {streak}/6`), gałęzi obsługi `SOLVED` oraz sześciu segmentów `Seg1`–`Seg6` w pliku XAML,
* pliku `wwwroot/app.js`, który wyświetla serię jako `/6`,
* zakresu ramki `STREAK` w Tabeli P4.2.

Nową regułę zagadki dodaje się w trzech krokach:
1. Napisać kolejną funkcję generującą, która gwarantuje dokładnie jedną poprawną odpowiedź.
2. Dodać nową gałąź w metodzie `generatePuzzle`, ustawiającą nazwę reguły w zmiennej `_currentRule`, i zwiększyć zakres losowania `random(0, 4)` w metodach `onEnterPlaying` i `onReset`.
3. Dopisać tłumaczenie nazwy reguły w funkcji formatującej w pliku `wwwroot/app.js`, inaczej panel pokaże Mistrzowi Gry surową nazwę z ramki `PUZ`.

## P6.2. Nowy rozkaz sieciowy

Nowy rozkaz pozwala aplikacji HERALD sterować dodatkową funkcją modułu. Dzięki rejestrowi rozkazów (P2.1.3) nie wymaga to zmian w bibliotece ShardCore.

Dodanie rozkazu przebiega w czterech krokach:
1. W metodzie `onInit` modułu zarejestrować rozkaz wywołaniem `_cmdMgr.registerCommand("NAZWA", [this](const String &args) { ... });`, a na końcu funkcji obsługi odesłać potwierdzenie `_comms.sendEvent("ACK:NAZWA")`. Wcześniej sprawdzić, czy w rejestrze jest wolne miejsce. Rozkaz z argumentami wymaga potwierdzenia z pełnym tekstem rozkazu, np. `ACK:NAZWA:50:20`, ponieważ HERALD czeka na `ACK` dokładnie dla tego tekstu, który wysłał.
2. W aplikacji HERALD wysłać rozkaz wywołaniem `_serialService.SendCommand("<ID>", "NAZWA")`. Rozkaz bez potwierdzenia wymaga dodatkowego argumentu `requireAck: false`.
3. Jeżeli moduł ma odpowiadać nową ramką, dopisać jej obsługę w metodzie `MainWindow.HandleModuleFrame` albo w metodzie `UpdateTelemetry` widżetu stacji (P3.1).
4. Dopisać rozkaz i ramkę do Tabel P4.1 i P4.2.

Bramka przekazuje dowolny tekst bez interpretacji, więc nie wymaga zmian. Warunkiem jest, aby rozkaz wraz z identyfikatorem mieścił się w linii o długości 160 znaków, a treść w polu o długości 199 znaków.

## P6.3. Nowy moduł M05

Nowy moduł tworzy się na wzór istniejącego, ponieważ cała komunikacja i maszyna stanów są już zaimplementowane w klasie `ShardModule`.

### P6.3.1. Oprogramowanie mikrokontrolera

Utworzenie oprogramowania modułu przebiega w czterech krokach:
1. Skopiować katalog jednego z modułów, np. `Firmware/Module_03_Switch`, pod nową nazwą.
2. W pliku `main.cpp` napisać klasę pochodną od `ShardModule` z metodami `onInit` i `onUpdatePlaying`, w której rozwiązanie zagadki kończy się wywołaniem `solve()`.
3. Nadać modułowi unikalny identyfikator o długości najwyżej 15 znaków, np. `MODULE_05_XYZ`.
4. Upewnić się, że tablica `GATEWAY_MAC` zawiera adres bramki.

Bramka nie wymaga zmian, ponieważ rejestruje nowy moduł automatycznie po pierwszym pakiecie. Limit wynosi 10 modułów.

### P6.3.2. Aplikacja HERALD

Listy modułów są wpisane w aplikacji w kilku miejscach, a nowy identyfikator trzeba dopisać do każdego z nich:
* tablica `TrackedModules` w klasie `PreFlightService`,
* tablica `moduleIds` w metodzie budującej stan panelu w klasie `TruthwatcherService`,
* słownik modułów w pliku `wwwroot/app.js` wraz z kafelkiem w pliku `index.html`.

Na ekranie graczy (P3.8) nowy moduł wymaga trzech kroków:
1. Utworzyć widżet implementujący interfejs `IWidget`.
2. Umieścić widżet w siatce pliku `MainWindow.xaml`.
3. Przypisać widżet do identyfikatora modułu w słowniku `_stationWidgets` w konstruktorze okna głównego.

Moduł staje się celem awarii po wpisaniu go w polu `target_station` scenariusza. Pasek wytrzymałości można mu przypisać tylko zamiast jednego z istniejących, ponieważ widżet `TopVitalsWidget` obsługuje dokładnie trzy paski podsystemów.

## P6.4. Wymiana płytki bramki i zmiana kanału radiowego

Adres MAC bramki jest wpisany na stałe w tablicy `GATEWAY_MAC` w plikach `main.cpp` wszystkich czterech modułów. Wymiana płytki bramki przebiega więc w czterech krokach:
1. Wgrać do nowej płytki oprogramowanie z katalogu `Firmware/Gateway`.
2. Odczytać nowy adres z linii `[GATEWAY] Gotowy! MAC:` w monitorze portu szeregowego.
3. Wpisać ten adres do tablicy `GATEWAY_MAC` w każdym module.
4. Wgrać oprogramowanie do wszystkich modułów.

Zmiana kanału radiowego wymaga zmiany wartości 1 w dwóch miejscach:
* w wywołaniach `esp_wifi_set_channel`,
* w polu `channel` struktur `esp_now_peer_info_t` w klasie `CommsManager` i w bramce.

Zmianę należy wprowadzić jednocześnie we wszystkich pięciu urządzeniach, ponieważ moduł i bramka na różnych kanałach nie usłyszą się nawzajem.

## P6.5. Wygląd ekranu i dźwięki

Wygląd kafelków jest zapisany w plikach XAML w katalogu `HERALD/Widgets`, a ich zachowanie w odpowiadających im plikach C# (P3.8). Napisy można zmienić bez programowania przez słownik `texts` scenariusza (P5), natomiast kolory, czcionki i układ wymagają edycji plików XAML.

Klasa `AudioService` odtwarza obecnie wyłącznie dźwięki systemowe Windows. Pliki `alarm_siren.mp3` i `panic_siren.mp3` z katalogu `HERALD/Assets/Audio` nie są używane.

Wprowadzenie własnych dźwięków przebiega w dwóch krokach:
1. W metodach `PlayAlarm`, `PlayPanic`, `PlaySuccess`, `PlayFailure` i `PlayClick` zastąpić wywołania `SystemSounds` odtwarzaniem pliku, np. za pomocą klasy `MediaPlayer`.
2. Dodać pliki dźwiękowe do projektu z opcją kopiowania do katalogu wynikowego.
