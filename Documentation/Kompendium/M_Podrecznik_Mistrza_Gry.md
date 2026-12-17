# M. Podręcznik Mistrza Gry — instrukcja obsługi systemu SHARD

Niniejszy dokument stanowi praktyczną instrukcję obsługi systemu SHARD przeznaczoną dla Mistrza Gry. Opisuje budowę i zamysł poszczególnych urządzeń, uruchamianie i prowadzenie rozgrywki oraz tworzenie własnych scenariuszy.

## M1. Ogólny zamysł i zasada działania systemu

System SHARD służy do prowadzenia gier terenowych w czasie rzeczywistym. Zadaniem graczy jest utrzymanie sprawności wirtualnego obiektu (np. statku kosmicznego, stacji badawczej lub maszyny przemysłowej – zależnie od wczytanego scenariusza), w którym cyklicznie wybuchają awarie podsystemów. Każda awaria wymaga fizycznego rozwiązania zagadki na odpowiedniej skrzynce terenowej przed upływem wyznaczonego czasu.

### M1.1. Elementy składowe systemu

System składa się z części programowej uruchamianej na komputerze PC z systemem Windows oraz pięciu urządzeń sprzętowych:
* Aplikacja główna `HERALD` działa na komputerze PC i wyświetla na pełnym ekranie pulpit dla graczy (paski wytrzymałości kadłuba i trzech podsystemów, cztery kafelki stacji oraz konsolę tekstową z czatem). Wewnątrz aplikacji działa silnik gry, który przechowuje cały stan rozgrywki, odlicza czas i zarządza awariami.
* Panel webowy `TRUTHWATCHER` to wbudowany w aplikację `HERALD` serwer WWW nasłuchujący na porcie `5000`. Mistrz Gry otwiera go w przeglądarce na telefonie lub laptopie, aby wybrać scenariusz, przetestować łączność radiową, uzbroić sesję, a w trakcie gry obserwować stan skrzynek, ręcznie wywoływać lub zaliczać awarie oraz pisać wiadomości do graczy.
* Bot `Telegram` stanowi dodatkowy kanał nadzoru przez internet. Automatycznie przesyła Mistrzowi Gry powiadomienia o wybuchu awarii, jej naprawie, upływie czasu, końcu gry oraz wiadomościach wpisanych przez graczy, a także pozwala sterować grą za pomocą komend tekstowych.
* Pliki scenariuszy `LIGHTWEAVE` (`HERALD/Scenarios/*.json`) określają wszystkie napisy na ekranie graczy, początkowe punkty wytrzymałości (HP), odstępy między awariami, czasy napraw, kary HP oraz listę awarii, bez konieczności modyfikowania programu komputerowego ani oprogramowania skrzynek. To tutaj decydujemy o przebiegu fabuły i klimacie gry.
* Bramka `Gateway` to urządzenie podłączane przewodem USB-C do komputera z działającą aplikacją `HERALD`. Pełni rolę mostu komunikacyjnego: tłumaczy polecenia z komputera na bezprzewodowe sygnały radiowe dalekiego zasięgu oraz przekazuje meldunki odebrane z modułów z powrotem do komputera.
* Moduł startowy `MODULE_01_START` służy do rozpoczęcia misji przez graczy, wstrzymywania rozgrywki oraz sygnalizacji świetlnej trwających awarii. Moduł ten nie posiada zagadki i nigdy nie jest celem awarii.
* Trzy moduły zagadkowe (`MODULE_02_POTEN`, `MODULE_03_SW` oraz `MODULE_04_AI`) to bezprzewodowe skrzynki rozmieszczane w terenie lub w sąsiednich pomieszczeniach, na których gracze rozwiązują zadania podczas awarii.

Wszystkie informacje o przebiegu sesji (bieżące punkty wytrzymałości, aktywna awaria, lista naprawionych wcześniej modułów) są przechowywane wyłącznie w aplikacji `HERALD`. Moduły terenowe wykonują jedynie nadsyłane z komputera polecenia uruchomienia lub wygaszenia zagadki i odsyłają meldunki o jej rozwiązaniu oraz odczyty manipulatorów. Dzięki takiemu podziałowi chwilowa utrata zasilania skrzynki lub odpięcie kabla USB bramki nie resetuje stanu misji.

### M1.2. Przebieg pętli rozgrywki

