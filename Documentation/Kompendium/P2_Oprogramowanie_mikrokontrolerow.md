# P2. Oprogramowanie mikrokontrolerów

Ten blok opisuje oprogramowanie mikrokontrolerów ESP32-S3, czyli czterech modułów terenowych oraz bramki Gateway.

## P2.1. Biblioteka wspólna ShardCore

ShardCore to biblioteka wspólna dla wszystkich modułów terenowych, z której nie korzysta bramka Gateway. Znajduje się w katalogu `Firmware/shared_lib/ShardCore/src/`.

Celem biblioteki jest oddzielenie logiki zagadki od komunikacji radiowej, ponieważ każdy moduł potrzebuje tych samych mechanizmów:
* obsługi radia ESP-NOW Long Range,
* kolejkowania pakietów,
* potwierdzeń odbioru,
* sygnału obecności,
* maszyny stanów gry.

Zamiast powielać ten kod w każdej skrzynce, zamknięto go w klasie bazowej `ShardModule`. Programista nowego modułu dziedziczy po tej klasie i zajmuje się wyłącznie swoimi czujnikami, przełącznikami oraz regułami zagadki. W efekcie plik `main.cpp` każdej skrzynki sprowadza się do wywołania metod `begin()` i `loop()` na obiekcie zagadki.

Biblioteka jest kompilowana osobno w każdym projekcie, dlatego zmiana w ShardCore wymaga ponownego wgrania oprogramowania do wszystkich czterech modułów.

### P2.1.1. Cykl życia modułu

Metoda `begin` przygotowuje moduł do pracy w czterech krokach:
1. Rejestruje pięć rozkazów wspólnych: `START`, `RESET`, `SOLVE`, `DISCOVERY` i `PING`.
2. Uruchamia radio.
3. Wywołuje metodę `onInit` klasy pochodnej, w której moduł konfiguruje swoje wyprowadzenia.
4. Wysyła zdarzenie `BOOT`, dzięki któremu HERALD wie, że moduł właśnie się uruchomił.

Metoda `loop` działa w nieskończonej pętli. W każdym obiegu najpierw wykonuje rozkazy z kolejki odbiorczej, a potem wywołuje metodę właściwą dla bieżącego stanu. Przejścia między stanami przedstawiono na Rys. P2.1.

```mermaid
stateDiagram-v2
    [*] --> LOBBY: begin, BOOT
    LOBBY --> PLAYING: START, onEnterPlaying()
    PLAYING --> SOLVED: solve(), zdarzenie SOLVED
    LOBBY --> SOLVED: SOLVE, onEnterSolved()
    PLAYING --> LOBBY: RESET, onReset()
    SOLVED --> LOBBY: po 12 s lub RESET, onReset()
```
Rys. P2.1. Stany modułu terenowego w klasie `ShardModule`
Źródło: opracowanie własne.

Na diagramie `solve()` pisane małymi literami to metoda wywoływana przez kod zagadki, natomiast `SOLVE` pisane wielkimi literami to rozkaz radiowy od HERALD. Rozkaz ten służy do przywrócenia stanu po zaniku zasilania (P3.7) i działa w każdym stanie modułu, nie tylko w `LOBBY`.

Zachowanie modułu w poszczególnych stanach:
* `LOBBY` to oczekiwanie na awarię. Po metodzie `onUpdateLobby` pętla zasypia na 30 ms, co zmniejsza pobór prądu.
* `PLAYING` to trwająca zagadka. Metoda `onUpdatePlaying` działa bez opóźnienia, więc odczyt manipulatorów nie wprowadza zwłoki.
* `SOLVED` to zagadka rozwiązana. Moduł odtwarza animację sukcesu, a po 12 s sam wraca do stanu `LOBBY` i wysyła status `LOBBY`.

Poza stanem `SOLVED` moduł co 15 s wysyła status `LOBBY` lub `PLAYING`. Jest to sygnał obecności, dzięki któremu bramka wie, że moduł nadal działa.

