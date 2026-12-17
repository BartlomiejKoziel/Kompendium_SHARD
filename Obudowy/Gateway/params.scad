// Obudowa SHARD Gateway – wszystkie wymiary w jednym miejscu.
// Układ (pozycja złożona): X w poprzek, 0 = lewa ścianka patrząc od portów;
// Y wzdłuż, 0 = zewnętrzna powierzchnia przedniej ścianki (porty); Z w górę, 0 = dno.
// Warstwa druku: 0,2 mm (Prusa MK4). Wysokości pokrywy są wielokrotnością warstwy.

$fn = 48;

// --- Płytka stykowa ---------------------------------------------------------
breadboard_rows = 30;                    // 30 (bez cięcia) albo 22 (cięcie między 8 a 9)
pitch = 2.54;

// --- Korpus -----------------------------------------------------------------
wall = 3.5;                              // ścianki (boki, przód, tył)
floor_t = 2.3;                           // dno
cav_w = 36.0;                            // wnęka na płytkę stykową (wcisk, sprawdzone)
cav_l = 82.0 - (30 - breadboard_rows) * pitch; // 82,0 przy 30 rzędach
W = cav_w + 2 * wall;                    // 43,0 – szerokość
L = cav_l + 2 * wall;                    // 89,0 – długość
H = 27.0;                                // wysokość
corner_r = 2.0;                          // zaokrąglenie pionowych krawędzi
foot_chamfer = 0.4;                      // faza dolnej krawędzi (stopa słonia)
ears = false;                            // krążki w narożnikach przeciw podwijaniu (eksport: true)
ear_d = 16;                              // średnica krążka, środek w narożniku obrysu
ear_h = 0.4;                             // 2 warstwy po 0,2 – odrywane po druku

bb_h = 9.0;                              // wysokość płytki stykowej
bb_top = floor_t + bb_h;                 // 11,3
pcb_bottom = bb_top + 2.0;               // 13,3
pcb_t = 1.6;
parts_h = 7.0;                           // ostrożna wysokość elementów nad płytką stykową
clear_z = bb_top + parts_h + 0.6;        // 18,9 – najniższy punkt przy pokrywie

// --- Rowek pokrywy (boki i przód) ------------------------------------------------
groove_d = 2.0;                          // w głąb ścianki
groove_z0 = 23.9;
groove_z1 = 25.5;
back_cut_z = 18.4;                       // wycięcie tylnej ścianki (przejście tunelu)

// --- Pokrywa ----------------------------------------------------------------
layer = 0.2;
fit_slide = 0.2;                         // luz przesuwu na stronę
lid_w = cav_w + 2 * groove_d - 2 * fit_slide; // 39,6
lid_x0 = (W - lid_w) / 2;                // 1,7
lid_y0 = wall - groove_d + fit_slide;    // 1,7 – wjeżdża w rowek przedni
lid_t = 6 * layer;                       // 1,2 – płyta (6 warstw)
relief_h = 3 * layer;                    // 0,6 – żółta warstwa (3 warstwy)
color_change_z = lid_t + layer;          // 1,4 – M600: pierwsza warstwa koloru
lid_z = groove_z0;                       // pokrywa leży na dnie rowka

skirt_ch_w = 1.2;                        // kanał zaślepki od spodu pokrywy
skirt_ch_d = 3 * layer;                  // 0,6
skirt_tongue_w = 1.1;
finger_w = 12; finger_l = 2; finger_d = 3 * layer; // wycięcie na palec (góra)
finger_gap = 1.0;                        // kanał przerwany pod wycięciem na palec ± tyle

// --- Gniazdo USB / otwór na wtyczkę ------------------------------------------
// Pozycje elementów płytki liczone od wnęki (płytka stykowa leży w narożniku X = wall, Y = wall).
usb_x = wall + 10.5;                     // 14,0
usb_z = 14.1;
plug_w = 14.0;
plug_h = 8.5;
plug_r = 3.0;
plug_chamfer = 0.8;

// --- Diody ------------------------------------------------------------------
led_x = wall + 11.0;                     // RGB: 14,5
led_y = wall + 21.5;                     // 25,0
pled_x = wall + 17.0;                    // dioda zasilania (Y jak RGB): 20,5

// --- Znak -------------------------------------------------------------------
logo_scale = 0.03;                       // mm / jednostkę diagramu (wysokość ok. 26 mm)
core_x = W / 2 - 2.0;                    // środek rdzenia (566,517): 2 mm od osi w stronę diody
core_y = led_y;                          // wzdłuż: dokładnie nad diodą RGB
stroke = 0.9;                            // kontur odłamków
text_y = L - 26;                         // środek napisów wzdłuż pokrywy (63 przy 30 rzędach)
shard_text_x = core_x + 3.0;             // linia bazowa „SHARD”
gate_text_x = core_x + 9.0;              // linia bazowa „GATEWAY”
gate_bold = 0.2;                         // pogrubienie „GATEWAY” (offset delta)

// --- Pęknięcia na bokach ----------------------------------------------------
crack_d = 0.6;
crack_w = 0.9;
crack_zmin = 2.0;
crack_zmax = 22.5;

// --- Luzy -------------------------------------------------------------------
fit_press = 0.15;                        // wkładka / szyjka tunelu w otworze rdzenia

// --- Tunel światła ----------------------------------------------------------
tunnel_wall = 1.0;
neck_h = 3 * layer;                      // 0,6 – szyjka w otworze pokrywy
neck_wall = 0.8;
tunnel_foot = 6.0;                       // kwadrat nad diodą RGB

// --- Zaślepka tyłu ----------------------------------------------------------
skirt_gap = 0.2;                         // luz nad krawędzią wycięcia tylnej ścianki

// --- Pochodne wspólne dla pokrywy i zaślepki -----------------------------------
skirt_ch_y = L - wall / 2;               // oś kanału zaślepki (87,25)
// Kanał i wypust przerwane pod wycięciem na palec (inaczej płyta byłaby przecięta na wylot).
skip_x0 = W / 2 - finger_w / 2 - finger_gap;  // 14,5
skip_x1 = W / 2 + finger_w / 2 + finger_gap;  // 28,5
skirt_segments = [[lid_x0, skip_x0], [skip_x1, lid_x0 + lid_w]];
tunnel_flange = 0.8;                     // kołnierz tunelu pod pokrywą (nie przejdzie przez otwór)
assembled = false;                       // true = część w pozycji złożonej (testy, podgląd)
