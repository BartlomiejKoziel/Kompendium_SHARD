# S. Poradnik Serwisanta — dokumentacja sprzętowa systemu SHARD

Ten blok opisuje budowę wewnętrzną, sposób montażu, zasilanie oraz połączenia elektryczne urządzeń systemu SHARD. Procedurę wgrywania oprogramowania mikrokontrolerów oraz podmiany adresu MAC bramki opisano w P1.5 i P6.4.

## S1. Budowa mechaniczna, zasilanie i układy pośredniczące

### S1.1. Konstrukcja obudów, montaż i izolacja elementów

Wszystkie pięć urządzeń bazuje na płytkach ESP32-S3-DevKitC-1 (N16R8), w których komunikacja i wgrywanie oprogramowania odbywają się przez lewe gniazdo USB-C, patrząc od strony portów. Zastosowane podzespoły elektroniczne to uniwersalne części powszechnego użytku, dlatego w razie wymiany ich parametry odczytuje się bezpośrednio z oznaczeń na elementach wewnątrz danej skrzynki.

Rozwiązania montażowe i zabezpieczenia zastosowane wewnątrz modułów:
* Obudowy modułów terenowych wykonano ze stalowych skrzynek, w których otwory pod widoczne elementy wycięto metodą CNC.
* Płytki mikrokontrolerów osadzono w ekspanderach wyprowadzeń wyposażonych w zaciski śrubowe, do których przykręcono przewody sygnałowe i zasilające.
* Aby odizolować spody płytek drukowanych od przewodzącej stalowej obudowy, ekspander pod mikrokontrolerem, przetwornicę napięcia oraz przekaźnik SSR przyklejono mocną taśmą dwustronną do drewnianych podkładek dystansowych, a same podkładki przyklejono taśmą dwustronną do ścianek skrzynki.
* Połączenia przewodów zasilających zrealizowano na złączkach zaciskowych WAGO przyklejonych taśmą dwustronną bezpośrednio do wnętrza obudowy. Są szeroko dostępne i umożliwiają łatwą rekonfigurację okablowania.
* Tranzystory 2N7000 oraz rezystory 10 kΩ polutowano bezpośrednio na przewodach i zaizolowano rurkami termokurczliwymi, podobnie jak wszystkie pozostałe punkty lutownicze na stykach przełączników i przycisków.
* Paski LED WS2812B osadzono w profilach aluminiowych i zabezpieczono na stykach przed zwarciem do metalowych krawędzi.
* Wyświetlacze TM1637 w module MODULE_04_AI osadzono w otworach obudowy na drewnianych podkładkach dystansowych wklejonych klejem epoksydowym.
* Dwa koguty ostrzegawcze 12 V w module MODULE_01_START mają w podstawach magnesy, dzięki czemu podczas gry mocuje się je bezpośrednio do stalowej obudowy lub ustawia obok niej.

Obudowy nie są wodoszczelne. Konserwacja sprzętu ogranicza się do przechowywania skrzynek w suchym pomieszczeniu oraz okresowej kontroli dokręcenia zacisków śrubowych na ekspanderze i stanu taśm mocujących podkładki.

### S1.2. Zasilanie urządzeń

Sposób zasilania zależy od roli urządzenia:
* Bramka Gateway jest zasilana napięciem 5 V bezpośrednio z portu USB komputera przez lewe gniazdo USB-C na płytce mikrokontrolera.
* Moduł MODULE_01_START jest zasilany z zewnętrznego zasilacza 12 V DC podłączonego do wewnętrznych złączek WAGO-4. Napięcie 12 V zasila bezpośrednio obwód dwóch kogutów alarmowych, a po obniżeniu do 5 V przez przetwornicę Step-Down trafia na piny 5V i GND mikrokontrolera.
* Obudowy MODULE_02_POTEN, MODULE_03_SW i MODULE_04_AI mają dwa równoległe gniazda USB-C 5 V: wewnętrzne do podłączenia powerbanka oraz zewnętrzne na obudowie do podłączenia zasilacza sieciowego.

Nie wolno podłączać zasilania do obu gniazd USB-C jednocześnie, gdyż grozi to zwarciem i spaleniem układu. Przed podłączeniem płytki mikrokontrolera do komputera w celu wgrania oprogramowania należy odłączyć od modułu powerbank oraz zewnętrzny zasilacz.

### S1.3. Układy pośredniczące