Klasa pochodna musi nadpisać dwie metody:
* `onInit`, która konfiguruje wyprowadzenia i peryferia,
* `onUpdatePlaying`, która zawiera logikę zagadki.

Pozostałe metody, czyli `onUpdateLobby`, `onUpdateSolved`, `onEnterPlaying`, `onEnterSolved` i `onReset`, są opcjonalne. Programista nadpisuje je tylko wtedy, gdy ich potrzebuje.

HERALD ponawia rozkaz, gdy nie dostanie potwierdzenia, więc moduł może otrzymać ten sam rozkaz kilka razy. Rozkazy wspólne są na to przygotowane. Na przykład `START` odebrany w stanie `PLAYING` nie losuje nowej zagadki, a moduł jedynie ponownie odsyła `ACK:START`.

Rozwiązanie zagadki moduł zgłasza metodą `solve`, która działa tylko w stanie `PLAYING`. Metoda umieszcza ramkę `SOLVED` w dwóch miejscach naraz:
* w kolejce zdarzeń, która ma pierwszeństwo i ponawia wysyłkę,
* w skrzynce statusu, która wysyła ramkę zaraz po zdarzeniach.

Ramka `SOLVED` jest najważniejszym pakietem w grze, a dwie niezależne drogi zwiększają szansę, że dotrze do bramki. HERALD ignoruje duplikaty, więc powtórzone powiadomienie nie zaliczy naprawy dwa razy.

### P2.1.2. Komunikacja radiowa

Klasa `CommsManager` obsługuje radio, a jej metoda `CommsManager::begin` inicjalizuje je w czterech krokach:
1. Ustawia Wi-Fi w trybie stacji.
2. Włącza protokół dalekiego zasięgu `WIFI_PROTOCOL_LR` na kanale 1.
3. Dodaje Gateway jako jedynego odbiorcę.
4. Uruchamia zadanie `commTask` przypięte do rdzenia 0.

Logika zagadki działa na rdzeniu 1, a radio na rdzeniu 0. Dzięki temu wolna transmisja nie blokuje odczytu przycisków i pokręteł. Rdzenie wymieniają dane wyłącznie przez trzy kolejki systemowe zestawione w Tabeli P2.1.

Tabela P2.1. Kolejki w klasie `CommsManager`
| Kolejka | Pojemność | Kierunek | Zachowanie przy zapełnieniu |
| :--- | :--- | :--- | :--- |
| `_eventQueue` | 8 | rdzeń 1 -> rdzeń 0 | Oczekiwanie do 200 ms, potem odrzucenie. |
| `_statusMailbox` | 1 | rdzeń 1 -> rdzeń 0 | Nadpisanie poprzedniego statusu. |
| `_rxQueue` | 8 | sterownik Wi-Fi -> rdzeń 1 | Odrzucenie rozkazu. |

Źródło: opracowanie własne.

Każda kolejka ma inne przeznaczenie:
* `_eventQueue` przechowuje ważne zdarzenia, np. `SOLVED` lub `ACK`, z których żadne nie może zginąć.
* `_statusMailbox` przechowuje tylko najnowszy status, np. położenie pokręteł, ponieważ starszy status nie ma już znaczenia.
* `_rxQueue` przechowuje rozkazy odebrane z radia. Funkcja zwrotna radia jedynie je kopiuje, a wykonanie odbywa się później w pętli głównej.

Zadanie `commTask` najpierw wysyła zdarzenia z `_eventQueue`, a status ze `_statusMailbox` dopiero wtedy, gdy kolejka zdarzeń jest pusta. Gdy obie kolejki są puste, zadanie zasypia na najwyżej 20 ms.

Każdy pakiet ESP-NOW ma stały rozmiar 216 bajtów i składa się z dwóch pól:
* identyfikatora modułu o długości 16 bajtów,
* treści wiadomości o długości 200 bajtów.

Zbyt długa treść zostaje obcięta bez ostrzeżenia, o czym musi pamiętać programista dodający nową ramkę.

