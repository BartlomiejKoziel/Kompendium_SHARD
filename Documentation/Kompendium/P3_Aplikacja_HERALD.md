# P3. Aplikacja HERALD, panel TRUTHWATCHER i bot Telegram

HERALD to centralna aplikacja systemu, która prowadzi grę, wyświetla mostek graczom i rozmawia z modułami przez bramkę. Jest projektem WPF dla platformy `net10.0-windows`, dlatego działa wyłącznie w systemie Windows.

Aplikacja korzysta z trzech zależności:
* `Microsoft.AspNetCore.App` dostarcza wbudowany serwer WWW panelu TRUTHWATCHER.
* `System.IO.Ports` obsługuje port szeregowy bramki.
* `Telegram.Bot` obsługuje bota Telegram.

Ten blok opisuje kolejno: okno główne, łącze z bramką, silnik gry, test łączności, panel Mistrza Gry, bota Telegram, odtwarzanie stanu po zaniku zasilania oraz ekran graczy.

## P3.1. Okno główne i przepływ ramek

Klasa `MainWindow` jest koordynatorem całej aplikacji, ponieważ tworzy wszystkie usługi i łączy je ze sobą, co przedstawiono na Rys. P1.2. Programista dodający nową funkcję zwykle zaczyna właśnie od tej klasy.

Konstruktor wykonuje kolejno trzy kroki:
1. Przypisuje widżety stacji do identyfikatorów modułów w słowniku `_stationWidgets`, dzięki czemu ramka od modułu trafia do właściwego kafelka na ekranie.
2. Uruchamia w osobnym wątku wyszukiwanie bramki na portach COM, aby interfejs nie zamarzał na czas wyszukiwania.
3. Uruchamia główną pętlę gry, czyli zegar `DispatcherTimer` o okresie 1 s.

Zegar w każdej sekundzie wywołuje metodę `IncidentEngine.Loop`, a następnie odświeża paski wytrzymałości i liczniki czasu na widżetach. Ponieważ zegar działa w wątku interfejsu, może bezpiecznie zmieniać kontrolki.

### P3.1.1. Obsługa ramek od modułów

Ramki z bramki przychodzą w wątku tła, skąd metoda `Dispatcher.InvokeAsync` przekazuje je do wątku interfejsu. Tam obsługuje je metoda `HandleModuleFrame`, będąca jedynym miejscem, w którym aplikacja decyduje, co zrobić z ramką. Znaczenie poszczególnych ramek zestawiono w Tabeli P3.1.

Tabela P3.1. Obsługa ramek w metodzie `HandleModuleFrame`
| Ramka | Skutek |
| :--- | :--- |
| `OFFLINE` | Stacja zostaje oznaczona jako niedostępna. Silnik przestaje ją wybierać. |
| każda inna | Stacja zostaje oznaczona jako dostępna. |
| `START` od MODULE_01_START | Rozpoczęcie misji. |
| `KEY:OFF`, `KEY:ON` od MODULE_01_START | Pauza i wznowienie misji. |
| `BOOT` | Odtworzenie stanu modułu po restarcie (P3.7). |
| `LOBBY`, `PLAYING` | Aktualizacja zapamiętanego stanu modułu. |
| `SOLVED` | Zaliczenie naprawy. Działa tylko dla celu bieżącej awarii. |
| `PONG`, `ONLINE`, `ACK:...` | Brak skutków w oknie. |
| pozostałe, np. `POS`, `SW`, `PUZ`, `STREAK`, `WRONG` | Telemetria. Trafia do panelu MG i do widżetu stacji. |

Źródło: opracowanie własne.

Telemetria trafia do widżetu przez metodę `IWidget.UpdateTelemetry`, w której każdy widżet sam interpretuje swoje ramki. Nowa ramka wymaga więc jednej z dwóch zmian:
* Ramka sterująca grą wymaga nowego warunku w `HandleModuleFrame`.
* Ramka wyświetlana na ekranie wymaga obsługi w metodzie `UpdateTelemetry` odpowiedniego widżetu.