Kolejne etapy rozgrywki – od uruchomienia programu do zakończenia misji – działają w następujący sposób:
1. Oczekiwanie na uzbrojenie: po uruchomieniu aplikacji `HERALD` ekran graczy jest zasłonięty planszą `OCZEKIWANIE NA UZBROJENIE SESJI` z adresami sieciowymi panelu Mistrza Gry. Jeżeli na tym etapie ktoś przekręci kluczyk i wciśnie przycisk na module `MODULE_01_START`, aplikacja zignoruje ten sygnał i automatycznie cofnie moduł do stanu czuwania.
2. Uzbrojenie sesji: gdy Mistrz Gry wybierze scenariusz w panelu `TRUTHWATCHER` i uzbroi sesję (M4.3), plansza powitalna znika, a na ekranie pojawiają się paski wytrzymałości, kafelki stacji z napisami ze scenariusza oraz komunikat początkowy w konsoli.
3. Rozpoczęcie misji i odliczanie do awarii: gracz przekręca kluczyk w stacyjce modułu `MODULE_01_START` i wciska czerwony przycisk. W konsoli pojawia się komunikat rozpoczęcia misji, a silnik gry losuje czas do pierwszej awarii z przedziału określonego w scenariuszu (M6.3).
4. Wybuch awarii: gdy odliczany czas spadnie do zera albo Mistrz Gry wywoła awarię ręcznie, silnik wybiera kolejną awarię z listy w scenariuszu. Aplikacja `HERALD` odtwarza sygnał alarmowy, wypisuje w konsoli komunikat fabularny, włącza koguty 12 V na module `MODULE_01_START` i uruchamia odliczanie czasu naprawy, a moduł docelowy losuje nowy wariant zagadki.
5. Liniowy spadek wytrzymałości: przez cały czas trwania awarii wytrzymałość kadłuba oraz uszkodzonego podsystemu spada płynnie z każdą sekundą, od wartości z chwili wybuchu awarii do tzw. podłogi, czyli tej wartości pomniejszonej o karę zapisaną w scenariuszu. Poziom podłogi wskazuje na obu paskach pionowa żółta kreska, dzięki czemu gracze od razu widzą, ile stracą, jeśli w ogóle nie zdążą naprawić usterki.
6. Wyciszenie kogutów i tryb paniki: gracze mogą kliknąć na ekranie przycisk `🚨 PRZYJĄŁEM DO WIADOMOŚCI`, co wyłącza koguty na czas pracy nad zagadką. Jeżeli jednak do końca czasu naprawy pozostanie mniej niż próg paniki ustawiony w scenariuszu, np. 60 s, aplikacja odtwarza dźwięk ostrzegawczy i ponownie włącza koguty na ostatnie sekundy naprawy.
7. Rozwiązanie zagadki: gdy gracz rozwiąże zagadkę na skrzynce albo Mistrz Gry zaliczy ją zdalnie, spadek wytrzymałości zatrzymuje się na bieżącym poziomie, więc im szybciej naprawiono usterkę, tym więcej punktów zostaje zachowanych. Koguty gasną, kafelki wracają do stanu spoczynku, a silnik losuje czas do następnej awarii. Skrzynka przez 12 sekund wyświetla animację sukcesu, po czym samoczynnie wygasza diody i wraca do czuwania.
8. Upływ czasu bez naprawy: jeżeli czas na naprawę spadnie do zera, awaria kończy się niepowodzeniem. Wytrzymałość kadłuba i podsystemu zatrzymuje się na poziomie podłogi, a aplikacja wyłącza koguty i cofa moduł zagadkowy do stanu czuwania. Jeżeli wytrzymałość podsystemu spadła do `0%`, stacja zostaje trwale odcięta i nie bierze udziału w dalszej grze.
9. Warunki końca gry: rozgrywka kończy się porażką i wyświetleniem pełnoekranowej planszy końca gry w trzech sytuacjach: gdy wytrzymałość głównego kadłuba spadnie do `0%`, gdy wytrzymałość wszystkich trzech podsystemów spadnie do `0%` albo gdy w momencie próby wywołania kolejnej awarii wszystkie stacje występujące na liście awarii są odcięte.

## M2. Opis zagadek i działania modułów

Widok zewnętrzny bramki przedstawiono na Rys. M2.1, natomiast obudowy czterech modułów terenowych na Rys. M2.2, Rys. M2.3, Rys. M2.4 i Rys. M2.5.

**Uwaga dotycząca zasilania:** w modułach `MODULE_02_POTEN`, `MODULE_03_SW` i `MODULE_04_AI` nie wolno podłączać jednocześnie zasilania do wewnętrznego gniazda USB-C (powerbank) i zewnętrznego gniazda USB-C (zasilacz sieciowy), ponieważ grozi to spaleniem układu (M3.1).

### M2.1. Bramka komunikacyjna Gateway

![Widok obudowy bramki Gateway](placeholder_gateway.png)
Rys. M2.1. Obudowa bramki komunikacyjnej Gateway
Źródło: opracowanie własne.

Po podłączeniu przewodem USB-C do komputera (w **lewe gniazdo USB-C** na płytce, patrząc od strony portów) bramka działa całkowicie automatycznie – sama wykrywa włączone w okolicy moduły terenowe i pośredniczy w komunikacji między nimi a aplikacją `HERALD`.

### M2.2. Moduł MODULE_01_START — rozruch, pauza i koguty alarmowe

![Widok obudowy modułu startowego MODULE_01_START](../Zdjecia/obudowa_module_01_start.jpg)
Rys. M2.2. Obudowa modułu startowego i alarmowego MODULE_01_START
Źródło: opracowanie własne.