Funkcja `esp_now_send` jedynie przekazuje pakiet do układu radiowego i nie gwarantuje, że pakiet dotarł. Ponieważ pakiet jest wysyłany na konkretny adres MAC bramki, Gateway po jego odebraniu odsyła automatyczne potwierdzenie sprzętowe.

Metoda `sendWithStrategy` czeka na to potwierdzenie najwyżej 50 ms, a wynik zgłasza funkcja zwrotna `onDataSent`. Brak potwierdzenia oznacza, że pakiet przepadł w zakłóceniach, i wtedy o dalszych krokach decyduje strategia ponawiania. Jest to wzorzec Strategia.

W kodzie są dwie strategie:
* `StatusRetryStrategy` nigdy nie ponawia, ponieważ utracony status wkrótce zastąpi nowszy.
* `CriticalRetryStrategy` ponawia do pięciu razy co 50 ms, co daje łącznie sześć prób.

W najgorszym przypadku obsługa jednego zdarzenia trwa około 550 ms i w tym czasie moduł nie wysyła żadnej innej wiadomości.

Funkcja `onDataRecv` nie sprawdza adresu nadawcy, tylko kopiuje treść pakietu do kolejki `_rxQueue`. Za trafienie rozkazu do właściwego modułu odpowiada bramka, która wysyła go na adres MAC adresata.

### P2.1.3. Rejestr rozkazów

Klasa `CommandManager` przypisuje nazwom rozkazów funkcje do ich obsługi. Dzięki temu nowy rozkaz dodaje się jedną rejestracją w `onInit`, bez zmieniania biblioteki.

Rozkazy są przechowywane w tablicy o stałej pojemności `MAX_COMMANDS = 10`. Stała tablica zamiast listy dynamicznej chroni pamięć mikrokontrolera przed fragmentacją.

Metoda `executeCommand` działa w dwóch krokach:
1. Dzieli odebrany tekst w miejscu pierwszego dwukropka na nazwę i argumenty, na przykład `TARGET:50:20:80` daje nazwę `TARGET` i argument `50:20:80`.
2. Wykonuje funkcję zarejestrowaną pod tą nazwą.

Funkcje obsługi są wyrażeniami lambda działającymi na rdzeniu 1, więc mogą sterować peryferiami. Nie powinny jednak zawierać długich opóźnień, bo zatrzymają zagadkę.

Moduł `MODULE_02_POTEN` ma już zajętych dziewięć z dziesięciu miejsc w rejestrze rozkazów, dlatego dodanie więcej niż jednego rozkazu wymaga zwiększenia stałej `MAX_COMMANDS` w pliku `CommandManager.h`.

## P2.2. Bramka Gateway

Bramka jest mostem między komputerem a modułami i tłumaczy linie tekstu z USB na pakiety radiowe oraz odwrotnie. Nie zna zasad gry ani stanów modułów, stanowi jedynie funkcję pośrednika.

Cały kod bramki znajduje się w klasie `Gateway` w pliku `Firmware/Gateway/src/main.cpp`.

Przy uruchomieniu bramka wykonuje cztery kroki:
1. Konfiguruje radio tak samo jak moduły.
2. Rejestruje adres rozgłoszeniowy `FF:FF:FF:FF:FF:FF`, który pozwala wysłać pakiet do wszystkich modułów naraz.
3. Wypisuje na USB linię `[GATEWAY] Gotowy! MAC:`, po której HERALD rozpoznaje port bramki.
4. Rozsyła rozkaz `DISCOVERY`, na który włączone moduły odpowiadają, dzięki czemu bramka je poznaje.

Następnie pętla główna w każdym obiegu wykonuje trzy czynności opisane poniżej.

### P2.2.1. Obsługa pakietów radiowych

Funkcja zwrotna `onDataRecv` kopiuje adres nadawcy, identyfikator i treść pakietu do kolejki `_radioQueue`, która mieści 32 pakiety. Metoda `processRadioQueue` w pętli głównej przetwarza je po kolei.

