# Obudowa bramki Gateway

Parametryczny model obudowy bramki Gateway (ESP32-S3-DevKitC-1 na płytce stykowej) w programie OpenSCAD.

Wymiary zewnętrzne: 43 × 89 × 27 mm. Ścianki mają 3,5 mm grubości. Pokrywa wchodzi na 2 mm w rowki w bokach i w przedniej ściance, więc od strony portu USB nie ma szczeliny.

![Złożenie](render/assembly.png)
![Pokrywa z góry](render/lid_top.png)

## Pliki

| Plik | Zawartość |
| :--- | :--- |
| `params.scad` | Wszystkie wymiary i luzy; jedyne miejsce, w którym zmienia się wymiary. |
| `logo.scad` | Znak SHARD i napisy (2D). |
| `body.scad` | Korpus z otworem na wtyczkę USB-C i rowkami pokrywy. |
| `lid.scad` | Pokrywa ze znakiem. |
| `insert.scad` | Półprzezroczysta wkładka rdzenia. |
| `tunnel.scad` | Tunel światła od diody RGB do rdzenia. |
| `skirt.scad` | Zaślepka tylnej ścianki, klejona do pokrywy. |
| `assembly.scad` | Podgląd złożenia. |
| `stl/` | Gotowe pliki STL do druku. |
| `render/` | Podglądy modelu. |

## Eksport STL

Gotowe pliki STL są w katalogu `stl/`. Po zmianie parametrów każdą część eksportuje się w OpenSCAD: otwórz plik części (np. `lid.scad`), wyrenderuj (F6) i zapisz jako STL. Korpus eksportuje się z krążkami w narożnikach:

```powershell
openscad -o stl/body.stl -D "ears=true" body.scad
```

## Druk (Prusa MK4, dysza 0,4, warstwa 0,2 mm)

| Część | Materiał | Orientacja | Uwagi |
|---|---|---|---|
| `body.stl` | czarny PLA | dnem do stołu | bez podpór; faza 0,4 na dolnej krawędzi zastępuje kompensację stopy słonia; w narożnikach krążki ⌀16 × 0,4 mm przeciw podwijaniu rogów – oderwij po druku |
| `lid.stl` | czarny + żółty | płytą do stołu | **M600 na wysokości 1,4 mm** (patrz niżej) |
| `tunnel.stl` | czarny | szyjką do góry | bez podpór; najbardziej pochylona ścianka (od strony diody zasilania) ma ok. 55° od pionu, więc włącz dobre chłodzenie |
| `insert.stl` | półprzezroczysty PLA | płasko | 100% wypełnienia albo 2–3 obrysy; dyfuzję daje sam druk, w razie potrzeby przeszlifuj |
| `skirt.stl` | czarny | na tylnej ściance (tak jak w pliku) | wypusty leżą poziomo, nie wymagają podpór |

### Ustawienia PrusaSlicer (Easy PLA, dysza 0,4)

**Wspólne dla wszystkich części**
- Drukarka: `Original Prusa MK4 Input Shaper 0.4 nozzle` (albo MK4S, zależnie od maszyny).
- Druk: `0.20mm STRUCTURAL` (wolniejsze ścianki zewnętrzne, lepsze detale; korpus może iść na `0.20mm SPEED`).
- Filament: profil producenta (np. `Fiberlogy Easy PLA`), w razie braku `Generic PLA`. Dysza 215 °C pierwsza warstwa / 210 °C dalej, stół 60 °C.
- Warstwy: wysokość 0,2 mm, **pierwsza warstwa 0,2 mm** (od niej zależy zmiana koloru na 1,4 mm).
- Generator obrysów: Arachne (domyślny). Podpory: brak.
- Brim: dozwolony na korpusie, tunelu i zaślepce (szerokość 3–5 mm, odstęp brimu 0,1 mm). Na pokrywie lepiej bez: resztka brimu na dolnej krawędzi zaciera się w rowkach. Jeśli jednak z brimem, oczyść krawędź do gładkiej.
- Gdy korpus się odkleja: płyta umyta płynem do naczyń (sam alkohol nie wystarcza), stół 65 °C, wentylator wyłączony na pierwsze 4 warstwy, brim 5 mm z odstępem 0, drukarka osłonięta od przeciągów.
- Kompensacja stopy słonia: 0,2 mm (domyślna w profilach Prusa, nie wyłączaj: dolna krawędź pokrywy jedzie w rowkach).
- Arkusz: gładki PEI (gładkie dno korpusu do przyklejenia).

**Według części**