### P3.1.2. Fazy sesji

Faza sesji określa, co aplikacji wolno zrobić w danej chwili, i jest przechowywana we właściwości `SessionPhase`. Przejścia między fazami wyglądają następująco:
* `WaitingForArm` obowiązuje od uruchomienia aplikacji. Ramka `START` od MODULE_01_START jest wtedy ignorowana, a moduł dostaje rozkaz `RESET` i wraca do oczekiwania.
* `Armed` zaczyna się po wczytaniu scenariusza metodą `ApplyLoadedScenario`.
* `Mission` zaczyna się po ramce `START` od MODULE_01_START.
* `Paused` włącza ramka `KEY:OFF`, natomiast ramka `KEY:ON` przywraca fazę `Mission`.

Porażka nie zmienia fazy, lecz ustawia flagę `IsGameOver`, która blokuje dalszą grę do ponownego uruchomienia aplikacji.

Okno graczy działa w trybie pełnoekranowym. Tryb okienkowy włącza jednoczesne wciśnięcie klawiszy `Esc`, `Space` i `F11` – kombinacja jest celowo trudna, aby gracze nie wyłączyli jej przypadkiem.

## P3.2. Łącze z bramką

Klasa `SerialService` odpowiada za całą komunikację z bramką przez USB, dzięki czemu reszta aplikacji nie musi wiedzieć, na którym porcie COM znajduje się bramka.

### P3.2.1. Wyszukiwanie bramki

Numer portu COM zmienia się w zależności od komputera i gniazda USB, dlatego aplikacja nie zakłada stałego numeru portu, lecz sprawdza równolegle wszystkie dostępne porty COM.

Metoda `PortLooksLikeGateway` sprawdza pojedynczy port w trzech krokach:
1. Otwiera port z prędkością 115200 baud, odczekuje 550 ms i czyści bufor odbiorczy, aby odrzucić początkowe śmieciowe dane po resecie mikrokontrolera.
2. Wysyła sondę `__SHARD__:PING`, którą bramka rozsyła do wszystkich modułów.
3. Przez najwyżej 1,4 s czyta odpowiedzi. Port należy do bramki, jeżeli pojawi się linia zawierająca `[GATEWAY]` albo dowolna linia zaczynająca się od `STATUS|`, np. odpowiedź modułu `STATUS|...|PONG`.

W praktyce wykrycie opiera się więc na odpowiedziach modułów, dlatego bramka bez żadnego włączonego modułu najpewniej nie zostanie rozpoznana.

Po połączeniu klasa czeka 250 ms i wysyła rozkaz `ALL:DISCOVERY`, dzięki czemu bramka od razu poznaje wszystkie włączone moduły.

### P3.2.2. Nadzór nad przewodem USB

Timer co 1 s sprawdza stan portu w trzech krokach:
1. Sprawdza, czy port jest otwarty i czy nadal widnieje na liście portów COM.
2. Jeżeli przez 1,5 s nie przyszły żadne dane, wysyła pustą linię, którą bramka ignoruje. Błąd zapisu oznacza wypięcie przewodu.
3. Po utracie portu próbuje połączyć się ponownie, najpierw z zapamiętanym portem, a pełne wyszukiwanie bramki uruchamia dopiero wtedy, gdy zmieni się lista portów COM.

Dzięki temu Mistrz Gry nie musi restartować aplikacji po przypadkowym odpięciu kabla.

### P3.2.3. Wysyłanie rozkazów z potwierdzeniem

Metoda `SendCommand` wysyła linię `<ID>:<ROZKAZ>` i domyślnie czeka na ramkę `ACK:<ROZKAZ>` od modułu. Działanie wygląda następująco:
* Brak potwierdzenia przez 1,5 s powoduje ponowne wysłanie rozkazu.
* Rozkaz może zostać wysłany łącznie cztery razy, a po ostatniej próbie w dzienniku pojawia się komunikat o braku potwierdzenia.
* Odebranie `ACK` przerywa ponawianie za pomocą obiektu `CancellationTokenSource`, przypisanego do pary adresat i pełny tekst rozkazu wraz z argumentami.
* Rozkazy na adres `ALL` nigdy nie czekają na potwierdzenie.