Dla każdego pakietu bramka wykonuje kolejne kroki:
1. Nowego nadawcę dopisuje do tablicy `_modules`, mieszczącej 10 modułów, i rejestruje go jako odbiorcę ESP-NOW. Od tej chwili bramka może wysyłać do niego rozkazy bezpośrednio.
2. Aktualizuje czas ostatniego odbioru `lastSeenTime`.
3. Jeżeli moduł był wcześniej niedostępny lub zgłasza się pierwszy raz, wysyła na USB linię `STATUS|<ID>|ONLINE`.
4. Przepisuje treść pakietu na USB jako linię `STATUS|<ID>|<TREŚĆ>`.

### P2.2.2. Aktywne sondowanie

Bramka sama pilnuje, czy moduły są w zasięgu, za pomocą metody `checkActiveProbing`, która:
1. Sprawdza, czy od danego modułu przyszedł pakiet w ciągu ostatnich 16 s.
2. Jeżeli nie, co 1 s wysyła do niego rozkaz `PING`.
3. Razem z trzecim zapytaniem wysyła do HERALD linię `STATUS|<ID>|OFFLINE`.

Po wysłaniu `OFFLINE` bramka przestaje sondować moduł, który wraca do gry dopiero z własnym sygnałem obecności. Dzięki temu moduły nie muszą nadawać częściej niż co 15 s. Koszt pilnowania łączności ponosi bramka zasilana z komputera, a moduły pracujące w terenie na powerbankach oszczędzają energię.

### P2.2.3. Odczyt portu USB

Metoda `pollUsbRx` odbiera rozkazy od HERALD w trzech krokach:
1. Składa znaki z USB w linię o długości najwyżej 159 znaków. Nadmiar zostaje obcięty bez ostrzeżenia.
2. Po znaku końca linii dzieli ją w miejscu pierwszego dwukropka na adresata i rozkaz.
3. Wysyła rozkaz przez radio do odpowiedniego modułu.

Sposób wysyłki zależy od adresata:
* Jeżeli moduł jest zarejestrowany w tablicy `_modules`, dostaje rozkaz na swój adres MAC.
* Jeżeli nie jest, dostaje rozkaz po wysłaniu go rozgłoszeniowo.
* Adres `ALL` oznacza wysyłkę kolejno do wszystkich znanych modułów, a gdy bramka nie zna żadnego, wysyła jeden pakiet rozgłoszeniowy.

## P2.3. Moduły terenowe

Każdy moduł ma w pliku `main.cpp` wpisaną na sztywno tablicę `GATEWAY_MAC` z adresem MAC bramki, dlatego wymiana mikrokontrolera bramki wymaga zmiany tej tablicy i ponownego wgrania oprogramowania do wszystkich czterech modułów (P6.4).

Pozostałe stałe, takie jak przypisania wyprowadzeń GPIO, czasy filtracji drgań styków i parametry zagadek, są opisane komentarzami bezpośrednio w kodzie każdego modułu.

### P2.3.1. Moduł MODULE_01_START - rozruch i alarm

Moduł MODULE_01_START rozpoczyna misję i steruje kogutami alarmowymi, ale nigdy nie jest celem awarii. Obsługuje go klasa `StartupModule`.

Moduł obsługuje stacyjkę na kluczyk, przycisk z diodą oraz przekaźnik SSR kogutów 12 V, a ich wyprowadzenia zestawiono w Tabeli S2.1.

Dioda przycisku jest sterowana sygnałem PWM przez tranzystor MOSFET 2N7000 z kanałem typu N. Układ ma odwróconą logikę, w której stan niski zapala diodę, dlatego metoda `writeButtonLed` zapisuje wartość `255 - brightness`.

Dioda podpowiada graczom, co mają zrobić:
* kluczyk wyjęty - płynne pulsowanie w cyklu 4 s,
* kluczyk przekręcony przed startem - miganie 4 Hz, zachęta do wciśnięcia przycisku,
* trwająca misja - światło stałe,
* pauza - miganie 1 Hz.

Start misji wymaga przekręcenia kluczyka i wciśnięcia przycisku, kiedy moduł jest w stanie `LOBBY`. Mikrokontroler wysyła wtedy zdarzenie `START` i sam przechodzi w stan `PLAYING`, w którym śledzi położenie kluczyka. Przekręcenie kluczyka zgłasza zdarzeniem `KEY:OFF`, a ponowne ustawienie w załączonej pozycji - zdarzeniem `KEY:ON`.