Moduł nie zawiera zagadki logicznej i nigdy nie jest celem awarii. Pełni w systemie trzy kluczowe zadania:
* **Uruchomienie misji:** gracze rozpoczynają odliczanie gry poprzez przekręcenie kluczyka w stacyjce i wciśnięcie czerwonego przycisku.
* **Pauza sprzętowa:** przekręcenie lub wyjęcie kluczyka w trakcie gry natychmiast zatrzymuje zegary awarii, drenaż HP oraz wygasza koguty (pozwala to Mistrzowi Gry na bezpieczną przerwę techniczną).
* **Sygnalizacja alarmowa:** steruje dwoma zewnętrznymi kogutami 12 V, które rozbłyskują przy wybuchu awarii oraz w końcowych sekundach trybu paniki.

Moduł zasilany jest z zewnętrznego zasilacza sieciowego **12 V DC**. Sposób świecenia diody LED w czerwonym przycisku informuje o aktualnym stanie modułu.

### M2.3. Moduł MODULE_02_POTEN — kalibracja współrzędnych 3D

![Widok obudowy modułu MODULE_02_POTEN](../Zdjecia/obudowa_module_02_poten.jpg)
Rys. M2.3. Obudowa modułu kalibracji współrzędnych 3D MODULE_02_POTEN
Źródło: opracowanie własne.

Zasada działania zagadki:
1. W chwili wybuchu awarii moduł losuje ukryty punkt docelowy (X, Y, Z) w skali `0–100`, położony zawsze z dala od aktualnego ustawienia obu pokręteł i suwaka, tak aby zagadka nie mogła zaliczyć się sama na starcie.
2. Zadaniem gracza jest jednoczesne dostrojenie obu pokręteł (osie X i Y) oraz suwaka (oś Z) do wylosowanego punktu. Im bliżej właściwych współrzędnych znajdują się wszystkie trzy manipulatory naraz, tym więcej diod na pasku LED zmienia kolor z czerwonego na zielony.
3. Gdy gracz zapełni pasek zielonymi diodami i trafi w punkt docelowy (z niewielkim marginesem tolerancji), zagadka zostaje zaliczona.

### M2.4. Moduł MODULE_03_SW — przełączniki logiczne XOR

![Widok obudowy modułu MODULE_03_SW](../Zdjecia/obudowa_module_03_sw.jpg)
Rys. M2.4. Obudowa modułu przełączników logicznych MODULE_03_SW
Źródło: opracowanie własne.

Zasada działania zagadki:
1. Zadaniem gracza jest ustawienie 6 hebelków w takiej pozycji, aby **wszystkie 15 diod na pasku zaświeciło jednocześnie na zielono** (diody niezałączone świecą na czerwono).
2. Każdy hebelek odpowiada za przypisaną mu grupę 4 lub 5 sąsiednich diod i przy każdym przełączeniu odwraca ich stan na przeciwny (zielone zmienia na czerwone, a czerwone na zielone). Ponieważ grupy sąsiednich hebelków częściowo na siebie nachodzą, przełączenie jednego hebelka wpływa także na diody sąsiadów.
3. Przy każdym uruchomieniu awarii układ początkowy jest dobierany tak, aby zagadka miała dokładnie jedno rozwiązanie i wymagała przełączenia **3 lub 4 hebelków** względem pozycji zastanej na skrzynce.

### M2.5. Moduł MODULE_04_AI — anomalia logiczna na wyświetlaczach 7-segmentowych

![Widok obudowy modułu MODULE_04_AI](../Zdjecia/obudowa_module_04_ai.jpg)
Rys. M2.5. Obudowa modułu rdzenia SI MODULE_04_AI
Źródło: opracowanie własne.

Zasada działania zagadki:
1. W chwili wybuchu awarii moduł losuje **jedną z czterech reguł matematycznych** (Tabela M2.1), która obowiązuje przez cały czas trwania danej usterki.
2. Na trzech wyświetlaczach pojawiają się trzy liczby, z których dwie mają wspólną cechę, a jedna do nich nie pasuje. Gracz musi wcisnąć przycisk pod wyróżniającą się liczbą.
3. Aby zaliczyć zagadkę, należy wskazać poprawną liczbę **6 razy z rzędu**:
   * po poprawnym wyborze na wyświetlaczach pojawia się napis **`good`**, na paskach LED przybywa 5 zielonych diod i losowany jest kolejny zestaw trzech liczb,
   * po błędnym wyborze na wyświetlaczach pojawia się napis **`Err`**, paski postępu cofają się do zera i serię 6 trafień trzeba zbierać od początku.

Tabela M2.1. Reguły zagadek losowane w module MODULE_04_AI
| Nazwa reguły w panelu `TRUTHWATCHER` | Zasada wyboru poprawnego przycisku |
| :--- | :--- |
| `Wskaż liczbę parzystą` | Dwie liczby są nieparzyste, a jedna parzysta – należy wskazać jedyną liczbę parzystą. |
| `Wskaż liczbę podzielną przez 5` | Dwie liczby nie dzielą się przez 5, a jedna kończy się cyfrą `0` lub `5` – należy wskazać liczbę podzielną przez 5. |
| `Wskaż inny rząd tysięcy` | Dwie liczby zaczynają się tą samą cyfrą tysięcy, a jedna inną – należy wskazać liczbę z inną pierwszą cyfrą. |
| `Wskaż największą liczbę` | Należy wskazać największą z trzech wyświetlanych liczb. |