Cały ruch na porcie trafia do pliku `SHARD_gateway.log` na pulpicie użytkownika, który jest podstawowym źródłem informacji przy analizie problemów z łącznością po grze.

## P3.3. Silnik gry

Klasa `IncidentEngine` zawiera całą logikę rozgrywki. Nie zna interfejsu ani portu USB, a o wszystkim informuje przez zdarzenia, dzięki czemu można zmieniać zasady gry bez dotykania widoku.

Silnik przechowuje trzy główne dane:
* `HullHp` – wytrzymałość kadłuba,
* `StationHealth` – słownik wytrzymałości poszczególnych stacji,
* `CurrentIncident` – bieżącą awarię.

Przebieg pojedynczej awarii przedstawiono na Rys. P3.1.

```mermaid
flowchart TD
    A[Odliczanie SecondsToNextIncident] --> B[TriggerNextIncident:<br/>kolejna awaria z listy]
    B --> C[OnIncidentTriggered:<br/>ALARM_ON do MODULE_01_START, START do celu]
    C --> D{Co sekunde}
    D -- SOLVED od celu<br/>lub naprawa MG --> E[Resolve: HP zostaje<br/>na biezacym poziomie]
    D -- uplyw czasu --> F[FailCurrentIncident:<br/>HP rowne podlodze]
    D -- pozostalo panic_mode_seconds --> G[OnIncidentPanic:<br/>ponowne ALARM_ON]
    G --> D
    E --> H[Losowanie odstepu do kolejnej awarii]
    F --> I{HP kadluba 0 lub<br/>wszystkie podsystemy 0?}
    I -- tak --> J[OnGameOver]
    I -- nie --> H
    H --> A
```
Rys. P3.1. Cykl awarii w klasie `IncidentEngine`
Źródło: opracowanie własne.

### P3.3.1. Wybór awarii

Awarie nie są losowane – silnik bierze je kolejno z listy `incidents` w scenariuszu, dzięki czemu Mistrz Gry może zaplanować kolejność wydarzeń.

Silnik pomija awarie, których stacje są niedostępne lub zniszczone (0% HP). Jeśli w danej chwili nie da się uruchomić żadnej awarii:
* przy ręcznym wywołaniu przez Mistrza Gry kolejna próba następuje po 5 sekundach,
* w trybie automatycznym silnik losuje pełny odstęp zdefiniowany w scenariuszu i czeka na kolejny cykl gry.

### P3.3.2. Utrata wytrzymałości

Wytrzymałość spada płynnie w trakcie awarii, dzięki czemu gracze widzą, że czas ucieka. Mechanizm działa w trzech krokach:
1. Metoda `BeginHpDrain` zapamiętuje wytrzymałość początkową i tzw. podłogę, czyli wartość początkową pomniejszoną o karę `penalty_hull_hp` dla kadłuba i `penalty_subsystem_hp` dla stacji.
2. Metoda `ApplyLinearHpDrain` co sekundę ustawia wytrzymałość między wartością początkową a podłogą, proporcjonalnie do upływu czasu naprawy.
3. Naprawa zatrzymuje spadek na bieżącej wartości.

Stacja o zerowej wytrzymałości zostaje trwale odcięta i nie bierze udziału w kolejnych awariach.

Gra kończy się porażką w trzech przypadkach:
* wytrzymałość kadłuba spadła do zera,
* wszystkie podsystemy mają zerową wytrzymałość,
* żadna stacja z listy awarii nie jest dostępna.

### P3.3.3. Zdarzenia silnika