Rozkazy `ALARM_ON` i `ALARM_OFF` ustawiają flagę `_alarmActive` i sterują wyjściem przekaźnika, a moduł potwierdza je ramkami `ACK`. W czasie pauzy przekaźnik jest zawsze wyłączony, niezależnie od alarmu.

### P2.3.2. Moduł MODULE_02_POTEN - radar trójwymiarowy

Zadaniem gracza jest odnalezienie ukrytego punktu w przestrzeni trójwymiarowej za pomocą manipulowania enkoderami oraz potencjometrem suwakowym. Klasa `PotenModule` wyznacza położenie wskaźnika w trzech osiach, z których każda ma zakres od 0 do 100.

Osie X i Y pochodzą z dwóch enkoderów obrotowych, a oś Z z potencjometru suwakowego na wejściu ADC (Tabela S2.2).

Enkodery są obsługiwane w przerwaniach z tablicą przejść kodu Graya, dzięki czemu szybki obrót pokrętła nie gubi kroków.

Odczyt suwaka bywa zaszumiony, dlatego oś Z przechodzi przez dwa filtry:
* filtr dolnoprzepustowy o współczynniku 0,1, który wygładza drobne wahania,
* filtr skoków, który zmianę o więcej niż 25 jednostek uwzględnia dopiero przy trzecim kolejnym takim odczycie, i to tylko jednym krokiem filtru dolnoprzepustowego.

Po rozkazie `START` metoda `generateTarget` losuje cel, który musi leżeć co najmniej 35 jednostek od bieżącego położenia. Dzięki temu gracz nie trafi w cel przypadkiem. Losowanie powtarza się najwyżej 50 razy.

Pasek 17 diod WS2812B działa jako wskaźnik: im bliżej celu, tym więcej zielonych diod. Liczba diod zmienia się najwyżej o jedną na obieg pętli, aby pasek nie skakał chaotycznie.

Moduł zgłasza rozwiązanie, gdy odległość od celu spadnie do 4 jednostek. Ten margines określa stała `WIN_THRESHOLD`, której zwiększenie ułatwia grę, a zmniejszenie ją utrudnia.

Położenie trafia do HERALD jako status `POS:<X>:<Y>:<Z>`. Moduł wysyła je tylko w stanie `PLAYING`, tylko przy zmianie i nie częściej niż co 100 ms, co ogranicza ruch w sieci radiowej.

### P2.3.3. Moduł MODULE_03_SW - przełączniki XOR

Zadaniem gracza jest zapalenie wszystkich diod za pomocą hebelków. Klasa `SwitchModule` odczytuje sześć hebelków z wyprowadzeń `{16, 15, 7, 6, 5, 4}` i steruje paskiem 15 diod.

Każdy hebelek ma w tablicy `SWITCH_MASKS` maskę bitową obejmującą cztery lub pięć sąsiednich diod. Przestawienie hebelka odwraca stan tych diod operacją XOR. Zagadka jest rozwiązana, gdy świecą wszystkie 15 diod, co odpowiada stałej `ALL_LEDS_ON`.

Metoda `generatePuzzle` buduje zagadkę od końca:
1. Odczytuje bieżące położenie hebelków.
2. Losuje 3 lub 4 hebelki do przestawienia i w ten sposób wyznacza stan docelowy.
3. Oblicza sumę XOR masek hebelków włączonych w stanie docelowym, oznaczoną jako `targetMask`.
4. Oblicza przesunięcie `_puzzleOffset = ALL_LEDS_ON ^ targetMask`.

Dzięki przesunięciu wszystkie diody świecą dokładnie w stanie docelowym, więc gracz zawsze ma rozwiązanie w zasięgu kilku ruchów.

