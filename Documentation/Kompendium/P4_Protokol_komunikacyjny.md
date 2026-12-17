# P4. Protokół komunikacyjny

Ten blok opisuje komunikaty wymieniane między warstwami systemu. Jest punktem odniesienia dla programisty, który dodaje nowy rozkaz lub nową ramkę.

## P4.1. Format komunikatów

Komunikacja przebiega przez dwa łącza fizyczne, a każde z nich ma własny format wiadomości.

Łącze USB między komputerem a bramką działa z prędkością 115200 baud i kodowaniem UTF-8. Każdy komunikat jest jedną linią zakończoną znakiem `\n`:
* Linia do bramki ma postać `<ID>:<ROZKAZ>`, np. `MODULE_01_START:ALARM_ON`.
* Linia do komputera ma postać `STATUS|<ID>|<TREŚĆ>`, np. `STATUS|MODULE_03_SW|SW:101100`.
* Linie diagnostyczne bramki zaczynają się od `[GATEWAY]` i trafiają jedynie do dziennika.

Łącze radiowe między bramką a modułami wykorzystuje ESP-NOW w trybie dalekiego zasięgu na kanale 1, bez szyfrowania. Każdy pakiet ma stały rozmiar 216 bajtów i zawiera pola `module_id` oraz `payload` (P2.1.2).

Identyfikatory `MODULE_01_START`, `MODULE_02_POTEN`, `MODULE_03_SW` i `MODULE_04_AI` są takie same w kodzie modułów, w ramkach, w plikach scenariuszy i w aplikacji HERALD. Bramka podpisuje swoje pakiety identyfikatorem `GATEWAY`, a adres `ALL` oznacza wszystkie moduły znane bramce.

Wiadomości wysyłane przez moduły należą do jednej z dwóch kategorii, których obsługę w kolejkach opisano w P2.1.2:
* Zdarzenia, wysyłane metodą `sendEvent`, są ponawiane i mają łącznie do sześciu prób, ponieważ żadne z nich nie powinno zginąć.
* Statusy, wysyłane metodą `sendStatus`, są nadawane jednokrotnie, a nowszy status zastępuje starszy, jeszcze niewysłany.

Rozkazy zmieniające stan gry są dodatkowo potwierdzane ramką `ACK:<ROZKAZ>` w warstwie aplikacji. Potwierdzenie sprzętowe ESP-NOW informuje bowiem jedynie o odebraniu pakietu przez układ radiowy, a nie o wykonaniu rozkazu przez moduł.

## P4.2. Rozkazy

Rozkazy wysyłane z aplikacji HERALD do modułów zestawiono w Tabeli P4.1.

Tabela P4.1. Rozkazy wysyłane z aplikacji HERALD do modułów
| Rozkaz | Adresat | Potwierdzenie | Działanie |
| :--- | :--- | :--- | :--- |
| `START` | MODULE_02_POTEN, MODULE_03_SW, MODULE_04_AI | `ACK:START` | Stan `PLAYING` i nowy wariant zagadki. |
| `RESET` | moduł lub `ALL` | `ACK:RESET`, bez `ALL` | Stan `LOBBY`, wygaszenie modułu. |
| `SOLVE` | moduł | `ACK:SOLVE` | Stan `SOLVED`, tylko przy odtwarzaniu stanu. |
| `ALARM_ON` | MODULE_01_START | `ACK:ALARM_ON` | Włączenie kogutów 12 V. |
| `ALARM_OFF` | MODULE_01_START | `ACK:ALARM_OFF` | Wyłączenie kogutów 12 V. |
| `DISCOVERY` | `ALL` | brak, odpowiedź `ONLINE` | Zgłoszenie się wszystkich modułów. |
| `PING` | moduł | brak, odpowiedź `PONG` | Pomiar łącza i sondowanie obecności. |
| `__SHARD__:PING` | bramka | brak, odpowiedź `PONG` od modułów | Sonda przy wyszukiwaniu portu bramki. |

Źródło: opracowanie własne.