W torach zasilania i sterowania zastosowano trzy układy dopasowujące:
* Przetwornica Step-Down w module MODULE_01_START obniża napięcie wejściowe 12 V DC do poziomu 5 V DC wymaganego przez płytkę mikrokontrolera.
* Przekaźnik półprzewodnikowy SSR w module MODULE_01_START (wejście sterujące 3,3 V z GPIO 20) załącza od strony masy obwód 12 V DC dwóch połączonych równolegle kogutów alarmowych, izolując mikrokontroler od wyższego napięcia i prądu obciążenia.
* Tranzystory MOSFET 2N7000 z rezystorami 10 kΩ dopasowują logikę 3,3 V mikrokontrolera do napięcia 5 V wymaganego do świecenia diod LED w przyciskach.

## S2. Wyprowadzenia GPIO i schematy połączeń

### S2.1. Bramka Gateway

Bramka Gateway (Rys. S2.1) nie ma podłączonych zewnętrznych elementów do wyprowadzeń GPIO. Płytka ESP32-S3-DevKitC-1 komunikuje się z komputerem przez lewe gniazdo USB-C z prędkością 115200 baud i pośredniczy w wymianie pakietów radiowych ESP-NOW na kanale 1.

![Widok wnętrza bramki komunikacyjnej Gateway](../Zdjecia/wnetrze_gateway.jpg)
Rys. S2.1. Wnętrze bramki komunikacyjnej Gateway
Źródło: opracowanie własne.

### S2.2. Moduł MODULE_01_START

Wyprowadzenia mikrokontrolera i połączenia wewnętrzne modułu startowego zestawiono w Tabeli S2.1 oraz na Rys. S2.2 i Rys. S2.3.

Tabela S2.1. Wyprowadzenia GPIO modułu MODULE_01_START
| Wyprowadzenie | Element | Tryb i działanie |
| :--- | :--- | :--- |
| GPIO 4 | Stacyjka na kluczyk | `INPUT_PULLUP`, zwarcie do masy oznacza stan ON. |
| GPIO 5 | Styk przycisku | `INPUT_PULLUP`, wciśnięcie zwiera pin do masy, stan `LOW` = ON. |
| GPIO 42 | Dioda LED przycisku | `OUTPUT` PWM przez tranzystor 2N7000 i rezystor 10 kΩ, stan `LOW` = ON. |
| GPIO 20 | Przekaźnik SSR (`IN+`) | `OUTPUT`, stan `HIGH` załącza dwa równoległe koguty 12 V; `IN-` spięty z masą. |
| 5V, GND | Zasilanie płytki | Wyjście 5 V z przetwornicy Step-Down zasilanej z szyny 12 V. |

Źródło: opracowanie własne.

![Widok wnętrza modułu MODULE_01_START](../Zdjecia/wnetrze_module_01_start.jpg)
Rys. S2.2. Wnętrze modułu MODULE_01_START
Źródło: opracowanie własne.

![Schemat połączeń modułu MODULE_01_START](rysunki/schemat_module_01_start.png)
Rys. S2.3. Schemat połączeń modułu MODULE_01_START
Źródło: opracowanie własne.

### S2.3. Moduł MODULE_02_POTEN

Wyprowadzenia mikrokontrolera i połączenia wewnętrzne modułu kalibracji współrzędnych 3D zestawiono w Tabeli S2.2 oraz na Rys. S2.4 i Rys. S2.5.

Tabela S2.2. Wyprowadzenia GPIO modułu MODULE_02_POTEN
| Wyprowadzenie | Element | Tryb i działanie |
| :--- | :--- | :--- |
| GPIO 4, GPIO 5 | Enkoder obrotowy 1 (oś X, kanały A i B) | `INPUT_PULLUP`, przerwania na zboczach, wspólne wyprowadzenie do masy. |
| GPIO 15, GPIO 16 | Enkoder obrotowy 2 (oś Y, kanały A i B) | `INPUT_PULLUP`, przerwania na zboczach, wspólne wyprowadzenie do masy. |
| GPIO 8 | Potencjometr suwakowy (oś Z) | Wejście analogowe ADC, skrajne wyprowadzenia do 3V3 i GND. |
| GPIO 19 | Pasek LED WS2812B (17 diod) | `OUTPUT`, zasilanie paska z szyny 5 V. |

Źródło: opracowanie własne.

![Widok wnętrza modułu MODULE_02_POTEN](../Zdjecia/wnetrze_module_02_poten.jpg)
Rys. S2.4. Wnętrze modułu MODULE_02_POTEN
Źródło: opracowanie własne.