Źródło: opracowanie własne.

## M3. Zasilanie i rozstawienie skrzynek w terenie

### M3.1. Zasilanie urządzeń i zakaz podwójnego podłączania

Poszczególne elementy systemu zasila się w następujący sposób:
* **Bramka `Gateway`:** zasilana przewodem USB-C bezpośrednio z komputera PC. Kabel należy zawsze wpinać w **lewe gniazdo USB-C** na płytce mikrokontrolera (patrząc od strony portów) – prawe gniazdo nie przesyła danych do aplikacji `HERALD`.
* **Moduł `MODULE_01_START`:** zasilany wyłącznie z zewnętrznego zasilacza sieciowego **12 V DC** .Zasila on zarówno elektronikę skrzynki, jak i koguty alarmowe.
* **Moduły `MODULE_02_POTEN`, `MODULE_03_SW` oraz `MODULE_04_AI`:** posiadają dwa gniazda USB-C (5 V) – wewnętrzne przeznaczone do podłączenia powerbanka oraz zewnętrzne na obudowie przeznaczone do podłączenia zasilacza sieciowego. **Kategorycznie zabrania się podłączania zasilania do obu gniazd USB-C jednocześnie (np. wpięcia zasilacza zewnętrznego, gdy wewnątrz skrzynki jest podłączony powerbank)! Równoczesne podanie napięcia na oba wejścia spowoduje zwarcie i trwałe spalenie układu elektronicznego.**

Ponieważ skrzynki w stanie czuwania mają wygaszone diody i pobierają bardzo mało prądu, niektóre modele powerbanków uznają je za odłączone i wyłączają się samoczynnie po 1–2 minutach. Przed użyciem nowego powerbanka należy podłączyć go do skrzynki pozostawionej w stanie czuwania na **5–10 minut** i upewnić się w panelu `TRUTHWATCHER`, że moduł nie przechodzi w stan `OFFLINE`.

### M3.2. Zasady rozstawienia skrzynek w terenie

Protokół ESP-NOW Long Range został dobrany tak, aby system radził sobie z przeszkodami terenowymi, jednak dla optymalnej pracy warto pamiętać o kilku prostych regułach:
* Najkorzystniejszy układ to wzajemna widoczność — idealnie, gdy z pozycji bramki `Gateway` widać rozmieszczone moduły i na odwrót.
* Na linii sygnału należy w miarę możliwości unikać gęstych ekranów radiowych: blach, metalowych szaf, zbrojonych stropów czy grubych ścian żelbetowych.
* System bez problemu przenika przez standardowe ścianki działowe, drzwi, drewno czy typową roślinność. Kluczowe jest po prostu wykonanie testu łączności przed uzbrojeniem sesji (`Pre-Flight` w panelu `TRUTHWATCHER`), który jednoznacznie potwierdzi, czy w danych punktach terenu zasięg jest w pełni stabilny.
* Obudowy nie są wodoszczelne — przy grach w terenie otwartym należy zabezpieczyć skrzynki przed bezpośrednim deszczem i wilgocią z gruntu.

## M4. Uruchomienie systemu i przygotowanie gry

### M4.1. Kolejność włączania sprzętu

System należy włączać w następującej kolejności:
1. Włączyć zasilanie wszystkich modułów.
2. Podłączyć bramkę `Gateway` przewodem USB-C (lewe gniazdo) do komputera PC.
3. Uruchomić na komputerze aplikację `HERALD`. Dzięki temu program od razu przy starcie automatycznie wykryje bramkę i aktywne moduły.

### M4.2. Otwarcie panelu Mistrza Gry (`TRUTHWATCHER`)

Po uruchomieniu aplikacji `HERALD` na ekranie widoczna jest plansza `OCZEKIWANIE NA UZBROJENIE SESJI`, a na jej dole wyświetlane są adresy sieciowe z portem `5000`. Panel `TRUTHWATCHER` otwiera się w przeglądarce internetowej:
* **na tym samym komputerze PC:** pod adresem `http://127.0.0.1:5000` (aby przełączyć `HERALD` z pełnego ekranu w okno, należy wcisnąć `Esc + Spacja + F11`),
* **na telefonie lub laptopie w tej samej sieci Wi-Fi (lub po podłączeniu komputera do hotspotu z telefonu MG):** pod adresem sieci lokalnej wyświetlonym na ekranie oczekiwania (np. `http://192.168.x.x:5000`),
* **przez internet (VPN Tailscale):** pod adresem `http://100.x.y.z:5000`, gdy na komputerze i telefonie działa aplikacja Tailscale połączona z tą samą siecią prywatną.

### M4.3. Wybór scenariusza, test radia i uzbrojenie sesji

