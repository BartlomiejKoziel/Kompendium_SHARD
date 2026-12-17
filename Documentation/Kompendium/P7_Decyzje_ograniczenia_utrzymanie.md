# P7. Decyzje projektowe, ograniczenia i utrzymanie

Ten blok zbiera informacje potrzebne przy planowaniu dalszego rozwoju systemu. Wyjaśnia, dlaczego kod wygląda tak, a nie inaczej, jakie ograniczenia przyjęto świadomie w pierwszej wersji oraz co zrobić, aby oprogramowanie dało się zbudować także po wielu latach.

## P7.1. Rejestr decyzji architektonicznych

Decyzje zestawione w Tabeli P7.1 mają wpływ na całą architekturę, dlatego przed ich zmianą warto poznać pierwotne uzasadnienie.

Tabela P7.1. Najważniejsze decyzje architektoniczne
| Decyzja | Uzasadnienie |
| :--- | :--- |
| ESP-NOW LR unicast na kanale 1 | Broadcast dawał 18-23% dostarczonych pakietów, unicast LR przez dwie kondygnacje ok. 77%, a z ponawianiem pełną niezawodność zdarzeń. |
| Łącze USB zamiast brokera MQTT | Brak dodatkowego serwera i pośrednika, automatyczne wykrywanie bramki. |
| Potwierdzenia `ACK` w warstwie aplikacji | Potwierdzenie sprzętowe ESP-NOW nie gwarantuje wykonania rozkazu. |
| Kolejki zamiast pracy w funkcjach zwrotnych radia | Praca w funkcji zwrotnej blokowała radio i wywoływała reset watchdoga. |
| Zdarzenia i statusy w osobnych kolejkach | Telemetria nie blokuje zgłoszenia rozwiązania zagadki. |
| Stały układ ekranu i stałe role modułów | Manipulatory są fizycznie stałe, a scenariusz zmienia warstwę fabularną. |
| Panel MG poza ekranem graczy | Ekran graczy zawiera wyłącznie treści fabularne. |
| Sondowanie przez bramkę, sygnał obecności co 15 s | Mniejszy pobór prądu modułów i mniejsze obciążenie pasma. |

Źródło: opracowanie własne.

## P7.2. Ograniczenia i kierunki rozwoju

Pierwsza wersja systemu ma kilka świadomie przyjętych ograniczeń, które uprościły implementację bez szkody dla przebiegu gry:
* W danej chwili może trwać tylko jedna awaria.
* Układ ekranu graczy i przypisanie widżetów do modułów są stałe.
* Ramki nie zawierają poziomu sygnału RSSI ani napięcia zasilania.
* Adres MAC bramki jest wpisany na stałe w oprogramowanie modułów (P6.4).
* Transmisja ESP-NOW nie jest szyfrowana, więc moduł wykona rozkaz od dowolnego nadajnika na kanale 1.
* Panel TRUTHWATCHER nasłuchuje pod adresem `http://0.0.0.0:5000` bez uwierzytelniania, więc każda osoba w tej samej sieci lokalnej może wywołać lub naprawić awarię. Dostęp spoza sieci lokalnej chroni jedynie Tailscale.
* Bot Telegram nie sprawdza, kto do niego pisze. Każdy użytkownik, który zna nazwę bota, może wysłać polecenia `/awaria` i `/napraw` oraz pisać do graczy, dlatego nazwy bota nie należy udostępniać graczom.
* Panel Mistrza Gry nie pozwala zatrzymać ani zrestartować misji, dlatego nową grę rozpoczyna się po ponownym uruchomieniu aplikacji.

### P7.2.1. Elementy nieużywane

W kodzie pozostały elementy zapasowe i nieużywane: rozkazy zapasowe opisane w P4.2, ramki `BTN` i `BUTTON_PRESSED`, pola `_lastActivityTime` i `_ackForEvt`, parametr `isCritical`, tablica `SWITCH_LED_IDX`, zmienna `ruleType` w klasie `CommsWidget` oraz właściwości `DefaultRepairTimeSeconds`, `DefaultPenaltyHullHp` i `DefaultPenaltySubsystemHp` w klasie `IncidentGeneratorConfig`. Można je usunąć bez wpływu na grę, choć rozkazy zapasowe przydają się przy testach sprzętu.

### P7.2.2. Kierunki rozwoju

Naturalne kierunki rozwoju wynikają wprost z powyższych ograniczeń:
* tryb oszczędzania energii z okresowym wyłączaniem radia, który zaprojektowano, ale nie wdrożono,
* przesyłanie RSSI i napięcia akumulatora w sygnale obecności,
* zapis adresu bramki w pamięci NVS z trybem parowania zamiast stałej w kodzie,
* szyfrowanie transmisji ESP-NOW,
* hasło dostępu do panelu TRUTHWATCHER oraz lista dozwolonych czatów w bocie Telegram, np. ograniczona do `default_chat_id`,
* aktualizacja oprogramowania wgrywana przez radio,
* równoległe awarie,
* wygodny, intuicyjny edytor scenariuszy w panelu TRUTHWATCHER.

## P7.3. Utrzymanie oprogramowania w długim okresie

Największym zagrożeniem dla możliwości zbudowania oprogramowania po latach są zmiany w zależnościach. Nowa wersja platformy lub biblioteki może bowiem zmienić interfejs i uniemożliwić kompilację bez zmian w kodzie.

Zabezpieczenie projektu obejmuje dwa działania:
1. Wersje zależności są przypięte w plikach `platformio.ini` do wersji użytych przy ostatnim udanym budowaniu: platforma `platformio/espressif32@6.13.0` we wszystkich pięciu projektach, biblioteka `adafruit/Adafruit NeoPixel@1.15.5` w modułach MODULE_02_POTEN–MODULE_04_AI oraz biblioteka `smougenot/TM1637@0.0.0-alpha+sha.9486982048` w module MODULE_04_AI. Biblioteka TM1637 nie ma wydań z numerem wersji, dlatego jest przypięta do konkretnej rewizji kodu. Aktualizacja zależności wymaga zmiany tych wpisów i próbnej kompilacji wszystkich projektów.
2. Po każdym wydaniu archiwizować:
   * pliki binarne oprogramowania modułów z katalogów `.pio/build`,
   * samodzielną wersję aplikacji HERALD z polecenia `dotnet publish`,
   * kopię katalogów `%USERPROFILE%\.platformio` i `%USERPROFILE%\.nuget\packages`.

Takie archiwum pozwala wgrać i uruchomić system bez dostępu do internetu.

### P7.3.1. Aktualizacja platformy .NET

Platforma .NET 10 ma wsparcie długoterminowe do listopada 2028 roku. Przejście na kolejną wersję LTS przebiega zwykle w trzech krokach:
1. Zmienić pole `TargetFramework` w pliku `HERALD.csproj`.
2. Zaktualizować pakiety NuGet.
3. Sprawdzić działanie portu szeregowego i bota Telegram.

### P7.3.2. Usługi zewnętrzne i przegląd okresowy

Interfejs Telegram Bot API i sieć Tailscale mogą zmienić warunki działania niezależnie od systemu. Nie są jednak potrzebne do przeprowadzenia gry, ponieważ panel TRUTHWATCHER działa także w sieci lokalnej.

Raz w roku zaleca się próbne zbudowanie wszystkich projektów i wgranie oprogramowania do jednego modułu. Dzięki temu problemy z narzędziami wychodzą na jaw przed planowaną grą, a nie w jej trakcie.