Silnik publikuje sześć zdarzeń: `OnIncidentTriggered`, `OnIncidentPanic`, `OnIncidentResolved`, `OnIncidentFailed`, `OnStationDestroyed` i `OnGameOver`. Realizuje to wzorzec Obserwator, ponieważ silnik nie wie, kto słucha jego zdarzeń.

Na zdarzenia reagują dwaj odbiorcy:
* Okno główne wysyła rozkazy do modułów, zmienia widżety i odtwarza dźwięki.
* Bot Telegram wysyła powiadomienia do Mistrza Gry.

Gracze mogą potwierdzić alarm na kafelku `CriticalAlarmWidget`, co wyłącza koguty rozkazem `ALARM_OFF`, natomiast w trybie paniki silnik włącza je ponownie.

Pauza ustawia flagę `IsPaused`, przy której metoda `Loop` nie odlicza czasu i nie zmienia wytrzymałości.

## P3.4. Test łączności Pre-Flight

Klasa `PreFlightService` sprawdza jakość łącza pomiędzy Gateway a modułami przed startem misji, co pozwala wykryć źle ustawioną skrzynkę, zanim gracze zaczną grę.

Test przebiega następująco:
1. Aplikacja rozsyła rozkaz `DISCOVERY`.
2. Do każdego z czterech modułów wysyła 8 zapytań `PING`.
3. Każde zapytanie ma do 4 prób i czeka na odpowiedź `PONG` przez 110 ms.

Dla każdego modułu aplikacja oblicza:
* odsetek dostarczonych zapytań,
* średni i największy czas odpowiedzi,
* liczbę zapytań, które wymagały kolejnych prób.

Wynik jest klasyfikowany według odsetka dostarczonych zapytań:
* co najmniej 95% oznacza łącze stabilne,
* od 80% do 95% oznacza łącze graniczne,
* poniżej 80% oznacza łącze niestabilne.

Wynik nie blokuje uzbrojenia sesji, lecz jedynie podpowiada Mistrzowi Gry, które moduły warto przestawić.

## P3.5. Panel TRUTHWATCHER

Panel TRUTHWATCHER pozwala Mistrzowi Gry kierować rozgrywką z telefonu lub laptopa bez podchodzenia do komputera z ekranem graczy.

Klasa `TruthwatcherHost` uruchamia wbudowany serwer WWW pod adresem `http://0.0.0.0:5000`. Adres `0.0.0.0` oznacza nasłuch na wszystkich interfejsach sieciowych, dlatego panel działa lokalnie, w sieci LAN i przez sieć Tailscale.

Serwer udostępnia pliki z katalogu `wwwroot` oraz punkty końcowe z Tabeli P3.2, z których każdy wywołuje jedną metodę fasady `TruthwatcherService`.

Tabela P3.2. Punkty końcowe REST panelu TRUTHWATCHER
| Metoda i adres | Działanie |
| :--- | :--- |
| `GET /api/health` | Sprawdzenie, czy serwer działa. |
| `GET /api/state` | Pełny stan gry, modułów, dzienników i czatu. |
| `GET /api/scenarios` | Lista plików scenariuszy bez pliku wzorcowego. |
| `POST /api/arm` | Wczytanie scenariusza i uzbrojenie sesji. |
| `POST /api/preflight` | Uruchomienie testu łączności w tle. |
| `POST /api/incident/trigger` | Wywołanie kolejnej awarii przez MG. |
| `POST /api/incident/repair` | Zdalna naprawa bieżącej awarii i rozkaz `RESET`. |
| `POST /api/chat` | Wiadomość od MG do graczy. |
| `GET /api/ports` | Lista portów COM. |
| `POST /api/serial/detect` | Ponowne wyszukanie bramki. |
| `POST /api/serial/connect` | Połączenie z wybranym portem. |

Źródło: opracowanie własne.

### P3.5.1. Fasada `TruthwatcherService`

Fasada oddziela serwer WWW od logiki gry – serwer nie zna silnika ani okna graczy.

