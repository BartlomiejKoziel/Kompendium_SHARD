# P1. Architektura oprogramowania, repozytorium i środowisko

Blok P jest przeznaczony dla osoby, która ma utrzymywać, poprawiać lub rozbudowywać oprogramowanie systemu SHARD. Opisuje budowę kodu w stopniu potrzebnym do bezpiecznego wprowadzania zmian.

## P1.1. Podział oprogramowania na warstwy

Oprogramowanie systemu podzielono na trzy warstwy, z których każda działa na innym urządzeniu. Dzięki temu każdą warstwę można zmieniać i testować osobno, bez znajomości szczegółów pozostałych.

Warstwy systemu:
* Najniższą warstwę tworzy oprogramowanie czterech modułów terenowych na mikrokontrolerach ESP32-S3. Moduły obsługują zagadki i komunikują się wyłącznie radiowo.
* Warstwę pośrednią stanowi bramka Gateway, czyli mikrokontroler ESP32-S3 podłączony do komputera przewodem USB. Bramka tłumaczy pakiety ESP-NOW na linie tekstowe portu szeregowego i odwrotnie.
* Najwyższą warstwą jest aplikacja HERALD na komputerze z systemem Windows. Prowadzi ona grę, wyświetla ekran graczy i udostępnia Mistrzowi Gry panel TRUTHWATCHER oraz bota Telegram.

Powiązania warstw i wątki wykonujące ich kod przedstawiono na Rys. P1.1.

```mermaid
flowchart TB
    MG[Przeglądarka<br/>Mistrza Gry]
    TGA[Aplikacja<br/>Telegram]
    subgraph PC[Komputer PC: aplikacja HERALD]
        WEB[Serwer WWW panelu<br/>TRUTHWATCHER, port 5000]
        TG[TelegramService]
        FAS[TruthwatcherService]
        UI[Wątek interfejsu<br/>MainWindow, IncidentEngine]
        SER[SerialService]
        WEB --> FAS
        TG --> FAS
        FAS -- Dispatcher --> UI
        UI -- rozkazy --> SER
        SER -- ramki, Dispatcher --> UI
    end
    subgraph GW[Bramka Gateway]
        GL[Pętla główna:<br/>parser USB,<br/>tablica węzłów]
    end
    subgraph MOD[Moduły MODULE_01_START–MODULE_04_AI]
        C0[Rdzeń 0:<br/>zadanie radiowe commTask]
        C1[Rdzeń 1:<br/>logika zagadki]
        C0 <-- kolejki --> C1
    end
    MG -- HTTP --> WEB
    TGA <-- Internet --> TG
    SER <-- USB, 115200 baud --> GL
    GL <-- ESP-NOW LR, kanał 1 --> C0
```
Rys. P1.1. Warstwy oprogramowania systemu SHARD i wątki wykonujące ich kod
Źródło: opracowanie własne.

Podział ten wyznacza granice odpowiedzialności:
* Moduły nie znają scenariusza ani przebiegu misji. Wykonują jedynie rozkazy, takie jak `START` i `RESET`, oraz zgłaszają zdarzenia, takie jak `SOLVED`.
* Bramka nie interpretuje treści komunikatów, a jedynie prowadzi tablicę znanych węzłów i pośredniczy w komunikacji.
* Cały stan gry, czyli punkty wytrzymałości, bieżąca awaria i lista naprawionych stacji, znajduje się w aplikacji HERALD.

Skoro stan gry jest w jednym miejscu, restart modułu lub bramki nie niszczy przebiegu misji, a zmiana zasad gry nie wymaga wgrywania oprogramowania do mikrokontrolerów.

## P1.2. Wzorce projektowe w kodzie

Wzorce projektowe porządkują kod tak, aby każdą jego część dało się zmienić bez naruszania pozostałych. Część z nich zastosowano w postaci uproszczonej, odpowiedniej dla małego systemu wbudowanego.

Najważniejsze klasy wszystkich trzech warstw, powiązania między nimi oraz realizowane wzorce przedstawiono na diagramie UML na Rys. P1.2. Diagram pomija klasy pomocnicze, widżety niepowiązane ze stacjami oraz część zdarzeń silnika gry.