Przygotowanie gry w panelu `TRUTHWATCHER` obejmuje dwa kroki kreatora:
1. **Scenariusz:** z listy `Plik scenariusza` należy wybrać scenariusz gry. Jeżeli w prawym górnym rogu widnieje czerwony napis `USB: BRAK`, należy kliknąć **`Wykryj Gateway`**. Uwaga: automatyczne wykrywanie bramki potwierdza połączenie poprzez odpytanie skrzynek przez radio, dlatego **przynajmniej jeden moduł terenowy musi być w tym momencie włączony** (jeżeli wszystkie moduły są wyłączone, port należy wskazać ręcznie na liście `Port COM` i kliknąć `Połącz z wybranym`). Po połączeniu bramki kliknąć **`Dalej — test radia`**.
2. **Test radia:** Po kliknięciu **`Dalej — test radia`** i naciśnięciu w drugim kroku przycisku **`Uruchom test radia`**, po kilkunastu sekundach wyświetli się tabela wyników – najważniejsza jest w niej kolumna **`Ocena`**:
   * **`stabilne` (zielony):** łączność ze skrzynką jest prawidłowa,
   * **`graniczne` (żółty) lub `niestabilne` (czerwony):** sygnał jest zbyt słaby lub gubi pakiety – należy przestawić wskazaną skrzynkę bliżej bramki lub odsłonić ją zza przeszkody i kliknąć `Powtórz test radia`.
3. **Szybkie sprawdzenie zagadek przed grą:** aby w 2 minuty przetestować fizyczne działanie stacyjki, kogutów, pokręteł, hebelków i przycisków na wszystkich skrzynkach, można wybrać scenariusz testowy **`debug_scenario.json`** (awarie wybuchają w nim co 20–30 sekund, a czas naprawy wynosi 45 sekund). Po teście należy zrestartować aplikację `HERALD` i wybrać docelowy scenariusz dla graczy.
4. **Uzbrojenie sesji:** kliknięcie przycisku **`Uzbrój sesję i otwórz pulpit`** zdejmuje planszę oczekiwania z ekranu graczy, wczytuje napisy ze scenariusza i przełącza panel Mistrza Gry do widoku `3. Rozgrywka`. Od tej chwili system czeka, aż gracze przekręcą kluczyk i wcisną czerwony przycisk na `MODULE_01_START`.

## M5. Obsługa gry w trakcie trwania misji

### M5.1. Ekran graczy (`HERALD`)

Na pełnoekranowym pulpicie graczy znajdują się następujące elementy:
* **Paski wytrzymałości i znacznik „podłogi”:** na górze widoczny jest pasek głównego kadłuba oraz trzy paski podsystemów. W chwili wybuchu awarii na pasku kadłuba i uszkodzonego podsystemu pojawia się **pionowa żółta kreska** – pokazuje ona poziom, na jakim zatrzyma się spadek HP, jeśli gracze w ogóle nie zdążą naprawić usterki przed końcem czasu. Gdy wytrzymałość podsystemu spadnie do `0%`, otrzymuje on status **`ODCIĘTY`** i zostaje wyłączony z dalszej gry.
* **Cztery kafelki stacji:** odwzorowują stan modułów `MODULE_01_START`–`MODULE_04_AI`. Na kafelku alarmowym podczas awarii widoczny jest zegar odliczający czas do końca naprawy oraz przycisk **`🚨 PRZYJĄŁEM DO WIADOMOŚCI`**, którym gracze mogą wyciszyć koguty 12 V (koguty włączą się ponownie same na ostatnie sekundy przed końcem czasu).
* **Konsola pokładowa z czatem (środkowa kolumna):** wyświetla komunikaty o awariach oraz wiadomości od Mistrza Gry. Gracze mogą odpisywać Mistrzowi Gry za pomocą pola tekstowego na dole konsoli.
* **Skrót wyjścia z pełnego ekranu:** jednoczesne wciśnięcie **`Esc + Spacja + F11`** przełącza aplikację `HERALD` między trybem pełnoekranowym a zwykłym oknem.

### M5.2. Panel Mistrza Gry (`3. Rozgrywka`)

Widok `3. Rozgrywka` w panelu `TRUTHWATCHER` służy do bieżącego nadzoru sesji:
* **Sterowanie awariami:** przycisk **`Wywołaj kolejną awarię`** wymusza start usterki bez czekania na zegar, a **`Napraw (RESET)`** natychmiast zalicza zadanie i cofa skrzynkę do czuwania.
* **Telemetria skrzynek:** kafelki pokazują stan łączności, bieżący tryb pracy oraz odczyty na żywo (dla `MODULE_04_AI` panel podświetla poprawną odpowiedź wraz z numerem wyświetlacza, ułatwiając podpowiedzi fabularne).
* **Czat z mostkiem:** pozwala pisać komunikaty do graczy; pole **`PODPIS`** umożliwia wcielenie się w dowolną postać lub system (np. `DOWÓDZTWO`, `KOMPUTER`).