Część rozkazów jest wysyłana w kilku różnych sytuacjach:
* `RESET` trafia do modułu po upływie czasu naprawy i po zdalnej naprawie przez Mistrza Gry. Dostaje go też moduł MODULE_01_START przy próbie startu przed uzbrojeniem sesji, a przy zamykaniu aplikacji rozkaz jest wysyłany na adres `ALL`.
* `DISCOVERY` wysyła bramka po uruchomieniu, a aplikacja po połączeniu z portem i na początku testu Pre-Flight.
* `PING` wykorzystuje test Pre-Flight oraz bramka przy aktywnym sondowaniu.
* `__SHARD__:PING` wysyła aplikacja przy wyszukiwaniu portu bramki. Bramka nie zna adresata `__SHARD__`, więc rozsyła `PING` do wszystkich modułów, a ich odpowiedzi `PONG` potwierdzają, że port należy do bramki.

Poza rozkazami z tabeli moduły MODULE_02_POTEN–MODULE_04_AI rejestrują rozkazy zapasowe `MODE`, `TARGET`, `LED_BAR`, `LED_COLOR` i `DISP`, które przełączają moduł w tryb bezpośredniego sterowania diodami lub wyświetlaczami. Nie są one używane w grze i nie wymagają potwierdzenia, ale przydają się przy testach sprzętu i mogą posłużyć w przyszłych scenariuszach.

## P4.3. Ramki od modułów i bramki

Ramki docierające do aplikacji HERALD zestawiono w Tabeli P4.2.

Tabela P4.2. Ramki przesyłane z modułów i bramki do aplikacji HERALD
| Treść | Nadawca | Kategoria | Znaczenie |
| :--- | :--- | :--- | :--- |
| `BOOT` | MODULE_01_START–MODULE_04_AI | zdarzenie | Uruchomienie modułu, odtwarzanie stanu. |
| `ONLINE` | moduł lub bramka | zdarzenie od modułu, linia bramki | Moduł dostępny. |
| `OFFLINE` | bramka | linia bramki | Brak pakietów od modułu przez ok. 18 s. |
| `LOBBY`, `PLAYING` | MODULE_01_START–MODULE_04_AI | status co 15 s | Sygnał obecności i bieżący stan. |
| `SOLVED` | MODULE_02_POTEN–MODULE_04_AI | zdarzenie i status | Zagadka rozwiązana. |
| `ACK:<ROZKAZ>` | MODULE_01_START–MODULE_04_AI | zdarzenie | Potwierdzenie wykonania rozkazu. |
| `PONG` | MODULE_01_START–MODULE_04_AI | zdarzenie | Odpowiedź na `PING`. |
| `START` | MODULE_01_START | zdarzenie | Uruchomienie misji kluczykiem i przyciskiem. |
| `KEY:OFF`, `KEY:ON` | MODULE_01_START | zdarzenie | Pauza i wznowienie gry. |
| `BUTTON_PRESSED` | MODULE_01_START | zdarzenie | Przycisk w czasie misji, bez skutku w grze. |
| `POS:<X>:<Y>:<Z>` | MODULE_02_POTEN | status | Położenie manipulatorów radaru. |
| `SW:<6 bitów>` | MODULE_03_SW | zdarzenie i status | Położenie hebelków. |
| `PUZ:<REGUŁA>:<N1>,<N2>,<N3>:<ODP>` | MODULE_04_AI | status | Bieżące liczby i poprawna odpowiedź. |
| `STREAK:<1-6>`, `WRONG` | MODULE_04_AI | status, `WRONG` także zdarzenie | Długość serii i błędna odpowiedź. |
| `BTN:<1-3>` | MODULE_04_AI | zdarzenie | Przycisk w trybie zapasowym. |

Źródło: opracowanie własne.

Aplikacja interpretuje ramki według trzech reguł:
* Dowolna ramka od modułu jest dowodem jego dostępności, więc moduł oznaczony jako `OFFLINE` wraca do gry najpóźniej z kolejnym sygnałem obecności.
* Ramka `SOLVED` liczy się tylko wtedy, gdy pochodzi od celu bieżącej awarii. Spóźniona ramka trafia do dziennika i nie ma wpływu na grę.
* Ekran graczy nie pokazuje informacji o łączności, a jedynie skutki fabularne, aby nie psuć immersji.