Fasada ma trzy zadania:
* Sprawdza warunki każdej operacji. Na przykład nie pozwala wywołać awarii, gdy inna trwa, ani zmienić scenariusza w fazie `Mission`. Blokada scenariusza nie obejmuje jednak fazy `Paused`, więc przeładowanie scenariusza w czasie pauzy pozostawia silnik gry w niespójnym stanie. Przycisk uzbrojenia w panelu jest w tej fazie nieaktywny, dlatego taki stan można wywołać tylko bezpośrednim zapytaniem do API.
* Przekazuje zmiany stanu gry do wątku interfejsu przez `Dispatcher.Invoke`, ponieważ serwer WWW działa w innych wątkach.
* Prowadzi dziennik gry i czat. Dziennik mieści 200 wpisów i pomija komunikaty `PING`, `PONG` i `DISCOVERY`, natomiast czat mieści 100 wiadomości.

### P3.5.2. Strona panelu w przeglądarce

Strona panelu składa się z dwóch plików, które nie korzystają z żadnego frameworka. Plik `index.html` zawiera układ i style, a plik `app.js` całą logikę zachowania strony. Dzięki temu panel działa na każdym komputerze i telefonie z przeglądarką i nie wymaga żadnego dodatkowego oprogramowania.

Panel prowadzi Mistrza Gry przez trzy kroki: wybór scenariusza i portu bramki, test łączności z uzbrojeniem sesji oraz główny pulpit rozgrywki (M4.3, M5.2). Funkcja `pollState` co 1 s pobiera `GET /api/state` i na tej podstawie odświeża całą stronę. Gdy sesja jest już uzbrojona, panel od razu pokazuje pulpit rozgrywki, dzięki czemu Mistrz Gry może odświeżyć stronę albo otworzyć panel na drugim urządzeniu bez utraty podglądu gry.

Przyciski są blokowane zależnie od fazy sesji. Na przykład wywołanie awarii jest możliwe tylko w fazie `Mission` bez trwającej awarii, a uzbrojenie i zmiana portu są nieaktywne w fazach `Mission` i `Paused`. Zablokowanie przycisków w przeglądarce chroni Mistrza Gry przed pomyłkowym kliknięciem, jednak ostateczną kontrolę zawsze sprawuje fasada w C#. Nawet jeśli żądanie HTTP dotrze do serwera z pominięciem interfejsu strony, aplikacja HERALD odrzuci niedozwoloną operację.

Plik `app.js` ma własne kopie kilku stałych: słownik modułów `moduleMap`, długość serii `/6` i nazwy reguł w funkcji `formatPuzzleType`. Każda zmiana tych wartości w kodzie modułów wymaga więc także zmiany w panelu (P6.1, P6.3).

## P3.6. Bot Telegram

Bot Telegram stanowi rozwinięcie panelu TRUTHWATCHER, dając Mistrzowi Gry kontrolę nad grą z dowolnego miejsca z dostępem do internetu. Nie wymaga sieci LAN ani Tailscale. Po uzbrojeniu sesji Mistrz Gry może sterować przebiegiem gry i otrzymywać powiadomienia o zdarzeniach. Mniejszy ekran nie pozwala jednak na wyświetlanie wszystkich informacji, więc bot ma ograniczony zestaw funkcji w porównaniu do panelu.

Konfiguracja bota (token autoryzacyjny oraz identyfikator czatu Mistrza Gry) znajduje się w pliku `telegram_config.json`. Przy starcie aplikacji metoda `LoadAndStartTelegram` wczytuje te dane i uruchamia usługę `TelegramService`, która w tle nasłuchuje nowych wiadomości. Jeżeli plik konfiguracyjny jeszcze nie istnieje, program automatycznie tworzy jego pusty szablon, a sam bot pozostaje wyłączony do momentu wpisania tokenu.

Bot obsługuje polecenia `/start`, `/stan`, `/awaria`, `/napraw`, `/nazwa`, `/stop` i `/pomoc`. Polecenia sterujące grą wywołują te same metody fasady co panel WWW, dzięki czemu logika gry nie jest powielana, a zwykła wiadomość tekstowa trafia bezpośrednio na ekran graczy.