### M5.3. Konfiguracja i obsługa bota Telegram

Bot Telegram pozwala otrzymywać powiadomienia z gry i sterować sesją z telefonu przez internet. Aby go uruchomić:
1. W aplikacji Telegram napisać do oficjalnego bota **`@BotFather`**, utworzyć nowego bota komendą `/newbot` i skopiować otrzymany token.
2. W folderze aplikacji `HERALD` otworzyć plik **`telegram_config.json`** (lub skopiować go z `telegram_config.example.json`) i wkleić token w pole `"bot_token"` (Listing M5.1):
```json
{
  "bot_token": "123456789:ABCDEF_twoj_token_z_BotFather",
  "default_chat_id": 0
}
```
Listing M5.1. Przykładowa zawartość pliku `telegram_config.json`
Źródło: opracowanie własne.

3. Uruchomić aplikację `HERALD`, a na telefonie otworzyć czat ze swoim botem i wysłać komendę **`/start`** (wszystkie obsługiwane komendy zestawiono w Tabeli M5.1).

Tabela M5.1. Komendy bota Telegram w systemie SHARD
| Wpis w czacie bota | Działanie |
| :--- | :--- |
| `/start` | Włącza powiadomienia z gry na danym telefonie i wyświetla listę komend. |
| `/stan` | Wyświetla aktualny poziom HP kadłuba i podsystemów oraz czas pozostały do końca aktywnej awarii. |
| `/awaria` | Natychmiast wywołuje kolejną awarię ze scenariusza. |
| `/napraw` | Natychmiast zalicza trwającą awarię jako naprawioną i wygasza skrzynkę. |
| `/nazwa NOWY_PODPIS` | Zmienia podpis nadawcy wiadomości wyświetlany graczom na ekranie (np. `/nazwa ORBITA`). |
| `/stop` | Wyłącza powiadomienia z gry na danym telefonie. |
| `/pomoc` | Wyświetla listę dostępnych poleceń. |
| Zwykły tekst (bez `/`) | Wysyła wiadomość bezpośrednio na czat ekranu graczy pod aktualnym podpisem. |

Źródło: opracowanie własne.

## M6. Tworzenie własnego scenariusza (LIGHTWEAVE)

Wszystkie napisy na ekranie graczy, czasy oraz lista awarii znajdują się w plikach JSON w katalogu `HERALD/Scenarios/`.

### M6.1. Zasady tworzenia nowego pliku scenariusza

1. W katalogu `HERALD/Scenarios/` należy skopiować plik **`scenario_template.json`**, nadać kopii własną nazwę (np. `baza_ksiezycowa.json`, kodowanie **UTF-8**) i uzupełnić w niej pola tekstowe oraz liczbowe. Sam plik `scenario_template.json` jest ukryty i nie wyświetla się na liście w panelu.
2. W pliku można zostawiać komentarze `// ...`. Wszystkie pola liczbowe z szablonu (takie jak `"initial_hull_hp"` czy `"initial_hp"`) należy uzupełnić wartościami większymi od zera (np. `100`).
3. **Nie wolno zmieniać wartości pól `station_id` (`MODULE_01_START`, `MODULE_02_POTEN`, `MODULE_03_SW`, `MODULE_04_AI`) ani `widget` (`"alarm"`, `"radar"`, `"power"`, `"comms"`)** – łączą one plik scenariusza z konkretnymi skrzynkami i kafelkami na ekranie. Z tego samego powodu jako cel awarii (`target_station`) można wpisać wyłącznie `"MODULE_02_POTEN"`, `"MODULE_03_SW"` lub `"MODULE_04_AI"`.

### M6.2. Opis pól pliku scenariusza

Znaczenie pól ogólnych, pasków wytrzymałości (`vitals`) i ekranu przegranej (`game_over`) zestawiono w Tabeli M6.1, natomiast teksty kafelków (`stations`) i obsługiwane w nich znaczniki dynamiczne – w Tabeli M6.2.

Tabela M6.1. Główne pola konfiguracyjne pliku scenariusza
| Klucz w pliku JSON | Opis i działanie |
| :--- | :--- |
| `header_title` | Główny tytuł wyświetlany na górnej belce ekranu graczy. |
| `startup_message` | Komunikat wypisywany w konsoli po uzbrojeniu sesji (przed przekręceniem kluczyka na `MODULE_01_START`). |
| `mission_start_message` | Komunikat wypisywany w konsoli w chwili rozpoczęcia gry przyciskiem na `MODULE_01_START`. |
| `console_title` | Nagłówek środkowej kolumny z konsolą i czatem. |
| `sender_name` | Domyślny podpis wiadomości wysyłanych przez Mistrza Gry (np. `"MISTRZ GRY"`). |
| `vitals.hull_label`, `vitals.initial_hull_hp` | Nazwa i początkowa wartość (`1–100`) głównego paska wytrzymałości kadłuba. |
| `vitals.subsystems[]` | Trzy podsystemy wyświetlane pod paskiem kadłuba (`station_id`, nazwa `label` oraz początkowa wytrzymałość `initial_hp` z zakresu `1–100`). |
| `game_over.headline`, `subtitle`, `footer`, `header_status` | Napisy wyświetlane na pełnoekranowej planszy końca gry po porażce. |
| `game_over.reason_hull_zero`, `reason_all_subsystems_zero`, `reason_no_stations` | Komunikaty przyczyny porażki wyświetlane odpowiednio przy spadku HP kadłuba do `0%`, zniszczeniu wszystkich trzech podsystemów lub zniszczeniu wszystkich stacji z listy awarii. |