![Diagram klas systemu SHARD](rysunki/klasy.png)
Rys. P1.2. Diagram klas systemu SHARD z zaznaczonymi wzorcami projektowymi
Źródło: opracowanie własne.

Zastosowane wzorce i ich miejsce w kodzie zestawiono w Tabeli P1.1.

Tabela P1.1. Wzorce projektowe w systemie SHARD
| Wzorzec | Miejsce w kodzie | Rola |
| :--- | :--- | :--- |
| Metoda szablonowa | `ShardModule` i klasy pochodne | Klasa bazowa definiuje cykl życia modułu, a klasy `StartupModule`, `PotenModule`, `SwitchModule` i `AiModule` uzupełniają tylko logikę zagadki. |
| Strategia | `CommsManager` | Polityka ponawiania transmisji zależy od wagi danych, osobna dla statusów i dla zdarzeń. |
| Polecenie | `CommandManager` | Rejestr wiąże nazwy rozkazów radiowych z funkcjami ich obsługi. |
| Adapter | `Gateway` | Bramka tłumaczy linie tekstu z USB na pakiety ESP-NOW i odwrotnie. |
| Obserwator | `SerialService`, `IncidentEngine`, `TruthwatcherService` | Ramki z bramki trafiają do okna głównego i testu Pre-Flight, zdarzenia gry do okna i bota Telegram, a wiadomości czatu do bota, wszystko przez zdarzenia języka C#. |
| Fasada | `TruthwatcherService` | Panel WWW i bot sterują grą przez jeden wspólny interfejs. |

Źródło: opracowanie własne.

Maszyny stanów zrealizowano typami wyliczeniowymi i instrukcją wyboru, a nie osobnymi klasami stanów. Przy trzech stanach modułu i czterech fazach sesji takie rozwiązanie jest czytelniejsze i nie wymaga dynamicznego przydziału pamięci.

Cała obsługa portu COM, czyli wyszukiwanie bramki, ponowne łączenie i potwierdzenia rozkazów, jest zamknięta w klasie `SerialService`. Pozostałe klasy korzystają głównie z metody `SendCommand` i zdarzenia `OnMessageReceived`, a okno, fasada i test Pre-Flight używają także metod łączenia z portem. Klasy te zależą od `SerialService` bezpośrednio, a nie od interfejsu, dlatego zmiana medium transmisji, np. z USB na sieć IP, wymaga napisania klasy o tym samym publicznym API albo wydzielenia wspólnego interfejsu.

## P1.3. Zasady obowiązujące przy zmianach

Z architektury wynikają cztery zasady, których naruszenie prowadziło w trakcie prac do trudnych do wykrycia błędów:
1. Funkcje zwrotne radia `onDataRecv` i `onDataSent` działają w kontekście sterownika Wi-Fi, dlatego mogą jedynie kopiować dane do kolejki lub ustawiać flagę. Nie wolno w nich pisać na port szeregowy ani sterować peryferiami, a całą reakcję na pakiet należy umieścić w pętli głównej modułu.
2. W aplikacji HERALD każda zmiana stanu gry i interfejsu odbywa się w wątku interfejsu. Kod z innych wątków przechodzi do niego przez `Dispatcher.Invoke` lub `Dispatcher.InvokeAsync`, więc każda nowa funkcja prezentująca telemetrię musi jawnie korzystać z dyspozytora WPF.
3. Identyfikatory modułów, np. `MODULE_03_SW`, występują w wielu miejscach naraz: w konstruktorze klasy modułu, w plikach scenariuszy, w słowniku `_stationWidgets` i literałach okna głównego, we właściwości `StationId` widżetów, w tablicach `TrackedModules` i `moduleIds` oraz w panelu WWW. Zmiana identyfikatora wymaga poprawienia wszystkich tych miejsc, których pełną listę podaje P6.3.
4. Rozkaz wysłany z domyślnym parametrem `requireAck = true` wymaga, aby moduł po jego wykonaniu odesłał ramkę `ACK:<ROZKAZ>`. W przeciwnym razie aplikacja ponowi rozkaz trzy razy, a w dzienniku pojawi się komunikat o braku potwierdzenia. Nowy rozkaz w C# wymaga więc zawsze obsługi potwierdzenia w `CommandManager` na mikrokontrolerze.

## P1.4. Mapa repozytorium