Bot rozsyła zdarzenia silnika i wiadomości od graczy metodą `SendBroadcast` do wszystkich zarejestrowanych czatów.

## P3.7. Odtwarzanie stanu po zaniku zasilania

Jeżeli w trakcie rozgrywki z jakiegoś powodu doszło do utraty zasilania modułu, po restarcie nie pamięta on przebiegu misji ani w jakim stanie się znajdował. Z tego powodu o dalszym stanie modułu decyduje HERALD, który zna cały przebieg gry.

Po otrzymaniu ramki `BOOT` aplikacja wywołuje metodę `RestoreAfterPowerLoss`, która wybiera jedną z trzech reakcji:
* Jeżeli moduł jest celem trwającej awarii, aplikacja wysyła rozkaz `START`, a gracze dostają nową zagadkę.
* Jeżeli żadna awaria nie trwa, a moduł znajduje się w zbiorze `_resolvedThisMission`, aplikacja wysyła rozkaz `SOLVE`, po którym moduł odtwarza animację sukcesu i wraca do stanu `LOBBY`.
* W pozostałych przypadkach moduł zostaje w stanie `LOBBY`.

Mechanizm nie obejmuje modułu MODULE_01_START – nie obsługuje on żadnej zagadki i jest zasilany z sieci. Po restarcie MODULE_01_START wraca do stanu `LOBBY` z wyłączonymi kogutami.

## P3.8. Ekran graczy

Ekran mostka jest jedynym elementem oprogramowania widzianym przez graczy, dlatego wszystkie parametry techniczne prezentuje w formie fabularnej: jako stan kadłuba, alarmy bojowe i odczyty stacji. Układ okna jest zapisany w pliku `MainWindow.xaml`, a wygląd i zachowanie każdego kafelka w osobnym pliku w katalogu `HERALD/Widgets`.

Interfejs zbudowano w modelu code-behind, czyli logika widżetu znajduje się w jego pliku C#, a nie w osobnym modelu widoku. Układ ekranu jest stały, a dane przychodzą jako ramki i zdarzenia silnika, więc bezpośrednie wywołania metod widżetu są tu prostsze niż wiązania danych.

### P3.8.1. Układ okna

Okno startuje w trybie pełnoekranowym, bez ramki. Jego siatka ma trzy wiersze, a ostatni z nich dzieli się na trzy kolumny. Rozmieszczenie elementów zestawiono w Tabeli P3.3.

Tabela P3.3. Układ okna głównego w pliku `MainWindow.xaml`
| Miejsce | Element | Moduł |
| :--- | :--- | :--- |
| wiersz 0 | Nagłówek: tytuł `TxtBridgeTitle`, zegar `TxtClock` i plakietka stanu `HeaderStatusBadge`. | – |
| wiersz 1 | `TopVitalsWidget`, czyli paski kadłuba i trzech podsystemów. | – |
| wiersz 2, kolumna lewa | `RadarScanWidget` nad `CommsWidget`. | MODULE_02_POTEN, MODULE_04_AI |
| wiersz 2, kolumna środkowa | `TerminalConsoleWidget`, kolumna o szerokości 1,35 pozostałych. | – |
| wiersz 2, kolumna prawa | `CriticalAlarmWidget` nad `PowerGridWidget`. | MODULE_01_START, MODULE_03_SW |
| nakładka | `ArmWaitOverlay`: komunikat o oczekiwaniu na uzbrojenie i adresy panelu. | – |
| nakładka | `GameOverOverlay`: ekran porażki z powodem zakończenia gry. | – |

Źródło: opracowanie własne.