Źródło: opracowanie własne.

Tabela M6.2. Klucze słownika `texts` i znaczniki dynamiczne na kafelkach stacji
| Stacja (`widget`) | Klucz w `texts` | Znaczenie napisu i obsługiwane znaczniki |
| :--- | :--- | :--- |
| `MODULE_01_START` (`alarm`) | `nominal_status`, `nominal_subtitle` | Główny zielony napis i podtytuł na kafelku alarmowym, gdy nie ma awarii. |
| `MODULE_01_START` (`alarm`) | `countdown_suffix` | Dopisek obok zegara odliczającego czas podczas awarii (np. `"DO KATASTROFY"`). |
| `MODULE_02_POTEN` (`radar`) | `coord_idle`, `coord_solved`, `coord_destroyed` | Tekst pod siatką radaru odpowiednio w spoczynku, po rozwiązaniu zagadki oraz po odcięciu stacji (`0% HP`). |
| `MODULE_02_POTEN` (`radar`) | `coord_live` | Tekst podczas kręcenia pokrętłami w czasie awarii; znaczniki **`{x}`**, **`{y}`**, **`{z}`** wstawiają bieżące współrzędne `0–100`. |
| `MODULE_02_POTEN` (`radar`) | `coord_incident` | Tekst ostrzeżenia w czasie awarii na `MODULE_02_POTEN`; znacznik **`{s}`** wstawia pozostałe sekundy. |
| `MODULE_03_SW` (`power`) | `rails_label` | Podpis nad sześcioma wskaźnikami hebelków. |
| `MODULE_03_SW` (`power`) | `status_online`, `status_alarm`, `status_solved`, `status_destroyed` | Krótki napis statusu w prawym górnym rogu kafelka zasilania. |
| `MODULE_03_SW` (`power`) | `destroyed_header`, `destroyed_detail` | Nagłówek i opis wyświetlany po odcięciu stacji (`0% HP`). |
| `MODULE_04_AI` (`comms`) | `streak_header` | Nagłówek nad 6-segmentowym paskiem postępu serii. |
| `MODULE_04_AI` (`comms`) | `channel_1`, `channel_2`, `channel_3` (lub wspólny `node_label`) | Podpisy trzech wyświetlaczy liczbowych (w `node_label` można użyć **`{n}`** dla `1..3` lub **`{nn}`** dla `01..03`). |
| `MODULE_04_AI` (`comms`) | `core_idle`, `core_wrong`, `core_solved`, `core_destroyed` | Dolny pasek statusu odpowiednio w spoczynku, po błędzie, po rozwiązaniu zagadki oraz po odcięciu stacji. |
| `MODULE_04_AI` (`comms`) | `core_calibrating`, `core_incident` | Dolny pasek podczas rozwiązywania zagadki (**`{n}`** wstawia długość serii `0–6`) oraz podczas odliczania czasu awarii (**`{s}`** wstawia pozostałe sekundy). |

Źródło: opracowanie własne.

### M6.3. Konfiguracja czasów (`incident_generator`) i listy awarii (`incidents`)

W sekcji `incident_generator` ustawia się odstępy między kolejnymi awariami oraz próg trybu paniki:
* **Sekundy a minuty:** jeżeli pole `min_interval_seconds` jest większe od `0`, gra losuje czas oczekiwania na awarię w sekundach (`min_interval_seconds`..`max_interval_seconds`) i całkowicie ignoruje pola minutowe. Aby podczas normalnej gry odstępy były losowane w minutach (`min_interval_minutes`..`max_interval_minutes`), pole `min_interval_seconds` musi być równe **`0`**.
* `panic_mode_seconds`: określa, na ile sekund przed końcem czasu naprawy włącza się dźwięk paniki i ponownie załączają się wyciszone wcześniej koguty na `MODULE_01_START`.

W sekcji `incidents` wpisuje się kolejne awarie, podając dla każdej:
* `target_station`: skrzynkę, na której wybuchnie awaria (`"MODULE_02_POTEN"`, `"MODULE_03_SW"` lub `"MODULE_04_AI"`),
* `alarm_title` oraz `terminal_alert`: krótki tytuł awarii na kafelku alarmowym oraz dłuższy opis fabularny wypisywany w konsoli graczy,
* `repair_time_seconds`: czas na rozwiązanie zagadki w sekundach,
* `penalty_hull_hp` oraz `penalty_subsystem_hp`: maksymalną stratę punktów HP kadłuba i podsystemu, jeśli czas upłynie bez naprawy.