Repozytorium zawiera kod wszystkich trzech warstw, model obudowy bramki i dokumentację. Znaczenie katalogów zestawiono w Tabeli P1.2.

Tabela P1.2. Zawartość repozytorium systemu SHARD
| Ścieżka | Zawartość |
| :--- | :--- |
| `Firmware/Gateway` | Oprogramowanie bramki Gateway. |
| `Firmware/Module_01_Startup`..`Module_04_AI` | Oprogramowanie modułów MODULE_01_START–MODULE_04_AI. |
| `Firmware/shared_lib/ShardCore` | Wspólna biblioteka modułów: stany, radio, rozkazy. |
| `HERALD/Services` | Usługi: silnik gry, łącze USB, panel MG, bot Telegram. |
| `HERALD/Models` | Klasy odwzorowujące plik scenariusza i stan panelu. |
| `HERALD/Widgets` | Widżety ekranu graczy (XAML i C#). |
| `HERALD/Scenarios` | Pliki scenariuszy LIGHTWEAVE i wzór scenariusza. |
| `HERALD/wwwroot` | Panel TRUTHWATCHER. |
| `Obudowy/Gateway` | Model OpenSCAD i pliki STL obudowy bramki Gateway. |
| `Documentation` | Kompendium (PDF i źródła w Markdown), zdjęcia urządzeń i zrzuty ekranu. |

Źródło: opracowanie własne.

Plik `HERALD/telegram_config.json` z tokenem bota nie jest przechowywany w repozytorium, ponieważ token jest poufny. Jego wzorem jest plik `telegram_config.example.json`, który przed pierwszym uruchomieniem aplikacji należy uzupełnić i zapisać pod nazwą `telegram_config.json`. Bez tego pliku bot Telegram nie działa.

## P1.5. Narzędzia i budowanie

Do pracy nad całym systemem wystarcza komputer z systemem Windows 11 i trzema narzędziami:
* programem Visual Studio Code,
* rozszerzeniem PlatformIO IDE,
* zestawem .NET 10 SDK.

Każde z pięciu urządzeń ma osobny projekt PlatformIO. Plik `platformio.ini` każdego projektu zawiera:
* model mikrokontrolera `esp32-s3-devkitc-1` i framework Arduino,
* taktowanie `board_build.f_cpu = 80000000L`,
* flagi `ARDUINO_USB_MODE=1` i `ARDUINO_USB_CDC_ON_BOOT=1`, które kierują obiekt `Serial` na wbudowany interfejs USB.

Projekty modułów dołączają bibliotekę `ShardCore` kluczem `lib_extra_dirs = ../shared_lib`. Moduły MODULE_02_POTEN–MODULE_04_AI korzystają także z biblioteki Adafruit NeoPixel, a moduł MODULE_04_AI dodatkowo z biblioteki `smougenot/TM1637`. Wersje platformy i bibliotek są przypięte na stałe (P7.3).

### P1.5.1. Programowanie bramki i modułów terenowych

Wgranie oprogramowania do bramki lub modułu przebiega w dwóch krokach:
1. Podłączyć płytkę do komputera lewym złączem USB-C, patrząc od strony portów.
2. W katalogu projektu danego urządzenia, np. `Firmware/Gateway`, wykonać w terminalu polecenie `pio run -t upload`. Opcjonalnie można uruchomić `pio device monitor`, aby sprawdzić komunikaty startowe.

Po wymianie płytki bramki jej nowy adres MAC trzeba dodatkowo wpisać do oprogramowania wszystkich czterech modułów (P6.4).

Nieudane wgrywanie zwykle oznacza, że mikrokontroler nie wszedł w tryb bootloadera. Wtedy należy:
1. Odłączyć przewód USB.
2. Przytrzymać przycisk `BOOT` i, nie puszczając go, podłączyć przewód USB.
3. Zwolnić przycisk `BOOT` i ponownie wgrać program.

### P1.5.2. Budowanie aplikacji HERALD

Zbudowanie i uruchomienie aplikacji przebiega w trzech krokach:
1. Upewnić się, że plik `HERALD/telegram_config.json` istnieje i zawiera właściwy token bota (P1.4).
2. W katalogu `HERALD` zbudować aplikację poleceniem `dotnet build`.
3. Uruchomić aplikację poleceniem `dotnet run`.