Nakładka `ArmWaitOverlay` jest widoczna od uruchomienia aplikacji. Metoda `FillTruthwatcherOverlayUrls` wypisuje na niej adresy panelu dla wszystkich interfejsów sieciowych komputera, dzięki czemu Mistrz Gry wie, jaki adres wpisać w telefonie. Nakładka jest ukrywana po uzbrojeniu sesji przez metodę `ApplyLoadedScenario`. Metoda `ShowGameOver` pokazuje nakładkę `GameOverOverlay` z napisami z sekcji `game_over` scenariusza.

Plakietka w nagłówku pokazuje stan gry: aktywny, wstrzymany po wyjęciu kluczyka albo katastrofa. Kolory wspólne dla okna są zdefiniowane w zasobach `Window.Resources`, np. `AmberPrimary` i `GreenTertiary`, a każdy widżet ma dodatkowo własne kolory zdefiniowane w kodzie C#.

### P3.8.2. Kontrakt `IWidget`

Kafelki stacji MODULE_02_POTEN, MODULE_03_SW i MODULE_04_AI implementują interfejs `IWidget`. Okno główne przechowuje je w słowniku `_stationWidgets` i wywołuje ich metody jednakowo, bez znajomości konkretnej klasy. Dzięki temu nowy kafelek wystarczy dopisać do słownika, a obsługa awarii i telemetrii zadziała bez zmian w oknie. Momenty wywołania poszczególnych metod zestawiono w Tabeli P3.4.

Tabela P3.4. Metody interfejsu `IWidget` i ich wywołania
| Metoda | Wywołujący | Moment wywołania |
| :--- | :--- | :--- |
| `ApplyStationTexts` | `MainWindow.ApplyStationTexts` | Uzbrojenie sesji, podmiana napisów ze słownika `texts`. |
| `UpdateTelemetry` | `HandleModuleFrame` | Każda ramka telemetrii oraz ramka `SOLVED` od celu awarii. |
| `SetIncidentState` | `OnIncidentTriggered` i `GameLoopTimer_Tick` | Początek awarii i każda kolejna sekunda jej trwania. |
| `ResetWidget` | `OnIncidentResolved`, `OnIncidentFailed` | Koniec awarii, o ile stacja nie została zniszczona. |
| `SetDestroyed` | `OnStationDestroyed` | Spadek wytrzymałości stacji do zera. |
| `SetActiveTargetState` | brak | Metoda nieużywana. |

Źródło: opracowanie własne.

Właściwość `StationId` interfejsu powiela informację ze słownika `_stationWidgets` i nie jest odczytywana przez okno. Pozostałe widżety nie implementują `IWidget`, ponieważ nie są kafelkami stacji z własną telemetrią.

### P3.8.3. Cykl stanów kafelka stacji

Kafelek stacji przechodzi przez stany w następującej kolejności:
1. Po uzbrojeniu sesji metoda `ApplyStationTexts` podmienia napisy, a kafelek pokazuje stan spoczynku.
2. Na początku awarii metoda `SetIncidentState` włącza widok alarmu. Zegar gry wywołuje ją ponownie co sekundę, aby odświeżyć licznik czasu.
3. W czasie awarii metoda `UpdateTelemetry` pokazuje odczyty manipulatorów.
4. Po naprawie albo upływie czasu metoda `ResetWidget` przywraca stan spoczynku.
5. Jeżeli stacja straci całą wytrzymałość, metoda `SetDestroyed` ustawia flagę `_isDestroyed`. Od tej chwili kafelek ignoruje wszystkie pozostałe wywołania.

### P3.8.4. Widżety stacji

Zachowanie kafelków stacji zestawiono w Tabeli P3.5.

Tabela P3.5. Widżety stacji na ekranie graczy
| Widżet | Moduł | Zawartość |
| :--- | :--- | :--- |
| `RadarScanWidget` | MODULE_02_POTEN | Znacznik położenia na polu 152 px i pionowy pasek osi Z. Osie X i Z są wyświetlane odwrócone, czyli `100 - x` i `100 - z`. Ramki `POS` są uwzględniane tylko w czasie awarii. |
| `PowerGridWidget` | MODULE_03_SW | Sześć wskaźników hebelków `Sw1`–`Sw6` z ramki `SW` oraz baner awarii z licznikiem w formacie `mm:ss`. |
| `CommsWidget` | MODULE_04_AI | Trzy liczby z ramki `PUZ` bez wskazania odpowiedzi, sześć segmentów serii `Seg1`–`Seg6` oraz stany węzłów. Ramka `WRONG` zabarwia segmenty na czerwono. |