| Część | Obrysy | Wypełnienie | Góra / dół | Inne |
|---|---|---|---|---|
| `body.stl` | 3 | 15% gyroid | 5 / 4 | szew `Rear` albo malowany na tylnej ściance (od anteny), żeby nie trafiał na pęknięcia |
| `lid.stl` | 2 | 100% (i tak cała pełna) | – | M600 na 1,40 mm; prędkość ścianki zewnętrznej max 25 mm/s dla ostrych liter |
| `tunnel.stl` | 2 | 15% | 4 / 3 | wentylator 100%; zostaw dynamiczne zwalnianie nad zwisami |
| `insert.stl` | 2 | 100% rectilinear | – | półprzezroczysty filament |
| `skirt.stl` | 3 | 20% | 4 / 4 | – |

**Rozmieszczenie na stołach:** zmiana koloru działa na całą warstwę stołu, więc pokrywę drukuj **sama**. Inaczej korpus, tunel i zaślepka powyżej 1,4 mm wyjdą na żółto.
1. Stół 1, czarny: `body` + `tunnel` + `skirt` (więcej części na stole wydłuża czas warstwy, co pomaga tunelowi).
2. Stół 2, czarny → żółty: `lid`.
3. Stół 3, półprzezroczysty: `insert`.

### Zmiana koloru na pokrywie

Płyta pokrywy ma 1,2 mm (6 warstw po 0,2), żółty znak 0,6 mm (3 warstwy) nad nią. W PrusaSlicer, po pocięciu, przesuń suwak warstw na **1,40 mm** (pierwsza warstwa znaku) i kliknij „+”, żeby dodać zmianę koloru (M600). Drukarka zatrzyma się po warstwie 1,20 mm; załaduj żółty filament i wznów.

Jeśli zmienisz wysokość warstwy, zmień `layer` w `params.scad`; grubość płyty, wysokość znaku i wysokość zmiany koloru (`color_change_z`) liczą się z niej same. Przy pierwszej warstwie innej niż `layer` sprawdź w podglądzie, czy granica wypada na 1,2 mm.

**Sprawdzenie przed drukiem:** w podglądzie warstw PrusaSlicer obejrzyj warstwy 1,4–1,8 mm. Litery „GATEWAY” muszą mieć ciągłe linie. Jeśli są przerwy, zwiększ `gate_bold` w `params.scad` (np. 0,25–0,3) i wyeksportuj ponownie pliki STL.

## Montaż

1. Wciśnij płytkę stykową z ESP32 we wnękę korpusu (porty przy przedniej ściance z otworem).
2. Wciśnij tunel od spodu pokrywy, szyjką w sześciokątny otwór rdzenia, aż kołnierz oprze się o pokrywę. Rdzeń jest nieregularnym sześciokątem, więc szyjka wchodzi tylko w jednym ułożeniu; dolny koniec tunelu wypada wtedy nad diodą RGB.
3. Wciśnij wkładkę od góry; oprze się na szyjce tunelu i zlicuje z żółtym znakiem.
4. Przyklej zaślepkę klejem CA: wypusty w kanał od spodu tylnego końca pokrywy, zewnętrzna ścianka równo z końcem pokrywy.
5. Wsuń pokrywę od tyłu w rowki, aż oprze się o przednią ściankę. Zaślepka zamknie wycięcie tylnej ścianki i służy za uchwyt; wycięcie na palec jest na górze przy tylnej krawędzi.

## Dopasowanie

| Problem | Parametr w `params.scad` | Kierunek |
|---|---|---|
| wkładka lub szyjka tunelu za luźna | `fit_press` (0,15) | zmniejsz, np. 0,10 |
| wkładka lub szyjka tunelu za ciasna | `fit_press` | zwiększ, np. 0,20 |
| pokrywa chodzi za ciężko / za lekko | `fit_slide` (0,2 na stronę) | zwiększ / zmniejsz |
| większa wtyczka USB-C | `plug_w`, `plug_h` (14 × 8,5) | zwiększ |

Po zmianie wyeksportuj ponownie pliki STL (sekcja „Eksport STL”).

Wkładkę, tunel i zaślepkę można drukować osobno; przy zmianie `fit_press` wystarczy przedrukować wkładkę i tunel.

## Dioda zasilania

Czerwona dioda zasilania leży ok. 6 mm od diody RGB i świeci zawsze. Tunel ma ściankę po jej stronie, ale kończy się kilka mm nad płytką, więc rdzeń może lekko łapać czerwień. Jeśli to przeszkadza, zaklej diodę zasilania kawałkiem czarnej taśmy izolacyjnej.

## Wariant awaryjny rdzenia

Zamiast wkładki: matowa folia (np. kalka techniczna) przyklejona na czoło szyjki tunelu przed wciśnięciem go w pokrywę.