![Schemat połączeń modułu MODULE_02_POTEN](rysunki/schemat_module_02_poten.png)
Rys. S2.5. Schemat połączeń modułu MODULE_02_POTEN
Źródło: opracowanie własne.

### S2.4. Moduł MODULE_03_SW

Wyprowadzenia mikrokontrolera i połączenia wewnętrzne modułu przełączników logicznych XOR zestawiono w Tabeli S2.3 oraz na Rys. S2.6 i Rys. S2.7.

Tabela S2.3. Wyprowadzenia GPIO modułu MODULE_03_SW
| Wyprowadzenie | Element | Tryb i działanie |
| :--- | :--- | :--- |
| GPIO 16 | Przełącznik hebelkowy 1 | `INPUT_PULLUP`, załączenie zwiera pin do masy (`LOW`), maska diod 1–4. |
| GPIO 15 | Przełącznik hebelkowy 2 | `INPUT_PULLUP`, załączenie zwiera pin do masy (`LOW`), maska diod 3–7. |
| GPIO 7 | Przełącznik hebelkowy 3 | `INPUT_PULLUP`, załączenie zwiera pin do masy (`LOW`), maska diod 5–9. |
| GPIO 6 | Przełącznik hebelkowy 4 | `INPUT_PULLUP`, załączenie zwiera pin do masy (`LOW`), maska diod 7–11. |
| GPIO 5 | Przełącznik hebelkowy 5 | `INPUT_PULLUP`, załączenie zwiera pin do masy (`LOW`), maska diod 9–13. |
| GPIO 4 | Przełącznik hebelkowy 6 | `INPUT_PULLUP`, załączenie zwiera pin do masy (`LOW`), maska diod 11–15. |
| GPIO 19 | Pasek LED WS2812B (15 diod) | `OUTPUT`, zasilanie paska z szyny 5 V. |

Źródło: opracowanie własne.

![Widok wnętrza modułu MODULE_03_SW](../Zdjecia/wnetrze_module_03_sw.jpg)
Rys. S2.6. Wnętrze modułu MODULE_03_SW
Źródło: opracowanie własne.

![Schemat połączeń modułu MODULE_03_SW](rysunki/schemat_module_03_sw.png)
Rys. S2.7. Schemat połączeń modułu MODULE_03_SW
Źródło: opracowanie własne.

### S2.5. Moduł MODULE_04_AI

Wyprowadzenia mikrokontrolera i połączenia wewnętrzne modułu rdzenia SI zestawiono w Tabeli S2.4 oraz na Rys. S2.8 i Rys. S2.9.

Tabela S2.4. Wyprowadzenia GPIO modułu MODULE_04_AI
| Wyprowadzenie | Element | Tryb i działanie |
| :--- | :--- | :--- |
| GPIO 9 (CLK), GPIO 10 (DIO) | Wyświetlacz TM1637 nr 1 | Dwa przewody sygnałowe do sterownika wyświetlacza, zasilanie 5 V i GND. |
| GPIO 11 (CLK), GPIO 12 (DIO) | Wyświetlacz TM1637 nr 2 | Dwa przewody sygnałowe do sterownika wyświetlacza, zasilanie 5 V i GND. |
| GPIO 13 (CLK), GPIO 14 (DIO) | Wyświetlacz TM1637 nr 3 | Dwa przewody sygnałowe do sterownika wyświetlacza, zasilanie 5 V i GND. |
| GPIO 4, GPIO 5, GPIO 6 | Styki przycisków 1, 2, 3 | `INPUT_PULLUP`, wciśnięcie zwiera odpowiedni pin do masy (`LOW`). |
| GPIO 35, GPIO 36, GPIO 37 | Diody LED przycisków 1, 2, 3 | `OUTPUT`, przez tranzystory 2N7000 i rezystory 10 kΩ, stan `HIGH` podświetla przyciski w czasie aktywnej zagadki. |
| GPIO 15, GPIO 16, GPIO 17 | Paski LED WS2812B 1, 2, 3 | `OUTPUT`, 3 osobne paski po 11 diod, zasilanie 5 V. |

Źródło: opracowanie własne.

![Widok wnętrza modułu MODULE_04_AI](../Zdjecia/wnetrze_module_04_ai.jpg)
Rys. S2.8. Wnętrze modułu MODULE_04_AI
Źródło: opracowanie własne.

![Schemat połączeń modułu MODULE_04_AI](rysunki/schemat_module_04_ai.png)
Rys. S2.9. Schemat połączeń modułu MODULE_04_AI
Źródło: opracowanie własne.