Źródło: opracowanie własne.

### P3.8.5. Pozostałe widżety

Trzy widżety nie są kafelkami stacji, ale pełnią ważne role na ekranie:
* `CriticalAlarmWidget` jest kafelkiem modułu MODULE_01_START. W stanie spoczynku pokazuje stan nominalny, a w czasie awarii jej nazwę i licznik czasu. Przycisk „PRZYJĄŁEM DO WIADOMOŚCI” zgłasza zdarzenie `OnAlarmAcknowledged`, po którym okno wysyła rozkaz `ALARM_OFF` i wyłącza koguty. Napisy kafelka pochodzą z obiektu stacji `MODULE_01_START` w scenariuszu.
* `TopVitalsWidget` pokazuje pasek kadłuba i trzy paski podsystemów, przypisane kolejno do wpisów `vitals.subsystems` scenariusza. Paski zmieniają kolor na żółty przy 50% i na czerwony przy 25%. Pasek podsystemu przy 0% wyświetla napis `ODCIĘTY`, a w czasie awarii jego stacji ikonę ostrzeżenia.
* `TerminalConsoleWidget` wyświetla dziennik fabularny z godziną i nadawcą każdego wpisu. Ma też pole tekstowe, w którym gracze piszą do Mistrza Gry. Wiadomość trafia przez zdarzenie `OnCommandSubmitted` do czatu panelu i do bota Telegram, a odpowiedzi Mistrza Gry wracają metodą `AppendBridgeChat`.

W czasie awarii `TopVitalsWidget` rysuje na paskach znaczniki podłogi, czyli pionowe kreski w miejscu, do którego spadnie wytrzymałość, jeżeli awaria nie zostanie naprawiona. Metoda `SetDrainFloors` przelicza wartość podłogi na położenie kreski na płótnie `Canvas`. Gracze widzą więc z wyprzedzeniem cenę porażki, co zwiększa presję czasu bez dodatkowych komunikatów.

### P3.8.6. Interfejs `IHeraldSession`

Fasada `TruthwatcherService` i bot Telegram muszą zmieniać stan okna, np. wczytać scenariusz albo dopisać wiadomość do konsoli. Nie odwołują się jednak do klasy `MainWindow`, tylko do interfejsu `IHeraldSession`, który okno implementuje. Interfejs ma cztery metody:
* `ApplyLoadedScenario` wczytuje scenariusz i uzbraja sesję,
* `AppendBridgeChat` dopisuje wiadomość Mistrza Gry do konsoli graczy,
* `GetModuleState` i `SetModuleState` odczytują i zapisują zapamiętany stan modułu.

Dzięki temu warstwa usług nie zależy od warstwy widoku. Okno można by zastąpić innym ekranem implementującym ten sam interfejs bez zmian w fasadzie i bocie.

### P3.8.7. Miejsca modyfikacji

Najczęściej zmieniane parametry ekranu graczy:
* Kolory wspólne okna są w zasobach `Window.Resources` pliku `MainWindow.xaml`, a kolory kafelków w pędzlach każdego widżetu.
* Progi kolorów pasków wytrzymałości, 50% i 25%, są w metodach `SetHullHp` i `UpdateCardVisuals` klasy `TopVitalsWidget`.
* Rozmiar pola radaru, 152 px, jest wpisany w metodzie `MoveBlip` i musi odpowiadać rozmiarowi pola w pliku XAML.
* Kombinację klawiszy przełączającą tryb pełnoekranowy obsługuje metoda `Window_PreviewKeyDown`.