Rozwiązanie jest tylko jedno, co wynika z budowy masek. Najmłodszy bit każdej maski to kolejno 0, 2, 4, 6, 8 i 10, a żaden z tych bitów nie występuje w maskach późniejszych, ponieważ maska o numerze `i` obejmuje wyłącznie bity od `2 * i` wzwyż. Maski mają więc postać schodkową i są liniowo niezależne nad ciałem dwuelementowym, przez co każde z 64 położeń hebelków daje inny układ diod.

Stan hebelków trafia do HERALD jako `SW:<6 bitów>` w dwóch sytuacjach:
* jako zdarzenie przy każdej zmianie,
* jako status co 2 s w stanie `LOBBY` i co 1 s w stanie `PLAYING`.

### P2.3.4. Moduł MODULE_04_AI - rdzeń SI

Zadaniem gracza jest wskazanie liczby, która nie pasuje do pozostałych. Klasa `AiModule` steruje trzema wyświetlaczami TM1637, trzema podświetlanymi przyciskami i trzema paskami LED po 11 diod każdy.

Po rozkazie `START` moduł losuje jedną z czterech reguł, która obowiązuje do końca awarii. Następnie wyświetla trzy liczby, z których dokładnie jedna wyróżnia się według tej reguły.

Każdy generator gwarantuje jednoznaczną odpowiedź:
* `generateEvenOdd` tworzy jedną liczbę parzystą i dwie nieparzyste.
* `generateDivisibleBy5` tworzy jedną liczbę podzielną przez 5 i dwie z resztą od 1 do 4.
* `generateThousands` tworzy dwie liczby z tą samą cyfrą tysięcy i jedną z inną.
* `generateLargest` losuje trzy liczby, a w razie remisu zwiększa największą, aby była większa od pozostałych.

Reakcja na odpowiedź gracza:
* Poprawna odpowiedź wydłuża serię, a wyświetlacze pokazują napis `good` przez 1 s.
* Błędna odpowiedź zeruje serię i wysyła zdarzenie `WRONG`, a wyświetlacze pokazują napis `Err` przez 1,5 s.

Po każdej odpowiedzi moduł losuje nowe liczby według tej samej reguły. Sześć poprawnych odpowiedzi z rzędu kończy zagadkę, a liczbę tę określa stała `STREAK_TARGET`.

Paski LED pokazują postęp i każdy z nich odpowiada dwóm poprawnym odpowiedziom. Po pierwszej pasek zapala 5 z 11 diod, a po drugiej 10, przy czym jedenasta dioda pozostaje zgaszona.

Każda nowa trójka liczb trafia do HERALD jako status `PUZ:<REGUŁA>:<N1>,<N2>,<N3>:<ODP>`. Na tej podstawie panel TRUTHWATCHER pokazuje Mistrzowi Gry poprawną odpowiedź, dzięki czemu może on podpowiedzieć graczom.

## P2.4. Zarządzanie energią w kodzie

Moduły pracują na powerbankach przez wiele godzin, dlatego aby uzyskać jak najdłuższy czas działania, kod ogranicza pobór prądu czterema mechanizmami:
* We wszystkich plikach `platformio.ini` taktowanie procesora obniżono z bazowych 240 MHz do 80 MHz.
* Po każdym przejściu pętli w stanie `LOBBY` mikrokontroler zasypia na 30 ms.
* Sygnał obecności jest wysyłany co 15 s, podczas gdy w pierwszych wersjach kodu był wysyłany co sekundę.
* Zadanie `commTask` czeka na kolejce zamiast ciągle ją sprawdzać.

Radio ESP-NOW jest stale włączone, ponieważ moduł musi w każdej chwili odebrać rozkaz `START`.

Szacowany pobór prądu w stanie `LOBBY` wynosi około 97 mA. W teście praktycznym moduł zasilany z powerbanku 20 000 mAh pracował bez przerwy przez 72 godziny.

Optymalizację można wyłączyć, np. przy podejrzeniu, że powoduje błędy. Wymaga to dwóch zmian:
* usunięcia wiersza `board_build.f_cpu` z pliku `platformio.ini`,
* usunięcia wywołania `vTaskDelay` w metodzie `ShardModule::loop`.