**Kolejność awarii:** awarie z listy `incidents` nie są losowane, lecz uruchamiane **po kolei od góry do dołu** (a po wyczerpaniu listy zaczynają się ponownie od pierwszej). Pozwala to zaplanować narastającą trudność gry (np. dać graczom więcej czasu i mniejsze kary w pierwszych awariach, a trudniejsze parametry w kolejnych) oraz uniknąć sytuacji, w której kilka razy z rzędu psuje się ta sama skrzynka.

## M7. Sytuacje awaryjne, rozwiązywanie problemów i reset sesji

### M7.1. Odporność systemu w trakcie gry

* **Przypadkowe wypięcie kabla USB bramki `Gateway`:** nie przerywa gry. Po ponownym wpięciu przewodu USB-C (nawet do innego portu USB w komputerze) aplikacja `HERALD` w ciągu kilku sekund sama odnajduje bramkę i wznawia komunikację.
* **Rozładowanie i wymiana powerbanku w skrzynce:** po podłączeniu nowego powerbanku skrzynka automatycznie zgłasza się do aplikacji `HERALD`, a komputer sam przywraca jej właściwy tryb (jeżeli trwała na niej awaria – od razu uruchamia zagadkę ponownie).
* **Utrata zasięgu lub wyłączenie skrzynki (`OFFLINE`):** jeżeli skrzynka przestanie odpowiadać przez około 18 sekund, w panelu Mistrza Gry pojawia się przy niej czerwony status `OFFLINE` (na ekranie graczy nie wyświetla się żaden błąd techniczny). Dopóki skrzynka jest `OFFLINE`, silnik gry automatycznie **pomija przypisane do niej awarie** i wybiera z listy kolejną awarię dotyczącą sprawnego modułu.

### M7.2. Najczęstsze problemy i ich rozwiązanie

Zestawienie najczęstszych problemów podczas uruchamiania i prowadzenia gry przedstawiono w Tabeli M7.1.

Tabela M7.1. Rozwiązywanie najczęstszych problemów
| Objaw problemu | Przyczyna | Sposób rozwiązania |
| :--- | :--- | :--- |
| Przycisk `Wykryj Gateway` nie znajduje bramki. | Przewód USB-C wpięto do prawego gniazda na płytce bramki albo wszystkie 4 moduły są wyłączone. | Wpiąć kabel USB-C do **lewego gniazda** bramki, włączyć przynajmniej jeden moduł albo wybrać port z listy `Port COM` i kliknąć `Połącz z wybranym`. |
| Moduł po 1–2 minutach w stanie `LOBBY` przechodzi w `OFFLINE`. | Powerbank samoczynnie wyłącza się przy niskim poborze prądu w stanie czuwania. | Włączyć w powerbanku tryb niskiego prądu (Low-Current Mode), użyć innego powerbanka lub zasilić skrzynkę zasilaczem 5 V (pamiętając o odłączeniu powerbanka!). |
| Wciskanie czerwonego przycisku na `MODULE_01_START` nie rozpoczyna gry. | Kluczyk w stacyjce jest wyłączony (dioda pulsuje powoli zamiast migać szybko) albo sesja nie została jeszcze uzbrojona w panelu. | Kliknąć `Uzbrój sesję i otwórz pulpit` w panelu MG, przekręcić kluczyk w `MODULE_01_START` (dioda zacznie szybko migać) i wcisnąć przycisk. |
| Zegary awarii i spadek HP zatrzymały się w trakcie gry. | Wyjęto lub przekręcono kluczyk w module `MODULE_01_START`, co włączyło pauzę (`SYSTEM WSTRZYMANY (BRAK KLUCZA) ⏸`). | Przekręcić kluczyk w module `MODULE_01_START` z powrotem w pozycję załączoną. |
| Telefon nie otwiera panelu `TRUTHWATCHER` pod adresem `:5000`. | Wpisano na telefonie `localhost:5000`, telefon jest w innej sieci Wi-Fi lub Zapora Windows blokuje port `5000`. | Połączyć telefon i PC z tym samym Wi-Fi/hotspotem, wpisać dokładny adres `http://192.168.x.x:5000` z ekranu oczekiwania i zezwolić aplikacji `HERALD` na dostęp w Zaporze Windows. |

Źródło: opracowanie własne.

### M7.3. Pełny reset sesji między kolejnymi drużynami

Aby zresetować grę i przygotować system dla kolejnej grupy graczy:
1. Na komputerze PC wyjść z pełnego ekranu skrótem **`Esc + Spacja + F11`** i zamknąć okno aplikacji `HERALD` (przy zamykaniu aplikacja automatycznie wygasza wszystkie włączone skrzynki i wyłącza koguty).
2. Na module `MODULE_01_START` przekręcić kluczyk w stacyjce w pozycję wyłączoną.
3. Uruchomić aplikację `HERALD` ponownie, w panelu `TRUTHWATCHER` wybrać scenariusz i kliknąć `Uzbrój sesję i otwórz pulpit`.
