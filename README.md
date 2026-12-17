# SHARD – system rozproszonych urządzeń interaktywnych do gier terenowych

*Distributed system of interactive devices for outdoor games*

Projekt inżynierski, Akademia Górniczo-Hutnicza im. Stanisława Staszica w Krakowie.
Autor: Bartłomiej Kozieł. Promotor: dr inż. Marek Frankowski.

SHARD prowadzi grę terenową w czasie rzeczywistym. Gracze utrzymują sprawność wirtualnego obiektu, na przykład statku kosmicznego, w którym co jakiś czas dochodzi do awarii podsystemów. Każdą awarię naprawia się, rozwiązując zagadkę na jednej z bezprzewodowych skrzynek rozstawionych w terenie. Mistrz Gry obserwuje grę i nią steruje z telefonu lub laptopa.

![Moduły terenowe](Documentation/Zdjecia/obudowa_module_03_sw.jpg)

## Elementy systemu

| Element | Opis |
| :--- | :--- |
| Moduły terenowe `MODULE_01_START`–`MODULE_04_AI` | Skrzynki z mikrokontrolerem ESP32-S3: moduł startowy z kluczykiem i kogutami oraz trzy moduły z zagadkami. |
| Bramka `Gateway` | ESP32-S3 podłączony do komputera przez USB; przekazuje rozkazy i meldunki przez radio ESP-NOW Long Range. |
| Aplikacja `HERALD` | Aplikacja WPF (.NET 10) z silnikiem gry i ekranem graczy. |
| Panel `TRUTHWATCHER` | Panel Mistrza Gry w przeglądarce, wbudowany w aplikację HERALD (port 5000). |
| Bot Telegram | Powiadomienia o awariach i sterowanie grą z komunikatora. |
| Scenariusze `LIGHTWEAVE` | Pliki JSON z fabułą, napisami i parametrami awarii. |

## Struktura repozytorium

```text
SHARD/
├── Firmware/
│   ├── Gateway/               bramka radiowa USB <-> ESP-NOW
│   ├── Module_01_Startup/     moduł startowy (kluczyk, przycisk, koguty 12 V)
│   ├── Module_02_Poten/       moduł kalibracji współrzędnych (enkodery, suwak)
│   ├── Module_03_Switch/      moduł przełączników logicznych XOR
│   ├── Module_04_AI/          moduł rdzenia SI (wyświetlacze TM1637)
│   └── shared_lib/ShardCore/  wspólna biblioteka modułów (stany, radio, rozkazy)
├── HERALD/                    aplikacja centralna, panel TRUTHWATCHER, bot Telegram
│   └── Scenarios/             scenariusze gry
├── Obudowy/Gateway/           model OpenSCAD i pliki STL obudowy bramki
└── Documentation/
    ├── Kompendium_SHARD.pdf   pełna dokumentacja systemu
    ├── Kompendium/            treść kompendium w Markdown
    ├── Zdjecia/               zdjęcia obudów i wnętrz urządzeń
    └── Zrzuty_ekranu/         panel TRUTHWATCHER, ekran graczy, bot Telegram
```

## Uruchomienie

### Aplikacja HERALD

Wymagany jest system Windows i .NET 10 SDK.

1. Skopiuj `HERALD/telegram_config.example.json` jako `HERALD/telegram_config.json` i wpisz token bota. Bez tego pliku aplikacja działa, ale bot Telegram jest wyłączony.
2. Uruchom aplikację:

   ```powershell
   cd HERALD
   dotnet run
   ```

3. Otwórz panel Mistrza Gry pod adresem `http://localhost:5000`. Z telefonu użyj adresu komputera w sieci lokalnej, który aplikacja wyświetla na ekranie startowym.

### Oprogramowanie bramki i modułów

Wymagane jest PlatformIO (np. rozszerzenie PlatformIO IDE do Visual Studio Code). Każde urządzenie ma osobny projekt:

```powershell
cd Firmware/Module_01_Startup
pio run -t upload
```

Płytkę podłącza się lewym złączem USB-C, patrząc od strony portów.

## Dokumentacja

Pełna dokumentacja jest w pliku [Kompendium_SHARD.pdf](Documentation/Kompendium_SHARD.pdf). Kompendium składa się z trzech części:

- **S – Poradnik Serwisanta:** budowa, zasilanie, wyprowadzenia GPIO i schematy połączeń.
- **P – Podręcznik Programisty:** architektura, oprogramowanie mikrokontrolerów, aplikacja HERALD, protokół, format scenariusza, rozbudowa.
- **M – Podręcznik Mistrza Gry:** przygotowanie i prowadzenie rozgrywki.

Ta sama treść w Markdown jest w katalogu [Documentation/Kompendium](Documentation/Kompendium).
